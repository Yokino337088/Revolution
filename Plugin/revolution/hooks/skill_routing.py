"""为两个插件从当前请求生成只读技能提示。打包时随各自 Hook 分发。"""

import re
import unicodedata
from pathlib import Path


# 需求设计规则同时用于会话恢复和每轮提示，适用于用户只描述功能的请求。
FEATURE_TEST_GUIDANCE = (
    "实现需求前先列验收用例、通过条件和清理方式。可执行需求要交付测试接口，并用 RevGM.Register 注册 GM 指令。"
    "指令调用测试接口，供 AI 和用户使用。已有入口覆盖操作、结果和复位时复用，只补缺项。交付完整命令名、参数和执行示例。"
    "自动化断言与回归默认由 GitHub Actions 执行。只有用户本轮明确要求才在本地执行，未指定次数时跑一轮。"
    "推荐把可重复执行的测试接入 GitHub Actions。用户委托本地进游戏验收时，截取关键真实画面，在交付回复中直接展示验收截图，说明改动和实测结果。"
)


# 每轮只保留一句业务选型规则，具体清单在命中逻辑补丁需求时再给出项目入口。
PATCH_GUIDANCE = (
    "性能敏感路径一律禁止接入 RevPatch。仅频繁改动、低频触发、无副作用且已登记的业务规则可热更，未列默认原生 C#。"
    "PC/Android 启动只恢复本机，版本更新由玩家手动检查并确认。核心资源覆盖不扩大代码权限。"
)
# RevGame 的发布门禁维护实际允许项，避免把示例或微基准当作业务授权。
REVGAME_PATCH_GUIDANCE = PATCH_GUIDANCE + "RevGame 核对 tools/RevPolicy/revpatch_allowlist.json 的编号与调用点。"


# 按职责排列。术语命中只是候选，主技能和实际执行顺序仍由本轮任务决定。
ROUTES = (
    ("revolution-revpatch", "低频纯规则、核心资源覆盖、版本兼容与回退",
     r"\brevpatch\w*|\brevolution\.patch(?:compiler)?\b|\brvp1\b|\.rvp\b|\bpatch\.(?:build|benchmark)\b|"
     r"\b(?:menu\.recommend|campaign\.(?:outnumbered|offereyestone)|endless\.openingorder|story\.chapterintro)\b|"
     r"(?:代码|逻辑|业务规则).{0,6}(?:热更|热补丁|增量更新|动态更新)|(?:热更|增量更新).{0,6}(?:代码|逻辑)|"
     r"资源目录\s*v2|revbundlecatalog|revbundlegroups|资源(?:增量|热更)|核心(?:内置)?资源.{0,8}(?:更新|覆盖)|(?:启动|大厅|图集).{0,6}热更新|"
     r"增量热更|逻辑补丁|代码补丁|资源与代码更新|(?:code|logic) (?:hot[ -]?(?:update|reload|patch)|patches?\b)"),
    ("revolution-visual-settings", "画质与特效的独立选择、临时保护、表现预算和帧率请求",
     r"revvisual(?:settings|options|level|mute)|画面与特效|画面/(?:预算规则检查|档位保存检查|设置预算)|"
     r"(?:画质|画面清晰度|特效)(?:档位|分档|选择|预算|设置|质量|推荐|开关|调节|调低|调高)|"
     r"(?:高清|均衡|流畅)(?:画面|画质).{0,10}(?:低|中|高)特效|(?:关闭|开启|禁用).{0,5}(?:动态背景|伤害数字|屏幕震动|技能闪光)|"
     r"(?:调高|调低|切换|恢复|自动|手动|设置).{0,5}(?:画质|特效档)|画质.{0,6}特效|特效.{0,6}画质|"
     r"垂直同步|最高可用帧率|设备保护.{0,8}(?:档位|画质)|(?:graphics|visual|effects?) settings|effect budget"),
    ("revolution-offline-bundle", "Android 完整离线包、首启缓存与交付验包",
     r"offline_android|revab-lzma-1|offline_delivery\.py|offline_bundle\.py|revab[.-]offline|revofflinebundles|资源/离线首包状态|"
     r"资源压缩|离线(?:首包|压缩|转码|封装)|(?:首包|包体|安装包|apk|资源包|游戏资源|\bab\b).{0,10}(?:压缩|减肥|瘦身|减小|缩小|体积|大小|预算|无损)|"
     r"(?:压缩|缩小|减小|精简|控制|优化).{0,10}(?:首包|包体|安装包|apk)|"
     r"(?:首启|首次启动|冷启动).{0,8}(?:解压|转码)|(?:安装后|运行时|进游戏).{0,8}(?:无需|不想|不用|不要|不再).{0,6}下载.{0,5}资源|"
     r"首包.{0,8}(?:离线|[0-9]+\s*mb)|(?:启动|离线|首包).{0,8}缓存.{0,8}转码|lzma.{0,20}lz4|lz4.{0,20}lzma|(?:unityfs|revab|首包|android|安卓|apk).{0,12}lzma|"
     r"offline (?:apk|assetbundle)|apk (?:size|compression)|lossless (?:assetbundle|bundle) compression"),
    ("revolution-framework", "业务门面、状态所有者、离线回归与 CI 交付",
     r"rev(?:ui|scope|model|task|services|event|scene|pool|resmanager|initialize)\b|"
     r"\bgithub\s+actions\b|\.github[/\\]+workflows\b|流水线|离线(?:规则|回归)|发布门禁|"
     r"\bfsm\b|业务门面|游戏玩法|新增玩法|战斗逻辑|boss.{0,8}(?:阶段|行为|规则)|"
     r"流程切换|切场(?:景)?|存档|storybook|胜利剧情|普通过场|弹窗|面板|手牌|棋子|连点|原生\s*ab\b"),
    ("revolution-ta", "角色展示、演出、画面和 Shader",
     r"renderdoc|frame\s*debugger|帧调试|绘制事件|抓帧渲染|shader|hlsl|渲染|特效|材质|纹理|贴图|图集\s*uv|粉屏|透明排序|画面穿帮|"
     r"角色展示|皮肤展示|入场演出|待机镜头|展示复刻|\bvfx\b|\bmaterial\b|\btexture\b|sprite\s*atlas"),
    ("revolution-showtime", "纯代码演出、换绑、时钟与播放自动化",
     r"(?<![a-z0-9_-])(?:revolution\.showtime|revshowtime|showtime)(?![a-z0-9_-])|"
     r"演出系统|纯代码.{0,10}演出|演出.{0,10}(热插拔|时间轴|前向轨)|角色预览卡|演出展台|展台布光"),
    ("revolution-gal", "Gal 节点、剧情会话与宿主",
     r"(?<![a-z0-9_-])(?:revolution\.gal|revgal|gal)(?![a-z0-9_-])|视觉小说"),
    ("fantasy-net", "Fantasy 协议、Scene、Session 和 FTask",
     r"(?<![a-z0-9_-])fantasy(?:\.net|\.unity|\.config)?(?![a-z0-9_-])|\bftask\b|"
     r"roaming\s*(?:route|路由)|协议导出|opcode\.cache"),
    ("revolution-revasset", "已选用或明确评估的 RevAsset 后端",
     r"(?<![a-z0-9_-])(?:revolution\.)?revasset(?![a-z0-9_-])"),
    ("revolution-unity-editor", "RevCLI 编辑、导入、编译和构建",
     r"\brevcli\s+(?:editor|asset|prefab|ab|build)\b|unity\s*editor|编辑器|场景搭建|导表|导入|预制体|挂(?:载|组件)|拖拽绑定|绑定按钮|"
     r"\bprefab\b|assetdatabase|重新?编译|分包|编译脚本|"
     r"(?:unity|脚本|游戏|安卓|资源|项目).{0,12}(?:编译|出包|打包|构建)|"
     r"(?:打|出|构建|build).{0,20}(?:apk|测试包|test package|android player)|"
     r"\b(?:assetbundle|asset bundle|gameci|streamingassets)\b|(?<![a-z0-9_-])ab(?![a-z0-9_-])"),
    ("revolution-android-testing", "手机实包、ADB 与真机连接", None),
    # normalize 已统一大小写。只匹配具体调度符号和场景，普通 offer / dispatch 不触发。
    ("revolution-performance", "主线程预算、慢帧、CPU/GPU、内存与同负载采样",
     r"\b(?:revburstreserve|revslicecost|runpredicted|revdeadlineslice|revframescheduler|irevframework|revframepriority|beginadaptiveframe|optionalworklimitms)\b|"
     r"下一固定步|阻挡行|行军预排|草稿采用率|分片成本|recentfit|剑气分层|逐刃采样|四向采样|长相位|剑刃缓存|空间桶|反馈环|备用池|hud.{0,6}刷新|调度自检|分片状态|期限调度|到期补算|主线程.{0,8}(?:预算|时间片|余量|分片)|跨帧(?:试算|续算)|"
     r"整队试算|覆盖格预排|首击|开战预热|预热不足|首次齐射|编辑器心跳|每秒卡|齐射装配|帧归因|单核.{0,8}时间片|帧预算|分片试算|"
     r"性能|掉帧|慢帧|帧率|卡顿|内存涨|压测|逐帧|热路径|渲染优化|动态网格|顶点(?:上传|提交)|"
     r"\b(?:fps|p95|p99|gc|profiler|overdraw|frame[ -]?time|benchmark)\b|"
     r"(?:cpu|gpu)(?:\s*(?:time|cost|budget|负载|耗时|压力|开销))"),
    ("revolution-ai-automation", "真实复现、RevMCP 业务断言及清理",
     r"revmcp|rev_discover|rev_run|回归|复现|复测|验收|断言|真机测试|"
     r"跑一遍|跑完.{0,8}流程|跑.{0,5}(?:技能|用例)|实际测试|测一(?:下|遍)|测.{0,5}(?:流程|回合)|"
     r"\bplay(?:\s*mode)?\b|smoke test|regression|reproduce|repro\b|runtime\.json"),
    ("revolution-automation-tester", "既有 RevCLI GM scenario 的维护",
     r"scenario(?:\.json|\b).{0,14}(?:循环|采样|脚本|门禁|回归)|(?:gm|revcli|旧).{0,12}\bscenario\b|"
     r"\bgm\b.{0,12}循环"),
    ("revolution-wiki", "项目 Wiki 的复盘、目录和发布",
     r"\bwiki\b|复盘文档|攻坚文档|项目知识库|技术案例文档"),
)

# 可直接点名技能，兼容 Codex 的命名空间和 Markdown 技能链接。
SKILL_NAMES = tuple(name for name, _, _ in ROUTES) + (
    "revolution-workflow", "revgame-workflow", "revgame-development",
)
EXPLICIT = re.compile(
    r"\$(?:(?:revolution|revgame):)?(" + "|".join(SKILL_NAMES) + r")(?![a-z0-9_-])"
)
ONLY_EXPLICIT = re.compile(r"(?:只(?:用|使用|加载)|仅(?:用|使用|加载)|only\s+(?:use|load))\s*\[?\s*\$")
NEGATIVE = (
    r"(?:不用|不使用|不需要|无需|未启用|没有启用|没有接入|不要|别用|避免使用|跳过|"
    r"without|do\s+not\s+use|don.t\s+use|not\s+using|exclude|skip)"
    r"\s*(?:(?:再)?(?:使用|加载|接入|启用|选用|引入|加上|用)\s*)?(?:新的?\s*)?\[?\s*[\x60'\x22]?"
    r"(?:\$(?:(?:revolution|revgame):)?)?"
)
ALIASES = {
    "revolution-revpatch": ("revpatch", "revolution.patch", "代码热更", "逻辑热更", "增量热更", "代码补丁", "逻辑补丁"),
    "revolution-visual-settings": ("revvisualsettings", "画质设置", "画面与特效"),
    "revolution-offline-bundle": ("offline_android", "离线压缩", "离线资源压缩"),
    "revolution-revasset": ("revasset", "revolution.revasset"),
    "revolution-gal": ("gal", "revgal", "revolution.gal"),
    "revolution-showtime": ("showtime", "revshowtime", "revolution.showtime"),
    "revolution-automation-tester": ("scenario", "revcli scenario"),
}
FENCED_CODE = re.compile(r"(?ms)^[ \t]*(?:\x60{3,}|~{3,})[^\n]*\n.*?(?:^[ \t]*(?:\x60{3,}|~{3,})[ \t]*$|\Z)")
ANDROID = re.compile(r"安卓|android|\badb\b|\bapk\b|runtime\.json", re.ASCII)
DEVICE = re.compile(r"真机|手机|上机|连接设备|实包.{0,10}(?:跑|测|验证)|\badb\b|runtime\.json|"
                    r"实机|安装.{0,12}\bapk\b|real device|on[ -]device|handset", re.ASCII)
STANDALONE = re.compile(
    r"plugin://revolution@|revolution\s*(?:框架|unity|插件|codex|skills?)|"
    r"(?<![a-z0-9_-])(?:revcli|revmcp|revui|revscope|revmodel|revvisualsettings|revvisualoptions|revframescheduler|revframepriority|revburstreserve|revslicecost|revdeadlineslice|irevframework|revasset|revpatch\w*|revolution\.patch(?:compiler)?|revofflinebundles|revab\.offline-(?:preview|status)|revgal|"
    r"revolution\.gal|fantasy\.config|fantasy\.net)(?![a-z0-9_-])"
)


def roots_for(event, tool_directory=False):
    """只从宿主的工作目录定位项目。工具钩子可沿显式 workdir 进入子工程。"""
    cwd = event.get("cwd")
    if not isinstance(cwd, str) or not cwd:
        return ()
    payload = event.get("tool_input")
    workdir = payload.get("workdir") if tool_directory and isinstance(payload, dict) else None
    try:
        base = (Path(cwd) / workdir).resolve() if isinstance(workdir, str) and workdir else Path(cwd).resolve()
        return (base, *base.parents)
    except (OSError, ValueError, RuntimeError):
        return ()


def revgame_root(roots):
    """用项目入口与策略文件共同确认 RevGame，两个插件据此选择唯一会话入口。"""
    return next((root for root in roots if (root / "AGENTS.md").is_file()
                 and (root / ".codex/rev-policy.json").is_file()
                 and (root / ".codex/skills/revgame-development/SKILL.md").is_file()), None)


def normalize(prompt):
    """处理中文全角术语，并忽略粘贴代码块里的示例命令，不向上下文复述输入。"""
    if not isinstance(prompt, str):
        return ""
    return FENCED_CODE.sub("", unicodedata.normalize("NFKC", prompt[:16000]).casefold())


def framework_intent(prompt):
    """目录未识别时，给明确点名 Revolution 工具或技能的任务提供入口。"""
    text = normalize(prompt)
    return bool(STANDALONE.search(text) or any(not name.startswith("revgame-") for name in EXPLICIT.findall(text)))


def excluded_skills(text):
    """过滤紧接在中文或英文否定语后面的技能和常用模块名。"""
    excluded = set()
    for name in SKILL_NAMES:
        names = (name,) + ALIASES.get(name, ())
        if re.search(NEGATIVE + "(?:" + "|".join(re.escape(item) for item in names)
                     + r")(?![a-z0-9_-])", text):
            excluded.add(name)
    return excluded


def requested_skills(prompt):
    """优先列出显式技能，再按本轮任务加各阶段候选，桌面编辑器和真机接线分别判断。"""
    text = normalize(prompt)
    excluded = excluded_skills(text)
    explicit = [name for name in dict.fromkeys(EXPLICIT.findall(text)) if name not in excluded]
    if ONLY_EXPLICIT.search(text) and explicit:
        return explicit
    android_device = ANDROID.search(text) and DEVICE.search(text)
    suggestions = []
    for name, _, pattern in ROUTES:
        match = re.search(pattern, text, re.ASCII) if pattern else android_device
        if android_device and name == "revolution-ai-automation":
            match = match or re.search(r"跑|测|回归|验证|样本|profile|run|test", text)
        if match and name not in excluded and name not in explicit:
            suggestions.append(name)
    return explicit + suggestions


def skill_entry(name, plugin, source=None):
    """找工作区或插件内实际可读的完整 Skill，目录筛选来自固定技能表。"""
    directories = []
    if source is not None:
        directories.extend((source / ".codex/skills", source / ".agents/skills", source / "Skills"))
    directories.append(plugin / "skills")
    for directory in directories:
        path = directory / name / "SKILL.md"
        if path.is_file():
            return f"入口 `{path.as_posix()}`"
    return "按已安装的 Skill 名称查找"


def routing_context(prompt, plugin, source=None, revgame=False):
    """输出固定的选用理由和可发现的入口。Hook 不调 Unity，也不从提示词继承执行权限。"""
    hints = requested_skills(prompt)
    reasons = {name: reason for name, reason, _ in ROUTES}
    lead = (
        "这轮按用户要做的工作识别适用 Skill。用户明确选择、排除、目标工程规则和授权优先。"
        "按风险分级，保留全部适用门禁。只读当前主技能与必要参考，同一会话复用未变化的规则，有本地项目直接核对源码，不强制读 GitHub。需要先例时按症状选一条项目实践。"
        "下面的候选补充 Codex 自身的语义选择，未列出的意图仍可按技能说明判断。"
        f"{FEATURE_TEST_GUIDANCE}"
        f"{REVGAME_PATCH_GUIDANCE if revgame else PATCH_GUIDANCE}"
    )
    if revgame:
        lead = "RevGame 内先读根 AGENTS.md 和 revgame-development。RevCLI 编辑，RevMCP 测试 Play。 " + lead
        if "revolution-revpatch" in hints:
            guide = plugin / "skills/revolution-revpatch/references/revgame.md"
            if source is not None:
                local = source / ".codex/skills/revgame-development/references/revpatch.md"
                if local.is_file():
                    guide = local
            lead += f" 项目接入范围见 `{guide.as_posix()}`。"
    if hints:
        options = []
        for name in hints:
            reason = reasons.get(name, "显式选择或项目入口")
            options.append(f"- `{name}` · {reason}。 {skill_entry(name, plugin, source)}")
        return lead + "\n" + "\n".join(options)
    guide = skill_entry("revolution-workflow", plugin, source)
    return lead + " 若这轮涉及 Revolution 或 RevGame 的工作，使用 revolution-workflow，" + guide + "。"
