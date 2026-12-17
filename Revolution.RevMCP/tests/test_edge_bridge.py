"""通过真正的回环 HTTP 验证 Edge 配对、能力目录、投递和收尾。"""
from http.server import ThreadingHTTPServer
import json
from pathlib import Path
import sys
from tempfile import TemporaryDirectory
from threading import Thread
import unittest
import urllib.error
import urllib.request
import uuid

ROOT = Path(__file__).resolve().parents[1]
sys.path[:0] = [str(ROOT), str(ROOT.parent / "Revolution.RevCLI")]
from revmcp.backends import Hub
from revmcp.edge_bridge import Bridge, EXTENSION_ORIGIN, Handler, TAB_ACTIONS, _edge_profile, _private_write
from revmcp.schema import object_schema
from revmcp.workflow import run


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
        """模拟经面板确认后建立 Edge 浏览器连接。"""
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

    def test_device_profile_adopts_a_legacy_pair_and_retains_it(self):
        """升级前的配对码继续使用同一端口，本机调用端每个进程仍用新密钥。"""
        with TemporaryDirectory() as directory:
            folder = Path(directory)
            profile, pair = folder / "edge-device.json", folder / "edge-pair.txt"
            secret = "b" * 48
            pair.write_text(f"49551.{secret}\n", encoding="utf-8")
            self.assertEqual(_edge_profile(profile, pair, 0), (49551, secret))
            _private_write(profile, json.dumps({"port": 49551, "browserToken": secret}))
            first, second = Bridge(secret), Bridge(_edge_profile(profile, pair, 0)[1])
            self.assertEqual(first.browser_token, second.browser_token)
            self.assertNotEqual(first.runtime_token, second.runtime_token)
            self.assertNotEqual(first.session_id, second.session_id)
            with self.assertRaises(ValueError):
                _edge_profile(profile, pair, 49552)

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
        self.assertNotIn("web.tab.open", {entry["id"] for entry in result["data"]["actions"]})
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

    def test_paired_browser_discovers_tab_actions_without_a_document(self):
        """即使页面还没绑定，也可用现有 RevMCP 协议发现和调用浏览器动作。"""
        self.attach()
        ident = self.submit("runtime.capabilities")
        self.assertEqual(self.request("POST", "/edge/poll", {"key": self.key})["action"], "runtime.capabilities")
        self.request("POST", "/edge/result", {"key": self.key, "id": ident, "response": {"success": True, "data":
                     {"actions": [], "commands": [], "gmEnabled": False, "edgeTabs": True}}})
        receipt = self.request("GET", "/jobs/" + ident)["data"]
        tools = {item["id"]: item for item in receipt["actions"]}
        self.assertTrue(tools["web.tab.open"]["edgeBrowserControl"])
        self.assertTrue(tools["web.tab.state"]["readOnly"])
        self.assertFalse(receipt["gmEnabled"])
        opened = self.submit("web.tab.open", {"url": "https://example.test/game", "active": False})
        order = self.request("POST", "/edge/poll", {"key": self.key})
        self.assertEqual(order["id"], opened)
        self.assertEqual(order["payload"]["url"], "https://example.test/game")
        self.request("POST", "/edge/result", {"key": self.key, "id": opened, "response":
                     {"success": True, "data": {"tabId": 412, "status": "loading"}}})
        self.assertEqual(self.request("GET", "/jobs/" + opened)["data"]["tabId"], 412)


class EdgePlanTests(unittest.TestCase):
    """走实际 RevMCP 计划调度器，汇合换页前的浏览器目录与绑定后的 GM 目录。"""

    def fixture(self, *, binding=True, registered=True, read_only=True):
        """浏览器声明在会话内始终可用，模拟游戏只在绑定成功后公开实际注册表。"""
        hub = Hub(cli_root=ROOT.parent / "Revolution.RevCLI")
        calls = []
        ready = False

        def call(action, arguments, *_args, **_kwargs):
            """提供框架协议回执，记录任何实际到达运行时的业务步骤。"""
            nonlocal ready
            calls.append(action)
            if action == "runtime.capabilities":
                command = {"name": "测试/页面状态", "readOnly": read_only, "inputSchema": object_schema()}
                return {"success": True, "data": {"actions": list(TAB_ACTIONS),
                        "commands": [command] if ready and registered else [], "gmEnabled": ready}}
            if action == "web.tab.bind":
                ready = binding
                return {"success": binding, "data": {"tabId": arguments["tabId"]}}
            if (action == "web.tab.open" and arguments.get("bind") is True) or (
                    action == "web.tab.navigate" and arguments.get("rebind") is True):
                ready = binding
                return {"success": binding, "data": {"tabId": 18, "bound": binding}}
            if action == "gm.exec":
                self.assertEqual(arguments["command"], "测试/页面状态")
                return {"success": True, "data": {"state": "ready"}}
            return {"success": True, "data": {"tabId": 18, "closed": action == "web.tab.close"}}

        hub.game_call = call
        return hub, calls

    def plan(self, **options):
        """让 finally 先检查当前游戏，再关闭自己打开的标签并核对关闭回执。"""
        tab = {"tabId": {"$ref": "page#/data/tabId"}}
        return {"steps": [
            {"id": "page", "target": "game", "action": "web.tab.open", "arguments": {"url": "https://example.test/game"}},
            {"target": "game", "action": "web.tab.bind", "arguments": tab},
            {"target": "gm", "action": "测试/页面状态", **options},
        ], "finally": [
            {"target": "gm", "action": "测试/页面状态"},
            {"target": "game", "action": "web.tab.close", "arguments": tab,
             "expect": [{"path": "/data/closed", "equals": True}]},
        ]}

    def test_plan_can_open_bind_and_call_new_gm_before_closing(self):
        """最初没有游戏能力时也可开页，按新文档的目录验证后续 GM。"""
        hub, calls = self.fixture()
        report = run(hub, self.plan(expect=[{"path": "/data/state", "equals": "ready"}]))
        self.assertTrue(report["success"], report)
        self.assertEqual(calls, ["runtime.capabilities", "web.tab.open", "web.tab.bind",
                                 "runtime.capabilities", "gm.exec", "gm.exec", "web.tab.close"])

    def test_plan_opens_and_reloads_a_hidden_document_without_manual_binding(self):
        """开页、导航所交付的新文档分别发现能力，再安全调用 GM。"""
        hub, calls = self.fixture()
        plan = self.plan()
        plan["steps"][0]["arguments"].update(bind=True, waitFor="revolution")
        plan["steps"][1] = {"target": "game", "action": "web.tab.navigate",
                            "arguments": {"tabId": {"$ref": "page#/data/tabId"}, "mode": "reload",
                                          "rebind": True, "waitFor": "revolution"}}
        report = run(hub, plan)
        self.assertTrue(report["success"], report)
        self.assertEqual(calls, ["runtime.capabilities", "web.tab.open", "web.tab.navigate",
                                 "runtime.capabilities", "gm.exec", "gm.exec", "web.tab.close"])

    def test_failed_binding_blocks_game_cleanup_but_closes_created_tab(self):
        """换页失败时不能向之前的网页发 GM，创建成功的测试标签仍然回收。"""
        hub, calls = self.fixture(binding=False)
        report = run(hub, self.plan())
        self.assertFalse(report["success"])
        self.assertEqual(calls[-1], "web.tab.close")
        self.assertNotIn("gm.exec", calls)
        self.assertIn("没有成功", report["cleanup"][0]["error"])

    def test_new_document_that_lacks_the_gm_is_rejected(self):
        """旧计划不能凭历史命令名向新文档直接派发请求。"""
        hub, calls = self.fixture(registered=False)
        report = run(hub, self.plan())
        self.assertFalse(report["success"])
        self.assertNotIn("gm.exec", calls)
        self.assertEqual(calls[-1], "web.tab.close")

    def test_until_is_checked_against_new_game_schema(self):
        """绑定后报告为变更动作时，拒绝按 until 循环调用。"""
        hub, calls = self.fixture(read_only=False)
        plan = self.plan(until={"path": "/data/state", "equals": "ready"})
        plan["finally"].pop(0)
        report = run(hub, plan)
        self.assertFalse(report["success"])
        self.assertNotIn("gm.exec", calls)
        self.assertEqual(calls[-1], "web.tab.close")
