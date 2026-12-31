"""在独立的 Codex App Server 请求中复用用户渠道和模型目录。"""

from contextlib import contextmanager
import json
import os
from pathlib import Path
import platform
import queue
import shutil
import subprocess
import tempfile
import threading
import time

from prediction import INSTRUCTIONS, PredictionError

# 一次目录查询或生成共享这一时限，留出退出子进程的时间。
TIMEOUT_SECONDS = 42

# SDK 消息包含模型元数据。一个进程只处理一个工具调用。
MAX_MESSAGE_BYTES = 8 * 1024 * 1024


class AppServer:
    """管理一个工具调用期间的 JSON-RPC 连接和本次产生的通知。"""

    def __init__(self, process):
        """启动读线程，避免等待模型时阻塞调用超时。"""
        # App Server 进程及其标准输入输出由外部上下文统一清理。
        self.process = process
        # 通知可能先于 turn/start 回执到达，按顺序留给生成逻辑处理。
        self.events = []
        # 读线程把完整的字节行交给主线程，便于统一校验消息并处理超时。
        self.lines = queue.Queue()
        # 单连接的 JSON-RPC 序号从 1 开始递增。
        self.request_id = 0
        # 所有阶段共享截止时间，避免逐次续期。
        self.deadline = time.monotonic() + TIMEOUT_SECONDS
        # 独立读线程在子进程退出后收到 EOF。
        self.reader = threading.Thread(target=self.read_lines, daemon=True)
        self.reader.start()

    def read_lines(self):
        """接收有长度上限的字节行，流关闭时让调用及时返回。"""
        try:
            while line := self.process.stdout.readline(MAX_MESSAGE_BYTES + 1):
                self.lines.put(line)
                if len(line) > MAX_MESSAGE_BYTES:
                    break
        except OSError:
            pass
        finally:
            self.lines.put(None)

    def send(self, message):
        """向 App Server 发出一条协议消息，关闭的进程统一视作连接失败。"""
        try:
            self.process.stdin.write(json.dumps(message, ensure_ascii=True).encode("ascii") + b"\n")
            self.process.stdin.flush()
        except OSError as error:
            raise PredictionError("Codex App Server 已退出。") from error

    def receive(self):
        """从本连接读取下一条消息并核对截止时间。"""
        try:
            remaining = self.deadline - time.monotonic()
            if remaining <= 0:
                raise queue.Empty
            line = self.lines.get(timeout=remaining)
        except queue.Empty as error:
            raise PredictionError("等待 Codex 模型超时。请检查渠道，或选一个响应更快的模型。") from error
        if line is None:
            raise PredictionError("Codex App Server 在返回结果前退出。请检查 Codex 版本和配置。")
        if len(line) > MAX_MESSAGE_BYTES:
            raise PredictionError("Codex App Server 消息超过 8 MiB。")
        try:
            message = json.loads(line)
        except ValueError as error:
            raise PredictionError("Codex App Server 返回了无效协议消息。") from error
        if not isinstance(message, dict):
            raise PredictionError("Codex App Server 返回了未知的协议结构。")
        if "id" in message and "method" in message:
            # 独立文本请求没有可批准的用户操作，也不接管账号更新工作流。
            raise PredictionError("该渠道要求额外的 Codex 授权或交互，请检查登录与渠道配置。")
        return message

    def request(self, method, params):
        """发出 RPC 并保留等待期间出现的通知。"""
        self.request_id += 1
        self.send({"id": self.request_id, "method": method, "params": params})
        while True:
            message = self.receive()
            if message.get("id") == self.request_id:
                result = message.get("result")
                if isinstance(result, dict):
                    return result
                error = message.get("error")
                code = error.get("code") if isinstance(error, dict) else None
                detail = f"（{code}）" if isinstance(code, int) else ""
                raise PredictionError(f"Codex 拒绝了 {method} 请求{detail}。请检查版本、模型和渠道设置。")
            if "method" in message:
                self.events.append(message)

    def list_models(self):
        """读取当前 Codex 供应商可见的模型。目录分页与调用共用时限。"""
        ids = []
        cursor = None
        seen_cursors = set()
        while True:
            result = self.request("model/list", {"limit": 100, "cursor": cursor, "includeHidden": False})
            rows = result.get("data")
            if not isinstance(rows, list):
                raise PredictionError("Codex 没有返回可用的模型目录。")
            ids.extend(row.get("model") or row.get("id") for row in rows if isinstance(row, dict))
            cursor = result.get("nextCursor")
            if not cursor:
                return ids
            if not isinstance(cursor, str) or cursor in seen_cursors:
                raise PredictionError("Codex 模型目录分页返回了无效游标。")
            seen_cursors.add(cursor)

    def generate(self, model, conversation, cwd):
        """只有 Codex 明确确认隔离生效才提交对话，关闭连接时回收临时会话。"""
        opened = self.request("thread/start", {
            "cwd": cwd,
            "model": model,
            "sandbox": "read-only",
            "approvalPolicy": "never",
            "ephemeral": True,
            "environments": [],
            "isolatedDynamicTools": True,
            "dynamicTools": [],
            "baseInstructions": INSTRUCTIONS,
            "developerInstructions": "",
        })
        thread = opened.get("thread")
        if (opened.get("isolatedDynamicTools") is not True
                or not isinstance(thread, dict) or thread.get("ephemeral") is not True
                or not isinstance(thread.get("id"), str)):
            raise PredictionError("当前 Codex 无法确认独立文本会话。请升级 Codex，或配置兼容 API 直连。")
        if opened.get("model") != model:
            raise PredictionError("Codex 返回了不同的模型。请在可用模型列表中选择模型 ID。")
        thread_id = thread["id"]
        turn_params = {
            "threadId": thread_id,
            "input": [{"type": "text", "text": conversation}],
            "serviceTier": None,
        }
        # 默认 Sol 用 low 控制延迟。其他模型沿用 Codex 给该渠道和模型选定的推理档位。
        if model == "gpt-6.2-sol":
            turn_params["effort"] = "low"
        turn = self.request("turn/start", turn_params).get("turn")
        if not isinstance(turn, dict) or not isinstance(turn.get("id"), str):
            raise PredictionError("Codex 没有接单，请检查渠道及模型是否可用。")
        turn_id = turn["id"]
        buffered, self.events = iter(self.events), []
        final = None
        while True:
            event = next(buffered, None) or self.receive()
            params = event.get("params")
            if not isinstance(params, dict) or params.get("threadId") != thread_id:
                continue
            if event.get("method") == "item/completed" and params.get("turnId") == turn_id:
                item = params.get("item")
                if isinstance(item, dict) and item.get("type") == "agentMessage":
                    if item.get("phase") in ("final_answer", "finalAnswer", None):
                        final = item.get("text")
            if event.get("method") == "turn/completed":
                completed = params.get("turn")
                if not isinstance(completed, dict) or completed.get("id") != turn_id:
                    continue
                if completed.get("status") != "completed" or not isinstance(final, str):
                    raise PredictionError("Codex 模型没有返回完整草稿。请检查渠道、额度及模型权限。")
                return final


@contextmanager
def connect(settings):
    """连接本机 Codex，进程退出后收回临时目录，结果与凭据只流经内存。"""
    executable = resolve_executable(settings.codex_command)
    # 在临时工作目录启动，并关闭继承的扩展入口。模型供应商和登录交给 Codex。
    environment = os.environ.copy()
    environment["CODEX_HOME"] = str(settings.home)
    args = [
        executable, "app-server", "--listen", "stdio://",
        "--disable", "plugins", "--disable", "hooks", "--disable", "apps",
        "-c", "mcp_servers={}", "-c", "web_search=\"disabled\"",
    ]
    with tempfile.TemporaryDirectory(prefix="codex-next-prompt-") as cwd:
        try:
            process = subprocess.Popen(
                args, cwd=cwd, env=environment, stdin=subprocess.PIPE,
                stdout=subprocess.PIPE, stderr=subprocess.DEVNULL,
                creationflags=subprocess.CREATE_NO_WINDOW if os.name == "nt" else 0,
            )
        except OSError as error:
            raise PredictionError("无法启动 Codex CLI。请检查 codex_command。") from error
        server = AppServer(process)
        try:
            server.request("initialize", {
                "clientInfo": {"name": "next_prompt_plugin", "version": "0.1.0"},
                "capabilities": {"experimentalApi": True},
            })
            server.send({"method": "initialized"})
            yield server, cwd
        finally:
            process.stdin.close()
            try:
                process.wait(timeout=2)
            except subprocess.TimeoutExpired:
                process.kill()
                process.wait()
            server.reader.join(timeout=1)
            process.stdout.close()


def resolve_executable(command):
    """定位原生 CLI。Windows 的官方 npm 启动脚本可通过相邻包找到二进制。"""
    if os.name == "nt" and command == "codex":
        executable = shutil.which("codex.exe") or shutil.which(command)
    else:
        executable = shutil.which(command)
    if not executable:
        raise PredictionError("未找到 Codex CLI。可配置 codex_command 或使用兼容 API 直连。")
    path = Path(executable)
    if os.name != "nt" or path.suffix.lower() == ".exe":
        return executable

    # 直接启动二进制，关闭请求时能准确回收子进程。兼容 npm 的独立依赖和提升依赖布局。
    if path.suffix.lower() == ".cmd" and path.stem.lower() == "codex":
        packages = path.parent / "node_modules" / "@openai"
        cli = packages / "codex"
        arch = "arm64" if platform.machine().lower() in ("arm64", "aarch64") else "x64"
        triple = "aarch64" if arch == "arm64" else "x86_64"
        dependency = f"codex-win32-{arch}"
        suffix = Path("vendor") / f"{triple}-pc-windows-msvc" / "bin" / "codex.exe"
        for directory in (cli / "node_modules" / "@openai" / dependency, packages / dependency, cli):
            candidate = directory / suffix
            if candidate.is_file():
                return str(candidate)
    raise PredictionError("请将 codex_command 指向 Codex CLI 的 codex.exe，或使用兼容 API 直连。")
