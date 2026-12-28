# AGENTS.md · Revolution

框架开发遵循 [Revolution 官方编程架构规范](Revolution.Document/编程范式/Revolution官方编程架构规范.md)。涉及导入、分包或发布资源时，同时查阅 [资源加载与 AB 技能](Skills/revolution-framework/references/resource-and-ab.md)。

- **验收通过后直接推送，游戏出包由用户在 GitHub Actions 手动启动。** 完成本轮约定的验收和仓库检查后，按已有授权提交并推送。编辑器导入、脚本编译和 Play 属于开发验收。本地生成游戏测试包或正式包，以及代用户触发游戏出包流水线，仅在用户本轮明确委托对应动作时执行。推送触发的常规 CI 检查照常运行。 [框架 Skill 最高开发规范](Skills/revolution-framework/SKILL.md#最高开发规范)
- **自动化断言和回归默认由 GitHub Actions 执行。** 仅在用户本轮明确要求本地执行时，才运行所委托的断言或回归，次数未指定时执行一轮。普通开发和修复照常维护用例、测试接口与 GM，按项目规则完成编译、静态检查和 AB 校验。推荐把可重复执行的断言和回归接入项目流水线。 [框架 Skill 最高开发规范](Skills/revolution-framework/SKILL.md#最高开发规范)
- **Android 全资源离线压缩。** 安装后无需下载资源、APK 瘦身、LZMA 转 LZ4 和缓存恢复先查 [离线首包技能](Skills/revolution-offline-bundle/SKILL.md)。已验原包保留，交付副本在工程资源目录外制作，核对展开内容、原生 CRC 和最终 APK，区分资源目录与签名包体积。
- **新版目标平台 AB 必须随本次改动一起推送。** 本轮交付的平台需要更新资源包时，按项目流程生成并校验该平台的 AssetBundle（AB）。将新版 AB、对应的资源映射和构建清单，与对应的源码和源资产一并提交推送。核对各自的构建目标、依赖和 SHA-256。依赖入库 AB 的云端出包从所选提交读取该平台的资源包。
- **业务默认使用原生 C#，性能敏感路径一律禁止接入 RevPatch。** 仅频繁改动、低频触发、无副作用且项目明确登记的业务规则可热更。动手前沿调用方检查最坏调用次数和状态归属，未列或无法确认时保留原生。见 [RevPatch 技能](Skills/revolution-revpatch/SKILL.md)。
- 每个需求先设计验收。实现时同时交付用例所需的测试接口和 GM 指令，用 `RevGM.Register` 注册指令，由指令调用测试接口，供 AI 和用户执行。复用能覆盖用例的现有指令，缺项随需求补齐。交付完整名称、参数、通过条件和示例。用户明确委托本地测试时，按实际注册调用并核对业务结果。 [框架 Skill 最高开发规范](Skills/revolution-framework/SKILL.md#最高开发规范)
- 功能涉及进游戏自动化验收时，在关键结果落屏后截取本轮实测画面。交付回复在对话中直接展示验收截图，写明本次改动及每张图对应的验证结果。 [自动化验收证据](Skills/revolution-ai-automation/SKILL.md#正式业务测试的报告与证据)
- 按用户本轮要完成的工作自动选择技能。需求跨实现、编辑、实测或交付时，只读各阶段适用的入口。用户点名或排除技能时按本轮要求处理。 [技能联动表](Skills/revolution-workflow/SKILL.md)

- 写业务、维护框架门面或验收时，优先用 [RevGame 工程实践索引](Skills/revolution-framework/references/revgame-practice-map.md) 找职责相近的真实入口和回归证据，再结合目标项目已安装版本、平台、规则和资产归属适配。
- 涉及开页、切场、初始化、异步命令和持久化时，优先采用 [业务自动交付契约](Skills/revolution-framework/references/automatic-delivery.md)。业务声明许可、依赖、就绪和提交点。接单、取消、失败回收和诊断由对应框架入口承担。
- 新增工具动作时尽量在 Unity 注册处声明 DTO。发布前通过 RevCLI `contract` 校验清单，有在线工程时加 `--live` 核对实际注册与编译结果。
- 新增或修改手写代码时，按 [新手注释规范](Skills/revolution-framework/references/code-style.md#3-面向新手的中文注释是交付门禁) 写中文注释。类型和接口、字段和属性、方法和回调逐项覆盖，方法内关键步骤写清原因、顺序和收尾。简单行为一句话，复杂契约分段说明。交付前按实际改动逐项补齐，方法体变更也要检查声明的注释。
- 自动化优先使用内联计划和直接响应。工具的工单、活动和截图目录只供过程暂存。临时文件由创建方或最后一个消费者在最后一次读取后立即永久删除。仅在用户明确要求时生成自动化测试报告，优先用用户指定的路径，省略时查项目现有文档目录。`Revolution.RevMCP/results/` 禁止写入运行产物。详见 [报告规范](Skills/revolution-ai-automation/references/report.md)。
- 制作或调整 Shader、材质和纹理时读 [Revolution-TA](Skills/revolution-ta/SKILL.md)，按实际管线和目标平台核对采样、依赖、画面与资源回收。
- 编写、修改或审查战斗、逐帧更新、密集 UI/特效及其它性能敏感代码时，读 [Revolution 性能 Skill](Skills/revolution-performance/SKILL.md)。在本次路径内分别核对 CPU 逻辑与提交、GPU、内存与 GC、缓存失效与所有权，按本轮委托的实测范围，用相同负载核对受影响的规则、画面和收益。
- 画质、特效分档和设备保护先读 [画面设置技能](Skills/revolution-visual-settings/SKILL.md)。只保存玩家选择，保护上限只影响生效值，帧率请求独立管理。
- 两个 Wiki 永久停用过曝光的无尽旧版声音设置动图及其衍生画面。按 [Wiki 最高宪法](Skills/revolution-wiki/SKILL.md#最高宪法) 只处理本次内容。已获授权时写完直接提交推送，不扫描全库或历史资源，不补拉无关媒体。
- 攻坚和高技术含量任务交付时，新建或实质更新对应的项目 Wiki 案例。用 [Revolution Wiki Skill](Skills/revolution-wiki/SKILL.md) 记录问题、取舍、实测证据和复用边界，按任务已有授权发布到对应项目。
- 导入前按内容与导入用途查已有资源，能复用就沿用现有 GUID 和逻辑路径，只导入真正缺少的资源。
- 同一构建目标中，同一资源只归一个 AB 包。跨模块通过原包的依赖与映射复用，参与图集的 Sprite 只归一个生效图集。发布前核对显式归属、隐式重复依赖和目标平台产物。

## 原生游戏的核心资源更新

原生 PC/Android 启动只恢复本机，禁止自动查询版本或下载。玩家在空闲大厅手动检查、确认才传输。Core 始终内置且能兼容覆盖，Lite 只补已安装组。无本机事务先开内置 Loading，再登记同版分包。已有本机事务才在资源策略建立前冷恢复。正常启动不显示救援页。资源目录、地址、依赖、代码一起启用和回退，首屏可交互后才确认。按 [V2 接入和验收](Skills/revolution-revpatch/references/catalog-v2.md) 处理。原生资源加载、维护、战斗与渲染均不得转成热更逻辑。
