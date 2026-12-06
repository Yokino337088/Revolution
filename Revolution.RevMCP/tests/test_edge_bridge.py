"""通过真正的回环 HTTP 验证 Edge 配对、能力目录、投递和收尾。"""
from http.server import ThreadingHTTPServer
import json
from pathlib import Path
import sys
from threading import Thread
import unittest
import urllib.error
import urllib.request
import uuid

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT))
from revmcp.edge_bridge import Bridge, EXTENSION_ORIGIN, Handler


class EdgeBridgeTests(unittest.TestCase):
    """每个用例拥有独立回环端口，不访问真实浏览器或已打开的 Unity。"""

    def setUp(self):
        """启动测试代理，结束后同步停止监听。"""
        self.server = ThreadingHTTPServer(("127.0.0.1", 0), Handler)
        self.server.bridge = self.bridge = Bridge()
        self.thread = Thread(target=self.server.serve_forever, kwargs={"poll_interval": 0.025})
        self.thread.start()
        self.url = f"http://127.0.0.1:{self.server.server_port}"
        self.key = str(uuid.uuid4())
        self.addCleanup(self.server.server_close)
        self.addCleanup(self.thread.join)
        self.addCleanup(self.server.shutdown)

    def request(self, method, path, body=None, *, origin=None, token=None):
        """发送与扩展或 RevMCP 相同的请求，可单独替换来源和密钥做反例。"""
        browser = path.startswith("/edge/")
        key = token or (self.bridge.browser_token if browser else self.bridge.runtime_token)
        headers = {"Authorization": "Bearer " + key, "X-Rev-Session": self.bridge.session_id,
                   "Content-Type": "application/json"}
        if browser or origin:
            headers["Origin"] = origin or EXTENSION_ORIGIN
        data = None if body is None else json.dumps(body, ensure_ascii=False).encode()
        request = urllib.request.Request(self.url + path, data, headers, method=method)
        with urllib.request.urlopen(request, timeout=2) as response:
            return json.load(response)

    def attach(self):
        """模拟经面板确认后建立一份文档租约。"""
        self.request("POST", "/edge/target", {"key": self.key})

    def submit(self, action, payload=None):
        """使用标准 Player 接单接口，返回待查询的工单 ID。"""
        ident = uuid.uuid4().hex
        self.request("POST", "/call", dict(id=ident, action=action, payload=payload or {}, confirm=False, timeoutSeconds=5))
        return ident

    def test_only_the_paired_extension_may_poll(self):
        """普通网页和拿错侧凭据的调用方都读不到工单。"""
        for origin, token in (("https://example.org", None), (None, self.bridge.runtime_token)):
            with self.subTest(origin=origin):
                with self.assertRaises(urllib.error.HTTPError) as failure:
                    self.request("POST", "/edge/pair", {}, origin=origin, token=token)
                self.assertEqual(failure.exception.code, 403)
        with self.assertRaises(urllib.error.HTTPError) as failure:
            self.submit("runtime.capabilities")
        self.assertEqual(failure.exception.code, 409)

    def test_discovery_and_input_use_standard_receipts(self):
        """原运行时 GM 保留，只有显式启用的浏览器能力加入目录。"""
        self.attach()
        ident = self.submit("runtime.capabilities")
        command = self.request("POST", "/edge/poll", {"key": self.key})
        self.assertEqual(command["id"], ident)
        self.request("POST", "/edge/result", {"key": self.key, "id": ident, "response": {"success": True, "data":
                     {"actions": [{"id": "runtime.screenshot"}], "commands": [{"name": "RevGame/流程状态"}],
                      "gmEnabled": True, "edgeInput": True}}})
        result = self.request("GET", "/jobs/" + ident)
        self.assertEqual(result["sessionId"], self.bridge.session_id)
        self.assertIn("web.input", {entry["id"] for entry in result["data"]["actions"]})
        self.assertNotIn("runtime.screenshot", {entry["id"] for entry in result["data"]["actions"]})
        self.assertEqual(result["data"]["commands"][0]["name"], "RevGame/流程状态")
        self.request("POST", f"/jobs/{ident}/ack", {})
        with self.assertRaises(urllib.error.HTTPError) as failure:
            self.submit("web.input", {"steps": [{"type": "Runtime.evaluate"}]})
        self.assertEqual(failure.exception.code, 400)

    def test_cancel_and_document_change_never_replay(self):
        """发送取消时仍用原标识，换页禁止迟到的旧结果改变终态。"""
        self.attach()
        ident = self.submit("web.input", {"steps": [{"type": "wait", "ms": 500}]})
        self.assertEqual(self.request("POST", "/edge/poll", {"key": self.key})["kind"], "run")
        self.request("DELETE", "/jobs/" + ident)
        self.assertEqual(self.request("POST", "/edge/poll", {"key": self.key})["kind"], "cancel")
        self.request("POST", "/edge/target", {"key": str(uuid.uuid4())})
        with self.assertRaises(urllib.error.HTTPError) as failure:
            self.request("POST", "/edge/result", {"key": self.key, "id": ident, "response": {"success": True}})
        self.assertEqual(failure.exception.code, 409)
        self.assertEqual(self.request("GET", "/jobs/" + ident)["error"], "EdgeTargetChanged")
