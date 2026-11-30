"""为 RevGame 会话恢复项目约定，并在可检查的工具调用上守住 Unity 验收渠道。"""

import json
import os
import re
import sys
from pathlib import Path


# 只匹配明确的 Unity 编辑操作。注册在 editor 目标上的 Play 验收夹具继续允许由 RevMCP 调用。
EDITOR_PREFIXES = ("editor.", "asset.", "ab.", "build.", "scene.", "sceneview.", "gameobject.",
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


def project_root(event):
    """从显式工作目录或会话目录识别 RevGame，其他工程沿自己的规则运行。"""
    payload = event.get("tool_input")
    workdir = payload.get("workdir") if isinstance(payload, dict) else None
    cwd = event.get("cwd")
    if not isinstance(cwd, str):
        return None
    base = (Path(cwd) / workdir).resolve() if isinstance(workdir, str) else Path(cwd).resolve()
    for root in (base, *base.parents):
        if ((root / "AGENTS.md").is_file()
                and (root / ".codex/rev-policy.json").is_file()
                and (root / ".codex/skills/revgame-development/SKILL.md").is_file()):
            return root
    return None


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
    root = project_root(event)
    if root is None:
        return
    name = event.get("hook_event_name", "SessionStart")
    if name == "PreToolUse":
        reason = policy_violation(event, root)
        if reason:
            print(json.dumps({"hookSpecificOutput": {
                "hookEventName": "PreToolUse",
                "permissionDecision": "deny",
                "permissionDecisionReason": reason
            }}))
        return
    if name in ("SessionStart", "UserPromptSubmit"):
        print(json.dumps({"hookSpecificOutput": {
            "hookEventName": name,
            "additionalContext": (
                "RevGame 规则入口是根目录 AGENTS.md 与 .codex/skills/revgame-development/SKILL.md。"
                "先查 references/code-knowledge.md 的模块所有者与代码搜索，再读本次命中的资料。"
                "Unity 编辑、资源、编译和构建用项目 RevCLI live。Play 业务验收必须用 RevMCP，"
                "先发现能力，按真实入口、精确断言和 finally 清理。禁止自写 Python 驱动 Play 测试。"
                "代码中文注释逐项覆盖；真实 AB、编译回执与 RevPolicy 门禁按项目规则核对。"
            )
        }}))


if __name__ == "__main__":
    main()
