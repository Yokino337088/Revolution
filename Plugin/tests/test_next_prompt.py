"""用无凭据夹具核对建议下一句的出站请求和临时会话隔离。"""

from contextlib import contextmanager
import json
import os
from pathlib import Path
import sys
from tempfile import TemporaryDirectory
import unittest
from unittest.mock import patch

# 从插件实际发布路径加载服务，避免测试使用另一套实现。
SERVER_ROOT = Path(__file__).resolve().parents[1] / "next-prompt/server"
sys.path.insert(0, str(SERVER_ROOT))
from codex_channel import AppServer
from prediction import DEFAULT_MODEL, PredictionError
from relay import Relay
from serve import dispatch
sys.path.pop(0)


class NextPromptTests(unittest.TestCase):
    """覆盖不同渠道的模型选择、MCP 输出与隔离确认。"""

    def call(self, name, arguments):
        """沿真实 MCP 调用入口取得工具结果。"""
        return dispatch({
            "jsonrpc": "2.0", "id": 1, "method": "tools/call",
            "params": {"name": name, "arguments": arguments},
        })["result"]

    def test_model_default_and_override(self):
        """旧配置目录开箱使用 Sol，按次指定模型时正确传给现有 Codex 渠道。"""
        captured = []

        class Channel:
            """记录生成时选中的模型并返回一条有效候选。"""

            def generate(self, model, conversation, cwd):
                """从收到的用户轮次生成固定结果，用于观察参数是否透传。"""
                captured.append((model, json.loads(conversation)[0]["content"]))
                return "看一下下一步的候选方案。"

        @contextmanager
        def channel(settings):
            """模拟随工具调用建立并关闭的 Codex 连接。"""
            yield Channel(), str(settings.home)

        messages = [{"role": "user", "content": "我们先选方案。"}]
        with TemporaryDirectory() as directory, patch.dict(os.environ, {"CODEX_HOME": directory}), patch("serve.connect", channel):
            first = self.call("suggest_next", {"messages": messages})
            second = self.call("suggest_next", {"messages": messages, "model": "vendor/model-v2"})
        self.assertEqual(captured, [(DEFAULT_MODEL, "我们先选方案。"), ("vendor/model-v2", "我们先选方案。")])
        self.assertEqual(first["structuredContent"], {"model": DEFAULT_MODEL, "suggestion": "看一下下一步的候选方案。"})
        self.assertEqual(second["structuredContent"]["model"], "vendor/model-v2")

    def test_relay_tool_uses_chat_completions(self):
        """通用中转站使用其协议及选定模型，并只接收已传入的对话文字。"""
        with TemporaryDirectory() as directory, patch.dict(os.environ, {"CODEX_HOME": directory}):
            (Path(directory) / "next-prompt.toml").write_text(
                'backend = "relay"\nmodel = "vendor/generic"\n[relay]\n'
                'base_url = "https://relay.example.test/api/v1"\napi = "chat_completions"\n',
                encoding="utf-8",
            )
            response = {"choices": [{"message": {"content": "检查移动端。"}, "finish_reason": "stop"}]}
            with patch.object(Relay, "request", return_value=response) as request:
                result = self.call("suggest_next", {"messages": [{"role": "user", "content": "桌面版已验证。"}]})
        endpoint, body = request.call_args.args
        self.assertEqual(endpoint, "chat/completions")
        self.assertEqual(body["model"], "vendor/generic")
        self.assertEqual(json.loads(body["messages"][1]["content"]), [{"role": "user", "content": "桌面版已验证。"}])
        self.assertNotIn("tools", body)
        self.assertEqual(result["structuredContent"]["suggestion"], "检查移动端。")

    def test_relay_responses_discards_no_suggestion(self):
        """Responses 路径不请求存储，模型认为没有后续时返回空候选。"""
        with TemporaryDirectory() as directory, patch.dict(os.environ, {"CODEX_HOME": directory}):
            (Path(directory) / "next-prompt.toml").write_text(
                'backend = "relay"\n[relay]\nbase_url = "http://localhost:12345/v1"\n',
                encoding="utf-8",
            )
            response = {"status": "completed", "output": [
                {"type": "reasoning", "summary": []},
                {"type": "message", "content": [{"type": "output_text", "text": "NONE"}]},
            ]}
            with patch.object(Relay, "request", return_value=response) as request:
                result = self.call("suggest_next", {"messages": [{"role": "user", "content": "任务结束了。"}]})
        endpoint, body = request.call_args.args
        self.assertEqual(endpoint, "responses")
        self.assertIs(body["store"], False)
        self.assertIsNone(result["structuredContent"]["suggestion"])

    def test_unconfirmed_isolation_never_sends_conversation(self):
        """老版本忽略隔离字段时，在给模型发送任何对话之前返回错误。"""
        server = object.__new__(AppServer)
        with patch.object(AppServer, "request", return_value={"model": DEFAULT_MODEL, "thread": {"id": "old"}}) as request:
            with self.assertRaises(PredictionError):
                server.generate(DEFAULT_MODEL, "sensitive fixture", ".")
        self.assertEqual(request.call_count, 1)
        method, arguments = request.call_args.args
        self.assertEqual(method, "thread/start")
        self.assertNotIn("sensitive fixture", repr(arguments))
