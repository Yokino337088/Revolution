# Revolution Codex 插件

[建议下一句](next-prompt/README.md) 可单独安装。它为任意 Codex 对话生成一条可复制的追问草稿，默认使用 GPT-6.2 Sol，支持按次选择模型以及 OpenAI 兼容中转站。

两个插件均提供 [`$revolution-revpatch`](revolution/skills/revolution-revpatch/SKILL.md)。会话启动和每轮开发提示都强调性能敏感路径禁止接入，未列规则保留原生 C#。只有频繁改动、低频触发、无副作用且获项目登记的业务规则可热更。RevGame 项目规则与允许清单优先。

两个插件均提供 [$revolution-visual-settings](revolution/skills/revolution-visual-settings/SKILL.md)。可问“为什么高清画面和低特效没能同时生效”“设备保护后怎么恢复原来的档位”。插件提供接入与排查方法，运行时由框架包提供。

Revolution 插件包含框架、编辑器、AI 自动化、性能、scenario、[Revolution-TA](revolution/skills/revolution-ta/SKILL.md) 和 [Gal 剧情创作与自定义接入](revolution/skills/revolution-gal/SKILL.md) 技能，以及 RevCLI、RevMCP。Shader 和材质制作、图集 UV、粉屏、目标 AB 或真机渲染可在需要时选用 `$revolution-ta`。RevGame 插件会从项目入口找到这套技术美术流程。两个插件的会话 Hook 都会提醒按改动写面向新手的中文注释并逐项核对。RevGame 的项目规则和检查配置由 RevGame 仓库维护。

使用 `$revolution-performance` 时，说清目标设备、玩家在哪一步卡住，以及要保住的画面和操作反馈。插件会引导 Agent 用真实玩法建立基线，一次只切一项，再按项目和平台选择 CPU、GPU、内存、加载或反馈的优化办法，用完整画面复测。 [性能 Skill](revolution/skills/revolution-performance/SKILL.md) · [换一个游戏怎么测](revolution/skills/revolution-performance/references/performance-investigation.md)

两个插件都随包提供 `$revolution-wiki`。攻坚和高技术含量任务用它写项目 Wiki，把读者看得见的问题、定位过程和实测证据讲给零基础读者。 [Wiki Skill](revolution/skills/revolution-wiki/SKILL.md)

## 资源与代码联合更新

原生 PC/Android 启动只恢复本机，禁止自动查询版本或下载。玩家在空闲大厅手动检查、确认才传输。Core 始终内置且能兼容覆盖，Lite 只补已安装组。 两个插件共用 [RevPatch V2 指南](../Skills/revolution-revpatch/references/catalog-v2.md)，会话钩子先说明手动检查与五项规则的边界。

## Android 全资源离线压缩

两个插件共用 [revolution-offline-bundle](revolution/skills/revolution-offline-bundle/SKILL.md)。可直接问“首包体积怎么压小且安装后不再下载资源”“offline_android 失败如何恢复”“revab.offline-status 怎么看”。普通 AB、RevAsset 标签分包和离线规则回归按各自入口处理。

Revolution 插件随包提供 `tools/Revolution.RevCLI/revautomation/offline_bundle.py`。RevGame 优先使用工程相邻 RevCLI 和仓库的 `offline-android.md`。只安装插件不会向 Unity 注入缓存实现，也不会授权执行出包。

## 一句需求可以联动哪些技能

直接说要做的事。比如“修 Boss 落地特效穿帮，用低端安卓测 P95，再写进 Wiki”。Codex 会按技能的描述选择技术美术、安卓真机、性能、实际回归和 Wiki，制作或编译时再用编辑器技能。用 `$技能名` 可以点名开工。 [技能联动表](revolution/skills/revolution-workflow/SKILL.md)

信任钩子后，两个插件都会在每轮提交时读取本轮提示词并给出符合范围的技能入口。命中的规则让简单请求更快找到真实文件，未覆盖的说法仍交给 Codex 按语义选择。RevGame 工程内由项目插件负责，优先读工程副本和根 AGENTS.md。提示只提供入口与原因，各动作沿用本轮授权。 [Codex 自动技能选择](https://learn.chatgpt.com/docs/build-skills) · [Codex 钩子](https://learn.chatgpt.com/docs/hooks)

两个插件在会话启动和每轮需求中提醒先设计验收，再交付测试接口和调用这些接口的 GM 指令。用户通过项目的 GM 入口执行，AI 通过 RevMCP 调用同名指令。 [框架 Skill 最高开发规范](revolution/skills/revolution-framework/SKILL.md#最高开发规范)

## 安装和使用

官方 `codex-plugin` 分支发布插件及市场清单。开发在 `main` 进行，GitHub Actions 将验证过的插件副本同步到发布分支。可直接用 Codex CLI 添加发布分支：

```powershell
codex plugin marketplace add Yokino337088/Revolution --ref codex-plugin
codex plugin add revolution@revolution-tools
codex plugin add revgame@revolution-tools
```

在 Codex 桌面端打开 Revolution 仓库并选择 **Revolution** 插件来源。安装 **Revolution**，在 RevGame 工作时再安装 **RevGame**。已安装的 Codex CLI 也可注册该市场并安装：

```powershell
codex plugin marketplace add .
codex plugin add revolution@revolution-tools
codex plugin add revgame@revolution-tools
```

插件使用 PATH 上的 Python 3.10+。在新会话里用 `rev_bind` 指定 Unity 工程的绝对路径。独立开发版 Player 可同时指定该实例的 `runtimeEndpoint`。一次绑定之后在同一连接里按需用 `rev_discover`、`rev_call`、`rev_run`。已有项目 RevMCP 的连接可以直接复用。项目安装的 Editor Bridge、Play 状态和业务注册表决定可用动作。

浏览器项目可使用 [Revolution Edge](edge/README.md)。它把已打开的 Edge 会话连到同一个 `runtimeEndpoint`，支持开关网页、标签导航、采集、玩家输入、页内 GM 和 WebGL 帧采样。

编辑器制作、导表和构建使用 `Revolution.RevCLI/rev.py`。优先用目标工程相邻工具，也可用 `rev_bind` 返回的 `bundledRevCli`。所有调用显式传 `--project`。RevMCP 通过现有 Hub 分发 Editor、开发态 GM 和测试计划，计划断言、取消与清理沿用 RevMCP。使用项目自己明确配置的外部扩展工具时，继续用项目的独立 RevMCP 启动参数。

功能验收或修 Bug 时，Codex 会按任务选用 `$revolution-ai-automation`。也可以点名该技能。技能引导 Codex 对照需求覆盖主流程、失败与重入，用 RevMCP 收集预期和实测，读当前源码找根因并给出修改建议。任务授权修复时，Codex 改工程后复跑原用例与受影响的回归，把修前修后证据连到同一缺陷。可在请求中指定“只测试和给建议”或“发现问题后直接修复并复测”。 [缺陷闭环](../Skills/revolution-ai-automation/references/defect-closure.md)

RevMCP 默认直接返回执行结果。功能涉及进游戏验收时，交付回复直接展示关键截图，并说明本次改动和实测结果。确需临时工单时，消费后立即永久删除。想要文件版报告时请明确告诉 AI，例如「测完请出一份报告，保存到这个项目文档目录」。已指定路径用 `plan.reportDirectory`。只要求报告时用 `plan.report: true` 查已有文档目录。 [报告规范](../Skills/revolution-ai-automation/references/report.md)

在桌面端 **Review hooks** 中审核插件 hooks 后，Codex 才会执行会话提醒和每轮技能路由。用 Git 检查器和 CI 落实可判定的规则。具体宿主支持范围和审核方式见官方文档。 [插件打包](https://developers.openai.com/plugins/build/plugins) · [Codex Hooks](https://learn.chatgpt.com/docs/hooks)

## 在项目内执行规范检查

### AI 增量构建与发布 AB

两个插件的资源工作流都要求导入前核对已有资产和分包。同一资源沿用现有资产与逻辑路径，在一个目标平台只由一个 AB 提供。改动图集或分包后检查依赖、映射与实际产物，避免重复导入和隐式副本占用包体积。 [资源复用与单包归属](revolution/skills/revolution-framework/references/resource-and-ab.md#61-资源复用与单包归属)

本轮目标平台需要更新 AB 时，在已升级的工程内发现 `ab.build-incremental` 和 `ab.publish-incremental`。两个动作都要求显式 `target`。先构建并核对 `ab.check-map`，再按同一平台发布至 StreamingAssets。将新版 AB 和清单随对应改动推送，供云端出包使用。若构建成功且 `data.rebuildReason` 非空，记录原因并使用本次全量产物继续流程。回退原因、发布拒绝和重试策略见 [增量 AB 配方](revolution/skills/revolution-unity-editor/references/incremental-ab.md)。

Unity 功能交付前需要在编辑态主动执行 `editor.recompile`，等 `editor wait`，再用 `editor.compilation` 核对本次工单的 `requestId`、`finished` 和错误。RevGame 从仓库规则读取这条约定，独立 Revolution 工程仍由通用 Hook 提醒。实际编译与验收由代理在目标工程中执行。

将 `Plugin/revolution/policy` 中的检查器源码随项目分发，配置放到项目根 `.codex/rev-policy.json`。项目自选资产目录、受查 C# 目录和启动入口。可直接查看 [RevGame 项目配置](https://github.com/Yokino337088/RevGame/blob/main/.codex/rev-policy.json)。

终端默认检查工作区，提交前用 `--staged`，CI 用 `--base <基线提交>`。GitHub Actions 可加 `--format github`，在完整日志之外生成文件注解。C# 注解定位到违规行列，GUID 注解定位到对应 `.meta` 的字段行，目录和缺失文件问题显示具体资产与修复提示。退出码 0 为通过，1 为违规，2 为检查无法完成。Unity 的资源验证、真机与业务验收继续走项目原入口。

资产规则检测目录与 `.meta`、Git 已识别的资产移动、变更 GUID 重复和框架快照锚点。C# 检查使用 .NET 8 SDK 内置 Roslyn 的语法树，在常用 Unity 符号组合中查新增问题。语义判断由 Unity 编译和代码审查负责。仓库管理员可把检查设为必需状态检查，以在合并时执行门禁。

## 维护和发布

从 Revolution 源码中的 `Skills/`、`Revolution.RevCLI/`、`Revolution.RevMCP/` 修改并重新导出。提示词规则源在 `Plugin/hooks/skill_routing.py`，Revolution 与 RevGame 都随包带同一份脚本。Codex 安装缓存只复制插件目录，导出的技能和工具随版本提交。

```powershell
python Plugin/package_plugins.py
python Plugin/package_plugins.py --check
python -m unittest discover -s Plugin/tests
```

推送前递增本次内容有变动的插件版本。发布任务先校验 `Skills/` 与导出副本，再检查有变动的插件是否用了新版本号，随后更新 `codex-plugin`。跟踪最新发布的 Git 子目录条目可用 `"ref": "codex-plugin"`，需要固定环境时可用 `sha`。已安装的用户通过插件更新或 `codex plugin add <插件>@<市场>` 刷新缓存，打开新会话核对版本和技能。 [Codex 插件分发](https://developers.openai.com/plugins/build/plugins)
