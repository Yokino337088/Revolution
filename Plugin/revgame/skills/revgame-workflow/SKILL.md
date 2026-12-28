---
name: revgame-workflow
description: 判断 RevPatch 规则热更范围。新增玩法、资源或 AB 时判定 Full/Lite 首包归属、分包下载、章节预取与发布。生成和替换 RevGame 晨光棋院风格的矢量 UI 素材、SVG、PNG 和设计稿。在 RevGame 围棋大作战仓库按需选用玩法、UI、技术美术、真机性能和回归技能。指导Android 离线压缩、包体预算、本机平台 AB 构建、同版源码推送、GitHub Actions 缺版补包和 Wiki 交付。
---

# RevGame 项目入口

**性能敏感路径一律禁止接入 RevPatch。** 仅频繁改动、低频触发且无副作用的已登记规则可热更。开工先查真实调用上界和原生状态归属，未列默认原生 C#。涉及逻辑补丁时读 [RevPatch](../revolution-revpatch/SKILL.md)，以项目 `.codex/skills/revgame-development/references/revpatch.md` 与 `tools/RevPolicy/revpatch_allowlist.json` 为准，核对编号、签名和调用点。

## 游戏启动与增量更新

原生 PC/Android 启动只恢复本机，禁止自动查询版本或下载。玩家在空闲大厅手动检查、确认才传输。Core 始终内置且能兼容覆盖，Lite 只补已安装组。 开工先读 [RevPatch 资源目录](../revolution-revpatch/references/catalog-v2.md)，再查项目的资源首包规则和业务白名单。不要代用户触发游戏打包。

## 玩法和资源需求先做分包判断

**触发看改动影响。** 新玩法、新章节、换美术或音频、调整 AB、图集、预制体、场景、材质、配置、动态路径、按钮入口和预加载时，先读[新增资源如何划分首包与下载组](references/resource-groups.md)。用户没有提分包也要查。先定首次读取点和离线可玩边界，再定图集和物理 AB，最后检查 Lite 分组、下载门禁、失败恢复与实际包体。纯文案讨论和美术评审不触发资源构建。

以工作区 `AGENTS.md`、项目专题及当前源码为准。新 AB 未命中规则会进入核心，已有 AB 新增一张图也可能扩大首包。交付前给出实际分组、体积差异和证据，遵守本机单平台、云端补齐、用户手动出包的约定。

## 默认 UI 美术风格

生成 UI 素材、设计稿、矢量控件或切图时默认使用 [revgame-ui-art](../revgame-ui-art/SKILL.md)。先看随包参考册和同类 SVG，出整页 PNG 设计稿给用户拍板，确认后再拆 SVG、烘焙透明 PNG。用户指定风格、路径或明确免审时按本轮要求。

编辑器周期性停顿先查 `性能/编辑器心跳` 和 `runtime.frame-budget.state` 的 `loopTiming`。无尽齐射用 `mathab.start` 的 `referenceFx` 独立切换，不改变行军开关。按工程性能技能的 frame-budget.md 与 ui-feedback.md 分开核对实际时序和回收。

处理单核时间片、主线程预算、申报排序、齐射准备或到期补算时，查[调度入口与检查方法](references/cpu-scheduling.md)。项目内先读 `.codex/skills/revolution-performance/references/frame-scheduling.md`，缺失时从 Revolution 插件读取同名专题。

设置界面画质、特效预算、设备保护和垂直同步先查 [画面与特效技能](../revolution-visual-settings/SKILL.md)，再按工程的显示服务和两个玩法核对实际额度。

Android APK 瘦身、资源无损压缩、`offline_android` 和首启缓存先查 [离线首包技能](../revolution-offline-bundle/SKILL.md)，再读工程 `.codex/skills/revgame-development/references/offline-android.md` 及 [项目云端入口](references/github-actions.md#android-完整离线压缩)。

遇到旧回调、资源重试、切页或重连问题，按项目 revolution-framework 的 references/async-ownership.md 选择对应反例。先用 game.lifetime.state 观察，明确委托故障测试时再调用检查入口。

选关等待优先使用真实注册的 `game.wait-ready` 或 game.snapshot 的 ready 条件。由 RevMCP 按目录配对，保留六张卡片、Shader 和退出断言。用 game.lifetime.state 看菜单持有数和图集热路径命中，离场或低内存回收后核对归零。在线操作走 HTTP 内存通道，禁止向项目写入工单。

## 最高交付规范

**按任务范围取证和交付。** 已知工程、模块或文件时直接定位，只沿本次改动的依赖和实际报错扩大范围。日常开发不默认扫描全仓、拉取历史资源、重跑无关任务或等待无关流水线。用户明确委托的审计、项目规定的编译与发布门禁、确有依赖的完整性校验仍按要求执行。

**自动化断言和回归默认由 GitHub Actions 执行。** 只有用户本轮明确要求时，才在本地执行所委托的测试，次数未指定时跑一轮。继续维护测试接口、GM 和用例，推荐将可重复执行的测试接入项目流水线。编译、静态检查和 AB 校验按项目规范执行。 [RevGame 项目规范](https://github.com/Yokino337088/RevGame/blob/main/AGENTS.md#最高交付规范)

**验收通过后按授权直接推送。** 游戏出包由用户在 GitHub Actions 手动启动，GameCI 从所选提交读取目标平台的同版 AB。本地生成游戏包或代为触发游戏出包流水线须用户本轮明确委托。以项目根 `AGENTS.md` 的最高交付规范为准。

**原工程先打本机目标 AB，验包后随同版源码推送。** 云端补齐缺版平台。具体步骤见下方构建入口。

按项目 `.codex/skills/revolution-workflow/SKILL.md` 分级。L0 查询只读，L1 局部修改查直接依赖，L2 标准功能追踪完整相关流程，L3 复杂攻坚补风险、恢复和 Wiki。高风险语义自动升级。各级保留全部适用门禁。已读且未变的项目规范在同一会话复用，按当前阶段加载一个主技能。

编写或验收业务时从本地项目实践地图和命中的实际源码查起，缺少资料再查本机框架与插件，必要时核对官方仓库。项目版本和约定优先。可从项目 `revolution-framework/references/revgame-practice-map.md` 按问题选一篇蒸馏案例，来源链接仅供追溯。

从工作目录向上找到同时包含 `AGENTS.md` 与 `RevGame_Client/UnityProject/RevGame.Unity` 的仓库根。读取根 `AGENTS.md` 与 `.codex/skills/revgame-development/SKILL.md`，沿后者只加载当前任务需要的专题。它们随 RevGame 版本更新。开工查 references/code-knowledge.md 查询 C# 声明、真实目录、GM/action 地址和所有者。references/policy-knowledge.md 汇总代码、编辑器、数据、资源、性能和交付门禁。

**注释随代码一起写、一起验收。** 先读 RevGame 根目录下的 `.codex/skills/revgame-development/references/code-and-comments.md`。新增或修改的类型、接口成员、字段、属性、方法、构造函数、重载和回调逐项写面向新手的中文说明，私有成员同样覆盖。用一句话写明简短逻辑的用途，复杂流程在关键实现处说明原因、顺序、边界和失败后的收尾。交付前检查实际 diff 和完整的新文件，只改方法体也检查声明。

制作或排查 Shader、材质、纹理和渲染特效时，读 RevGame 根目录下的 `.codex/skills/revolution-ta/SKILL.md`，也可用已安装的 Revolution 插件中的 `revolution-ta`。RevGame 自有 Shader 在 `Assets/GameShader/<模块>`，材质在 `Assets/GameRes/Material/<模块>`。按现行采样、分包和实际目标画面验证。

要在保持原画与动效的前提下降低密集战斗开销，优先读项目 `.codex/skills/revolution-performance/references/incremental-rendering.md`。若项目副本尚无该专题，读 Revolution 插件内的同名参考。对照无尽的实际绘制量与上传字节，章节背景同时核对图集换页、画幅和场景退出。 [实测与源码](https://github.com/Yokino337088/RevGame/wiki/密集战斗怎样只上传变化的顶点)

检查真实一帧时，用 `ta.frame-events` 找 Game 视图的绘制，再以 `ta.frame-analyze` 查看实际 Pass、管线状态、资源绑定和 Shader 源码对应位置。用已绑定项目的在线动作确认入口。 [帧调试与 Shader 溯源](https://github.com/Yokino337088/Revolution/blob/main/Skills/revolution-ta/references/frame-analysis.md)

Unity 目标是该仓库的 `RevGame_Client/UnityProject/RevGame.Unity`。编辑器操作必须用相邻的 `Revolution.RevCLI/rev.py --mode live`，包括资源、Shader、场景、编译、构建和进出 Play。Play 里的业务测试必须由已绑定的官方 RevMCP 执行。禁止 AI 自写 Python 驱动、直连运行时或用 RevCLI 代跑游戏测试。项目自带的规范检查和资源工具沿用正式入口。使用 Revolution 插件内置 MCP 时，先用 `rev_bind` 绑定此工程的绝对路径，再 `rev_discover`。用 `rev_call` 检查单步业务，用 `rev_run` 执行内联计划和 finally。工具调用、业务断言和清理分别核对。

新版在线 RevCLI 支持 `editor read editor.status scene.list editor.compilation` 同帧只读查询，`--timeout 420 editor verify-compilation` 覆盖下方完整编译链。定向发现后，RevMCP 普通计划只需回执时可在 plan 同级传 receipt=true。最后一次影响编译的修改后，在同一在线工程确认编辑态，刷新并等导入稳定，执行 `editor recompile`、 `editor wait`、`editor compilation` 和 `editor console --severity error`，确认 requestId 匹配、finished=true、compiling=false、failed=false 且无 Error。按源码行列修错，改脚本后重跑完整编译。场景、资源和构建走 RevCLI，游戏业务走 RevMCP。桌面控制仅用于用户另行明确要求的任务。实际编译和验收口径见项目的 `.codex/skills/revgame-development/references/project-acceptance.md`。

制作 Android 测试包前，读项目 `revgame-development` 的 Android 出包专题，并按 Revolution 插件的 Android 构建预检核对 SDK 清单和 Gradle 缓存。包名涉及 Android 应用 ID 时，从 APK 验证实际读出的显示名、应用 ID 和 ABI。

每个需求开工前按项目的 `revolution-framework` 最高开发规范列验收用例。现有测试接口和已注册的 GM 能覆盖操作、断言与清理时复用，缺项随需求补齐。用户用 GM 面板，AI 用 RevMCP 调用同名命令。写清完整命令名、参数、前置和使用示例。

用户明确委托本地功能测试或修复回归时，沿 `revgame-development` 的验收入口加载 `revolution-ai-automation`。覆盖本次需求对应的玩家路径、失败与重入，保留首轮实测、`code_refs`、修改建议、原断言复测和相关回归。原始证据按项目约定放 `.codex/work/`。

改远征规则、排查 CI 红灯或查 GitHub Actions 的入口，使用 [插件内的 CI 与回归指引](references/github-actions.md)。完整目录与命令以项目 `.codex/skills/revgame-development/references/github-actions.md` 为准。

同场景切页在画面交付后才算就绪。选关等待 game.snapshot 的 ready 并核对 LevelSelect、实际章节卡片和背景绑定。断线验收优先使用 `RevGame/限时选关 30` 与原编号释放，规则见项目 `revolution-ai-automation/references/practice-proof.md`。GM 慢时用 rev_call 的 timing 分段查，重连只查原工单，不重放业务提交。

用户委托进游戏自动化验收时，首次连接、切换实例和域重载后精确发现。优先读 `game.snapshot` 或 `RevGame/状态快照`，复用有效签名，稳定步骤合并到带断言和清理的计划中。视觉验收及关键结果稳定后抓真实截图，普通中间步骤用状态判断。交付回复直接展示图片，并写清改动和图中能看到的验收结果。

写代码或移动资产后，从 RevGame 根运行 `python tools/RevPolicy/check.py`。准备提交时用 `--staged` 检查索引。资源改动经过 Unity 的 `GameResourceUsage.Validate` 和本轮约定的资源验收。用现有 AB 验收时，确认包中包含本次改动。

导入前查 RevGame 中现有资源、逻辑路径、图集和 AB。大厅、战斗与 Gal 共用的资源沿用现有资产，只补真正缺少的项。对同一目标平台，同一资源只保留一份生产资产和一个实体 AB。其他包或模块通过依赖复用。图集和分包变更按项目资源专题核对重复导入、隐式重复依赖与实际包体积。

构建本机目标 AB 时，先用 `local-input` 记录暂存资源指纹，经 RevCLI `--mode live` 在同一目标构建、检查映射并发布，再用 `stamp-local` 验包。需要真包冷启动时，在本机目标平台使用同版产物。本机验收通过和推送成功即完成默认交付，额外平台的人工验收按本轮明确委托执行。 [构建和验包入口](references/github-actions.md#资源改动与同版-ab)

首击、齐射、预热不足和提前开战按性能技能的 frame-scheduling.md、ui-feedback.md 处理。隔离 GM `性能/首战开始 -1 0`、`性能/首战结果`、`性能/首战清理` 可独立测加载到首击；无尽用 11 或 0 限制布阵期借用，比较真实命中数、原始画面和退出归还。

远征整队、无尽行军、围棋排名和决斗回放要分局查 `性能/分片状态`。按 `dispatchFrame` 比同一派发窗口的超支、过期和等待，再看业务实际采用。未进入场景或未派发时的零值不能当作通过。
