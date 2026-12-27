"""为 RevGame 恢复项目约定、按请求联动技能并校验 Unity 操作渠道。"""

import json
import os
import re
import sys
from pathlib import Path

from skill_routing import (FEATURE_TEST_GUIDANCE, NEGATIVE, ONLY_EXPLICIT, REVGAME_PATCH_GUIDANCE, normalize,
                           revgame_root, roots_for, routing_context, skill_entry)


# 即使只安装 RevGame 插件，也优先读取工作区中随工程同步的 Skill。
PLUGIN = Path(__file__).resolve().parents[1]

# 仅 RevGame 项目采用这套美术默认值，普通 UI 逻辑修复不触发出稿。
ART_REQUEST = re.compile(
    r"(?:生成|画|补绘|补齐|设计|绘制|做|制作|替换|重绘|烘[焙培]|导出|切图).{0,20}"
    r"(?:ui\s*(?:界面|美术)?\s*(?:素材|资产|设计稿|效果图|切图)|界面设计稿|矢量(?:稿|图|素材|控件)|"
    r"(?:按钮|面板|弹窗|进度条|图标|血条|hud).{0,6}(?:素材|底板|三态|切图|设计稿|矢量|svg|png))"
    r"|(?:画|绘制|重绘|补画|设计|生成).{0,10}(?:图标|按钮|底板|弹窗|进度条|界面|hud)"
    r"|(?:ui\s*素材|矢量作图).{0,12}(?:生成|绘制|补画|烘[焙培]|切图)"
    r"|(?:generate|create|draw|design|bake)\s+.{0,20}ui\s+assets?"
)


# 覆盖只提玩法或美术的请求，实际是否改动资源由工作区和需求共同决定。
DELIVERY_REQUEST = re.compile(
    r"分包|首包|资源下载|按需下载|预取|预加载|热更|game-assets|resource_groups|revbundlegroups|assetbundle|\bab\b|ab包|"
    r"(?:新增|增加|添加|接入|替换|更换|换|补|新做|重做|调整|迁移|移除|删除|加|改|做).{0,32}"
    r"(?:玩法|模式|章节|第.{1,3}章|关卡|boss|角色|皮肤|资源|素材|图集|贴图|图片|背景|插画|立绘|动画|特效|场景|"
    r"界面|面板|弹窗|入口|音效|音乐|配音|音频|配置表|预制体|材质|prefab|shader|ui|bgm)|"
    r"(?:第.{1,3}章|玩法|角色|关卡|场景|无尽|决斗|小屋|回忆|围棋).{0,16}(?:换图|换皮|补图|配音|新资源|新技能)"
)


def project_context(prompt, root):
    """保留共享候选，按工程副本、安装副本的顺序定位项目专属画稿技能。"""
    context = routing_context(prompt, PLUGIN, root, revgame=True)
    text = normalize(prompt)
    if DELIVERY_REQUEST.search(text) and not ONLY_EXPLICIT.search(text):
        guide = root / ".codex/skills/revgame-development/references/resource-groups.md"
        if not guide.is_file():
            guide = PLUGIN / "skills/revgame-workflow/references/resource-groups.md"
        context += (
            "\n涉及正式资源或入口变化时，先查首次读取、物理 AB 和 Lite 分组，"
            "核对核心反向引用及 Full 离线可用性。按项目规则验收。 " + guide.as_posix()
        )
    named = "revgame-ui-art" in text
    if re.search(NEGATIVE + r"(?:revgame-ui-art|生成\s*ui\s*素材|矢量作图)", text):
        return context
    if not named and (ONLY_EXPLICIT.search(text) or not ART_REQUEST.search(text)):
        return context
    entry = skill_entry("revgame-ui-art", PLUGIN, root)
    return context + "\n- `revgame-ui-art` · 默认对照同类模板，先给整页设计稿拍板，确认后拆 SVG 并烘焙 PNG。纯美术稿无需 Unity 或 GM。用户指定风格和免审要求优先。 " + entry


# 只匹配明确的 Unity 编辑操作。注册在 editor 目标上的 Play 验收夹具继续允许由 RevMCP 调用。
EDITOR_PREFIXES = ("editor.", "asset.", "ab.", "revab.", "build.", "scene.", "sceneview.", "gameobject.",
                   "component.", "transform.", "prefab.", "material.", "shader.", "atlas.", "excel.",
                   "settings.", "package.", "script.", "clip.", "animator.", "lighting.", "bake.", "navmesh.")
EDITOR_PROJECT_ACTIONS = {
    "game.story.test-arm", "game.story.test-disarm", "game.background.audit", "game.background.build",
    "game.background.import", "game.background.mode", "game.resources.configure", "game.resources.validate",
    "game.pvp.compile-mono-patch",
}

# 捕获自行连运行时、直接拼游戏工单等可识别的 Play 测试用法。
PLAY_DRIVER = re.compile(r"revmcp\.backends|revautomation\.(?:client|memory_transport)|"
                         r"runtime\.performance\.|runtime\.call|/captures/|"
                         r"RevGame/(?:跳转章回|开始战斗|进入战斗|落指定棋子)|"
                         r"rev_mcp\.py.{0,80}\bcall\s+(?:game|gm)\b", re.I | re.S)
PYTHON_COMMAND = re.compile(r"(?<![\w.])(?:python(?:3(?:\.\d+)?)?|py)(?:\.exe)?\b", re.I)
PYTHON_PATH = re.compile(r'"([^"\r\n]+\.py)"|\'([^\'\r\n]+\.py)\'|([\w./\\:$-]+\.py)', re.I)
OFFICIAL_TOOLS = {"rev.py", "rev_mcp.py", "check.py", "font-subset.py"}


def editor_action(payload):
    """找出送到 MCP 的编辑动作；只读发现与实际的 Play 验收仍可以使用 MCP。"""
    if not isinstance(payload, dict):
        return None
    plan = payload.get("plan")
    if isinstance(plan, dict):
        steps = plan.get("steps") if isinstance(plan.get("steps"), list) else []
        cleanup = plan.get("finally") if isinstance(plan.get("finally"), list) else []
        for step in [*steps, *cleanup]:
            found = editor_action(step)
            if found:
                return found
        return None
    action = payload.get("action")
    if payload.get("target") == "editor" and isinstance(action, str):
        if action.startswith(EDITOR_PREFIXES) or action in EDITOR_PROJECT_ACTIONS:
            return action
    return None


def python_play_driver(command, root):
    """检测命令中的内联运行时接线和当前可读的临时 Python 驱动，官方 Rev 工具沿用原入口。"""
    if not PYTHON_COMMAND.search(command):
        return False
    # 会话通常把路径放在当前项目或 .codex/work，读取限于这些路径和系统临时目录。
    temp = Path(os.getenv("TEMP") or os.getenv("TMPDIR") or "/tmp").resolve()
    custom_entries = []
    for matched in PYTHON_PATH.finditer(command):
        candidate = next(value for value in matched.groups() if value is not None)
        name = candidate.replace("\\", "/").split("/")[-1].lower()
        if name in OFFICIAL_TOOLS:
            continue
        custom_entries.append(candidate)
        path = Path(candidate)
        path = (path if path.is_absolute() else root / path).resolve()
        if not any(path == base or base in path.parents for base in (root, temp)):
            continue
        try:
            if path.is_file() and path.stat().st_size <= 128 * 1024:
                if PLAY_DRIVER.search(path.read_text(encoding="utf-8-sig", errors="replace")):
                    return True
        except OSError:
            continue
    # PowerShell/命令变量尚未展开时，结合明确的运行时标志识别内联测试。
    if not custom_entries and re.search(r"rev_mcp\.py.{0,140}\b(?:run|call|discover|serve)\b", command, re.I | re.S):
        return False
    inline = re.search(r"\bpython(?:3)?\s+-c\b|\|\s*&\s*\$?\w+\s+-\s*$", command, re.I)
    return bool((custom_entries or inline) and PLAY_DRIVER.search(command))


def policy_violation(event, root):
    """把编辑操作和游戏测试分流，不拦截项目自己的规范检查、导表和打包。"""
    payload = event.get("tool_input")
    tool = event.get("tool_name", "")
    if "revolution_unity" in tool:
        action = editor_action(payload)
        if action:
            return "RevGame 的 Unity 编辑动作 {} 请使用项目 RevCLI --mode live。".format(action)
        return None
    if isinstance(payload, dict):
        command = payload.get("command") or payload.get("cmd") or payload.get("code")
    else:
        command = payload
    if not isinstance(command, str):
        return None
    if re.search(r"rev\.py.{0,120}\b(?:game\s+(?:gm|call|scenario)|call\s+(?:gm\.exec|runtime\.call))\b",
                 command, re.I | re.S):
        return "RevGame 的 Play 业务测试请交给 RevMCP 的 rev_discover、rev_call 或 rev_run。"
    mcp_editor = re.search(r"rev_mcp\.py.{0,220}\bcall\s+editor\s+[\"']?([\w.-]+)", command, re.I | re.S)
    if mcp_editor and editor_action({"target": "editor", "action": mcp_editor.group(1)}):
        return "RevGame 的 Unity 编辑动作请使用项目 RevCLI --mode live。"
    if python_play_driver(command, root):
        return "RevGame 禁止临时自写 Python 驱动测试 Play，请把动作、断言与 finally 交给官方 RevMCP。"
    return None


def main():
    """响应已注册的会话、用户输入和工具事件。没有项目规则或不匹配时保持静默。"""
    event = json.load(sys.stdin.buffer)
    if not isinstance(event, dict):
        return
    name = event.get("hook_event_name", "SessionStart")
    root = revgame_root(roots_for(event, tool_directory=name == "PreToolUse"))
    if root is None:
        return
    if name == "PreToolUse":
        reason = policy_violation(event, root)
        if reason:
            print(json.dumps({"hookSpecificOutput": {
                "hookEventName": "PreToolUse",
                "permissionDecision": "deny",
                "permissionDecisionReason": reason
            }}))
        return
    if name == "UserPromptSubmit":
        print(json.dumps({"hookSpecificOutput": {
            "hookEventName": name,
            "additionalContext": project_context(event.get("prompt"), root),
        }}))
        return
    if name == "SessionStart":
        print(json.dumps({"hookSpecificOutput": {
            "hookEventName": name,
            "additionalContext": (
                "RevGame 规则入口是根目录 AGENTS.md 与 .codex/skills/revgame-development/SKILL.md。"
                "先查代码搜索库定位模块所有者，需交接状态时看 RevGame 工程实践索引和业务自动交付契约。"
                "玩法或正式资源变更先按项目 resource-groups.md 核对首包与下载组，检查实际依赖和体积。"
                f"{FEATURE_TEST_GUIDANCE}"
                f"{REVGAME_PATCH_GUIDANCE}"
                "按 revolution-workflow 的 L0 至 L3 分级，按需加载专题，保留全部适用门禁。Unity 编辑、资源、编译和构建用项目 RevCLI live。"
                "Play 业务验收用 RevMCP 在首次连接、切换实例及域重载后精确发现，优先读 game.snapshot，按真实入口、精确断言和 finally 清理。"
                "禁止自写 Python 驱动 Play 测试。类型、接口成员、字段、属性、方法和回调均按新手注释守则补中文说明。"
                "关键实现写清原因、顺序、边界和收尾。交付前逐项核对 diff 和完整的新文件，只改方法体也检查声明。"
                "资源改动默认只验原工程本机目标平台的 AB，通过即可随同版源码推送。其他缺版平台由云端自动补建和校验。"
                "真实 AB、编译回执与 RevPolicy 门禁按项目规则核对。"
            )
        }}))


if __name__ == "__main__":
    main()
