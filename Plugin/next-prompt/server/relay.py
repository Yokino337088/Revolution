"""通过安装者的私有配置调用 OpenAI 兼容 API。"""

import json
import os
from http.client import HTTPException
from ipaddress import ip_address
from urllib.error import HTTPError, URLError
from urllib.parse import urlsplit, urlunsplit
from urllib.request import HTTPRedirectHandler, ProxyHandler, Request, build_opener

from prediction import INSTRUCTIONS, PredictionError

# 兼顾中转站延迟和 Codex 的 60 秒 MCP 调用上限。
TIMEOUT_SECONDS = 35

# 目录可能包含各模型的说明，预留空间并限制异常响应的内存占用。
MAX_REPLY_BYTES = 4 * 1024 * 1024


class NoRedirect(HTTPRedirectHandler):
    """保持运行者选定的目标，避免将凭据或对话发给跳转目标。"""

    def redirect_request(self, req, fp, code, msg, headers, newurl):
        """让 urllib 按 HTTP 错误报告跳转，有新地址时由人检查设置。"""
        return None


class Relay:
    """封装 Responses 或 Chat Completions 请求。每次工具调用重新读取设置。"""

    def __init__(self, config):
        """校验配置并取得内存中的认证信息。"""
        try:
            base = config.get("base_url", "")
            if not isinstance(base, str) or any(char.isspace() for char in base):
                raise ValueError
            self.base = urlsplit(base)
            if (self.base.scheme not in ("http", "https") or not self.base.hostname
                    or self.base.username is not None or self.base.fragment):
                raise ValueError
            self.base.port  # 访问属性时验证端口格式和范围。
        except ValueError as error:
            raise PredictionError("[relay].base_url 应为中转站的 HTTP 或 HTTPS API 根地址。") from error

        # 中转站通过接口类型明确选路。请求失败时保留原错误，避免重复计费。
        self.api = config.get("api", "responses")
        if self.api not in ("responses", "chat_completions"):
            raise PredictionError("[relay].api 可设为 responses 或 chat_completions。")
        # 仅在 Chat Completions 请求中使用。较早的兼容实现可以改用 max_tokens。
        self.chat_limit_field = config.get("chat_limit_field", "max_completion_tokens")
        if self.chat_limit_field not in ("max_completion_tokens", "max_tokens"):
            raise PredictionError("[relay].chat_limit_field 可设为 max_completion_tokens 或 max_tokens。")

        # 直连密钥只取插件专用来源，避免把 Codex 的 OpenAI 登录凭据发送给中转站。
        key = os.environ.get("NEXT_PROMPT_API_KEY") or config.get("api_key", "")
        if not isinstance(key, str) or any(not 33 <= ord(char) <= 126 for char in key):
            raise PredictionError("中转站密钥格式无效，请检查 NEXT_PROMPT_API_KEY 或 [relay].api_key。")
        # 该请求头仅在本次插件工具调用中有效。
        self.headers = {"Accept": "application/json"}
        if key:
            self.headers["Authorization"] = f"Bearer {key}"

    def request(self, endpoint, payload=None):
        """读取一次 JSON 响应。错误只暴露 HTTP 状态和处理建议。"""
        path = self.base.path.rstrip("/") + "/" + endpoint
        url = urlunsplit(self.base._replace(path=path))
        body = None
        headers = self.headers.copy()
        if payload is not None:
            headers["Content-Type"] = "application/json"
            body = json.dumps(payload, ensure_ascii=False).encode("utf-8")
        try:
            request = Request(url, data=body, headers=headers)
            # 本机请求直连，避免受机器上的全局代理设置影响。
            host = self.base.hostname
            is_loopback = host.lower() == "localhost"
            try:
                is_loopback = ip_address(host).is_loopback
            except ValueError:
                pass
            proxy = ProxyHandler({}) if is_loopback else ProxyHandler()
            with build_opener(proxy, NoRedirect()).open(request, timeout=TIMEOUT_SECONDS) as response:
                raw = response.read(MAX_REPLY_BYTES + 1)
        except HTTPError as error:
            status = error.code
            error.close()
            if status in (401, 403):
                message = f"中转站鉴权失败（HTTP {status}），请检查插件密钥和模型权限。"
            elif 300 <= status < 400:
                message = f"中转站返回跳转（HTTP {status}），请在配置中填写最终 API 根地址。"
            elif status == 429:
                message = "中转站限流或额度不足（HTTP 429）。"
            else:
                message = f"中转站拒绝请求（HTTP {status}），请检查接口类型、API 根地址和模型 ID。"
            raise PredictionError(message) from error
        except (URLError, OSError, HTTPException, ValueError) as error:
            raise PredictionError("无法连接中转站或读取响应。请检查地址、网络和代理。") from error
        if len(raw) > MAX_REPLY_BYTES:
            raise PredictionError("中转站响应超过 4 MiB。")
        try:
            value = json.loads(raw)
        except ValueError as error:
            raise PredictionError("中转站返回了无效 JSON。请检查 API 根地址。") from error
        if not isinstance(value, dict) or value.get("error"):
            raise PredictionError("中转站没有返回可用结果。请核对接口和模型。")
        return value

    def list_models(self):
        """读取兼容 API 的 /models，提供可直接用于预测的模型 ID。"""
        value = self.request("models")
        rows = value.get("data")
        if not isinstance(rows, list):
            raise PredictionError("中转站的 /models 格式不兼容，可以直接指定已知的模型 ID。")
        return [row.get("id") for row in rows if isinstance(row, dict)]

    def generate(self, model, conversation):
        """只提交文本和模型参数，将兼容响应转为候选草稿。"""
        if self.api == "chat_completions":
            value = self.request("chat/completions", {
                "model": model,
                "messages": [
                    {"role": "system", "content": INSTRUCTIONS},
                    {"role": "user", "content": conversation},
                ],
                self.chat_limit_field: 768,
            })
            choices = value.get("choices")
            if isinstance(choices, list) and choices and isinstance(choices[0], dict):
                choice = choices[0]
                message = choice.get("message")
                if isinstance(message, dict) and choice.get("finish_reason") in ("stop", None):
                    return message.get("content")
            raise PredictionError("Chat Completions 没有返回完整草稿。")

        value = self.request("responses", {
            "model": model, "instructions": INSTRUCTIONS, "input": conversation,
            "max_output_tokens": 768, "store": False,
        })
        if value.get("status") not in ("completed", None):
            raise PredictionError("Responses 没有返回完整草稿。")
        output = value.get("output")
        parts = []
        for item in output if isinstance(output, list) else []:
            if not isinstance(item, dict) or item.get("type") != "message":
                continue
            contents = item.get("content")
            for content in contents if isinstance(contents, list) else []:
                if isinstance(content, dict) and content.get("type") == "output_text":
                    text = content.get("text")
                    if isinstance(text, str):
                        parts.append(text)
        if not parts:
            raise PredictionError("Responses 没有返回可用文本。")
        return "".join(parts)
