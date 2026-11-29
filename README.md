<p align="center">
  <img src=".github/assets/revolution-logo.png" alt="Revolution · Is time for a new revolution" width="760">
</p>

# 🚀 Revolution · 具有革命性的unity客户端框架
## 一万年以后还会有革命

**Revolution 的核心竞争力，不是再凑一套 UI、事件、对象池，而是让 AI 把功能接进 Unity、亲自操作游戏、在安卓真机上验收，再拿实际数据回答「到底做对了没有」。** 给游戏加一个「领取奖励」按钮，AI 不只写回调：它能接好控件，点真实按钮，核对钱包首次到账、重复领取被拒绝和退场后的状态。框架提供工具，项目声明规则与预期，不把「编译通过」冒充「玩家用起来正确」。

**这条链不是架在一个空壳上。** Revolution 自带资源、UI/动效、输入、音频、计时、事件、池、异步、状态机、作用域、服务、配置和存档等常用客户端能力，业务通过同源公开入口组合它们；编程规范再约定谁拥有、谁能提交、谁收尾、怎样验。[门面覆盖矩阵](#facade-coverage)、[编程合同](#programming-contracts)和[依赖成本对比](#dependency-cost)一起看，才能看懂它为什么不仅是“给 Unity 接了几个 AI 工具”。

🎮 **[RevGame（围棋大作战）](https://github.com/Yokino337088/RevGame) 是公开的实践工程，不是一张商业案例海报。** 六章远征、棋盘、Boss、无尽和剧情都有对应源码；怎么接框架、怎么测、哪里失败、怎样回到框架修复，都有入口可追。你既可以[先玩游戏](https://yokino337088.github.io/RevGame/)，也可以沿[新手代码导读][rg-code-guide]学习。 [RevGame 项目与作者说明][rg-project]

[![框架面向 Unity 2022.3](https://img.shields.io/badge/Unity-2022.3-blue?logo=unity&logoColor=white)](RevolutionFrameWork_Unity/Assets/Revolution/package.json)
[![自动化工具需要 Python 3.10+](https://img.shields.io/badge/Python-3.10%2B-3776AB?logo=python&logoColor=white)](Revolution.RevCLI/README.md)
[![MIT 许可](https://img.shields.io/badge/License-MIT-green)](LICENSE)

- 🧭 [TEngine、QFramework 差在哪里，Revolution 强在哪里](#why-revolution)
- [第三方依赖与工程成本](#dependency-cost) · [八个选型维度对比](#engineering-comparison)
- 🧱 [第一章 · 把架构规范锁进工程，换个 AI 也能接着做](#architecture) · [九条编程合同](#programming-contracts)
- 🛠️ [第二章 · 用 RevCLI 把 Unity 操作变成可重跑的步骤](#unity-automation)
- 🧪 [第三章 · 用 RevMCP 和 RevGM 真玩、真测、真定位](#ai-testing)
- [安卓真机 · 手机测试 App 怎样连电脑，让 AI 测真正的游戏包](#android-testing)
- 🎮 [旮旯给木 Revolution.Gal](#gal) · 🧩 [二十一类通用能力](#facade-coverage) · 📦 [自己的项目怎样安装](#getting-started)

<a name="why-revolution"></a>

## 🧭 TEngine、QFramework 差在哪里，Revolution 强在哪里？

**如果最后仍要开发者自己进游戏、点按钮、看余额、查退场，再插手机重测，那么 AI 只是帮你写了一部分代码，并没有替你完成交付。** Revolution 要补上的正是这段最费时间、也最容易被「已完成」三个字掩盖的工作。

### 先把「核心竞争力」翻译成新手能验的四件事

1. **AI 能真的玩，而不是只看源码猜。** 用 `RevMCP` 发现当前游戏的 UI、GM 和业务查询，沿玩家入口选牌、落子、开战；操作后读回额度、占格、血量和结果，按明确预期检查。RevGame 的第一章实时游玩记录有 **11 个胜利回合、61 次成功落子、2 次被拒绝的操作**。这是操作与后置结果，不是生成一段测试代码就宣布成功。 [第一章 AI 实测][rg-play-report]
2. **测试能到安卓真机，而不是停在 Editor。** `Revolution.Android` 提供原生安卓测试 App 与电脑 HTTPS 服务。手机主动连接电脑，电脑 Agent 经 RevMCP 下发动作和测试计划，手机把真实 Player 的状态、截图和性能数据回传。局域网模式无需 USB 调试；另有 USB/ADB 路线。**「支持打 Android 包」和「AI 能在手机上测这个包」是两件事。** [通信与安装](Revolution.Android/Android_APP/README.md) · [真机测试详解](#android-testing)
3. **新手有一款公开游戏可以照着查，不必凭空猜整套系统怎么合作。** 在 RevGame，你能从 `GameBootstrap` 查初始化，从 `GameFlow` 查切场和作用域，从 HUD 查显示与点击，从 GM/业务查询查验收，从报告查失败与清理。**框架 API 告诉你零件叫什么，开源游戏告诉你零件怎样组成一台能跑的机器。** [启动源码][rg-bootstrap] · [流程源码][rg-flow] · [新手导读][rg-code-guide]
4. **通用底座和使用合同一起交付。** 加载、开页、异步、计时、输入、资源归还和退局不用各造一套；对应门面、失败反馈、owner 与作用域、编程规范都有出处。**能调用不够，还得知道何时能调用、失败怎样处理、退出时谁负责。** [能力矩阵](#facade-coverage) · [编程规范](#programming-contracts)

### 为什么 TEngine、QFramework 在这条赛道上已经落后？

这里比较的是 **核心依赖控制、客户端通用合同、AI 驱动交付、安卓真机验收与可追溯实践**，不是凭空宣布谁的每个模块都更快。以下按 **2026-11-29 核查的官方公开入口**比较；「未展示」表示这些入口未给出对应的完整可复跑链，不等于断言所有社区项目都不可能实现。

| 你真正需要的交付能力 | TEngine | QFramework | Revolution + RevGame |
| --- | --- | --- | --- |
| 规范写代码、操作 Unity、查编译 | 已有 AGENTS、Skill、Unity CLI/Pipeline 和验证流程，不能说它「没有 AI」。 | 有四层架构、Command、事件和 UIKit/ResKit 等工具，核心可以轻量接入。 | 规则、Skill、RevCLI 和当前能力发现一起工作；制作后继续进入业务验收。 |
| AI 走玩家输入，断言真实游戏结果，失败定位并清理 | 已支持 EditMode/PlayMode 测试和桌面 Player 入口；所查官方入口未展示与 RevGame 同类的完整游戏业务实测链。 | 所查官方入口未展示随框架交付的同类 AI 业务测试计划与实测链。 | RevMCP + RevGM + 项目业务/输入适配；第一章游玩和收藏书有公开实测，包含拒绝、重入与资源归还。 |
| 安卓测试 App ↔ 电脑服务 ↔ 游戏包，真机断言与性能回读 | 集成的 Runtime Pipeline 文档当前正式支持桌面 Player，其他平台尚未正式支持；未展示同类安卓测试 App 接线。 | 所查官方入口未展示同类安卓测试 App、电脑接线器与业务计划链。 | 安卓测试台、HTTPS 配对、运行时端点、RevMCP 计划，以及可选 ADB；业务结果与真机帧时一起回读。 |
| 开源游戏怎么参考，证据能追到哪里 | 有飞机大战 Demo 和社区塔防 Demo；商业上架说明不等于公开那些游戏的业务源码与验收过程。 | 有 FlappyBird、ShootingEditor2D 等示例，也有 **CrazyCar 开源联机赛车游戏**；不能说「没有开源游戏」。 | RevGame 由框架维护者作为业务验证工程持续维护，公开规则、业务源码、测试入口、历史报告和构建记录，并将共用问题回灌框架。 |

来源：[TEngine 官方项目][te-project] · [TEngine AI 工作流][te-ai] · [TEngine Runtime 支持边界][te-runtime] · [QFramework 官方项目][qf-project] · [CrazyCar 开源游戏][qf-crazycar]。Revolution 的实现与 RevGame 证据均在本页对应链接中。

<a name="dependency-cost"></a>

### TEngine：你接入的不是一个独立底座，而是一组必须维护的技术栈

**把 HybridCLR、YooAsset、Luban、UniTask 接起来，是集成能力，不是把这些核心技术都自研出来了。** TEngine 有自己的模块、UI、事件和流程代码；不能把它说成「只复制几份源码」。但代码热更、资源后端、配置生成、异步基础依赖外部组件也是事实。**明星组件的成绩单不能直接算成集成框架的成绩单；把名字排满一页，更不能代替对整套版本组合负责。** [TEngine 官方依赖与起步流程][te-project]

| 关键环节 | TEngine 采用什么 | 这笔成本最终由谁承担 |
| --- | --- | --- |
| C# 代码热更 | HybridCLR | 使用这条线的项目要维护 Unity/IL2CPP 与热更构建组合，核对安装、代码生成、DLL 和最终包；不是导入框架就免除这些工序。 |
| 资源与资源包 | YooAsset | 团队要理解外部资源模式、句柄与释放约定，同时理解 TEngine 如何封装；升级或替换后端需要沿项目资源链复测。 |
| 配置表 | Luban | 源表、模板、生成代码与运行时数据必须配套；改管线要核对生成和加载两端，不能只换一个程序就宣布迁移完成。 |
| 业务异步 | UniTask | 等待、取消和异常的底层行为来自另一套库；涉及退出与资源迟到时，仍需检查项目与外部异步契约怎样接。 |

**所谓「东拼西凑」最值得批评的，不是复用第三方，而是把组合成本藏在“开箱即用”后面。** 只要项目采用这条技术栈，就必须回答：谁固定版本组合？谁验证升级？故障在业务、TEngine 封装还是外部组件？跨层修改怎样回到正式维护源？这些责任不会因为 README 写了「商用级」就消失。

- **新手门槛被低估。** 官方起步流程已经列出 HybridCLR 安装、启用、生成与热更 DLL，以及 YooAsset 构建。若游戏只是本地资源、无代码热更，团队就应该评估是否需要这整条启动链，而不是为一个按钮先背一套发布工具栈。
- **替换不是删目录那么简单。** 项目一旦围绕既有生成物、资源模式和程序集边界写业务，换组件就要核对调用、资产、构建和回归。模块可替换是设计目标，不等于任何已接好的项目都能零成本替换。
- **排错边界更长。** UI 没显示，可能落在面板、资源封装、外部加载器、构建产物或平台条件；查清哪层负责，比只知道「用到了某个成熟库」重要。**依赖不是免费的外包，组合出了问题，玩家只会找你的游戏。**
- **现成验证仍有覆盖缺口。** TEngine 的 AI 工作流明确说明：默认用例不代表全部游戏测试，当前场景资产检查不遍历场景内部内容，文中描述的工作流 CI 尚未在该仓库配置。编译、Prefab 检查和所选测试不能顺手扩写成整款游戏已验收。 [官方验证边界][te-ai]

**Revolution 选择另一条路：常用运行时底座在同一份源码里维护。** 资源用 `RevResManager`，异步用 `RevTask`，UI 与动效用 `RevUI`/`RevUIAnim`，Excel 导表和运行时表由自带工具接起来，不要求先安装同职责的第三方框架。核心包未声明第三方包依赖，核心运行时程序集也没有第三方程序集引用；它仍依赖 Unity 与 .NET，**不是脱离引擎的万能库**。 [核心包清单](RevolutionFrameWork_Unity/Assets/Revolution/package.json) · [运行时程序集](RevolutionFrameWork_Unity/Assets/Revolution/Runtime/Revolution.Runtime.asmdef) · [UI 动效设计](Revolution.Document/UI系统/UI系统架构解析.md)

同源的收益是**修改点、失败约定和回归入口更集中**，不是「手写必然比成熟库快」。代价也要自己承担：内核维护、兼容性与回归由 Revolution 负责。核心不提供 HybridCLR 式代码热更；若项目必须热更 C#，TEngine 的现成组合仍是有价值的选项。安卓 HTTPS 接线器使用 `cryptography`，云发布工具使用 COS SDK，真实业务也可按需用第三方；这里说的是**核心底座不强绑上述技术栈**，不是整个仓库、每个游戏都零第三方。

### QFramework：轻量核心能管分层，不能替你补齐重型工程的责任

**不到千行的核心是低接入成本，不是完整客户端能力的证明。** `QFramework.cs` 主要提供 Architecture、System/Model/Utility、Command/Query、事件与可绑定属性；Toolkits 则另有 UIKit、ResKit、AudioKit、ActionKit、PoolKit 等工具。它不是「只有四层接口」，也不是一到大项目就必然失效。**真正的短板是：当你需要一套完整交付底座时，轻量核心之外还有多少合同要由团队自己设计、拼接和验收。** [官方产品边界][qf-project] · [单文件核心][qf-core]

- **模块数量不等于协作完成。** 有 UI、有资源、有事件，不自动回答「关的是哪一轮面板、取消的是哪个请求、跨场景共享资源谁还持有、旧回调能否写入新一局」。QFramework 确有事件注销触发器，ResKit 也有引用计数与加载器回收；但这些机制不能直接当作同一条覆盖 Timer、输入、服务、资源与异步交付的游戏域合同。
- **生命周期跨度需要额外规划。** 当前单文件核心提供 Architecture/System/Model 的初始化和 Deinit，并不统一接管游戏的一局资源、计时器与输入。原场景没卸载、池中对象没销毁、共享服务仍在时，只以 GameObject 销毁或场景卸载为边界就未必符合玩法寿命；团队必须另定解绑、取消、复用和提交策略，而不是假设一个事件解绑扩展会包办退局。
- **默认分层不是项目门禁。** 官方文档明确允许按项目需要放宽能力接口，例如让 Controller 发送事件。这种灵活性有价值，但多人或多个 AI 同时开发时，必须把「允许怎么放宽」写成同版本规则并落实检查。**每个人都能解释一遍的架构，不等于所有人解释的是同一套架构。** [官方架构规则与放宽说明][qf-rules]
- **扩展性不能当作现成功能交付。** 「能接自己的资源发布、配置管线、测试适配」说明可以继续建设，不说明这些已经交付。工具包、项目扩展、外部插件与自己的规范都要算入总成本；不能只拿核心行数来比较一套完整客户端底座。
- **规模问题要按需求判，不能按标签判。** 百张面板、反复切场、多域共享、长时间运行和多人协作，需要的是依赖边界、寿命、诊断和回归。**轻量没有消灭这些问题，只是没有替你承诺全部解决。** 有能力补齐这些工程合同的团队可以把 QFramework 用到更大的项目；没有准备的人会发现，少写的框架代码最终变成了自己要维护的外围代码。

Revolution 针对这些需求提供**按生存期选承载点 + 显式 owner + 游戏域收尾 + 失败与取消合同**：当前屏幕用面板，一段无界面玩法用 `RevLogicBase`，跨阶段共享用 `RevServices`；FSM 控制阶段，`RevScope` 管登记在这一段寿命里的工作。新需求先复用现有门面，不另造一批职责重叠的 Manager。**它强在少让项目重复建设这些合同，而不是给 QFramework 编造一个未经测试的容量上限。** [官方编程规范](Revolution.Document/编程范式/Revolution官方编程架构规范.md) · [作用域合同](Revolution.Document/作用域系统/作用域系统使用说明.md)

<a name="engineering-comparison"></a>

### 再把其他差距摊开：看维护责任，不看宣传形容词

| 选型维度 | TEngine 的代价或待核对项 | QFramework 的代价或待核对项 | Revolution 给出的具体路径 |
| --- | --- | --- | --- |
| 依赖与修改控制 | 接受多组件版本组合；修改要判断框架封装与外部维护源的边界。 | 核心轻量；选了哪些工具和外部插件，团队要另记完整组合。 | 常用核心同源，按门面职责定位；共用缺陷回源仓库改，扩展按需接入。 |
| 业务组织 | 已有模块、程序集和流程；不能拿热更启动流程代替所有玩法许可与退场政策。 | 已有四层与 Command；业务寿命和跨场景协作仍需项目设计。 | 屏幕/局内 Logic/长期服务按寿命分工，FSM 与域有明确进入、退出和准备期。 |
| 跨模块收尾 | UI 已有资源和事件自动清理；其他模块与游戏阶段的联动须查具体合同。 | 已有事件解绑、加载器回收；不能把各自局部释放当作一局完整结案。 | owner、域和资源租约配对；关域报告、迟到回调丢弃及失败交接检查。 |
| 取消与失败 | 核对外部异步、加载和项目状态之间的失败/取消语义。 | Command/Query 可组织业务，但不会自动生成业务拒绝与补偿策略。 | 资源句柄、UI 打开结果、受控 GM、域请求和场景交接都有对应反馈；项目声明提交与恢复。 |
| 配置与资源发布 | Luban 与 YooAsset 提供成熟能力，但生成、包与程序集组合仍须验。 | ResKit 可加载资源；完整版本发布、跨表业务校验按所用工具与项目方案验。 | Excel → 强类型表 → 业务校验 → 同平台 AB/映射 → 真包回读；可选资源热更。 |
| 人与 AI 的统一规范 | 已有 AGENTS/Skill/验证工作流；具体门禁部署与覆盖仍需确认。 | 可组合接口和修改规则；团队须把最终约定固化，而非每次口头讨论。 | 公开门面、项目规则、Skill、Hook 提醒与实际配置的 Git/CI 检查共同落实。 |
| 制作到设备的验收 | Editor/桌面工具不是安卓测试台的替代品，所查链路仍有覆盖边界。 | 架构与工具箱不是默认具备的 AI 真玩/真机交付链。 | RevCLI 制作与构建，RevMCP 业务断言，安卓测试台连接实际测试 Player。 |
| 学习与复现 | Demo 和商业说明有用；未公开的商业业务与其验收仍无法照着查。 | 示例与 CrazyCar 有用；其成绩不自动代表所有模块与默认测试能力。 | RevGame 源码、项目规则、历史失败/实测和构建身份连到同一实践。 |

TEngine 的 UI 生命周期与自动清理有官方文档依据，不能抹掉；QFramework 的引用计数、事件解绑和扩展能力也不能抹掉。比较的重点是**哪些工作已由框架接好，哪些只是可以接，剩余合同由谁写、谁维护、谁实测**。 [TEngine UI 机制][te-ui] · [QFramework 核心与规则][qf-rules]

**Revolution 更值得优先选的组合条件是：你既要常用底座可控，又要人和 AI 遵循同一套编程合同，还要把制作、真玩、真机与回归连起来。** 单一需求仍要单独比较：代码热更、成熟第三方配置生态、特定平台或项目既有工具链，不会因为本页写了「更好」就自动被 Revolution 替代。没有同设备、同负载、同功能的跨框架测试，就不写“更快”“永不泄漏”或“大项目全部兜住”。

**最没有说服力的，是让读者把产品宣传当工程证据。** 「有商业项目使用」可以说明有人采用；商店链接却不能让新手看到资源怎样装配、退出怎样收、测试怎样跑。**框架源码开源，不等于采用它的商业游戏用法也已公开；那些未公开的业务部分，对学习者仍是黑盒。** Demo 和社区游戏提供了参考，但不是天然就有同版本的测试计划、真机回执和缺陷修复链。Revolution 的优势不在于否认别人有案例，而在于把这条证据链放在 RevGame 里，让你可以亲自审查。

**所以，「落后」落在交付方式上：只把代码组织好、工程编译过，已经不足以证明 AI 把游戏功能做好了。** 如果你的首要目标是让 AI 从制作一直做到真实游戏验收，Revolution 值得优先试；如果你只需要既有热更组合或轻量分层，仍按那个需求选。不要把这个取舍偷换成未经同条件测量的全模块性能排名。

### 🧰 Revolution 怎样把这条链连起来？

| 一次开发要过哪一关 | 用什么 | RevGame 可以查什么 |
| --- | --- | --- |
| 换人、换 AI 会话后还能按同一套规矩做 | 项目规则、Skill、公开门面、FSM + RevScope | [项目规则][rg-agents]、[启动装配][rg-bootstrap]、[流程与域][rg-flow]。 |
| 脚本、Prefab、资源引用确实接进 Unity | RevCLI 查询、制作、导表、构建与本轮编译检查 | [资源构建][rg-resource-build]、[台词从 Excel 到真实 PC AB 的验收][rg-export-report]。 |
| 不是「命令成功」，而是「业务确实正确」 | RevMCP 发现真实能力、玩家输入、GM/查询、`expect`、`until`、`finally` | [第一章实时游玩][rg-play-report]、[六章收藏书 191 步与 5 步清理][rg-memory-report]。 |
| Editor 的结果能继续到手机核对 | 安卓测试台或 ADB + 同一游戏的运行时注册表 | [安卓普通局实测][rg-android-normal]、[第四章 81 棋可复跑计划](Revolution.Android/examples/revgame-perf.json)。 |
| 问题和结果能追到正式修法与游戏包 | 源码、报告、构建身份与平台资源核对 | [粉屏修复回灌框架][rg-pink-report]、[云端构建与验包][rg-build-wiki]。 |

例如名为 `first-chapter-delivery.json` 的交付计划，实际覆盖**无尽域进退、旧请求取消、迟到回调拦截、隔离存档与资源归还**；它是一份可审查计划，不是第一章通关记录，也不凭文件存在就算执行通过。 [域退出交付计划][rg-delivery-plan]

**这套说服力也必须约束 Revolution 自己。** 历史报告只证明标注的版本、设备和条件；一款开源游戏不是所有游戏的生产担保。安卓真机实测也会公开未达标窗口，不会把 Windows 的帧率写成手机成绩。没有注册的业务要先补最小受控入口，未跑过的平台就明确写未验证。下面三章说明开发链，[安装章节](#getting-started)则把这套能力接到你自己的工程。

<a name="architecture"></a>

## ❌🔥❤️先把规矩立住，写起代码来才能不烧心

### 🧠 大模型本身不会替你的项目记规矩

😵 第一次请 AI 做背包，你告诉它「资源走 `RevResManager`，关面板时记得清理监听」。那次对话里它看得见这句话。第二天你换了个会话做商店，新助手只收到「加个商店」，可能直接读磁盘、另写一套资源管理器。两块界面各自能跑，等第三个人改商店图标，才发现要在两个地方查加载规则。🫠

📨 常说「大模型没有记忆」，在项目里最直接的影响，就是上一段聊天定好的规矩需要再次交给新会话。模型每次根据收到的上下文做判断，聊天产品可以把历史消息、摘要或记忆再次提供给它。项目改了分支、装了新版框架，旧对话里那条 API 签名仍可能过期。**今天适用的架构，应该能从今天检出的仓库查到。** 交接时，新会话第一条消息写「继续做商店」，助手就能从项目入口读到同版本的规则、源码和测试用例。 [模型请求与会话状态](https://developers.openai.com/api/docs/guides/conversation-state)

💬 有责任边界才知道哪里该改。第一次写「领取奖励」，最容易在按钮回调里顺手放发金币、更新标签、播音效、存档和返回大厅。后来加「领取条件」或「失败后重试」，所有人都往那个按钮里加判断。再多两个入口，大家就得猜哪一个发奖函数算数。🔍

### 🔒 「把架构规范锁死」具体锁哪几件事？

📐 先约定 **代码放哪、用哪个公开入口、谁负责收尾、怎样验证**。这里的「锁死」落实到项目接口、规范检查、编译和运行验收。项目要改分层或引入新能力时，可以审查并更新这些约定。AI 平时实现商店、战斗或剧情时，已有的规则直接复用。

| 🧭 要先决定的事 | 🧱 Revolution 的工程约定 | 💰 领取奖励怎么做 |
| --- | --- | --- |
| 🧰 常用功能从哪调用？ | 使用 `Rev` 开头的公开入口。代码里叫「门面」，内部缓存、查找和调度由框架处理。 | 用 `RevUI` 打开结算面板，用 `RevResManager` 按逻辑路径读奖励图标。 |
| 🚦 游戏到了哪一阶段？ | FSM（有限状态机）负责当前阶段和合法转移，`RevScope` 定义这一段玩法的生命周期。 | 战斗结束才能进入结算。回大厅时关闭战斗相关作用域，让登记在里面的逻辑和回调收尾。 |
| 🖱️ 谁能决定是否发奖？ | `RevUIPanel` 显示和接收交互，`RevLogicBase` 装阶段内的无界面逻辑，`RevServices` 装配跨阶段共享的业务能力。 | 面板把点击交给业务。业务验证本局是否结束、奖励是否领过，再返回成功或拒绝。 |
| 🧹 用完谁收？ | 事件、计时器、帧回调和服务有对应的 owner（所有者）或作用域。资源取用和释放要配对。 | 关结算面板后，移除属于它的监听与刷新计时。异步加载晚到时，归还本次拿到的资源。 |
| ⏳ 等待中碰到切场景怎么办？ | 业务异步使用 `RevTask`，等待结束再核对当前请求和对象寿命。 | 玩家退出时取消或终止相关流程，先前的等待结果按原所有者清理。 |
| 📊 策划要把 100 金币调到 150 呢？ | 数值从 Excel 导出，`RevDataTableManager` 加载强类型表，项目启动时校验业务约束。 | 发多少从关卡表读。「领过就拒绝」是业务规则。缺表或数字越界时写出原因。 |
| 🧯 出错怎么找？ | 业务返回可读的失败结果，`RevLog` 按级别和模块记录现场。 | 「奖励已领」「关卡配置没加载」「面板被关闭」各有处理方式，测试也能断言对应结果。 |

<a name="programming-contracts"></a>

### 编程规范强在哪里：不只规定放哪一层，还规定怎样活、怎样失败、怎样交付

**Revolution 不把“分层正确”当成项目正确的全部条件。** [官方编程架构规范](Revolution.Document/编程范式/Revolution官方编程架构规范.md)规定业务职责，[业务自动交付契约](Skills/revolution-framework/references/automatic-delivery.md)规定启动、场景、请求、UI 和保存的提交与收尾，[代码与注释规范](Skills/revolution-framework/references/code-style.md)要求把原因与边界写在实现旁。三个层面一起约束，才不是一张好看的架构图。

| 工程合同 | 默认做法 | 防止哪类反复发生的问题 |
| --- | --- | --- |
| 通用能力只走公开入口 | 先查现有 `Rev` 门面，不绕 `Core/Implementation`，不另造同职责的加载器、事件总线或 Manager。 | 不同模块各写一套底座，维护者不知道哪个实现才算数。 |
| 业务按寿命承载 | 当前屏用 `RevUIPanel`；一段无界面玩法用 `RevLogicBase`；跨阶段共享用 `RevServices`，服务集中装配。 | 面板装进所有业务，或长期服务持有上一局短寿命对象。 |
| 阶段与退出只有明确所有者 | FSM 管合法转移，状态持有自己的域句柄；异步准备与真正交割分开，失败由业务声明恢复。 | 按钮、GM、加载回调各切一次流程，旧域提前销毁。 |
| 工作必须有回收归属 | 监听、Timer、帧回调、服务标 owner 或登记到活动域；资源获取与归还配对，池中实例按原使用者归还。 | 退局后仍刷新 HUD、发旧事件、持有图集或调用已释放服务。 |
| 跨帧结果必须核对身份 | 业务异步统一用 `RevTask`；请求看原域、取消令牌与业务版本，迟到资源按原租约归还。 | 上一局的加载或回包写进下一局，取消了却继续提交。 |
| 显示与改规则分开 | `OnBindView` 装配，`OnRefreshView` 只落屏，点击交业务；声明式按钮与状态绑定复用现有入口。 | 刷 UI 顺便发奖，或多个监听对同一次点击重复提交。 |
| 数值与校验有源头 | 策划会调的数值走 Excel、生成表与 `RevDataTableManager`；项目启动补跨表、资源键和业务范围校验。 | 文案与实际奖励不同、缺表仍放玩家进场、只改代码不更新数据。 |
| 失败与拒绝可观察 | 按对应句柄/结果检查原因，`RevLog` 留现场；业务提供查询、动作与拒绝入口，不能只用日志或静默 return 代替后置结果。 | AI 把“调用成功”当发奖成功，开发者无法复现首次失败。 |
| 资产、规范与验收能交接 | 保留 `.meta`/GUID，注释讲职责与边界，规则/Skill 随项目版本维护；接好检查器、完整编译和真实正反例回归。 | 换个人就换架构，移动资产后引用全断，旧编译结果被当成新功能通过。 |

**关键不是“规矩更多”，而是把容易漏掉的责任从聊天提醒变成工程合同。** RevGame 的 `GameBootstrap` 集中注册和注销服务，`BattleLogic` 随战斗域起停，HUD 用自己的 owner 管刷新和监听；这些是新手可以沿真实源码追的默认姿势，不是空泛的“请注意内存”。 [启动装配][rg-bootstrap] · [战斗 Logic][rg-battle-logic] · [HUD][rg-hud]

规范也必须说清不会替你做什么：**暂停域 Tick 不会顺带暂停 Timer/Event；进域不代表所有资源自动配对；传入容器的外部实例不会被容器擅自 Dispose。** 正因为这些边界有明文，团队才知道该检查什么，而不是把“自动管理”当魔法。Git/CI 只拦它能判断的规则，编译检查类型，运行测试检查本次状态，业务语义仍需审查；**Hook 提醒不是硬门禁，装 Skill 更不是所有规则已经执行。** [作用域边界](Revolution.Document/作用域系统/作用域系统使用说明.md) · [服务释放责任](Revolution.Document/服务定位器/服务定位器使用说明.md)

### 🧩 用一扇结算面板看懂分工

🚪 **界面知道玩家点了哪里。** 用 `OnBindView` 找控件并接事件，用 `OnRefreshView` 把余额、奖励图标和按钮状态更新到屏幕。玩家点「领取」，回调把请求交出去。数据变了，面板按框架的刷新契约重新显示。再加一个手柄快捷键时，它也可以传同一种领取请求。🎮 [UI 分层与刷新时机](Skills/revolution-framework/references/ui-and-layering.md)

⚙️ **业务知道这次操作能不能做。** 本局阶段、领取资格、奖励记录和钱包变更由业务入口判断。只活在一局里的规则可以由该域的 Logic 编排，跨两张界面共用的存档与钱包可以注册为服务。发奖成功再通知界面，失败结果照样有明确含义。这样做自动测试时，同一个服务也能回答「余额原来是多少、现在是多少」。🧮

🚦 **流程知道现在在哪，作用域知道退出时该收什么。** `RevScene` 加载真正的 Unity 场景，项目的 FSM 在状态回调里开关作用域。战斗结束时，停掉登记在战斗域的 Logic 和回调。大厅公用的图集、存档服务等按它们自己的寿命保留。多个资源使用者共用一张图时，各自归还自己取得的引用。🧹 [官方编程架构规范](Revolution.Document/编程范式/Revolution官方编程架构规范.md#1-总原则常用能力走框架业务只写规则与编排) · [作用域使用说明](Revolution.Document/作用域系统/作用域系统使用说明.md)

⏰ **回收要按所有者核对。** 假如 HUD 每 0.1 秒刷一次数值，HUD 退场时该停的是自己的刷新。暂停域的 Tick（每帧更新）也要留意 Timer 和 Event 的独立契约。要是异步回调在退场后才到，就检查原请求是否仍有效。玩家都打完下班了，过期计时器也不用替大家加班。😄 [资源与释放契约](Skills/revolution-framework/references/resource-and-ab.md)

### 📚 规矩写在哪里，AI 又怎样读到？

🤖 Agent 是能读工程、调用工具、接着做任务的 AI 助手。Skill 是一份能随项目更新的操作手册。Hook（钩子）是到指定时机自动运行的一小段程序。它们和 Git 检查器各管一段，才让「架构锁死」有实际动作。🔧

| 🗂️ 载体 | 👀 什么时候起作用 | 🛠️ 能解决的实际麻烦 |
| --- | --- | --- |
| 📜 仓库规则，比如 `AGENTS.md` | 新开发者或 Agent 从项目根进入 | 告诉它目标 Unity 工程在哪、哪些目录是自己的、当前项目怎么编译和验收。 |
| 📖 Skill | 接到具体任务时加载对应专题 | 写面板查公开 API 与同类面板，打包查真实编辑器动作，找 Bug 查用例、证据和复测方法。 |
| 🔔 会话 Hook | 安装插件并完成信任审核后，由支持的 Codex 宿主在启动、恢复、压缩等会话事件运行 | 给新上下文补一行提醒，让助手重新找到当前项目规则与 Skill。 |
| 🧰 已安装的源码与公开门面 | 写代码、调用工具之前 | 拿当前版本真实存在的类型、重载和参数写业务。旧文章里的范例可以对照职责，调用按项目现状确认。 |
| 🚧 Git Hook 与 CI | 已配置的提交检查、推送或合并请求 | 检查变更里的资产目录、`.meta`、GUID、框架快照和可静态判断的 C# 规则，把违规定位到文件。 |
| ▶️ Unity 编译和实跑 | 脚本接完、准备验收时 | 验证类型、资产接线、切场景和业务后置结果。审查继续判断规则写得对不对、对象是不是在合适的时机回收。 |

🔔 通用 Revolution 插件在识别到安装框架的 Unity 工程时注入简短的开发约定。识别到 RevGame 的项目入口后，由 RevGame 插件把助手引向仓库的 `AGENTS.md` 和 `revgame-development`。Hook 给的是开工提示。真正能拦下违规提交的是已经接好的检查器和对应 CI 门禁。🧱 [Revolution 会话钩子](Plugin/revolution/hooks/session.py) · [RevGame 会话钩子](Plugin/revgame/hooks/session.py) · [插件审核与项目检查](Plugin/README.md)

| 🧑‍🏫 我手上的任务 | 📚 先打开哪份手册 |
| --- | --- |
| 🧱 写业务、看门面、审查资源和生命周期 | [revolution-framework](Skills/revolution-framework/SKILL.md) |
| 🛠️ 搭场景、挂组件、导表、构建、恢复连接 | [revolution-unity-editor](Skills/revolution-unity-editor/SKILL.md) |
| 🧪 亲自测玩法、定位 Bug、给修改建议、做回归 | [revolution-ai-automation](Skills/revolution-ai-automation/SKILL.md) |
| 🎬 写分支剧情、调 Gal 默认面板或接自己的界面 | [revolution-gal](Skills/revolution-gal/SKILL.md) |
| 🎨 做 Shader、材质和特效，查粉屏、图集 UV 及渲染依赖 | [Revolution-TA](Skills/revolution-ta/SKILL.md) |
| 📈 查帧时、内存、GPU 批次和资源寿命 | [revolution-performance](Skills/revolution-performance/SKILL.md) |

### 🎮 RevGame 实践 · 把规矩落到大厅、战斗和数据表

1. 🏁 **`GameBootstrap` 负责开机和装配。** 它调用 `RevInitialize.Initialize()`，用 `RevServices` 登记流程、战斗、资源、音量和存档等能力。图集服务提前实例化，以便在界面请求 Sprite 之前装好监听。业务里的服务引用可以沿这里查到来源。 [RevGame 的启动代码][rg-bootstrap]
2. 🚦 **`GameFlow` 控制屏幕切换。** 大厅和选关在 `StartScene`。进战斗时，`GameFlow` 编排遮罩、预载、`RevScene` 切场景和画面就绪检查。状态进入时打开自己的域，并按需要启动 `BattleLogic`。退出时关闭自己持有的域。AI 若想加「返回大厅」按钮，可以顺着现有流程接线。 [屏幕状态机][rg-flow] · [跨场景交接][rg-flow-scenes]
3. ♟️ **战斗节奏和显示各有归属。** `BattleLogic` 绑定战斗域，停止时收尾敌方 AI 等本局工作。`BattleHudPanel` 的 `OnBindView` 接界面、`OnRefreshView` 更新数值，刷新计时器用面板自己的 owner，释放时按 owner 清理。改一条显示规则，可以先找到 HUD 和它读取的业务数据。 [战斗域 Logic][rg-battle-logic] · [战斗 HUD][rg-hud]
4. 📊 **配置从 Excel 进，数字沿同一路通到界面。** 游戏加载棋子、星级、增益、关卡和敌方阵容等生成表。项目的 `GameConfig` 把表装配成校验后的定义，缺表和不认识的 ID 可以在启动或过场里拦下来。策划改一列数值，代码从同一份数据判断这条规则，提示文字也能引用表里的数。 [项目配置装配][rg-config] · [导表与数据校验](Skills/revolution-framework/references/playbooks.md)
5. 🔎 **项目知道哪些规则可以自动检查。** RevGame 把业务目录、启动入口、资产边界写进 `.codex/rev-policy.json`。本地可以执行 `python tools/RevPolicy/check.py`，提交检查用 `--staged`，CI 用基线提交核对本次变动。移动 Unity 素材时，资产与它的 `.meta` 一起走，保住 GUID 才能保住已有引用。 [项目约定][rg-agents] · [检查配置][rg-policy] · [提交检查][rg-precommit] · [CI 工作流][rg-ci]

📦 **RevGame 的 `Assets/Revolution` 是框架发布快照。** 项目自己的战斗、棋子、剧情、场景和制作规则在 RevGame 写。发现框架共用加载行为出了问题，就到 Revolution 源仓库修、导出相应版本，再同步回项目验证。这样下一位开发者查 Git 就能找到正式修法和生效版本。 [RevGame 的项目入口][rg-project]

### ⚡ 第一章的革命性 · 架构能跟着仓库交接

🤝 换一个 AI 接着加商店时，它从同一个仓库看到「面板负责什么、规则找谁、退场怎么收、怎么验收」。Skill 告诉它先读同类实现，Hook 帮它回到规则入口，检查器把能自动发现的问题提前指出来。团队可以在 Git 里审查**下一位助手也能读到的规则**，新功能因此能按已有工程继续长出来。

🎯 想象两个会话分别做「结算按钮」和「战斗奖励记录」。一个接 `RevUI` 与数据刷新，另一个接现有服务和配置，最后都能沿真实业务入口测领取和重复领取。一份明确的架构把这两份工作接到一起。大家评审时还能把时间花在「这个奖励好不好玩」上。💰

<a name="unity-automation"></a>

## 🛠️ 从开发者手动操作Unity，到AI自动化操作Unity，彻底解放你的双手

### 🖱️ C# 写好了，Unity 里的工作刚做了一半

🧩 回到「领取奖励」。新脚本写出来以后，要进对的场景或 Prefab（可复用的预制体），找到结算面板，挂上组件，接好按钮、文字、图标和资源引用。改了美术还可能要调导入设置、重做图集或更新资源包。最后等 Unity 编译，点 Play 看功能。关错一个窗口，下次还得从头找按钮躲在哪。😄

📌 这些动作会改变 Unity 保存的数据。脚本存在于磁盘上，引用存在于场景和预制体里，资源导入设置跟着 `.meta`。AI 能通过编辑器提供的入口读到真实对象、接上字段、让 Unity 按原本的规则保存。下次接着做，仓库里也能看到发生了哪些变更。🔍

### ⌨️ RevCLI 把编辑器动作变成命令

🔌 **RevCLI** 是 Revolution 的命令行工具。给它目标工程、动作名和参数，Unity 编辑器中的桥接代码就在主线程执行已注册的动作。工具会交回结果。查询对象能拿到对象标识和字段，改引用能读回实际绑定，长任务则可以拿工单 ID 等最终结果。终端、脚本和 Agent 都能走这条路径。 [RevCLI 使用说明](Revolution.RevCLI/README.md)

| 🎯 你想完成什么 | 🛠️ RevCLI 或 Unity 桥提供的操作 |
| --- | --- |
| 🏗️ 搭场景、放对象、接字段 | `scene.compose` 按 JSON 建出对象树，并可给组件设置字段。对象、变换和组件还能分别查改。保存前可以用 `scene.capture` 看相机画面。 |
| 🧑‍💻 写脚本并等它能挂上去 | `script.create` 生成脚本，等本次编译完成再 `script.attach`。挂完用组件查询读回类型与序列化引用。 |
| 🎨 搭 UI 和 Prefab | `ui.create` 创建控件，`ui.layout` 查看屏幕位置与父节点，`prefab.inspect` 检查 Prefab。还可编辑锚点、创建变体和维护引用。 |
| 🗂️ 处理资源和工程设置 | `asset.find` 找指定类型资产，`asset.importer-set` 调导入设置。图集打包项、项目设置和构建平台也有各自的动作。 |
| 🎬 调材质、动画和场景预览 | 能创建或调整材质、动画 Clip、Animator 控制器，提交光照、导航网格等编辑器任务，按回执检查当前结果。 |
| 📊 做 Excel 导表 | 预览会读取字段和内容，导出可以生成 C# 表类与运行时数据。改数值时可以按项目现有的导表方式只更换数据。 |
| 📦 做 AB（AssetBundle）和发布产物 | 可按平台扫描分包、依赖和映射，打全量或增量包，生成热更清单并自检。 |
| 🧯 查日志、编译、跑 Unity Test Runner | 从 Console 取真实错误，主动重编译并对照工单。长任务可以提交后查询状态和结果。 |
| 🚚 出独立游戏程序 | `ship` 能串起切平台、导表、打 AB 和构建 Player。构建回执会记录哪一步失败、最后有无可用产物。 |
| 🎮 Play 内查状态和点几下 | `runtime start` 后，用 `game gms` 查命令，`game gm` 调 GM，`game call` 调已经注册的 UI 或业务能力。 |

💡 **动作清单要从目标工程读。** `commands.json` 便于离线看手册，`commands --live` 会去问在线 Unity 自己注册了什么。比如项目没装 Gal，或者编译后桥接尚未就绪，对应动作就可能缺席。Agent 先按关键字发现，再按返回的参数契约调用。类似「挂脚本」的请求也要先确定目标对象唯一。 [通用 Unity 自动化](https://yokino337088.github.io/Revolution/自动化工具/RevCLI与RevMCP通用Unity扩展使用说明.html)

### ⚙️ 真正省下来的是什么？

- 📋 **一套配置可以重复用。** 比如三张结算面板都用同一个奖励控件，一次写好目标、组件和要接的引用。后来资源名改了，可以更新这份配置，按同样的方式读回三张面板。谁的按钮还没接上，工单里查得到。
- ⚡ **可在同一编辑帧完成的多项操作，可以一次往返。** `batch.call` 把一组同步动作发给 Unity，最多 64 步，前面查到的对象 ID 可以传给后面的动作。一次查十个对象或接多个相互相关的字段时，就能省下反复启动命令和等待回复的时间。📨
- ⏳ **需要等待的事有顺序。** `pipeline` 可把导入、编译、查错、下一步操作和收尾串起来。比如脚本导入后等 Unity 完成重编译，再挂组件。这样失败时手上有具体步骤，查完当前工单再决定能否继续。
- 🔄 **同一编辑器可以继续接着干。** `connect` 能检查对应工程和 Unity 安装、等待编译、启动常驻服务并核对能力。电脑重启后还用同一入口。长任务的接单、运行、完成可以分开查询，构建正在跑时尤其有用。📦

🧱 `scene.compose` 适合一份 JSON 描述整组新对象。它先校验配置，创建中途失败会撤回这次创建的对象。普通批处理则按步骤返回结果，已经完成的动作按任务需要核对和清理。📌 因此「建一整组摆设」和「顺手查三张已存在的面板」可以用各自适合的入口。 [批处理和工单示例](Revolution.RevCLI/README.md) · [场景装配和重连实测](https://yokino337088.github.io/Revolution/自动化工具/RevCLI全链路开发与重启连接使用说明.html)

### 🧱 一次「把领取奖励接进 Unity」可以这样完成

1. 🎯 **先找到真实对象。** 确认正在操作的 Unity 工程、场景和 Prefab 路径。读结算面板的层级、组件与已有绑定，选好要写回的是场景实例还是可复用的 Prefab。
2. 🧑‍💻 **接代码时先核对编译。** 在编辑模式写完最后一次脚本，刷新资源和脚本导入。调用 `editor recompile`，用 `editor wait` 等到就绪，再读 `editor compilation`，确认诊断对应本次工单且没有编译错误。🧯
3. 🔗 **挂组件、设字段、保存。** 给正确的对象挂脚本，填上按钮和文字引用。读回组件和属性，确认引用到了预期对象，有需要时再保存 Prefab 或场景。
4. 📸 **查配置和效果。** 编辑态可检查 UI 布局与对象状态。看 Play 里的最终界面，用运行时截图捕获 Game 画面。相机预览和运行时 UI 合成各有各的用途。
5. ▶️ **进 Play 做业务验收。** 点真实按钮，才知道玩家能不能点到、金币实际加到哪、重复领取时会发生什么。验收用的状态与报告交给第三章的测试流程。🧪

📍 **动手前先认工程。** Revolution 源仓库里的教学工程叫 `RevolutionFrameWork_Unity`。RevGame 的真实工程在它自己的 `RevGame_Client/UnityProject/RevGame.Unity`。同一台电脑可能开着多个 Unity，工具用绝对路径指向要操作的工程。已打开的编辑器走 live。需要无人值守构建时，可以对关闭的工程使用适用的 batch 动作。 [编辑器 Skill 和本次编译的核对方式](Skills/revolution-unity-editor/SKILL.md)

### 🚀 新手上手 · 从列出场景开始

💻 在 Revolution 仓库根目录打开 PowerShell，安装 **Python 3.10+**，以及 Unity 2022.3 编辑器。本文历史验收使用的是 **Unity 2022.3.15f1c1**。第一次克隆可以用 Unity Hub 打开工程生成本机版本记录，也可以在 `connect` 前加 `--unity` 指定编辑器可执行文件的绝对路径。🔧

```powershell
$revProject = (Resolve-Path './RevolutionFrameWork_Unity').Path
python Revolution.RevCLI/rev.py --project $revProject doctor
python Revolution.RevCLI/rev.py --project $revProject connect
python Revolution.RevCLI/rev.py --project $revProject --mode live commands --live --query scene.
python Revolution.RevCLI/rev.py --project $revProject --mode live scene list
```

🔍 `doctor` 查看本机依赖和桥接状态。`connect` 连到正确的编辑器。最后两条分别查已注册的场景能力和当前打开的场景。想看看某个动作需要什么参数，可以继续用 `commands --live --action scene.compose` 看指定动作的契约。📖 [重连与开机检查](Skills/revolution-unity-editor/references/reconnect.md)

💬 在 Codex 里也可以让 AI 做这套操作。

> 🛠️ 连接 Revolution 的 Unity 教学工程。先列出场景，再查当前选中的物体和组件。给我场景路径和真实查询结果。

### 🎮 RevGame 实践 · 从一张 Excel 到游戏里确实换了台词

📊 **2026-11-06，项目替换了鸦鸦的 36 条战斗台词。** 开发动作落在配置表、字体、AB 和游戏画面四个地方。只看到 Excel 被改了，还无法判断玩家玩起来读到了哪份文件。那次记录从源数据一路核对到 Unity 实际落屏。 [鸦鸦台词导表与 PC 资源包验收][rg-export-report]

1. 📝 **先核对源表。** 改的是 `YayaReactionLine` 的 36 个文本字段。表里其他字段与分类规则继续按原表。用 `excel.plan`、`excel.read`、`excel.export` 查导出计划、读取真实表，再导出。报告记录这次写入了台词数据，生成代码保持原样。
2. 🔤 **让新增文字有可用字形。** 编译通过之后，游戏还需要用到字库。记录里重新生成字库并核对 1749 个字符可用。一个字缺失，可能一切都「运行成功」，但字幕里留下一个小方框。▫️
3. 📦 **沿项目配方生产 PC AB。** 调用项目的构建入口和框架的 AB 工具，检查依赖、映射和构建结果。该次记录对构建输出与 `StreamingAssets/PC` 中 155 个非 `.meta` 文件核对了 SHA-256。
4. 🎮 **从真正的 AB 冷启动进战斗。** 用隔离的 Play 会话进第一章，等棋盘、手牌与过场就绪，再触发三档台词的正式分类入口。对照实际返回的 `lineId` 与表里文本，核对无遮挡。回大厅再进一次，仍读取和显示这份新数据。

📸 这次的交付有源表到游戏画面的证据，还写清了验证的是 Windows Editor 真实 PC AB。对于策划，一次改台词就得到了「游戏显示了哪一行」的答案。对于接手的人，每一段的工单和报告都能复查。 [台词实测画面与完整记录][rg-export-report]

### 📦 RevGame 实践 · 通用工具和项目构建配方一起工作

🧩 **框架处理通用 Unity 操作，项目决定怎样给自己的游戏分包。** RevGame 的 `GameResourceBuild` 把美术资源、图集、场景、材质和配置数据纳入同一套构建规则。图集是否都有明确归属、生产包用了哪些图片、逻辑路径指向哪个包，由项目检查。这样新增关卡资源时，AI 可以运行已有配方。 [RevGame 资源构建源码][rg-resource-build] · [资源动作注册][rg-resource-actions]

1. 🏷️ **先核对资源规则。** 分包、引用或图集归属有改动时，发现并使用项目的 `game.resources.configure`，再核对 `game.resources.validate`。只改已有包里的内容时，先按项目已有分包做验证，再进入构建。
2. 🔨 **为明确的平台构建。** RevCLI 的 `ab build-incremental` 接受显式 BuildTarget。做 Windows Editor 的 PC AB 验收可用 `StandaloneWindows64`，出 Android 产物使用 `Android`。产物与平台一起核对。
3. 🗺️ **检查映射和依赖。** 用同一目标的 `ab check-map` 检查映射和构建产物，确认通过后再 `ab publish-incremental`，把已完成的同平台产物同步到 `StreamingAssets`。
4. 🔍 **看发生了什么。** 新平台、首次构建或缓存异常时，本次可能回退到全量构建。成功回执的 `rebuildReason` 会解释原因。发布时记录实际更新、移除的包，随后在正确的资源模式下验证游戏启动与使用。🎮

📦 这里的「发布增量 AB」是把资源产物同步到项目对应平台目录。云端资源热更还需要自己的清单与上传步骤。知道这两步的边界，测试报告就能写明「这次更新了游戏里读取的 PC AB」，以及验收在哪个环境做的。 [增量 AB 步骤与回执字段](Skills/revolution-unity-editor/references/incremental-ab.md)

### ⚡ 第二章的革命性 · AI 能把功能装进工程，还能读回验证

🛠️ 一次 Unity 工作终于可以连着做完。先查已有对象，拿结果生成脚本和资产配置，等编译，挂载，再读回实际引用。开发者把精力留给玩法、手感和美术判断，Agent 能处理那些原先要逐个打开窗口操作的步骤。过两周再给第四个关卡套同一套资源规则，这份制作方法仍能照着跑。🔁

🤝 **RevCLI** 适合编辑器制作、日常导表、构建与简单 Play 操作。**RevMCP** 把已开放的 Editor 和游戏能力交给 AI 客户端，适合在多步验证里查状态、等几帧、跑断言和留报告。两个入口针对的是同一个工程，制作好以后可以直接进入下一段验收。 [RevCLI 与 RevMCP 怎么选](Revolution.Document/自动化工具/RevCLI与RevMCP怎么选.md)

<a name="ai-testing"></a>

## 🧪 AI自动化测试，并且还能给出测试报告和修改建议，完成开发流程上的闭环

### 🔎 「写完了」之后，游戏里到底发生了什么？

💰 领取按钮亮了，点完也播了音效，玩家钱包却没到账。另一次正常加了钱，连点两下又领了一份。还有一种情况更有迷惑性，奖励确实到账了，回大厅后上一局的刷新仍在跑。光看按钮截图，很难把这三件事都查清楚。📸

🧪 **自动验收要把「预期」和「实际」放在一起。** 先记录余额与领取标记，通过真实操作领取，再查询余额和记录。接着试重复领取、退出重进、加载中取消等与功能相关的路径。AI 从结果继续决定下一步检查什么，发现偏差时还能沿当前源码找原因。🔍

### 🧰 RevMCP、RevGM 和业务接口分别做什么？

🔌 **MCP** 是 AI 客户端连接工具的协议，**RevMCP** 是 Revolution 提供的服务端。AI 通过它发现并使用当前工程开放的 Editor、运行时 UI、GM 和业务能力。**RevGM** 是游戏里的命令系统，负责登记命令、解析参数、调用处理函数并返回结果。项目提供的查询与动作，则把真正的业务状态交出来。🎮

| 🧩 角色 | 🛠️ 做什么 | 💰 测领取奖励时的用途 |
| --- | --- | --- |
| 🤖 Coding Agent | 理解需求、看源码、组织用例、解读结果，按授权修改和复测 | 找出首次领、重复领和退出重进的预期，追踪具体发奖入口。 |
| 🔌 RevMCP | 发现当前实例能力，执行调用或测试计划，保存回执和证据 | 调 UI、GM、状态查询，把每一步的输入和实际响应留好。 |
| 🧰 RevGM | 用命令名和参数调用项目登记的处理函数 | 查询本局阶段，准备合法的测试局面，触发玩家共用的业务入口。 |
| 📏 运行时业务接口 | 用 `RevRuntimeAutomation.Register` 登记结构化查询、动作和复位 | 把余额、发奖记录和面板状态作为可精确比对的数据返回。 |
| 🖱️ 玩家输入入口 | 从真实控件或项目输入适配器发送事件 | 点击「领取」，让遮挡、禁用、阶段校验和发奖流程都实际生效。 |

🔗 同一轮测试可以把这些入口放在一起。AI 用 GM 准备一个奖励可领的局面，点击真实面板，再查业务状态。读不到的字段，可以在开发授权内补一个最小的只读查询，复用项目已有服务和所有者清理方式。 [自动化接入与注册](Skills/revolution-framework/references/automation-integration.md)

```mermaid
flowchart TD
    user["🧑 玩法与验收要求"] --> agent["🤖 AI 读规则和当前源码"]
    agent --> mcp["🔌 RevMCP 发现目标工程能力"]
    mcp --> ui["🖱️ 玩家 UI 或项目输入"]
    mcp --> gm["🧰 游戏实际注册的 GM"]
    mcp --> query["📏 只读状态查询"]
    ui --> business["🎮 同一套游戏业务"]
    gm --> business
    business --> query
    query --> check["✅ 对照预期，保存报告"]
    check --> fix["🔧 有偏差时定位、修改、重编和复测"]
```

### 🔍 AI 怎样拿到游戏当前的 GM？

🏁 项目启动或进入对应业务阶段时，用 `RevGM.Register` 登记命令。每条命令有完整名称、说明和参数契约，处理函数调用项目自己的 Service、Logic 或流程控制者。RevMCP 读取 `RevGM.Commands` 等运行时注册信息，AI 因此能查到**这个实例、这个阶段实际登记的命令**。📋 [GM 公开门面](RevolutionFrameWork_Unity/Assets/Revolution/Runtime/RevGMCommand/Facade/RevGM.cs) · [运行时能力注册](RevolutionFrameWork_Unity/Assets/Revolution/Runtime/RevAutomation/Facade/RevRuntimeAutomation.cs)

1. 🎯 **绑定到工程。** 使用 Revolution Codex 插件时，先 `rev_bind` 指定 Unity 工程绝对路径。RevGame 的目标就是它自己的 `RevGame_Client/UnityProject/RevGame.Unity`。
2. 🔍 **发现能力。** 进入所需的 Play 阶段后调用 `rev_discover`，可传 `target="gm"`，再用 `query` 找相关命令。编辑器制作能力用 `target="editor"`，业务和 UI 用 `target="game"`。
3. 🎯 **按真实名字调用。** `rev_call` 的 `action` 填发现到的完整 GM 名。比如教学场景的 `自动化演示/增加` 接受数量参数 `arg0`。项目的命令按实时返回的参数来传。
4. 🔁 **阶段或实例变了就重新查。** 切场景、退出重进、脚本重载后，命令和对象 ID 都可能变化。AI 从新目录和状态继续判断，避免把上一局的对象拿到下一局使用。

🧰 RevGame 已在开发态登记 `RevGame/快照`、`RevGame/打开选关`、`RevGame/进入战斗`、`RevGame/开始战斗` 等命令。进入战斗会走 `GameFlow`，开战会走 `BattleLogic`。同一个游戏可以提供很多受控测试按钮，具体哪几条适合当前用例，由 AI 结合目录、业务前置和源码来选。 [RevGame 的真实命令注册][rg-gm]

🖥️ 编辑器 Play 和支持运行时桥的独立测试 Player 可以共用这套注册方式。开发版 Player 用 `-revAutomation` 开启本地服务，RevMCP 指向该实例的 `runtime.json`。普通发布默认关闭自动化桥，项目把测试命令限定在允许的开发环境。开发者还能在 **Revolution.Tools → AI → RevMCP 控制台** 查看活动日志、参数、结果和工单。📋 [RevMCP 使用说明](Revolution.Document/自动化工具/RevMCP使用说明.md) · [独立 Player 测试](Revolution.Document/自动化工具/独立Player构建与性能自动化.md)

### 🖱️ 「模拟玩家真实输入」怎样落地？

🎮 框架的 `ui.dump` 查询当前 Canvas 界面的控件。`ui.click` 计算控件中心，让 Unity 的 **EventSystem** 做命中检查，然后发出按下、松开和点击事件。按钮被禁用、中心被遮住或没有接收点击的对象，调用会失败。受支持的 UGUI 或 TextMeshPro 输入框还可以用 `ui.input` 填文字。 [框架 UI 输入实现](RevolutionFrameWork_Unity/Assets/Revolution/Runtime/RevAutomation/Implementation/RevRuntimeTools.cs)

♟️ RevGame 的棋盘有自己的 `GamePointerInput`。它从屏幕坐标走 EventSystem 射线，确认最上层目标，把按下和后续松开连起来，落子仍经过游戏已有的阶段与合法性判断。这样「手牌没选」「棋盘格被占」「过场还在」都能在真正的操作链上表现出来。 [RevGame 玩家指针输入][rg-pointer]

📖 书页拖动需要持续移动和松手，RevGame 又把自己的拖页事件链开放为 `memories.drag`。测试可以按住书页边缘，移动一点后松手，验证它回弹，再拖过阈值看是否翻页。框架提供通用点击，项目把自己的手势与业务输入适配成可发现的能力。🖐️ [RevGame 收藏书输入与状态接口][rg-memory-automation]

### 📏 断言是什么，为什么需要它？

✅ 断言就是一句写得很明确的检查。比如「余额等于 100」「棋子总数增加 1」「返回大厅后本局没有活动计时器」。条件写清楚，同样的输入就可以在修改前后重复比对。一个请求返回 `success=true` 后，下一步继续看它承诺的业务后置结果。🔍

| 🧪 操作 | 📏 可以核对的结果 |
| --- | --- |
| 💰 点一次领取奖励 | 余额增加配置里的数量，领取标记已写入，奖励记录增加一条。 |
| 🚫 再点一次领取 | 返回重复领取的拒绝结果，余额与奖励记录保持上一步的值。 |
| ♟️ 手牌落到空格 | 合法落点出现对应棋子，可用手牌或额度扣一次，占格和界面一致。 |
| 🚧 落到被占的格子 | 操作被拒绝，手牌、额度、占格与操作前一致。 |
| 🚪 返回大厅后再开一局 | 本局规则重新初始化，旧事件、输入状态和临时资源已经按所属生命周期收尾。 |

🧩 `rev_run` 接收多步计划，`expect` 写精确预期，`until` 在有限期限内轮询明确声明只读的查询，`finally` 放收尾。比如「开始进入战斗」刚返回时，资源可能仍在加载，要等 `IsTransitioning=false`，再查屏幕和棋盘就绪。⏳ [计划、等待与断言](Skills/revolution-ai-automation/references/plans.md)

### ✅ 跑通一个小 Demo，再换成自己的玩法

🔢 Revolution 自带的 `RevAutomationDemo` 用按钮和 GM 操作同一个计数。完整步骤是 **归零 → 找到按钮并点击 → 读到 1 → GM 加 2 → 读到 3 → 截图、查日志 → 最后归零**。只要把「计数」换成自己游戏能查询的真实状态，就能理解更大的测试怎么组织。 [示例场景](RevolutionFrameWork_Unity/Assets/Revolution.Demo/RevAutomation.Demo/RevAutomationDemo.unity) · [完整计划](Revolution.RevMCP/examples/ui-gm.plan.json)

💻 在已连接且处于编辑模式的教学工程上，可以从 Revolution 仓库根目录用终端复跑这份计划。命令行 `run` 默认直接返回 JSON，MCP 的 `rev_run` 默认返回实际步骤、断言和清理结果。明确要求文件报告时，在计划设置 `report: true` 或 `reportDirectory`，再从 `evidencePath` 领取 HTML；下面的原始计划不默认导出报告。

```powershell
$revProject = (Resolve-Path './RevolutionFrameWork_Unity').Path
$revDemo = 'Assets/Revolution.Demo/RevAutomation.Demo/RevAutomationDemo.unity'
python Revolution.RevCLI/rev.py --project $revProject --mode live editor play --scene $revDemo
try
{
    python Revolution.RevMCP/rev_mcp.py --project $revProject run Revolution.RevMCP/examples/ui-gm.plan.json
}
finally
{
    python Revolution.RevCLI/rev.py --project $revProject --mode live editor stop
}
```

🤖 使用 Codex 插件时，可以直接给助手这个请求。

> 🧪 打开 RevAutomationDemo 并进 Play。发现当前按钮和 GM，执行仓库的 UI + GM 测试计划。点击后断言 1，GM 加 2 后断言 3，截图并检查错误。最后归零，退出本次启动的 Play，给我报告和清理结果。

📸 仓库保留了 **2026-10-22** 在 Unity Editor 与独立 Windows 开发版 Player 跑这条链的记录。计数为 3 的截图和最后归零的回执都在报告里。 [历史验证记录](Revolution.Document/自动化工具/验证记录/2026-10-22-RevMCP.md)

### ♟️ RevGame 实践 · AI 真正在第一章里选牌、落子和开战

🎮 **2026-10-23 的一份记录，测试方式是边读棋盘边决定下一步。** AI 查询敌我位置、血量、手牌和合法落点，再通过指针入口操作。报告记下了 11 个回合的胜利、61 次成功落子，以及两次被拒绝的操作，最后领取章节奖励并进入第二章准备。每次落子都回读额度与棋子数。 [第一章 AI 实时决策游玩记录][rg-play-report]

1. 🔍 **先看局面。** 哪张牌在手里、哪些点合法、敌人站哪、有多少血，都由当前运行的游戏查询。AI 再决定先下哪张牌、往哪放。
2. 🖱️ **按玩家路径操作。** 选手牌、点格子、按开始战斗，走真实输入入口。报告中有一次点到了已有己方棋子的格子，状态检查识别了这次落子失败。
3. 📏 **每步看实际后置。** 发送点击之后，额度和己方棋子数要符合预期。进入战斗和结算也等真实状态变化，下一步据此继续。
4. 🧾 **把本次范围写明白。** 记录来自当时的第一章版本，仅在通关后留了一张画面。战斗规则和输入结果有记录，完整的过程视觉与帧率需要相应采样再验收。📸

### 📖 RevGame 实践 · 六章收藏书怎样验到「退出再进仍然正确」

📅 **2026-11-16 的鸦鸦点滴报告**记录了 Windows Editor Play、1920×1080 和真实 PC AB。RevMCP 执行了 **191 步与 5 步清理**，跨三个 Play 会话检查六章解锁、已阅、提醒、拖页和资源引用。为缩短六次战斗，测试使用战术布阵与隔离的最后一击，随后走实际胜负结算和章节收尾。 [收藏书完整测试报告][rg-memory-report]

| 📖 测什么 | 🖐️ 做了什么 | ✅ 读到了什么结果 |
| --- | --- | --- |
| 🔒 未解锁时访问 | 新存档请求第一、二章，检查反馈和资源 | 对应提示出现，六章插画引用维持零。 |
| 🏆 解锁来自正式通关 | 逐章经过最后一击、胜负结算、章节收尾 | 六章通关记录依次变化，Boss 退场预览保持原通关进度。 |
| 🔴 红点和未阅提醒 | 故意保留第六章未阅，退出 Play 后重新启动 | 未阅状态和提醒保留，打开时直达第六章。 |
| 🖐️ 翻页和边界 | 点上一页、下一页，拖动 0.20 后松手，再拖过翻页阈值 | 小幅拖动回弹，越过阈值后翻到目标页，首页和末页的边界按钮禁用。 |
| 💾 已阅持久化 | 六章读完后再退出重进 | 已阅保留，红点和对应提醒收起。 |
| 🧹 合书资源回收 | 等合书动画结束，再查六章资源引用 | 引用回到零，三次 Play 会话新增运行错误均为零。 |

🎞️ 书页卷曲、纸背和阴影怎么动，报告里有真实拖曳 GIF。进度和引用数值则由状态查询核对。一个功能里，按钮、动画、业务数据、存档与回收各有对应的证据，接手的人可以顺着同一用例复跑。 [拖页与状态接线][rg-memory-automation] · [报告及实拍动图][rg-memory-report]

<a name="android-testing"></a>

### 安卓真机 · 手机测试 App 怎样连电脑，让 AI 测真正的游戏包？

**不是把 Editor 截图放到手机上，也不是替手机点几个坐标。** 安卓测试台是一款独立的原生 App；真正被测的，是你自己构建并安装到手机上的 Unity 测试游戏。电脑 Agent 经已配对的连接操作游戏登记的 UI、GM 和业务能力，再读取那个 Player 的结果。

```text
电脑 Agent → RevMCP → 电脑接线器（HTTPS，默认端口 18767）
                              ↑ 手机主动连接，沿此连接收指令、回结果
                         安卓测试台 App
                              ↕ 游戏回环 HTTP（127.0.0.1）
                         真实 Unity 测试 Player → UI / RevGM / 业务查询
```

| 哪一端装什么 | 它负责什么 | 不要混淆什么 |
| --- | --- | --- |
| 手机：Revolution 安卓测试台 App | 选择测试游戏、配对电脑、启动游戏、转发工单与回执；可用悬浮窗查看采样和 Agent 操作记录。 | **测试台 APK 不等于游戏 APK**，手机要分别安装。 |
| 手机：你自己的 Unity 测试包 | 带框架运行时桥，执行当前版本登记的动作，返回游戏状态和采样。 | 任意正式游戏不会因为装了测试台就能被测；必须由自己的测试构建接入。 |
| 电脑：接线器 + RevMCP | HTTPS 接收手机连接，核对运行身份，为 Agent 发布本机 `runtime.json` 端点，发现并执行能力。 | IP 与端口负责接线；端点包含本轮凭据，不是可以上传到 Git 的公共配置。 |

**第一次上手，让 AI 处理电脑侧，手机只做选择与配对。** 在[安装好框架和工具](#getting-started)后，可以直接提出：

> 给我的 Unity 工程准备安卓自动化测试包，沿项目自己的 Android 资源和构建流程，不动正式存档。启动安卓测试台的电脑服务，给我实际 IP、端口和配对提示。手机连接后核对包名和 Build ID，绑定该端点，发现游戏能力；先测正常按钮和拒绝路径，再采一轮前台性能，最后恢复测试状态。需要报告时保存到本项目已有的测试文档目录。

手机上的步骤：

1. 安装[安卓测试台 APK](https://github.com/Yokino337088/Revolution/raw/refs/heads/main/Revolution.Android/Android_APP/dist/Revolution-Android-Test-Companion.apk)，支持 Android 8.0+；再安装自己的游戏测试 APK。
2. 手机和电脑在同一局域网。电脑运行 `Revolution.Android/Android_APP/start-test-service.cmd`，或用下面安装章节的 Python 命令起服务。手机在「局域网 HTTPS」填**电脑窗口实际显示的 IP 与端口**，不是 `127.0.0.1`。
3. 点「连接电脑」，核对证书指纹，输入电脑当前显示的八位配对码，确认授权。点「启动测试游戏」；已运行的旧游戏先正常退出，让冷启动读取本轮参数。
4. 电脑核对包名、Android 平台、启动号、进程与 Build ID，随后打印私有端点路径。将 Unity 工程路径与这个端点交给 Agent；插件用 `rev_bind` 的 `runtimeEndpoint`，独立 RevMCP 用 `--runtime-endpoint`。`target=editor` 仍到电脑编辑器，`game`/`gm` 到手机。
5. 游戏保持前台。测试计划通过真实动作造局、只读查询核对、`expect` 断言、`finally` 收尾。局域网接线不用 USB 调试；网络受限时，另选[USB/ADB 方案](Revolution.Android/README.md)，两种路线不要混配。

**接入条件要讲明白。** 游戏包必须带 `DEVELOPMENT_BUILD` 或 `REV_AUTOMATION`，保留 Android 启动 Intent，并有 `INTERNET` 权限。RevCLI `build player --automation` 会为该测试构建准备权限，性能采样可加 `--frame-timing`。正式发布默认不开放运行时测试桥；项目测试动作也应限制在开发/测试环境。测试台不是绕过游戏权限的通用控制器。 [构建与验包要求](Revolution.Android/README.md) · [完整接线说明](Revolution.Android/Android_APP/README.md)

#### RevGame 实践：不只测满盘，还按真实手牌跑六章

**2026-11-28，荣耀 DIO-AN00 上的 RevGame 测试包 `ffdd5c87`**请求 60 FPS，走选关、真实手牌落子、留子、交火和 Boss 回合。六章得到 **60 个有效采样窗口、24,096 帧**，六个 Boss 自然施法，失焦帧和运行错误均为零。GM 攻防与攻速协助只放在采样窗外；两个跨回合窗口被剔除并补采。 [设备、版本与实测复盘][rg-android-normal]

这轮最有价值的不是一串「通过」：**第四章 Boss 为 48.43 FPS，整帧 P95 为 35.33 ms。** P95 表示约 95% 的帧间隔在这个值以内；平均帧率看着接近目标，慢的几帧仍可能影响手感。用同一批数据按「平均至少 45 FPS、P95 严格小于 40 ms」重判，硬线是 **56/60**，不是全过。报告公开改过的验收口径与未达标窗口，没有靠换标准宣称产生了优化收益。

随后用固定 81 棋的背景 **开 → 停绘 → 恢复**对照，第四章 GPU 帧时 P95 是 **32.50 → 13.27 → 30.80 ms**，把背景绘制定位出来。那是固定负载下的 GPU 诊断，**不是普通局整帧成绩，也不是新版已经验收通过**；诊断轮的帧率请求与普通局不同。新的代码和 APK 必须按自己的 Build ID 再测。 [逐回合数据与定位][rg-android-normal]

你也可以阅读框架随附的[RevGame 第四章 81 棋计划](Revolution.Android/examples/revgame-perf.json)：它核对 Android 与隔离会话，准备 81 棋，预热 5 秒、采样 120 秒，检查前后棋数、失焦和错误，最后回大厅并检查 Logic 与棋子资源引用归零。**这是可复跑计划，不是用计划文件替代本次实测。** 新手学的是「同一负载怎么准备、结果怎么判、退出怎么收」；自己的游戏需要注册自己的业务入口。

电脑和手机都可开始采样。测试台悬浮窗能发起 30 秒窗口；Agent 也可组织正常操作、失败和重入测试，并取 FPS、P95/P99、长帧、PSS（进程内存分摊值）、电池温度和热状态。GPU 数据依赖设备、驱动和 Frame Timing Stats，有效样本缺失时明确保留无效标记，不拿 CPU 或 Editor 统计代替。通用采样计划只测当前前台场景，不自动替任何游戏宣布性能达标。 [通用 Android 采样计划](Revolution.Android/Android_APP/examples/android-performance.json)

### 🧾 测完交什么，发现 Bug 又怎么给修改建议？

📄 **平时直接在对话看测试结果。** RevMCP 默认返回实际步骤、断言和清理结果。编辑器优先走内存通道，确需临时工单时在系统临时目录或项目忽略目录使用，领取结果后立即彻底删除。工具目录 `Revolution.RevMCP/results/` 已停用。

📝 **需要文件版报告时，请明确告诉 AI。** 例如「测完请出一份自动化测试报告，保存到 `文档/自动化测试报告/登录验收`」。有指定路径就用该项目内的路径。只要求出报告时，AI 从绑定工程查找项目已有的文档目录和测试报告子目录，找不到会说明。RevMCP 中 `plan.report: true` 请求报告，`plan.reportDirectory` 可直接指定目录，生成后的 HTML 路径见 `evidencePath`。

📸 报告记录环境、前置、输入、预期、实测、首个失败、清理和复测。视觉验收可附必要的截图或 GIF，读者可据此核对覆盖和待复测项。 [报告和证据说明](Skills/revolution-ai-automation/references/report.md)

| 🔁 闭环步骤 | 🛠️ AI 具体做什么 | 📌 给开发者留下什么 |
| --- | --- | --- |
| 🎯 明确用例 | 从需求列正常、拒绝、取消与重入等相关路径 | 可重跑的条件、输入和精确预期。 |
| ▶️ 执行并取证 | 调实际输入和业务接口，查询状态、截图、查新增错误 | 首次失败发生在哪一步，实际是什么值。 |
| 🔎 追到源码 | 沿按钮、Logic、Service、资源或资产引用查原因 | 文件位置、触发条件、根因依据和建议改法。 |
| 🔧 按任务授权修复 | 做证据支持的改动，处理相关引用和失败出口 | 可审查的代码 diff 与修复说明。 |
| 🧯 重编并复测 | 在目标编辑器确认本次完整编译，再按原条件跑失败用例和相关回归 | 修前修后的同一组断言、画面和清理结果。 |

### 🩷 RevGame 实践 · 粉屏缺陷怎样回到框架里修

🧯 **2026-11-09 的序章背景粉屏**有一份带修前修后证据的记录。当时在 Windows Editor，活动构建目标是 Android，渲染用 D3D11，项目开启真实 AB。旧加载逻辑按平台宏选了 Android 包，背景 Shader 无法适配当前编辑器渲染。界面中的立绘和按钮仍显示，问题集中在背景链路。 [粉屏根因与修复记录][rg-pink-report]

🔍 排查时记录了实际包来源、材质、纹理绑定和画面。修法回到 Revolution 源仓库，让 Editor 优先使用 PC 主包，再同步到 RevGame。保持原来的 Android 构建目标与真实 AB 条件，复测序章冷加载，记录里背景纹理绑定从 `false` 变为 `true`，截图亮粉占比从 72.42% 变为 0.00%。这组数字对应那两张现场图，验证范围是 Windows Editor。📸 [同条件的修复前后证据][rg-pink-report]

🔁 这条路线让「发现一个画面不对」最终落实为可审查的框架修复和项目回归。下一次排查类似现象，可以先查平台、主包和 Shader 的实际状态，再按同条件验证改动。旧报告的条件和边界也保留在那里，之后还能继续补目标设备的检查。🧩

### ⚡ 第三章的革命性 · 开发结果能被追问、复现和验证

🤝 你提出「把这个功能做好」时，AI 能接着去操作、查询和检查。它知道点击发到了哪里，也能读取规则实际做了什么。测试失败可追到实际输入、响应、画面和源码位置，修完有原断言的复跑结果。开发者因此可以审查**这次功能在什么条件下成立**，再决定是否接受。✅

💬 一条完整的任务可以这样提。

> 🎮 按 Revolution 和 RevGame 当前规则做这个功能。查公开入口和同类实现，完成必要的代码和 Unity 接线。🧪 用玩家入口验证正常操作、相关拒绝和退出重进。请出一份带必要截图的 HTML 测试报告，保存到 `RevGame_Client/文档/AI自动化测试报告/本次功能`。🔧 发现问题就定位源码、按本任务授权修复，重新完整编译并复跑原失败用例与相关回归，最后检查清理。

📚 本文早期业务源码与历史报告链接固定在已提交版本 `71c55916`；第一章游玩和收藏书报告在较新的主干中已移除，保留历史提交链接才能读到原记录。项目介绍与新手导读固定在 `31dc6daa`，域退出计划固定在 `6e5f7bbb`；安卓案例按正文标明的 `ffdd5c87` 与设备解读，不把旧测试包的结果算到新包上。阅读时对照「源码怎样接」和「当时在哪个环境跑过」，自己的项目仍沿实际版本、平台和注册表验收。 [功能完整性与缺陷闭环](Skills/revolution-ai-automation/references/defect-closure.md)

<a name="gal"></a>

## 🎮 旮旯给木（Revolution.Gal）· 从台词、分支到游戏里的真实播放

☔ 玩家在雨夜遇见一间小店，你想让他选「进去避雨」或「继续赶路」。进去以后还要记住借没借伞，下次见面换一句对白。**Revolution.Gal** 把对白💬、选项🔀、变量🧮、舞台🎭和结局🏁放在可编辑的剧情里，沿 Revolution 已有的 UI、异步、资源和生命周期接入游戏。

### 📝 在 Unity 工作台里把故事连起来

1. 🪟 打开 **Revolution.Tools → Gal → 剧情工作台**。可以新建 `RevGalStory`，也可以用「快速创建并试读示例」得到一份能走两条路线的故事。这里的 SO（ScriptableObject）就是 Unity 能保存、检查和引用的一份配置资产。
2. 🔗 用节点写对白、旁白和选项，拖端口连下一步。自动分支可以按变量条件选路线，选项还能控制什么时候出现、什么时候能点。比如借过伞才会出现「把伞还给她」。
3. 🔍 按 ID、角色或正文查找节点。问题列表能跳回出错处，在工作台从起点或指定节点试读，看看变量与选项怎么变。故事越长，稳定 ID 越有价值，存档和翻译都靠它找回对应内容。
4. 🧪 把重要路线写成用例。选 A 到哪个结局，选 B 会加哪个变量，被条件挡住的选项能否正确拒绝，都可以用 `gal story.test` 验证。进游戏后再检查真实界面、媒体和输入表现。

🧠 **文本内容和控制关系一起保存。** AI 改「开场之后那句话」时，先用 `gal node.find` 查节点和入边，确认当前故事位置。几处相关改动可以用一次 `gal node.patch` 预检和保存，通过内容 hash 检查确认查询后资产没有又被别人改过。这样长故事也能用具体节点和路线交流。 [剧情数据与节点编辑](Skills/revolution-gal/references/story-model.md) · [自然语言与 RevCLI](Skills/revolution-gal/references/revcli.md)

### 🎨 一套剧情，可以怎样显示？

| 🎯 你要的接法 | 🛠️ 使用方式 |
| --- | --- |
| 📖 开箱可用的视觉小说界面 | 工作台生成默认 UGUI 面板，游戏中用 `RevGal.OpenAsync` 打开。自带打字机、快显、自动播放、跳过已读、选项、回看、回退和快速存读档。 |
| 🖌️ 贴合游戏美术的默认面板 | 共用主题资产设置字体、图集、颜色、按钮和对白框。面板设计器可改尺寸、位置和图片，`gal ui.layout-set` 可按控件名批量调整。 |
| 🎮 接已有的 RevUI、UI Toolkit 或自有界面 | 用 `RevGalPlayback.Create` 或 `RevGalPlayback.LoadAsync` 获取 `RevGalSession`。界面订阅会话帧，把玩家的前进和选项意图提交给同一个会话。 |
| 📋 只制作剧情数据，交给已有叙事系统 | 用工作台「接入检查」核对变量、信号和媒体，或导出 JSON。运行时也可以从已持有的故事定义创建会话。 |

🎭 舞台支持一个背景、左中右三位立绘、持续 BGM、节点语音和音效。「章节 / 小节背景」可以让一组剧情共享舞台，小节继承章节后覆盖个别设置。背景材质可以携带 Shader 和参数，例如做流动星空或魔法小屋。章节设置、节点覆盖和主题最终随实际资源加载验证。✨ [章节方案与面板设计](Skills/revolution-gal/references/stages-and-layout.md)

💾 会话负责节点、变量、舞台和历史，存档携带剧情 ID 与修订号，已读、结局和插画解锁也能记录。宿主可以提供自己的存储。剧情遇到「发道具」或「切场景」信号时，由宿主完成业务，再通知会话前进。接自有界面时，关窗、换故事和流程取消都有明确的会话与媒体释放者。🧹 [自定义宿主](Skills/revolution-gal/references/custom-host.md) · [运行时与默认面板说明](RevolutionFrameWork_Unity/Assets/Revolution.Gal/README.md)

### 🏡 RevGame 已经怎样使用 Gal？

🎮 RevGame 当前提交中，大厅的 `HomePanel.CottageStory` 读取六章通关进度，在符合条件时开放续篇入口，使用逻辑路径 `Gal/Stories/yaya_days_together`。点击后调用同一个 `GameFlow.OpenGalAsync`，沿现有流程打开 Gal。隔离测试可以关闭默认剧情存储，让本轮用例有自己的状态。 [大厅剧情入口][rg-gal-home]

🚦 `GameFlow.Gal` 在加载开始就把 Gal 加进玩法门禁。加载中切流程会取消原请求，打开成功后记录自己持有的会话，关闭时清理所属的面板或待完成请求。项目还登记 `game.gal.open`、`game.gal.state`、`game.gal.close`，自动化可以读到等待、播放、阻挡和错误状态。🔎 [Gal 与项目流程接线][rg-gal-flow]

📦 构建时，`GameGalResourceBuild` 检查故事结构，给剧情、默认 UI、材质和语音安排包归属。它通过 `RevGalHostContract.InspectMedia` 收集写在剧情里的逻辑媒体路径，把依赖交给现有资源检查。一个章节在编辑器里选好了背景，项目打包时也能继续追到那份媒体。🗺️ [Gal 的项目资源构建][rg-gal-build]

📖 这让剧情作者可以在工作台写和试读，AI 可以按节点编辑、跑路线，程序沿现有 GameFlow 接入，资源仍按项目同一套 AB 规则交付。故事、界面和游戏业务各自有入口，最后能在同一个游戏流程里协作。🤝 [Gal 快速开始与路线测试](Skills/revolution-gal/references/quickstart-and-tests.md)

<a name="modules"></a>

<a name="facade-coverage"></a>

## 🧩 通用能力矩阵：从启动到退出，不只交一套分层接口

**Revolution 覆盖的是游戏客户端反复要用的基础设施：装配 → 加载 → 交互与演出 → 规则编排 → 保存 → 退场与诊断。** 下表列出 21 类常见需求，公开入口、使用合同和 RevGame 落点都能查。UI、资源、音频、配置、池和场景并非互不相干的孤岛：它们沿同一套加载入口、业务寿命和失败反馈协作，AI 制作与测试也使用这些真实入口。

| 常见通用需求 | Revolution 的入口与合同 | 在 RevGame 里怎么看 |
| --- | --- | --- |
| 初始化游戏 | `RevInitialize` 在组合根装配资源策略，其余模块沿框架生命周期启动。 [使用说明](Revolution.Document/一键初始化/一键初始化说明.html) | [GameBootstrap][rg-bootstrap] 初始化一次，再登记自己的流程、图集、配置和诊断。 |
| 启动依赖与失败补偿 | `RevStartupPlan` 声明步骤/依赖，执行前检查缺失与循环，失败逆序尝试本轮补偿。 [合同](Skills/revolution-framework/references/automatic-delivery.md) | 从真实启动代码查哪些服务和表要先到位；需要声明式启动时复用这项能力，不照搬游戏依赖。 |
| 游戏阶段与敌人状态 | `RevLightFSM`、`RevLightStackFSM`、`RevHeavyFSM` 按线性、返回式或复杂状态需求选。 [使用说明](Revolution.Document/状态机/状态机使用说明.md) | [GameFlow][rg-flow] 管屏幕，敌人/Boss 的状态属于游戏规则。 |
| 一段玩法的生命周期 | `RevScope`、`RevLogic` 管域与局内单元，按归属收尾并给关域反馈。 [使用说明](Revolution.Document/作用域系统/作用域系统使用说明.md) | [BattleLogic][rg-battle-logic] 随战斗域起停，回大厅核对旧工作归零。 |
| 场景与首屏交接 | `RevScene` 管加载、进度和反馈，场景交接入口按项目声明的预热、就绪与提交编排。 [使用说明](Revolution.Document/场景系统/场景系统使用说明.md) | [跨场景交接][rg-flow-scenes] 等场景、资源与画面就绪，不把加载返回当开战条件。 |
| UI、返回与控件动效 | `RevUI`/`RevUIPanel` 管层级、遮罩、返回、绑定、刷新与复用；`RevUIAnim` 自带动效。 [使用说明](Revolution.Document/UI系统/UI系统使用说明.md) | 大厅、HUD、奖励、剧情与设置沿同一生命周期；[HUD][rg-hud] 显示与业务分开。 |
| 资源加载与引用归还 | `RevResManager` 用逻辑路径、句柄、分组与引用配对，支持编辑器直读和 AB 后端。 [使用说明](Revolution.Document/资源加载系统/资源加载系统使用说明.md) | 图集、预载与媒体按实际模式加载，各使用者归还自己取得的引用。 |
| 分包、映射与资源发布 | RevAB 工具检查包归属、依赖、映射与快照，RevCLI 构建/发布增量产物。 [资源合同](Skills/revolution-framework/references/resource-and-ab.md) | [GameResourceBuild][rg-resource-build] 维护同平台资源配方，真实 AB 验收核对字节和映射。 |
| 延时、重复与倒计时 | `RevTimer` 提供时间域、句柄和 owner 清理，不让业务散落不可追踪的计时器。 [使用说明](Revolution.Document/计时器系统/计时器系统使用说明.md) | HUD 的刷新、玩法节拍和临时工作按自己的寿命停止。 |
| 异步等待、组合与取消 | `RevTask` 作为业务异步基建，跨帧提交仍须核对原请求身份。 [API 与纪律](Skills/revolution-framework/references/modules-core.md) | 加载、开 Gal 与等待资源复用这一条异步线，退场处理迟到结果。 |
| 纯 C# 对象的帧驱动 | `RevMono` 统一帧回调与旧协程桥接，回调登记所属 owner。 [使用说明](Revolution.Document/公共Mono模块/公共Mono模块使用说明.md) | 业务对象无需各建隐藏 Mono 宿主，按对象或域释放。 |
| 跨模块通知 | `RevEvent` 登记、派发、按 owner 移除；同名事件维持一种签名。 [使用说明](Revolution.Document/事件系统/事件系统使用说明.md) | 命中、死亡、阶段切换通知相关显示，监听者归属可追。 |
| 共享服务与实例隔离 | 默认 `RevServices` 注册/获取/注销；确需并行实例才用 `RevServiceLocator` 的独立容器/作用域。 [使用说明](Revolution.Document/服务定位器/服务定位器使用说明.md) | 战斗、音量、图集与进度从启动装配点查来源，注销按创建责任处置。 |
| 高频对象复用 | `RevPool` 管 GameObject，`RevRefPool` 管纯 C# 对象，取用与回池按契约配对。 [使用说明](Revolution.Document/对象池/对象池使用说明.md) | 棋子、弹道、飘字和特效回池，不让旧回调污染下一次使用。 |
| 键鼠、手柄、触屏与门禁 | `RevInput` 提供动作、改键、屏蔽和手势，业务走事件入口。 [使用说明](Revolution.Document/输入系统/输入系统使用说明.md) | 游戏指针与拖页适配自己的玩家链；过场/弹窗不能越权落子。 |
| BGM、音效与分类音量 | `RevSound` 提供 BGM、2D/3D 音效与音量控制，媒体生命周期按宿主管理。 [使用说明](Revolution.Document/音效系统/音效系统使用说明.md) | 章节音乐与玩家音量设置复用对应服务和加载合同。 |
| 多步演出与取消收尾 | `RevSequence` 组织顺序、等待、并行及收尾，不要求另引一套序列框架。 [使用说明](Revolution.Document/动作序列/动作序列使用说明.md) | Boss 入退场与剧情演出结束或取消时归还显示和资源。 |
| 配置生产与强类型读取 | 自带 Excel 导表工具生成代码/数据，`RevDataTableManager` 读取；业务校验由项目声明。 [使用说明](Revolution.Document/导表工具/导表工具使用说明.md) | 棋子、章节、奖励与台词由[GameConfig][rg-config] 校验装配，[台词案例][rg-export-report]追到真实包与画面。 |
| 本机保存与检查点 | `RevFileSave` 处理文件槽、备份与读回校验，`RevSaveCheckpoint` 合并脏数据提交；编码/迁移由项目决定。 [合同](Skills/revolution-framework/references/automatic-delivery.md) | 参考项目的隔离存档与退出重进要求；不同存储后端仍按平台适配。 |
| 日志、GM 与业务自动验收 | `RevLog` 统一日志，`RevGM` 提供受控命令，`RevRuntimeAutomation`/RevMCP 回读真实状态。 [日志](Revolution.Document/日志系统/日志系统使用说明.md) · [GM](Revolution.Document/GM指令/GM指令使用说明.md) | [真实 GM][rg-gm]、第一章与收藏书报告把动作、失败、后置与清理放在一起。 |
| 后台、裁剪与设备诊断 | `RevAppLifecycle` 提供前后台事件，`RevStripGuard` 启动自检，自动化桥采帧时和有效设备指标。 [生命周期](Revolution.Document/应用生命周期/应用生命周期使用说明.md) · [裁剪](Revolution.Document/代码裁剪/代码裁剪使用说明.md) | 目标包核对裁剪、显示、失焦、运行错误与资源回收，不以 Editor 成绩代替手机。 |

**「全面」指常见客户端通用需求有现成入口、合同和实践，不指“任何品类、任何规模、任何平台都自动满足”。** 联网协议、服务器权威、支付与平台 SDK、游戏玩法仍由项目设计；C# 代码热更不是核心能力。Gal、RevAsset、资源热更按需装，不把没用的能力强塞进核心。大规模配置 schema、全项目本地化或特殊渲染管线须按实际要求核对，不因有一个表系统或 UI 模块就宣称全覆盖。

**模块齐的价值在于能组合，不在于数量。** 例如做一个关卡入口：`RevInput`/`RevUI` 接点击，业务核对许可，FSM 与域编排，`RevResManager`/`RevScene` 等到资源和首屏就绪，`RevLogic` 推规则，`RevEvent` 通知 HUD，配置/保存记录进度，退出沿原 owner 收尾，最后 RevMCP 查真实后置。这正是 RevGame 的[流程][rg-flow]与[交接][rg-flow-scenes]可供学习的原因。

📚 [Revolution.Document 模块导航](Revolution.Document/README.md)把《使用说明》与《架构解析》分别列出：前者讲怎么用，后者讲为什么这么设计；具体 API 以安装版本源码为准。部分纯 C# 内核能离线断言，但不代表 `RevTask` 调度、Unity 资产、AB、图形和设备行为都已脱离 Unity 验证。 [核心门面速查](Skills/revolution-framework/references/modules-core.md) · [内容门面速查](Skills/revolution-framework/references/modules-content.md)

### 📊 Unity 与 Windows 都能导表

📝 Unity 菜单 **Revolution.Tools → 配置表 → 导表工具** 能预览字段和数据，按需要生成表类和文本。只调数据时可以用仅数据导出，增删字段后再生成代码、重编译和检查装配。Windows 桌面工具 `Revolution.ExcelTool` 也能导出，运行时都沿同一套数据格式读取。 [导表工具使用说明](Revolution.Document/导表工具/导表工具使用说明.md)

🔎 导表之后，数据文件仍要进入项目的 AB 规则和 `ResMap`。这样编辑器直读、真包加载和资源热更都能沿同一个逻辑路径找到表。RevGame 的新台词案例把这条链从源表核到了实际 AB 画面，策划就能明确这次改动已经到了游戏哪一步。📦

### 📦 RevAsset · 可选资源后端

RevAsset 将资源采集、原生 AB、首包分配与签名热更新装在同一个可选扩展中。项目可以在编辑器面板选择后端，并用 RevCLI 预览、分包和发布。业务接着用 RevResManager、RevUI 和 RevScope 持有、预热与释放资源。 [安装与使用](RevolutionFrameWork_Unity/Assets/Revolution.RevAsset/README.md) · [开发 Skill](Skills/revolution-revasset/SKILL.md)

### 🔄 RevHotUpdate · 把资源更新送到客户端

📡 **RevHotUpdate** 是可选的资源热更新扩展。它读取远端清单，比对版本与包的变化，下载需要的 AB，核对尺寸与 SHA-256，再按完整性检查激活资源版本。已有的 `RevResManager` 逻辑路径继续使用，图、音频和配置因此可以随资源版本更新。客户端 C# 代码仍按自己的构建交付流程发布。 [资源热更使用说明](Revolution.Document/热更新/RevHotUpdate使用说明.md)

🗃️ 下载支持断点续传、多源与重试策略，版本目录记录可用资源和历史版本。校验或激活失败时，沿已有可用版本收尾。做发布的人还能在清单工具里自检包、映射、依赖和版本。想先理解整条链，仓库有本地假 CDN Demo，电脑上就能看完「打包 → 清单 → 下载 → 加载新资源」。🔁 [资源热更 Demo](RevolutionFrameWork_Unity/Assets/Revolution.Demo/RevHotUpdate.Demo/README.md)

☁️ 配套 Windows 工具 **Revolution.Could** 面向腾讯云 COS。选择产物目录、核对版本与目标路径，程序检查本地文件和线上同版本内容，先传资源，最后传入口清单。COS / OSS 命令行脚本也能接入已有发布流程。发布后再让客户端检查更新并真实加载，才能确认从产物到使用的整段结果。📦 [Revolution.Could 使用说明](Revolution.Could/README.md) · [资源发布流程](Revolution.Document/热更新/RevHotUpdate使用说明.md#五出包与发布流程)

<a name="getting-started"></a>

## 📦 在自己的项目安装：核心 → 工具 → AI 配置 → 第一个验收

**默认姿势是让 AI 按下面的顺序接好，不要求新手先背命令。** 可以把这段需求交给助手；各步命令作为手动排障和 CI 的兜底。

> 在当前 Unity 工程安装 Revolution 核心和同版本 RevCLI/RevMCP，保留已有代码、资产与 Skill。先识别真正的 Unity 工程根目录，再把核心接到启动入口，配置项目级开发/编辑器/自动化手册。连接这个工程，读回本轮编译、场景和真实能力，最后用一个按钮验证首次成功、重复拒绝与退场清理。先不装用不到的扩展，不用 RevGame 的专用 GM 冒充本项目能力。

### 0. 先分清装在哪：不是把所有目录塞进 Assets

| 要装的东西 | 装到哪里 | 为什么要它 |
| --- | --- | --- |
| **Revolution 核心** | 自己的 Unity 工程 `Assets/Revolution` | C# 门面、资源/UI/生命周期，以及 Editor 和运行时自动化桥。 |
| **RevCLI + RevMCP** | Unity 工程外的工具目录，或工程内但 **Assets 之外**的 `Tools/Revolution` | Python 进程负责与 Unity 通信；RevMCP 依赖相邻的 RevCLI，不能只拿一个 `rev_mcp.py`。 |
| **项目 Skill / 可选 Codex 插件** | 所用 Agent 的项目 Skill 目录或插件目录 | 告诉 AI 当前架构、真实入口、制作与验收规程；**装 Skill 不等于装了 Unity 桥**。 |
| **可选 Revolution.Android** | 电脑工具目录；手机分别安装测试台与游戏测试 APK | 把电脑 Agent 接到安卓真机，电脑接线器不是游戏里的 C# 模块。 |

**最省事怎么选：** Codex 用户走第 1 步核心 + 第 3 步 A 插件，插件已带工具，可以省去第 2 步独立下载；连接时用插件返回的 `bundledRevCli`。其他 Agent 走第 1、2、3 步 B。安卓是第 5 步的可选项，两条路线都不要求先把所有扩展装一遍。

RevGame 就按这个边界组织：Unity 工程是 `RevGame_Client/UnityProject/RevGame.Unity`，核心在其 `Assets/Revolution`；Python 工具在相邻的 `RevGame_Client/UnityProject/Revolution.RevCLI`、`Revolution.RevMCP`。业务源码在 `Assets/GameScripts`，不写进框架快照。 [RevGame 目录与上手][rg-project]

### 1. 在自己的 Unity 工程装核心，并接到启动入口

准备 **Unity 2022.3、Git、Python 3.10+**。RevGame 历史验收使用 `2022.3.15f1c1`。下面的 `python` 必须实际指向 3.10+；电脑有多个 Python 时，让 AI 选择合适解释器的绝对路径，不要让旧版本抢到 PATH。先用 `python --version` 核对。

在**自己项目里 `Assets`、`Packages`、`ProjectSettings` 同级的目录**执行。目标目录应当尚未安装；已有框架不要覆盖重克隆。

```powershell
git clone -b package --depth 1 https://github.com/Yokino337088/Revolution.git Assets/Revolution
```

如果项目已经用 Git 管理、希望团队明确记录框架提交，改用子模块；**与上一条二选一**，不要在同一路径重复安装。

```powershell
git submodule add -b package https://github.com/Yokino337088/Revolution.git Assets/Revolution
```

打开这个 Unity 工程，等资源导入和编译完成。核心包已带 `Editor/RevAutomation` 与 `Runtime/RevAutomation`，**不是再下载一套不明桥接插件**。在自己的既有启动脚本调用一次 `RevInitialize.Initialize()`；没有启动入口时，再让 AI 建并挂载最小的 `MyGameBootstrap`。最小脚本可这样写：

```csharp
using Revolution;
using UnityEngine;

public sealed class MyGameBootstrap : MonoBehaviour
{
    private void Awake()
    {
        RevInitialize.Initialize();
    }
}
```

把新脚本挂到启动场景的一个对象上；已有启动脚本只加初始化调用，不重复建宿主。初始化装配资源策略，**不会替你创建奖励业务、场景或面板**。需要资源时按项目规划设置资源根，常用约定是 `Assets/GameRes`。RevGame 的 `GameBootstrap` 正是在初始化后登记自己的流程、战斗、图集与存档服务。 [真实启动装配][rg-bootstrap] · [核心安装、UPM 与生成目录说明](RevolutionFrameWork_Unity/Assets/Revolution/README.md)

### 2. 同时装 RevCLI 和 RevMCP，一次下载两块工具

仍在自己的 Unity 工程根目录执行。`revmcp` 发布分支已经包含两块相邻工具，不必再克隆 `automation` 来凑依赖。

```powershell
git clone -b revmcp --depth 1 https://github.com/Yokino337088/Revolution.git Tools/Revolution
```

装完应该看到：

```text
你的 Unity 工程/
├── Assets/Revolution/                          核心与 Unity 桥
├── Packages/
├── ProjectSettings/
└── Tools/Revolution/
    ├── Revolution.RevCLI/rev.py                命令行入口
    └── Revolution.RevMCP/rev_mcp.py             MCP 入口
```

**RevCLI/RevMCP 本身用 Python 标准库，不要求装 UniTask 或额外 pip 包。** 工具可以换到工程外，但要保留这两个目录的相邻关系；路径变化后同步 MCP 配置。安卓 HTTPS 接线器的证书依赖是另一回事，见第 5 步。 [RevCLI](Revolution.RevCLI/README.md) · [RevMCP](Revolution.RevMCP/README.md)

先连**自己这份工程**，不是框架教学工程。在本步骤的 Unity 工程根目录运行：

```powershell
$project = (Resolve-Path '.').Path
$revCli = (Resolve-Path './Tools/Revolution/Revolution.RevCLI/rev.py').Path
$revMcp = (Resolve-Path './Tools/Revolution/Revolution.RevMCP/rev_mcp.py').Path

python $revCli --project $project doctor
python $revCli --project $project connect
python $revCli --project $project --mode live commands --live --query scene.
python $revCli --project $project --mode live scene list
python $revMcp --project $project discover
```

`doctor` 查依赖，`connect` 找对应 Editor、等就绪并起常驻服务。若从未打开过工程、找不到 Unity 版本，先用 Unity Hub 打开一次，或在 `connect` 前加 `--unity '<Unity Editor 可执行文件绝对路径>'`。确认场景路径属于自己的项目；这几条只证明连接与能力发现，**不证明你的玩法已经通过测试**。

### 3. 把规矩交给 AI，并配置 MCP

**方式 A：Codex 插件，最省事。** 对支持这些插件命令的 Codex，安装市场与 Revolution 插件：

```powershell
codex plugin marketplace add Yokino337088/Revolution --ref codex-plugin
codex plugin add revolution@revolution-tools
```

插件已经带 Skill、RevCLI、RevMCP；有插件工具可直接复用，不必为它再造另一套连接。自己项目仍要装第 1 步的核心。新会话让 Agent 用 `rev_bind` 指定**自己 Unity 工程的绝对路径**。只有开发 RevGame 才额外装 `revgame@revolution-tools`，不要把 RevGame 业务规则装成自己游戏的通用规则。Hook 按宿主的 Review hooks 流程审核启用。 [插件完整说明](Plugin/README.md)

**方式 B：支持 stdio MCP 的其他 Agent，使用第 2 步的独立工具。** 在客户端的 MCP 设置中合并下面这项，不覆盖已有服务。`<...>` 全部替换为真实绝对路径；配置中的路径不是自动展开的变量。

```json
{
  "mcpServers": {
    "revolution": {
      "command": "<Python 3.10+ 的可执行文件绝对路径>",
      "args": [
        "<自己 Unity 工程绝对路径>/Tools/Revolution/Revolution.RevMCP/rev_mcp.py",
        "--project",
        "<自己 Unity 工程绝对路径>",
        "--compact-tools",
        "serve"
      ]
    }
  }
}
```

路径用 `/`，或在 JSON 中把 `\` 写成 `\\`。客户端用 TOML 时，把同样的 `command` 与 `args` 写进其 MCP 服务项；以该客户端配置格式为准。服务由 AI 客户端启动，**不是把 `serve` 敲进终端就自动给所有 AI 连好了**。`--compact-tools` 暴露 `rev_discover`、`rev_call`、`rev_run` 三个稳定入口，实际能力按需发现。独立服务没有插件专用的 `rev_bind`，用启动参数 `--project` 绑定工程。 [配置示例](Revolution.RevMCP/examples/mcp-config.example.json)

没有插件时，再把完整的 `revolution-framework`、`revolution-unity-editor`、`revolution-ai-automation` 目录放进所用 Agent 的**项目级 skills 目录**，保留各自 `SKILL.md`、`references` 与模板。源目录可从 [skill 分支](https://github.com/Yokino337088/Revolution/tree/skill) 获取，具体目录映射见 [Skills 安装说明](Skills/README.md)。已有 skills 目录就逐项合并缺少的专题，不用整目录覆盖。项目入口文件写清 Unity 工程、业务目录、构建方式和验收要求，参考 [RevGame 的项目规则][rg-agents]，不复制其章节数值或专用 GM。

装好后的第一次请求可以是：

> 确认当前连接的就是我的 Unity 工程。先用 RevCLI 列场景、核对本轮编译；再用 rev_discover 查 editor 能力。没有编译错误再进 Play，查当前 UI、GM 和业务目录。把真实路径、可用能力和缺失接线告诉我，不要替我假造命令或宣称业务已通过。

### 4. 给自己的第一个功能接验收，不复制 RevGame 的命令名

**安装工具不会让 AI 自动知道你的金币、任务和存档规则。** UI 用框架入口查询和点击；关键业务通过 `RevGM.Register` 或 `RevRuntimeAutomation.Register` 开放最小受控动作与只读状态。后者只在开发/测试环境登记，退出时按 owner 清理。玩家输入有自己的手势链，就像 RevGame 的棋盘指针和收藏书拖页那样提供项目适配。 [自动化接入](Skills/revolution-framework/references/automation-integration.md) · [RevGame GM][rg-gm] · [指针输入][rg-pointer]

例如「领取奖励」先写清三个预期：首次按配置到账、重复领取不再发奖、关页或退场后旧请求和监听收掉。让 AI 点玩家按钮后读实际余额与领取记录，再测拒绝和重入；失败追源码，修完核对完整编译并重跑同一用例。`rev_run` 用 `expect` 断言、只读 `until` 等待、`finally` 收尾。**测试夹具可以准备局面，不能直接把余额改成期望值来制造通过。**

RevGame 的 `RevGame/进入战斗`、`game.performance.*`、`memories.drag` 都是它自己的业务，不是装核心就附送的通用命令。你学的是接线方式和验收契约；自己的项目先发现自己的目录。 [玩家与业务接口](Skills/revolution-framework/references/automation-integration.md) · [缺陷闭环](Skills/revolution-ai-automation/references/defect-closure.md)

### 5. 可选：把同一套验收接到安卓测试 App

**最省事：让 AI 用框架完整工具包准备电脑服务与游戏测试包，自己在手机选择与配对。** 第 2 步的精简 `revmcp` 分支不包含安卓 App 工程。需要手机测试时，可以将完整工具源仓库放到 Assets 之外；这里仍从自己 Unity 工程根执行，目录应当空闲：

```powershell
git clone -b main --depth 1 https://github.com/Yokino337088/Revolution.git Tools/RevolutionSource
```

这份完整源仓库已包含相邻的 RevCLI、RevMCP、Revolution.Android 和安卓测试台。**不要再把它的教学 Unity 工程复制覆盖自己的工程。** 已有完整框架仓库或插件的同版本安卓电脑工具时直接复用，不必重下。

Windows 可以打开 `Tools/RevolutionSource/Revolution.Android/Android_APP/start-test-service.cmd`；脚本检查 Python 与证书依赖，首次缺少时在工具目录准备虚拟环境，再显示 IP、端口和配对提示。喜欢手动控制或用于排障时，等价流程是在自己的 Unity 工程根执行：

```powershell
$source = (Resolve-Path './Tools/RevolutionSource').Path
python -m venv "$source/Revolution.Android/Android_APP/.venv"
$phonePython = "$source/Revolution.Android/Android_APP/.venv/Scripts/python.exe"
& $phonePython -m pip install -r "$source/Revolution.Android/Android_APP/requirements.txt"
& $phonePython "$source/Revolution.Android/Android_APP/connect.py" lan --stay-open
```

这段是 **Windows PowerShell**；macOS/Linux 的虚拟环境解释器在 `.venv/bin/python`。证书依赖 `cryptography` 仅用于 HTTPS 接线器，不是给 RevCLI/RevMCP 另加的基础依赖。

手机安装[测试台 APK](https://github.com/Yokino337088/Revolution/raw/refs/heads/main/Revolution.Android/Android_APP/dist/Revolution-Android-Test-Companion.apk)与自己的游戏测试包，按[真机章节](#android-testing)选择、配对和冷启动。先将自己的 Editor 切到 Android，按项目流程准备该平台 AB；需要本机出测试包时，使用下列兜底命令。`Builds/AndroidAutomation` 应当是为本轮准备的空输出目录，实际出包前核对场景、包名与存档隔离：

```powershell
$project = (Resolve-Path '.').Path
$source = (Resolve-Path './Tools/RevolutionSource').Path
$apk = Join-Path $project 'Builds/AndroidAutomation/MyGame-test.apk'
python "$source/Revolution.RevCLI/rev.py" --project $project --mode live --timeout 3600 build player --target Android --path $apk --backend il2cpp --automation --frame-timing
```

RevGame 的日常交付优先用已有 [GitHub GameCI 测试包流程][rg-build-wiki]，本机打包是工具链排障兜底；自己的游戏也应优先沿既有构建配方。把本轮 `rev-build.json` 与手机实际 Build ID 对齐，不凭 APK 文件名认版本。

服务窗口打印端点后，插件让 Agent 绑定 `project` 与 `runtimeEndpoint`。独立 MCP 将服务参数中的目标切到手机；下面是启动参数的排障形式，客户端配置使用相同参数：

```powershell
$endpoint = '<电脑接线器实际打印的 runtime.json 绝对路径>'
python "$source/Revolution.RevMCP/rev_mcp.py" --project $project --runtime-endpoint $endpoint --compact-tools serve
```

不能把 `runtime.json` 上传、提交或发到公共文档；每轮重连按实际端点重新绑定。通用 [30 秒采样计划](Revolution.Android/Android_APP/examples/android-performance.json)可测当前前台场景，自己的业务流程另由项目注册。USB 情况按 [Android 接线说明](Revolution.Android/README.md)选 ADB，别把 USB 转发参数加到局域网配对流程里。

### 6. 先体验 Demo，或直接沿 RevGame 学真实工程

**只想先看效果，不急着接自己的游戏：** 克隆完整源码，用 Unity Hub 打开其中的 `RevolutionFrameWork_Unity/`，等编译，在 `Assets/Revolution.Demo/` 选模块场景。`RevAutomationDemo` 可验证按钮计数、GM、查询和最后归零。 [Demo 索引](RevolutionFrameWork_Unity/Assets/Revolution.Demo/README.md) · [UI + GM 计划](Revolution.RevMCP/examples/ui-gm.plan.json)

**想学完整游戏怎样用框架：** 在准备放参考工程的目录克隆 RevGame，再用 Unity Hub 打开它真正的 Unity 工程。

```powershell
git clone https://github.com/Yokino337088/RevGame.git RevGame
```

打开 `RevGame/RevGame_Client/UnityProject/RevGame.Unity`，用项目要求的 Unity 版本，等编译，运行 `Assets/Scenes/StartScene.unity`。它已含自己的框架快照与相邻工具，**不需要再往里面重复 clone 一个核心**。先看 [新手代码导读][rg-code-guide]，再沿「启动 → 大厅 → 选关 → 战斗 → 结算 → 回大厅」追源码与报告；学习时区分编辑器直读、真实 PC AB 与 Android AB，不能拿一种模式的结果冒充另一种。

### 🗺️ 按需下载与后续更新

| 要什么 | 对应入口 | 怎么选 |
| --- | --- | --- |
| 核心 | [package](https://github.com/Yokino337088/Revolution/tree/package) | 第 1 步；只含 Unity 核心与桥，不含电脑 Python 工具。 |
| RevCLI + RevMCP | [revmcp](https://github.com/Yokino337088/Revolution/tree/revmcp) | 新手需要两块工具时选它，已经保持相邻。 |
| 仅 RevCLI | [automation](https://github.com/Yokino337088/Revolution/tree/automation) | 只走 CLI 时可选，独立包根是 `rev.py`，不是再套一层 `Revolution.RevCLI`。 |
| Skill / Codex 插件 | [skill](https://github.com/Yokino337088/Revolution/tree/skill) · [codex-plugin](https://github.com/Yokino337088/Revolution/tree/codex-plugin) | 规则与工具安装，不替代核心。 |
| 安卓测试台、电脑服务、完整教程与 Demo | [main](https://github.com/Yokino337088/Revolution/tree/main) · [测试台安装](Revolution.Android/Android_APP/README.md) | 第 5 步；手机 APK 也可从对应 Actions 制品取得。 |
| 可选 Gal / 资源热更 | [gal](https://github.com/Yokino337088/Revolution/tree/gal) · [hotupdate](https://github.com/Yokino337088/Revolution/tree/hotupdate) | 游戏确实需要再装到 `Assets/Revolution.Gal`、`Assets/Revolution.HotUpdate`；与核心版本配对。 |

扩展的首次安装命令同样在自己的 Unity 工程根执行，按需选，不是每个项目都要两条全跑：

```powershell
git clone -b gal --depth 1 https://github.com/Yokino337088/Revolution.git Assets/Revolution.Gal
git clone -b hotupdate --depth 1 https://github.com/Yokino337088/Revolution.git Assets/Revolution.HotUpdate
```

**更新要记录核心、工具、Skill 和游戏的版本，并做增量核对。** 生成分支可能从主干重建，不靠盲目 `pull`、强制重置或镜像覆盖更新自己的项目。保护项目生成的 `RevResPath.cs`、`ResMap.txt` 和既有 `.meta`/GUID；按改动范围同步，随后核对本轮编译与原验收用例。RevGame 的框架层修复回 Revolution 源仓库，再按范围同步到游戏，不在游戏快照里另养一套内核。 [框架变更记录](RevolutionFrameWork_Unity/Assets/Revolution/CHANGELOG.md) · [RevGame 项目约定][rg-agents]

📚 [在线文档站](https://yokino337088.github.io/Revolution/) · [仓库文档导航](Revolution.Document/README.md) · [RevGame 实践工程][rg-project] · [反馈问题](https://github.com/Yokino337088/Revolution/issues) · [MIT 许可证](LICENSE)

[te-project]: https://github.com/Alex-Rachel/TEngine
[te-ai]: https://github.com/Alex-Rachel/TEngine/blob/main/Books/AI-Development-Workflow.md
[te-runtime]: https://github.com/Alex-Rachel/TEngine/blob/main/UnityProject/Packages/com.unity.pipeline/Documentation~/runtime-setup.md
[te-ui]: https://github.com/Alex-Rachel/TEngine/blob/main/Books/3-5-UI%E6%A8%A1%E5%9D%97.md
[qf-project]: https://github.com/liangxiegame/QFramework
[qf-core]: https://github.com/liangxiegame/QFramework/blob/master/QFramework.cs
[qf-rules]: https://github.com/liangxiegame/QFramework/blob/master/Doc.md
[qf-crazycar]: https://github.com/TastSong/CrazyCar
[rg-code-guide]: https://github.com/Yokino337088/RevGame/blob/31dc6daa/RevGame_Client/文档/架构/RevGame代码阅读指南-新手版.html
[rg-delivery-plan]: https://github.com/Yokino337088/RevGame/blob/6e5f7bbb4107a1da3904cebdd961b19783b92500/tools/automation/first-chapter-delivery.json
[rg-android-normal]: https://github.com/Yokino337088/RevGame/wiki/81%E6%A3%8B%E6%B5%8B%E5%BE%97%E9%A1%BA%E6%97%B6%E5%AE%89%E5%8D%93%E6%99%AE%E9%80%9A%E5%B1%80%E4%B8%BA%E4%BB%80%E4%B9%88%E8%BF%98%E4%BC%9A%E5%8D%A1
[rg-build-wiki]: https://github.com/Yokino337088/RevGame/wiki/GitHub%E4%BA%91%E7%AB%AF%E6%80%8E%E6%A0%B7%E6%8A%8ARevGame%E6%89%93%E6%88%90%E6%B8%B8%E6%88%8F%E5%8C%85
[rg-project]: https://github.com/Yokino337088/RevGame/blob/31dc6daa/README.md
[rg-agents]: https://github.com/Yokino337088/RevGame/blob/71c55916dfdf9eb9a752b98c4a2b2835bb66c2c2/AGENTS.md
[rg-policy]: https://github.com/Yokino337088/RevGame/blob/71c55916dfdf9eb9a752b98c4a2b2835bb66c2c2/.codex/rev-policy.json
[rg-precommit]: https://github.com/Yokino337088/RevGame/blob/71c55916dfdf9eb9a752b98c4a2b2835bb66c2c2/.githooks/pre-commit
[rg-ci]: https://github.com/Yokino337088/RevGame/blob/71c55916dfdf9eb9a752b98c4a2b2835bb66c2c2/.github/workflows/revgame-policy.yml
[rg-bootstrap]: https://github.com/Yokino337088/RevGame/blob/71c55916dfdf9eb9a752b98c4a2b2835bb66c2c2/RevGame_Client/UnityProject/RevGame.Unity/Assets/GameScripts/Bootstrap/Startup/GameBootstrap.cs
[rg-flow]: https://github.com/Yokino337088/RevGame/blob/71c55916dfdf9eb9a752b98c4a2b2835bb66c2c2/RevGame_Client/UnityProject/RevGame.Unity/Assets/GameScripts/Flow/States/GameFlow.cs
[rg-flow-scenes]: https://github.com/Yokino337088/RevGame/blob/71c55916dfdf9eb9a752b98c4a2b2835bb66c2c2/RevGame_Client/UnityProject/RevGame.Unity/Assets/GameScripts/Flow/States/GameFlow.Scenes.cs
[rg-battle-logic]: https://github.com/Yokino337088/RevGame/blob/71c55916dfdf9eb9a752b98c4a2b2835bb66c2c2/RevGame_Client/UnityProject/RevGame.Unity/Assets/GameScripts/Flow/Logic/BattleLogic.cs
[rg-hud]: https://github.com/Yokino337088/RevGame/blob/71c55916dfdf9eb9a752b98c4a2b2835bb66c2c2/RevGame_Client/UnityProject/RevGame.Unity/Assets/GameScripts/UI/Panels/Battle/Hud/BattleHudPanel.cs
[rg-config]: https://github.com/Yokino337088/RevGame/blob/71c55916dfdf9eb9a752b98c4a2b2835bb66c2c2/RevGame_Client/UnityProject/RevGame.Unity/Assets/GameScripts/Data/Config/GameConfig.cs
[rg-resource-build]: https://github.com/Yokino337088/RevGame/blob/71c55916dfdf9eb9a752b98c4a2b2835bb66c2c2/RevGame_Client/UnityProject/RevGame.Unity/Assets/Editor/RevGame/ResourceBuild/GameResourceBuild.cs
[rg-resource-actions]: https://github.com/Yokino337088/RevGame/blob/71c55916dfdf9eb9a752b98c4a2b2835bb66c2c2/RevGame_Client/UnityProject/RevGame.Unity/Assets/Editor/RevGame/ResourceBuild/GameResourceUsageAutomation.cs
[rg-gm]: https://github.com/Yokino337088/RevGame/blob/71c55916dfdf9eb9a752b98c4a2b2835bb66c2c2/RevGame_Client/UnityProject/RevGame.Unity/Assets/GameScripts/Bootstrap/Diagnostics/GameGmCommands.cs
[rg-pointer]: https://github.com/Yokino337088/RevGame/blob/71c55916dfdf9eb9a752b98c4a2b2835bb66c2c2/RevGame_Client/UnityProject/RevGame.Unity/Assets/GameScripts/Automation/Input/GamePointerInput.cs
[rg-memory-automation]: https://github.com/Yokino337088/RevGame/blob/71c55916dfdf9eb9a752b98c4a2b2835bb66c2c2/RevGame_Client/UnityProject/RevGame.Unity/Assets/GameScripts/Bootstrap/Diagnostics/YayaMemoryAutomation.cs
[rg-gal-home]: https://github.com/Yokino337088/RevGame/blob/71c55916dfdf9eb9a752b98c4a2b2835bb66c2c2/RevGame_Client/UnityProject/RevGame.Unity/Assets/GameScripts/UI/Panels/Lobby/HomePanel.CottageStory.cs
[rg-gal-flow]: https://github.com/Yokino337088/RevGame/blob/71c55916dfdf9eb9a752b98c4a2b2835bb66c2c2/RevGame_Client/UnityProject/RevGame.Unity/Assets/GameScripts/Flow/States/GameFlow.Gal.cs
[rg-gal-build]: https://github.com/Yokino337088/RevGame/blob/71c55916dfdf9eb9a752b98c4a2b2835bb66c2c2/RevGame_Client/UnityProject/RevGame.Unity/Assets/Editor/RevGame/ResourceBuild/GameGalResourceBuild.cs
[rg-export-report]: https://github.com/Yokino337088/RevGame/blob/71c55916dfdf9eb9a752b98c4a2b2835bb66c2c2/RevGame_Client/%E6%96%87%E6%A1%A3/%E8%BF%9B%E5%BA%A6%E5%90%8C%E6%AD%A5/%E9%B8%A6%E9%B8%A6%E5%8F%B0%E8%AF%8D%E9%87%8D%E6%96%B0%E5%AF%BC%E8%A1%A8%E4%B8%8E%E8%B5%84%E6%BA%90%E6%89%93%E5%8C%85-2026-11-06/%E9%B8%A6%E9%B8%A6%E5%8F%B0%E8%AF%8D%E5%AF%BC%E8%A1%A8%E4%B8%8EPC%E8%B5%84%E6%BA%90%E5%8C%85%E9%AA%8C%E6%94%B6_2026-11-06.html
[rg-play-report]: https://github.com/Yokino337088/RevGame/blob/71c55916dfdf9eb9a752b98c4a2b2835bb66c2c2/RevGame_Client/%E6%96%87%E6%A1%A3/AI%E8%87%AA%E5%8A%A8%E5%8C%96%E6%B5%8B%E8%AF%95%E6%8A%A5%E5%91%8A/2026%E5%B9%B410%E6%9C%8823%E6%97%A5/%E7%AC%AC%E4%B8%80%E7%AB%A0AI%E5%AE%9E%E6%97%B6%E5%86%B3%E7%AD%96%E6%B8%B8%E7%8E%A9%E5%AE%9E%E6%B5%8B-2026-10-23.html
[rg-memory-report]: https://github.com/Yokino337088/RevGame/blob/71c55916dfdf9eb9a752b98c4a2b2835bb66c2c2/RevGame_Client/%E6%96%87%E6%A1%A3/AI%E8%87%AA%E5%8A%A8%E5%8C%96%E6%B5%8B%E8%AF%95%E6%8A%A5%E5%91%8A/%E9%B8%A6%E9%B8%A6%E7%82%B9%E6%BB%B4%E6%B5%8B%E8%AF%95/%E9%B8%A6%E9%B8%A6%E7%82%B9%E6%BB%B4%E8%87%AA%E5%8A%A8%E5%8C%96%E6%B5%8B%E8%AF%95_2026-11-16.html
[rg-pink-report]: https://github.com/Yokino337088/RevGame/blob/71c55916dfdf9eb9a752b98c4a2b2835bb66c2c2/RevGame_Client/%E6%96%87%E6%A1%A3/Bug%E8%B8%A9%E5%9D%91%E8%AE%B0%E5%BD%95/2026-11-09-EditorPlay%E8%AF%AF%E5%8A%A0%E8%BD%BDAndroidAB%E5%AF%BC%E8%87%B4%E5%89%A7%E6%83%85%E7%B2%89%E5%B1%8F.html
