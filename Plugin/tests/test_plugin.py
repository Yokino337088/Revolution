"""验证离线 Git 门禁与插件实际使用的 MCP 协议入口。"""

import json
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path


ROOT = Path(__file__).resolve().parents[1]
FRAMEWORK = ROOT / "revolution"
CHECK = FRAMEWORK / "policy/check.py"
GUID = "abcd0123456789ef" * 2


class PolicyTests(unittest.TestCase):
    """使用一次性 Git 仓库，复现工作区、索引与提交内容不一致的情况。"""

    def setUp(self):
        """创建合规资产和一个已有 C# 诊断，供增量规则比较。"""
        directory = tempfile.TemporaryDirectory(prefix="rev-policy-test-")
        self.addCleanup(directory.cleanup)
        self.repo = Path(directory.name)
        self.git("init", "-q")
        self.git("config", "user.name", "RevPolicy Test")
        self.git("config", "user.email", "rev-policy@example.invalid")
        self.put(".codex/rev-policy.json", json.dumps({
            "version": 1, "unityProject": "Unity", "assetExcludes": ["Revolution"],
            "assetLocations": {".mat": {"directory": "GameRes/Material", "moduleSubdirectory": True}},
            "frameworkSnapshot": {"directory": "Revolution", "anchor": "PACKAGE_VERSION.txt"},
            "code": {"directories": ["GameScripts"], "runtimeDirectories": ["GameScripts"],
                     "panelDirectories": ["GameScripts/Panels"], "internalTypes": ["RevABLoader"]},
        }))
        for index, folder in enumerate(("GameRes", "GameRes/Material", "GameRes/Material/Board", "Scenes",
                                        "GameScripts", "GameScripts/Panels"), 1):
            self.put(f"Unity/Assets/{folder}.meta", f"guid: {index:032x}\n")
        self.material = "Unity/Assets/GameRes/Material/Board/棋盘.mat"
        self.put(self.material, "baseline material\n")
        self.put(self.material + ".meta", f"guid: {GUID}\n")
        self.code = "Unity/Assets/GameScripts/Panels/Duel.cs"
        self.old_code = "class Duel\n{\n    void Start()\n    {\n        if (true) return;\n    }\n}\n"
        self.put(self.code, self.old_code)
        self.put(self.code + ".meta", f"guid: {'1' * 32}\n")
        self.put("Unity/Assets/Revolution/Runtime.cs", "source")
        self.put("Unity/Assets/Revolution/PACKAGE_VERSION.txt", f"commit = {'a' * 40}\n")
        self.git("add", ".")
        self.git("commit", "-qm", "fixture")

    def git(self, *args):
        """Fixtures use their own index and branch."""
        return subprocess.check_output(["git", "-C", str(self.repo), *args], encoding="utf-8")

    def put(self, relative, data):
        """Write an asset or config under this fixture."""
        path = self.repo / relative
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(data, encoding="utf-8")

    def check(self, expected, *args):
        """Assert both the exit status and the human-readable result."""
        result = subprocess.run([sys.executable, str(CHECK), "--repo", str(self.repo), *args],
                                capture_output=True, encoding="utf-8", timeout=90)
        self.assertEqual(result.returncode, expected, result.stdout + result.stderr)
        return result.stdout

    def test_staged_bad_material_ignores_unstaged_fix(self):
        """A proposed commit cannot borrow its missing meta from the working tree."""
        new = "Unity/Assets/Scenes/错放材质.mat"
        self.put(new, "new material\n")
        self.git("add", new)
        self.put(new + ".meta", f"guid: {'2' * 32}\n")
        staged = self.check(1, "--staged")
        self.assertIn("REV100", staged)
        self.assertIn("REV101", staged)
        self.assertNotIn("REV101", self.check(1))
        self.git("commit", "-qm", "bad material")
        self.assertIn("REV101", self.check(1, "--base", "HEAD^"))

    def test_move_out_of_assets_keeps_old_path_gate(self):
        """纯文档改动可省去目录索引，移出资产时旧路径的孤立元数据仍要报错。"""
        self.put("Guide.md", "notes")
        self.git("add", "Guide.md")
        self.check(0, "--staged")
        self.git("mv", self.material, "moved.mat")
        self.assertIn("REV101", self.check(1, "--staged"))

    def test_untracked_duplicate_and_stable_moves(self):
        """Compare GUIDs against the destination snapshot and keep a valid move legal."""
        duplicate = "Unity/Assets/GameRes/Material/Board/duplicate.mat"
        self.put(duplicate, "new material\n")
        self.put(duplicate + ".meta", f"guid: {GUID}\n")
        self.assertIn("REV103", self.check(1))
        (self.repo / duplicate).unlink()
        (self.repo / (duplicate + ".meta")).unlink()
        self.git("mv", self.material, duplicate)
        self.git("mv", self.material + ".meta", duplicate + ".meta")
        self.check(0, "--staged")
        self.put(duplicate + ".meta", f"guid: {'3' * 32}\n")
        self.git("add", duplicate + ".meta")
        self.assertIn("REV102", self.check(1, "--staged"))

    def test_framework_anchor_must_change_with_snapshot(self):
        """Re-recording the same commit must not silence an edited framework snapshot."""
        self.put("Unity/Assets/Revolution/Runtime.cs", "changed source")
        self.assertIn("REV110", self.check(1))
        self.put("Unity/Assets/Revolution/PACKAGE_VERSION.txt", f"# local note\ncommit = {'a' * 40}\n")
        self.assertIn("REV110", self.check(1))
        self.put("Unity/Assets/Revolution/PACKAGE_VERSION.txt", f"commit = {'b' * 40}\n")
        self.check(0)

    def test_roslyn_flags_new_bypasses_and_ignores_strings(self):
        """The existing single-line if stays grandfathered until it changes."""
        new = self.old_code.replace("        if (true)", '        string example = "if (x) return; Application.dataPath";\n        if (true)')
        self.put(self.code, new)
        self.check(0)
        new = "using TaskAlias = System.Threading.Tasks.Task;\n" + new.replace(
            "        if (true)", "        if (false) { Destroy(gameObject); }\n"
            "#if UNITY_ANDROID\n        var path = UnityEngine.Application.streamingAssetsPath;\n#endif\n"
            "        var loader = new Revolution.RevABLoader();\n"
            "        RevInitialize.Initialize();\n"
            "        UnityEngine.SceneManagement.SceneManager.LoadScene(\"SomeScene\");\n"
            "        if (true)")
        self.put(self.code, new)
        output = self.check(1)
        for number in range(200, 207):
            self.assertIn(f"REV{number}", output)

    def test_ci_annotations_use_changed_files_and_exact_tokens(self):
        """同类旧违规留在基线。CI 使用提交中的实际列，并标记本次改动的重复 GUID。"""
        changed_code = self.old_code.replace("        if (true)", (
            "        if (true) return; // 新增一处同类违规\n"
            "        var resource = UnityEngine.Resources\n"
            "            .Load<object>(\"test\");\n"
            "        if (true)"
        ))
        self.put(self.code, changed_code)
        misplaced = "Unity/Assets/Scenes/材质,100%.mat"
        self.put(misplaced, "material\n")
        duplicate = "Unity/Assets/GameRes/Material/Board/新材质.mat"
        self.put(duplicate, "material\n")
        self.put(duplicate + ".meta", f"fileFormatVersion: 2\nguid: {GUID}\n")
        self.git("add", "--", self.code, misplaced, duplicate, duplicate + ".meta")
        self.git("commit", "-qm", "annotation fixture")
        self.put(self.code, "\n\n" + self.old_code)
        output = self.check(1, "--base", "HEAD^", "--format", "github")
        self.assertIn(f"::error file={self.code},title=REV200,line=5,col=19::", output)
        self.assertIn(f"::error file={self.code},title=REV203,line=7,col=14::", output)
        self.assertNotIn(f"file={self.code},title=REV200,line=8", output)
        escaped = "Unity/Assets/Scenes/材质%2C100%25.mat"
        self.assertIn(f"::error file={escaped},title=REV100::", output)
        self.assertIn(f"::error file={escaped},title=REV101::", output)
        self.assertIn(misplaced + ".meta", output)
        self.assertIn(f"::error file={duplicate}.meta,title=REV103,line=2::", output)
        self.assertIn(self.material + ".meta", output)

    def test_metadata_diagnostic_points_to_guid_field(self):
        """格式错误的 GUID 有真实坐标。缺目录 meta 时跳到本次新增的子文件。"""
        self.put(self.material + ".meta", "fileFormatVersion: 2\nguid: bad\n")
        added = "Unity/Assets/GameRes/Material/New/新材质.mat"
        self.put(added, "material\n")
        self.put(added + ".meta", f"guid: {'2' * 32}\n")
        output = self.check(1, "--format", "github")
        self.assertIn(f"::error file={self.material}.meta,title=REV102,line=2::", output)
        self.assertIn(f"::error file={added},title=REV101::", output)
        self.assertIn("Unity/Assets/GameRes/Material/New.meta", output)


class PluginTests(unittest.TestCase):
    """Use the installed layout and the real RevMCP stdio worker."""

    def test_manifests_and_packaged_components(self):
        """检查市场中各插件的清单入口与安装后实际能发现的 Skill。"""
        market = json.loads((ROOT.parent / ".agents/plugins/marketplace.json").read_text(encoding="utf-8"))
        for entry in market["plugins"]:
            root = ROOT.parent / entry["source"]["path"]
            manifest = json.loads((root / ".codex-plugin/plugin.json").read_text(encoding="utf-8"))
            self.assertEqual(entry["name"], manifest["name"])
            for name in ("skills", "hooks", "mcpServers"):
                if name in manifest:
                    self.assertTrue((root / manifest[name]).exists())
        self.assertEqual(
            {path.parent.name for path in (FRAMEWORK / "skills").glob("*/SKILL.md")},
            {"revolution-workflow", "revolution-framework", "revolution-unity-editor", "revolution-ai-automation",
             "revolution-performance", "revolution-automation-tester", "revolution-gal", "revolution-ta",
             "revolution-wiki", "revolution-offline-bundle", "revolution-visual-settings", "revolution-revpatch", "revolution-android-testing", "revolution-revasset", "revolution-showtime", "fantasy-net"},
        )
        self.assertEqual(
            {path.parent.name for path in (ROOT / "revgame/skills").glob("*/SKILL.md")},
            {"revgame-workflow", "revgame-ui-art", "revolution-wiki", "revolution-offline-bundle", "revolution-visual-settings", "revolution-revpatch"},
        )

    def test_mcp_binds_explicitly_and_retains_binding_on_error(self):
        """无效的重新绑定保留原工程，插件返回发现结果且无需创建工单文件。"""
        with tempfile.TemporaryDirectory(prefix="rev-plugin-test-") as directory:
            project = Path(directory) / "测试 Unity"
            (project / "Assets").mkdir(parents=True)
            (project / "ProjectSettings").mkdir()
            (project / "ProjectSettings/ProjectSettings.asset").touch()
            process = subprocess.Popen([sys.executable, "-B", str(FRAMEWORK / "server/serve.py")],
                                       stdin=subprocess.PIPE, stdout=subprocess.PIPE)
            try:
                def exchange(method, params=None, ident=1):
                    request = {"jsonrpc": "2.0", "method": method}
                    if params is not None:
                        request["params"] = params
                    if ident is not None:
                        request["id"] = ident
                    process.stdin.write(json.dumps(request).encode() + b"\n")
                    process.stdin.flush()
                    if ident is not None:
                        response = json.loads(process.stdout.readline())
                        self.assertEqual(response["id"], ident)
                        return response["result"]

                def call(name, args):
                    return exchange("tools/call", {"name": name, "arguments": args})

                exchange("initialize", {"protocolVersion": "2025-03-26"})
                exchange("notifications/initialized", ident=None)
                tools = {tool["name"]: tool for tool in exchange("tools/list")["tools"]}
                self.assertEqual(set(tools), {"rev_bind", "rev_discover", "rev_call", "rev_run"})
                report_options = tools["rev_run"]["inputSchema"]["properties"]["plan"]["properties"]
                self.assertEqual(set(report_options), {"report", "reportDirectory", "benchmark"})
                self.assertTrue(call("rev_discover", {})["isError"])
                bound = call("rev_bind", {"project": str(project)})["structuredContent"]
                self.assertEqual(bound["project"], str(project.resolve()))
                self.assertEqual(bound["contractVersion"], 1)
                self.assertEqual(len(bound["manifestHash"]), 64)
                self.assertTrue(call("rev_bind", {"project": "relative"})["isError"])
                result = call("rev_discover", {"target": "editor", "query": "editor.status"})["structuredContent"]
                self.assertTrue(result["unavailable"])
                self.assertNotIn("reportPath", result)
                self.assertFalse((project / ".codex/work/revmcp").exists())
                # 外部工具是按绑定启用的能力，重绑为空后恢复默认目录。
                manifest = Path(directory) / "external.json"
                manifest.write_text(json.dumps({"version": 1, "tools": [{
                    "name": "fantasy.fixture", "description": "固定测试动作",
                    "command": [sys.executable, "-c", "print('{\"fixture\": true}')"],
                    "cwd": directory,
                    "inputSchema": {"type": "object", "properties": {}, "additionalProperties": False},
                    "readOnly": True, "confirm": False,
                }]}), encoding="utf-8")
                query = {"target": "cli", "query": "fantasy."}
                self.assertFalse(call("rev_discover", query)["structuredContent"]["actions"])
                result = call("rev_bind", {"project": str(project), "externalManifest": str(manifest)})["structuredContent"]
                self.assertEqual(result["externalActions"], ["fantasy.fixture"])
                self.assertEqual(len(call("rev_discover", query)["structuredContent"]["actions"]), 1)
                result = call("rev_call", {"target": "cli", "action": "fantasy.fixture", "arguments": {}, "full": True})
                self.assertTrue(result["structuredContent"]["data"]["fixture"])
                call("rev_bind", {"project": str(project)})
                self.assertFalse(call("rev_discover", query)["structuredContent"]["actions"])
            finally:
                process.stdin.close()
                process.wait(timeout=15)
                process.stdout.close()

    def test_revgame_session_context_is_scoped(self):
        """RevGame 根目录和嵌套 Unity 工程只注入一条入口提示。"""
        project_hook = ROOT / "revgame/hooks/session.py"
        framework_hook = FRAMEWORK / "hooks/session.py"
        with tempfile.TemporaryDirectory(prefix="rev-hook-test-") as directory:
            root = Path(directory)
            child = root / "client/Unity"
            package = child / "Assets/Revolution/package.json"
            package.parent.mkdir(parents=True)
            package.write_text("{}", encoding="utf-8")

            def invoke(hook, cwd, source):
                """发送真实的 SessionStart 输入，返回目标 Hook 的标准输出。"""
                event = {"cwd": str(cwd), "hook_event_name": "SessionStart", "source": source}
                return subprocess.check_output([sys.executable, str(hook)], input=json.dumps(event), encoding="utf-8")

            self.assertEqual(invoke(project_hook, child, "startup"), "")
            skill = root / ".codex/skills/revgame-development/SKILL.md"
            skill.parent.mkdir(parents=True)
            skill.touch()
            (root / ".codex/rev-policy.json").write_text(json.dumps({"unityProject": "client/Unity"}), encoding="utf-8")
            fallback = json.loads(invoke(framework_hook, child, "startup"))["hookSpecificOutput"]["additionalContext"]
            self.assertIn("完整重编", fallback)
            (root / "AGENTS.md").write_text("# RevGame", encoding="utf-8")
            for cwd in (root, child):
                for source in ("startup", "resume", "compact", "fork", "clear"):
                    with self.subTest(cwd=cwd, source=source):
                        self.assertEqual(invoke(framework_hook, cwd, source), "")
                        context = json.loads(invoke(project_hook, cwd, source))["hookSpecificOutput"]["additionalContext"]
                        for expected in ("AGENTS.md", "revgame-development", "RevGame 工程实践索引", "业务自动交付契约",
                                         "新手注释守则", "关键实现", "核对 diff", "先列验收用例", "注册 GM 指令",
                                         "默认只验原工程本机目标平台的 AB", "随同版源码推送", "云端自动补建和校验"):
                            self.assertIn(expected, context)

    def test_revolution_session_finds_nested_project(self):
        """根目录与嵌套工程的压缩会话都能恢复框架约定和注释要求。"""
        hook = FRAMEWORK / "hooks/session.py"
        with tempfile.TemporaryDirectory(prefix="rev-nested-hook-") as directory:
            root = Path(directory)
            project = root / "client/Unity"
            package = project / "Assets/Revolution/package.json"
            package.parent.mkdir(parents=True)
            package.write_text("{}", encoding="utf-8")
            policy = root / ".codex/rev-policy.json"
            policy.parent.mkdir()
            policy.write_text(json.dumps({"unityProject": "client/Unity"}), encoding="utf-8")
            for cwd in (root, project):
                event = {"cwd": str(cwd), "hook_event_name": "SessionStart", "source": "compact"}
                output = subprocess.check_output([sys.executable, str(hook)], input=json.dumps(event), encoding="utf-8")
                context = json.loads(output)["hookSpecificOutput"]["additionalContext"]
                self.assertIn("RevScope", context)
                self.assertIn("RevGame 工程实践索引", context)
                self.assertIn("业务自动交付契约", context)
                self.assertIn("完整重编", context)
                self.assertIn("revolution-ai-automation", context)
                for expected in ("新手注释规范", "关键实现", "核对 diff", "先列验收用例", "注册 GM 指令"):
                    self.assertIn(expected, context)


if __name__ == "__main__":
    unittest.main()
