"""给 Revolution 会话补充项目约定，并按每轮请求提供技能入口。"""

import json
import sys
from pathlib import Path

from skill_routing import FEATURE_TEST_GUIDANCE, PATCH_GUIDANCE, framework_intent, revgame_root, roots_for, routing_context


# 插件离开源码树安装后，从随包 skills 读取与当前版本相同的入口。
PLUGIN = Path(__file__).resolve().parents[1]


def uses_revolution(root):
    """查找源码、内置包或已声明的 UPM 依赖，普通 Unity 工程不注入。"""
    projects = [root, root / "RevolutionFrameWork_Unity"]
    # 项目规范与检查器共用 unityProject 入口，仓库根也能找到嵌套工程。
    policy = root / ".codex/rev-policy.json"
    if policy.is_file():
        try:
            project = (root / json.loads(policy.read_text(encoding="utf-8-sig"))["unityProject"]).resolve()
            if project == root or root in project.parents:
                projects.append(project)
        except (KeyError, OSError, TypeError, ValueError):
            pass
    for project in projects:
        if (project / "Assets/Revolution/package.json").is_file():
            return True
        manifest = project / "Packages/manifest.json"
        if manifest.is_file():
            try:
                if "com.yokino.revolution" in json.loads(manifest.read_text(encoding="utf-8-sig")).get("dependencies", {}):
                    return True
            except (OSError, ValueError, AttributeError, TypeError):
                continue
    return False


def main():
    """区分会话规则与本轮路由。同一个 RevGame 工程只由它的项目插件注入。"""
    event = json.load(sys.stdin.buffer)
    if not isinstance(event, dict):
        return
    roots = roots_for(event)
    if revgame_root(roots) is not None:
        return
    # 在框架原仓库内用可编辑的源 Skill。依赖工程用实际项目或插件快照。
    source = next((root for root in roots if (root / "Plugin/package_plugins.py").is_file()
                   and (root / "Skills/revolution-workflow/SKILL.md").is_file()), None)
    project = source or next((root for root in roots if uses_revolution(root)), None)
    name = event.get("hook_event_name", "SessionStart")
    if name == "UserPromptSubmit":
        prompt = event.get("prompt")
        if project is None and not framework_intent(prompt):
            return
        print(json.dumps({"hookSpecificOutput": {
            "hookEventName": name,
            "additionalContext": routing_context(prompt, PLUGIN, project),
        }}))
        return
    if name != "SessionStart" or project is None:
        return
    print(json.dumps({"hookSpecificOutput": {
        "hookEventName": name,
        "additionalContext": (
            "Revolution 工程。按 revolution-workflow 的 L0 至 L3 分级选当前主技能，按需扩展，全部适用门禁保留。"
            "写业务前读 revolution-framework 的 RevGame 工程实践索引，"
            "先查职责相近的真实入口、提交和验收，再按当前安装版本、规则、平台及资源归属适配。"
            f"{FEATURE_TEST_GUIDANCE}"
            f"{PATCH_GUIDANCE}"
            "场景交接、域内异步、界面命令、启动、保存和校验交付依业务自动交付契约使用已安装的入口。"
            "按 revolution-framework 最高开发规范中的新手注释规范验收。类型、接口成员、字段、属性、方法、构造函数和回调逐项写中文说明，私有成员同样覆盖。"
            "简单行为写清用途，关键实现解释原因、顺序、边界与失败收尾。交付前逐项核对 diff 和完整的新文件，只改方法体也核对声明。"
            "FSM 管阶段，RevScope 管生命周期，业务异步用 RevTask。"
            "编写或修改战斗、逐帧更新、密集 UI 和特效等热路径时先读 revolution-performance，核对 CPU、GPU、内存与缓存，按同负载验收。"
            "Unity 操作先确认绝对工程路径与真实注册表，编辑器验证和运行期验收各用对应证据。"
            "Unity 功能最后一次脚本改动后，用户原有对局先交接，确认编辑态后在目标编辑器主动完整重编并核对本次编译无错误，再进 Play 或交付。"
            "功能验收或修 Bug 读 revolution-ai-automation，按需求覆盖和源码证据定位，修复后由 CI 复跑原断言与相关回归，仅本轮明确委托时在本地执行。"
            "自动化默认在对话汇报。用户明确要求才出报告，优先用指定路径，省略时查项目文档目录。临时工单消费后立即永久删除。"
        ),
    }}))


if __name__ == "__main__":
    main()
