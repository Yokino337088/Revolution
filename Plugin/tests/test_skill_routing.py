"""在两个插件的实际安装目录验证提示词入口、优先级和项目边界。"""

import json
import re
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path


# 直接运行插件自带的 Hook 文件，持续验证打包后仍能定位 Skill。
PLUGIN = Path(__file__).resolve().parents[1]
FRAMEWORK = PLUGIN / "revolution"
REVGAME = PLUGIN / "revgame"


class SkillRoutingTests(unittest.TestCase):
    """用原始 Hook JSON 协议验证路由行为，不启动编辑器或模型。"""

    def setUp(self):
        """准备 Revolution 宿主、RevGame 子工程与无关目录，防止跨项目误触发。"""
        sandbox = tempfile.TemporaryDirectory(prefix="rev-skill-routing-")
        self.addCleanup(sandbox.cleanup)
        self.base = Path(sandbox.name).resolve()
        self.framework = self.base / "Revolution 使用工程"
        self.revgame = self.base / "RevGame 游戏"
        self.unrelated = self.base / "普通文档"
        self.unrelated.mkdir()
        self.write(self.framework / "Packages/manifest.json", '{"dependencies":{"com.yokino.revolution":"1.0"}}')
        self.write(self.revgame / "AGENTS.md", "# RevGame")
        self.write(self.revgame / ".codex/rev-policy.json", '{"unityProject":"client/Unity"}')
        self.write(self.revgame / ".codex/skills/revgame-development/SKILL.md", "RevGame 项目入口")
        self.write(self.revgame / ".codex/skills/revolution-workflow/SKILL.md", "项目内联动")
        self.write(self.revgame / ".codex/skills/revolution-ta/SKILL.md", "项目实际 TA")
        self.game_project = self.revgame / "client/Unity"
        self.write(self.game_project / "Assets/Revolution/package.json", "{}")

    def write(self, path, text):
        """写入该用例的独立目录，形成可定位的项目或技能入口。"""
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(text, encoding="utf-8")

    def invoke(self, plugin, cwd, event, **payload):
        """送入 Codex 对应事件，空输出代表当前插件不参与。"""
        request = {"hook_event_name": event, "cwd": str(cwd), **payload}
        raw = subprocess.check_output(
            [sys.executable, "-B", str(plugin / "hooks/session.py")],
            input=json.dumps(request, ensure_ascii=False).encode("utf-8"),
            timeout=10,
        )
        if not raw:
            return {}
        result = json.loads(raw)["hookSpecificOutput"]
        self.assertEqual(result["hookEventName"], event)
        return result

    def prompt(self, plugin, cwd, text):
        """取本轮注入的候选和实际入口。候选顺序能反映显式选择的优先级。"""
        result = self.invoke(plugin, cwd, "UserPromptSubmit", prompt=text)
        context = result.get("additionalContext", "")
        return re.findall(r"(?m)^- \x60([a-z-]+)\x60", context), context

    def test_manifest_runs_prompt_hook_in_both_plugins(self):
        """验证两个插件声明了每轮钩子，而且安装包都携带共享脚本。"""
        for plugin in (FRAMEWORK, REVGAME):
            with self.subTest(plugin=plugin.name):
                manifest = json.loads((plugin / ".codex-plugin/plugin.json").read_text(encoding="utf-8"))
                hooks = json.loads((plugin / manifest["hooks"]).read_text(encoding="utf-8"))["hooks"]
                handler = hooks["UserPromptSubmit"][0]["hooks"][0]
                self.assertIn("session.py", handler["command"])
                self.assertIn("session.py", handler["commandWindows"])
                self.assertTrue((plugin / "hooks/skill_routing.py").is_file())

    def test_project_routing_preserves_gates(self):
        """项目候选只引导按需阅读，已有命令复用与关键截图要求同时保留。"""
        for plugin, cwd in ((FRAMEWORK, self.framework), (REVGAME, self.revgame)):
            with self.subTest(plugin=plugin.name):
                _, context = self.prompt(plugin, cwd, "修改远征玩法 UI")
                for rule in ("有本地项目直接核对源码", "保留全部适用门禁", "只补缺项", "GitHub Actions", "直接展示验收截图"):
                    self.assertIn(rule, context)

    def test_frame_budget_routes(self):
        """两个插件统一识别大小写和实际调度语句，不截获普通英文任务。"""
        for plugin, cwd in ((FRAMEWORK, self.framework), (REVGAME, self.game_project)):
            for prompt in ("下一固定步与阻挡行", "草稿采用率", "RevBurstReserve", "反馈环与空间桶", "RevFrameScheduler.Shared.Offer", "REVSLICECOST", "IRevFrameWork.Step", "RevDeadlineSlice",
                           "RunPredicted", "BeginAdaptiveFrame", "RevFramePriority.Due", "主线程动态预算", "跨帧续算与到期补算"):
                with self.subTest(plugin=plugin.name, prompt=prompt):
                    names, _ = self.prompt(plugin, cwd, prompt)
                    self.assertIn("revolution-performance", names)
            names, _ = self.prompt(plugin, cwd, "dispatch an offer")
            self.assertNotIn("revolution-performance", names)
        names, _ = self.prompt(FRAMEWORK, self.unrelated, "RevFrameScheduler 如何处理迟帧")
        self.assertIn("revolution-performance", names)

    def test_natural_language_across_roles(self):
        """未点名技能时，从真实需求识别独立职责，覆盖两种语言和全角指标。"""
        cases = (
            ("修 Boss 技能 Shader 穿帮，Unity 编辑器里编译，进 Play 跑技能，然后看掉帧",
             ("revolution-ta", "revolution-unity-editor", "revolution-performance", "revolution-ai-automation")),
            ("从零设计角色展示与入场演出，安排两个待机镜头", ("revolution-ta",)),
            ("全平台做渲染优化，保持原有动效和画质，减少重复顶点上传",
             ("revolution-ta", "revolution-performance")),
            ("用 Revolution.ShowTime 做纯代码演出", ("revolution-showtime",)),
            ("低端安卓手机用测试包跑六章，测平均帧率、Ｐ９５，最后写进 Wiki",
             ("revolution-android-testing", "revolution-performance", "revolution-ai-automation", "revolution-wiki")),
            ("大厅新增竖屏设置面板，绑定按钮，Play 一遍并断言返回和重进",
             ("revolution-framework", "revolution-unity-editor", "revolution-ai-automation")),
            ("给 Gal 新建剧情节点和分支，用 RevCLI 导入，进 Play 跑一遍",
             ("revolution-gal", "revolution-unity-editor", "revolution-ai-automation")),
            ("Fantasy.Net 的 FTask Handler 做协议导出并跑 RevMCP 回归",
             ("fantasy-net", "revolution-ai-automation")),
            ("维护既有的 GM scenario 循环采样",
             ("revolution-automation-tester",)),
            ("检查 GitHub Actions 的离线规则回归和发布门禁",
             ("revolution-framework", "revolution-ai-automation")),
            ("Review a Shader on an Android real device, record frame time and run a smoke test",
             ("revolution-ta", "revolution-android-testing", "revolution-performance", "revolution-ai-automation")),
            ("确认 Revolution.RevAsset 的签名热更新与缓存回退",
             ("revolution-revasset",)),
        )
        for prompt, expected in cases:
            with self.subTest(prompt=prompt):
                names, context = self.prompt(FRAMEWORK, self.framework, prompt)
                self.assertEqual(names, list(expected))
                for name in expected:
                    self.assertIn((FRAMEWORK / "skills" / name / "SKILL.md").as_posix(), context)

    def test_revpatch_guard_and_discovery(self):
        """双插件开工即说明边界，只有相关请求给出技能，资源更新和用户排除不误路由。"""
        skill = "revolution-revpatch"
        for plugin, cwd in ((FRAMEWORK, self.framework), (REVGAME, self.game_project)):
            with self.subTest(plugin=plugin.name):
                start = self.invoke(plugin, cwd, "SessionStart")["additionalContext"]
                ordinary = self.prompt(plugin, cwd, "修改 UI 布局")[1]
                for context in (start, ordinary):
                    self.assertIn("性能敏感路径一律禁止接入 RevPatch", context)
                    self.assertIn("频繁改动、低频触发、无副作用", context)
                    self.assertIn("未列默认原生 C#", context)
                    self.assertIn("版本更新由玩家手动检查", context)
                for text in ("核心资源增量更新", "修复资源热更新下载", "资源目录 V2", "维护 RevPatchable 方法", "检查逻辑热更新", "构建补丁.rvp", "Campaign.OfferEyeStone"):
                    names, context = self.prompt(plugin, cwd, text)
                    self.assertIn(skill, names)
                    self.assertIn((plugin / "skills" / skill / "SKILL.md").as_posix(), context)
                for text in ("仅更新图片", "不用 RevPatch，排查逻辑热更新"):
                    self.assertNotIn(skill, self.prompt(plugin, cwd, text)[0])
                names, _ = self.prompt(plugin, cwd, "能不能让逐帧战斗接入 RevPatch")
                self.assertIn(skill, names)
                self.assertIn("revolution-performance", names)
        self.assertIn(skill, self.prompt(FRAMEWORK, self.unrelated, "解释 RevPatch")[0])
        self.assertNotIn(skill, self.prompt(FRAMEWORK, self.unrelated, "解释网页补丁")[0])

    def test_revpatch_project_ownership(self):
        """RevGame 只注入一次，优先工作区副本与允许清单，缺少说明时用随包指南。"""
        skill = "revolution-revpatch"
        name = "只用 $revgame:revolution-revpatch 检查逐帧回调中的逻辑热更新"
        self.assertEqual(self.prompt(FRAMEWORK, self.game_project, name), ([], ""))
        fallback = REVGAME / "skills" / skill / "references/revgame.md"
        self.assertIn(fallback.as_posix(), self.prompt(REVGAME, self.game_project, name)[1])
        guide = self.revgame / ".codex/skills/revgame-development/references/revpatch.md"
        entry = self.revgame / ".codex/skills" / skill / "SKILL.md"
        self.write(guide, "项目补丁范围")
        self.write(entry, "工程入口")
        names, context = self.prompt(REVGAME, self.game_project, name)
        self.assertEqual(names, [skill])
        self.assertIn(entry.as_posix(), context)
        self.assertIn(guide.as_posix(), context)
        self.assertNotIn(fallback.as_posix(), context)
        self.assertIn("tools/RevPolicy/revpatch_allowlist.json", context)

    def test_revgame_resource_delivery(self):
        """不说分包也能发现交付规则，优先项目正本，缺失则选插件副本。"""
        guide = "references/resource-groups.md"
        fallback = REVGAME / "skills/revgame-workflow" / guide
        self.assertTrue(fallback.is_file())
        for prompt in ("给第二章换背景", "新增玩法", "把新 AB 放进下载组"):
            context = self.prompt(REVGAME, self.game_project, prompt)[1]
            self.assertIn(fallback.as_posix(), context)
        local = self.revgame / ".codex/skills/revgame-development" / guide
        self.write(local, "项目分包")
        self.assertIn(local.as_posix(), self.prompt(REVGAME, self.game_project, "补配音")[1])
        self.assertNotIn(guide, self.prompt(REVGAME, self.game_project, "解释一下这个排序算法")[1])

    def test_revgame_art(self):
        """用真实用户短句检查安装包、工程覆盖和普通 UI 修复的边界。"""
        skill = "revgame-ui-art"
        for prompt in ("生成UI素材", "帮我画一个邀请弹窗", "重绘按钮三态", "生成 ＵＩ 素材"):
            names, context = self.prompt(REVGAME, self.game_project, prompt)
            self.assertIn(skill, names)
            self.assertIn((REVGAME / "skills" / skill / "SKILL.md").as_posix(), context)
            self.assertIn("拍板", context)
        for prompt in ("修复按钮点击穿透", "不要生成UI素材", "不使用 $revgame:revgame-ui-art 生成UI素材"):
            self.assertNotIn(skill, self.prompt(REVGAME, self.game_project, prompt)[0])
        local = self.revgame / ".codex/skills" / skill / "SKILL.md"
        self.write(local, "晨光棋院")
        self.assertIn(local.as_posix(), self.prompt(REVGAME, self.game_project, "生成UI素材")[1])

    def test_visual_settings_discovery(self):
        """两个插件都能独立找到画面设置，区分一般材质需求并尊重本地入口和排除。"""
        skill = "revolution-visual-settings"
        for plugin, cwd in ((FRAMEWORK, self.framework), (REVGAME, self.game_project)):
            for text in ("高清画面和低特效", "调低画质", "画面/设置预算 3 1 12", "RevVisualSettings", "关闭动态背景", "effect budget"):
                names, context = self.prompt(plugin, cwd, text)
                self.assertIn(skill, names)
                self.assertIn((plugin / "skills" / skill / "SKILL.md").as_posix(), context)
            for text in ("优化角色贴图", "修复技能特效穿帮", "不用 RevVisualSettings，只查帧率"):
                self.assertNotIn(skill, self.prompt(plugin, cwd, text)[0])
        local = self.revgame / ".codex/skills" / skill / "SKILL.md"
        self.write(local, "画面设置")
        names, context = self.prompt(REVGAME, self.game_project, "只用 $revgame:revolution-visual-settings 排查特效设置")
        self.assertEqual(names, [skill])
        self.assertIn(local.as_posix(), context)

    def test_offline_bundle_discovery(self):
        """离线压缩在双插件和项目副本中可找，普通包和显式排除沿用原入口。"""
        skill = "revolution-offline-bundle"
        for plugin, cwd in ((FRAMEWORK, self.framework), (REVGAME, self.game_project)):
            for text in ("安卓首包体积控制在 80 MB", "核对 offline_android", "revab.offline-status",
                         "检查资源/离线首包状态", "Verify LZMA to LZ4 cache", "APK size budget"):
                names, context = self.prompt(plugin, cwd, text)
                self.assertIn(skill, names)
                self.assertIn((plugin / "skills" / skill / "SKILL.md").as_posix(), context)
            for text in ("检查 RevAsset 首包标签", "修复普通 AB 映射", "不用离线压缩，按原流程出包"):
                self.assertNotIn(skill, self.prompt(plugin, cwd, text)[0])
        local = self.revgame / ".codex/skills" / skill / "SKILL.md"
        self.write(local, "离线资源交付")
        names, context = self.prompt(REVGAME, self.game_project, "只用 $revgame:revolution-offline-bundle 验收安卓 APK")
        self.assertEqual(names, [skill])
        self.assertIn(local.as_posix(), context)
        self.assertTrue((FRAMEWORK / "tools/Revolution.RevCLI/revautomation/offline_bundle.py").is_file())

    def test_native_ab_storybook_and_optional_extensions(self):
        """普通 AB、安卓出包和现有 StoryBook 各自保留原通道。"""
        build = "替换贴图并更新原生 AB，给安卓出测试包，项目不用 RevAsset"
        names, _ = self.prompt(REVGAME, self.game_project, build)
        self.assertEqual(names, ["revolution-framework", "revolution-ta", "revolution-unity-editor"])
        story = "修 Boss 胜利剧情时 StoryBook 的遮挡，复测，未启用 Revolution.Gal"
        names, _ = self.prompt(REVGAME, self.game_project, story)
        self.assertEqual(names, ["revolution-framework", "revolution-ai-automation"])

    def test_feature_prompt_includes_test_design_guidance(self):
        """用户只提出功能时，两个插件仍要求注册供人和 AI 调用的 GM 指令。"""
        for plugin, cwd in ((FRAMEWORK, self.framework), (REVGAME, self.game_project)):
            with self.subTest(plugin=plugin.name):
                names, context = self.prompt(plugin, cwd, "大厅加一个设置面板")
                self.assertIn("revolution-framework", names)
                self.assertIn("先列验收用例", context)
                self.assertIn("用 RevGM.Register 注册 GM 指令", context)
                self.assertIn("指令调用测试接口，供 AI 和用户使用", context)
                self.assertIn("交付回复中直接展示验收截图", context)

    def test_revgame_ci_prompt_resolves_project_skill(self):
        """离线回归在 RevGame 工程中优先读工程技能，两个发行包都可装载 CI 参考。"""
        framework_skill = self.revgame / ".codex/skills/revolution-framework/SKILL.md"
        self.write(framework_skill, "框架 CI 与项目工作流")
        names, context = self.prompt(REVGAME, self.game_project, r"修 .github\workflows 的远征全量回归")
        self.assertIn("revolution-framework", names)
        self.assertIn(framework_skill.as_posix(), context)
        self.assertTrue((REVGAME / "skills/revgame-workflow/references/github-actions.md").is_file())
        self.assertTrue((FRAMEWORK / "skills/revolution-framework/references/github-actions-and-regression.md").is_file())

    def test_explicit_names_come_first_and_respect_exclusions(self):
        """显式选择排首位。只用、排除或多次提及同一个技能都有确定结果。"""
        text = "先用 $revolution:revolution-performance 分析，然后改 Shader 并进 Play 验收"
        names, _ = self.prompt(REVGAME, self.revgame, text)
        self.assertEqual(names, ["revolution-performance", "revolution-ta", "revolution-ai-automation"])
        text = "只用 [$revolution:revolution-ta](D:/Skills/revolution-ta/SKILL.md) 查 Android 真机 P95 和 Wiki"
        names, _ = self.prompt(REVGAME, self.revgame, text)
        self.assertEqual(names, ["revolution-ta"])
        text = "不要用 $revolution-ta，加载 $revolution-performance 和 $revolution:revolution-performance"
        names, _ = self.prompt(REVGAME, self.revgame, text)
        self.assertEqual(names, ["revolution-performance"])
        names, _ = self.prompt(FRAMEWORK, self.framework, "only use $revolution-wiki to explain the AB test")
        self.assertEqual(names, ["revolution-wiki"])

    def test_revgame_owns_nested_session_and_prefers_local_skills(self):
        """双插件启用时，RevGame 只注入一次并给出当前工程的可读路径。"""
        request = "查一下 Boss 技能 Shader 粉屏并回归"
        for cwd in (self.revgame, self.game_project):
            with self.subTest(cwd=cwd):
                self.assertEqual(self.prompt(FRAMEWORK, cwd, request), ([], ""))
                names, context = self.prompt(REVGAME, cwd, request)
                self.assertEqual(names, ["revolution-ta", "revolution-ai-automation"])
                self.assertIn((self.revgame / ".codex/skills/revolution-ta/SKILL.md").as_posix(), context)
                self.assertIn("RevCLI", context)
                self.assertIn("RevMCP", context)
                self.assertNotIn((FRAMEWORK / "skills").as_posix(), context)

    def test_outside_scope_and_semantic_fallback(self):
        """普通聊天保持安静，确认是框架工具任务但缺词时仍能找到语义指引。"""
        self.assertEqual(self.prompt(FRAMEWORK, self.unrelated, "整理我的表格和行程"), ([], ""))
        self.assertEqual(self.prompt(REVGAME, self.unrelated, "整理我的表格和行程"), ([], ""))
        names, context = self.prompt(FRAMEWORK, self.unrelated, "RevMCP 怎样复现流程？")
        self.assertEqual(names, ["revolution-ai-automation"])
        self.assertIn("revolution-ai-automation/SKILL.md", context)
        names, context = self.prompt(FRAMEWORK, self.framework, "构建两个 Codex 插件并让 Skills 联动")
        self.assertEqual(names, [])
        self.assertIn("revolution-workflow/SKILL.md", context)
        names, context = self.prompt(REVGAME, self.revgame, "帮我看看刚才那里卡住的原因")
        self.assertEqual(names, [])
        self.assertIn((self.revgame / ".codex/skills/revolution-workflow/SKILL.md").as_posix(), context)
        text = "\x60\x60\x60log\n$revolution-revasset 先引入\n\x60\x60\x60\n检查修复后的 Shader。原始记录 PRIVATE_EXAMPLE_1358。"
        names, context = self.prompt(FRAMEWORK, self.framework, text)
        self.assertEqual(names, ["revolution-ta"])
        self.assertNotIn("PRIVATE_EXAMPLE_1358", context)

    def test_revgame_pretool_guards_still_apply(self):
        """提示路由继续执行 RevGame 通道约束，并保留注册的 Play 夹具。"""
        result = self.invoke(REVGAME, self.unrelated, "PreToolUse",
                             tool_name="mcp__revolution_unity__rev_call",
                             tool_input={"workdir": str(self.revgame), "target": "editor", "action": "prefab.modify"})
        self.assertEqual(result["permissionDecision"], "deny")
        self.assertIn("RevCLI", result["permissionDecisionReason"])
        result = self.invoke(REVGAME, self.game_project, "PreToolUse",
                             tool_name="mcp__revolution_unity__rev_call",
                             tool_input={"target": "editor", "action": "game.boss-impact.begin"})
        self.assertEqual(result, {})


if __name__ == "__main__":
    unittest.main()
