"""在 CI 校验 ShowTime 的命令入口、运行时载荷和技能计划。无需连接游戏。"""
import json
from pathlib import Path
import subprocess
import sys
import unittest

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "Revolution.RevCLI"))
from revautomation import cli


class ShowTimeTests(unittest.TestCase):
    """与实际运行时接口配套的离线解析检查。"""

    def request(self, command):
        """复用真实解析器，包括独立 Player 的会话参数。"""
        args = cli.parser().parse_args(["showtime", *command.split(), "--session", "probe"])
        self.assertEqual(args.session, "probe")
        return cli.showtime_request(args)

    def test_commands(self):
        """既有播放接口兼容，工具侧不发明第二份动作状态。"""
        for command, action, data in (
            ("state", "state", {}),
            ("seek Idle 0.25", "control", {"operation": "seek", "phase": "Idle", "seconds": .25}),
            ("advance 1", "control", {"operation": "advance", "seconds": 1}),
            ("refresh", "control", {"operation": "refresh"}),
            ("portrait state", "portrait.state", {}),
            ("portrait yaw -30", "portrait.yaw", {"degrees": -30}),
            ("portrait resize 256 144", "portrait.resize", {"width": 256, "height": 144}),
            ("light state", "light.state", {}),
            ("light blend 0.5", "light.blend", {"mix": .5}),
            ("light restore", "light.restore", {}),
            ("history state", "history.state", {}),
            ("history reset", "history.reset", {}),
        ):
            with self.subTest(command=command):
                self.assertEqual(self.request(command), ("showtime." + action, data))

    def test_reject(self):
        """不向游戏发送非数、越界比例或过大纹理请求。"""
        for command in ("advance -1", "seek Exit nan", "portrait yaw inf", "light blend 1.1",
                        "light blend nan", "portrait resize 0 1", "portrait resize 4097 256"):
            with self.subTest(command=command), self.assertRaises(cli.RevError):
                self.request(command)

    def test_studio_plan(self):
        """验证生成的计划既覆盖新展台也保留无条件清理。"""
        path = ROOT / "Skills/revolution-showtime/scripts/showtime_plan.py"
        plan = json.loads(subprocess.check_output([sys.executable, str(path), "studio"]))
        self.assertEqual(plan["finally"][0]["action"], "演出/清理演示")
        actions = {step["action"] for step in plan["steps"]}
        self.assertTrue({"演出/展台自检", "showtime.portrait.yaw", "showtime.light.blend", "showtime.history.reset"} <= actions)
