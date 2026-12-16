---
name: revgame-workflow
description: 在 RevGame 围棋大作战仓库按需选用玩法、UI、技术美术、真机性能和回归技能。指导Android 离线压缩、包体预算、本机平台 AB 构建、同版源码推送、GitHub Actions 缺版补包和 Wiki 交付。
---

# RevGame 项目入口

设置界面画质、特效预算、设备保护和垂直同步先查 [画面与特效技能](../revolution-visual-settings/SKILL.md)，再按工程的显示服务和两个玩法核对实际额度。

Android APK 瘦身、资源无损压缩、`offline_android` 和首启缓存先查 [离线首包技能](../revolution-offline-bundle/SKILL.md)，再读工程 `.codex/skills/revgame-development/references/offline-android.md` 及 [项目云端入口](references/github-actions.md#android-完整离线压缩)。

## 最高交付规范

**按任务范围取证和交付。** 已知工程、模块或文件时直接定位，只沿本次改动的依赖和实际报错扩大范围。日常开发不默认扫描全仓、拉取历史资源、重跑无关任务或等待无关流水线。用户明确委托的审计、项目规定的编译与发布门禁、确有依赖的完整性校验仍按要求执行。

**自动化断言和回归默认由 GitHub Actions 执行。** 只有用户本轮明确要求时，才在本地执行所委托的测试，次数未指定时跑一轮。继续维护测试接口、GM 和用例，推荐将可重复执行的测试接入项目流水线。编译、静态检查和 AB 校验按项目规范执行。 [RevGame 项目规范](https://github.com/Yokino337088/RevGame/blob/main/AGENTS.md#最高交付规范)

**验收通过后按授权直接推送。** 游戏出包由用户在 GitHub Actions 手动启动，GameCI 从所选提交读取目标平台的同版 AB。本地生成游戏包或代为触发游戏出包流水线须用户本轮明确委托。以项目根 `AGENTS.md` 的最高交付规范为准。

**资源改动先在原 Unity 工程构建 AB，默认只验本机目标平台。** 按本轮验收平台构建，未指定时沿用当前 Unity 构建目标。目标为 PC 时可用 Windows Editor 验收真包。本机验收通过即可将目标平台产物、清单、映射和配套 `.meta` 随同版源码推送。GitHub Actions 接续补建、合验与回写其他缺版平台。 [本机 AB 与云端补包](references/github-actions.md#资源改动与同版-ab)

用户直接说玩法现象、画面目标或验收任务时，先确认本轮目标，从项目的 `.codex/skills/revgame-development/SKILL.md` 及 `.codex/skills/revolution-workflow/SKILL.md` 选择主技能和后续阶段。例如“低端安卓测六章的 P95 并写 Wiki”要接真机、跑业务断言、采性能并写 Wiki。只做原生 AB 时查项目分包与 RevCLI。明确点名、排除和授权按本轮要求，局内玩法用已装的功能。

编写或验收业务前，先查目标仓库的 `.codex/skills/revolution-framework/references/revgame-practice-map.md` 和命中的实际源码。用 [框架参考](https://github.com/Yokino337088/Revolution/blob/main/Skills/revolution-framework/references/revgame-practice-map.md) 找跨阶段、UI、内容、联机和交付先例，当前项目保持自己的规则和版本。自动交付在仓库同专题查看实际接口。

从工作目录向上找到同时包含 `AGENTS.md` 与 `RevGame_Client/UnityProject/RevGame.Unity` 的仓库根。读取根 `AGENTS.md` 与 `.codex/skills/revgame-development/SKILL.md`，沿后者只加载当前任务需要的专题。它们随 RevGame 版本更新。开工查 references/code-knowledge.md 查询 C# 声明、真实目录、GM/action 地址和所有者。references/policy-knowledge.md 汇总代码、编辑器、数据、资源、性能和交付门禁。

**注释随代码一起写、一起验收。** 先读 RevGame 根目录下的 `.codex/skills/revgame-development/references/code-and-comments.md`。新增或修改的类型、接口成员、字段、属性、方法、构造函数、重载和回调逐项写面向新手的中文说明，私有成员同样覆盖。用一句话写明简短逻辑的用途，复杂流程在关键实现处说明原因、顺序、边界和失败后的收尾。交付前检查实际 diff 和完整的新文件，只改方法体也检查声明。

制作或排查 Shader、材质、纹理和渲染特效时，读 RevGame 根目录下的 `.codex/skills/revolution-ta/SKILL.md`，也可用已安装的 Revolution 插件中的 `revolution-ta`。RevGame 自有 Shader 在 `Assets/GameShader/<模块>`，材质在 `Assets/GameRes/Material/<模块>`。按现行采样、分包和实际目标画面验证。

要在保持原画与动效的前提下降低密集战斗开销，优先读项目 `.codex/skills/revolution-performance/references/incremental-rendering.md`。若项目副本尚无该专题，读 Revolution 插件内的同名参考。对照无尽的实际绘制量与上传字节，章节背景同时核对图集换页、画幅和场景退出。 [实测与源码](https://github.com/Yokino337088/RevGame/wiki/密集战斗怎样只上传变化的顶点)

检查真实一帧时，用 `ta.frame-events` 找 Game 视图的绘制，再以 `ta.frame-analyze` 查看实际 Pass、管线状态、资源绑定和 Shader 源码对应位置。用已绑定项目的在线动作确认入口。 [帧调试与 Shader 溯源](https://github.com/Yokino337088/Revolution/blob/main/Skills/revolution-ta/references/frame-analysis.md)

Unity 目标是该仓库的 `RevGame_Client/UnityProject/RevGame.Unity`。编辑器操作必须用相邻的 `Revolution.RevCLI/rev.py --mode live`，包括资源、Shader、场景、编译、构建和进出 Play。Play 里的业务测试必须由已绑定的官方 RevMCP 执行。禁止 AI 自写 Python 驱动、直连运行时或用 RevCLI 代跑游戏测试。项目自带的规范检查和资源工具沿用正式入口。使用 Revolution 插件内置 MCP 时，先用 `rev_bind` 绑定此工程的绝对路径，再 `rev_discover`。用 `rev_call` 检查单步业务，用 `rev_run` 执行内联计划和 finally。工具调用、业务断言和清理分别核对。

日常 RevGame 开发使用 Revolution 工具链。编译时从同一在线工程执行 `editor wait`、`editor compilation` 和 `editor console --severity error`，按本次编译回执与源码行列修错并复测。场景、资源和构建走 RevCLI，游戏业务走 RevMCP。桌面控制仅用于用户另行明确要求的任务。实际编译和验收口径见项目的 `.codex/skills/revgame-development/references/project-acceptance.md`。

制作 Android 测试包前，读项目 `revgame-development` 的 Android 出包专题，并按 Revolution 插件的 Android 构建预检核对 SDK 清单和 Gradle 缓存。包名涉及 Android 应用 ID 时，从 APK 验证实际读出的显示名、应用 ID 和 ABI。

每个需求开工前按项目的 `revolution-framework` 最高开发规范列验收用例。实现时交付测试接口，并注册调用这些接口的 GM 指令。用户用 GM 面板，AI 用 RevMCP 调用同名命令。写清完整命令名、参数、前置和使用示例。

用户明确委托本地功能测试或修复回归时，沿 `revgame-development` 的验收入口加载 `revolution-ai-automation`。覆盖本次需求对应的玩家路径、失败与重入，保留首轮实测、`code_refs`、修改建议、原断言复测和相关回归。原始证据按项目约定放 `.codex/work/`。

改远征规则、排查 CI 红灯或查 GitHub Actions 的入口，使用 [插件内的 CI 与回归指引](references/github-actions.md)。完整目录与命令以项目 `.codex/skills/revgame-development/references/github-actions.md` 为准。

用户委托进游戏自动化验收时，等关键结果稳定后抓真实截图。交付回复直接展示图片，并写清改动和图中能看到的验收结果。

写代码或移动资产后，从 RevGame 根运行 `python tools/RevPolicy/check.py`。准备提交时用 `--staged` 检查索引。资源改动经过 Unity 的 `GameResourceUsage.Validate` 和本轮约定的资源验收。用现有 AB 验收时，确认包中包含本次改动。

导入前查 RevGame 中现有资源、逻辑路径、图集和 AB。大厅、战斗与 Gal 共用的资源沿用现有资产，只补真正缺少的项。对同一目标平台，同一资源只保留一份生产资产和一个实体 AB。其他包或模块通过依赖复用。图集和分包变更按项目资源专题核对重复导入、隐式重复依赖与实际包体积。

构建本机目标 AB 时，先用 `local-input` 记录暂存资源指纹，经 RevCLI `--mode live` 在同一目标构建、检查映射并发布，再用 `stamp-local` 验包。需要真包冷启动时，在本机目标平台使用同版产物。本机验收通过和推送成功即完成默认交付，额外平台的人工验收按本轮明确委托执行。 [构建和验包入口](references/github-actions.md#资源改动与同版-ab)
