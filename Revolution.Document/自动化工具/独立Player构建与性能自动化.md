# 独立Player构建与性能自动化

⚡ Editor 跑得顺，只说明编辑器这次跑得顺。要交独立包上的性能答卷，就让玩家将来要启动的那个进程上场。

**测哪个包，就先认哪个包的身份。少一项条件，平均数也站不住。**

📖 “任何质量都表现为一定的数量，没有数量也就没有质量。” —— 毛泽东《党委会的工作方法》

🔎 把样本、单位和成功条件说到可以复算的程度。

## 🧭 为什么这样设计

🛠️ 把构建、会话身份、业务负载和帧采样各自验证。IL2CPP 是 Unity 把脚本编成原生程序的后端。性能验收测试包可以使用非 Development 配置，明确打开自动化和帧时统计，正式发行关掉诊断入口。

## 🚀 照着做一遍

1. 🎯 按项目流程准备目标平台的 AB（供游戏加载的资源包） 与场景。RevGame 的 Windows 本机诊断走项目 RevCLI。记录构建目标、Build ID 和真实构建回执。
2. 🎯 让 RevCLI 启动本次独立 Player（打包后的独立游戏程序），RevMCP 绑定本次返回的 runtimeEndpoint。先发现能力，再查 runtime.identity 和 game.performance.state。
3. 🎯 用实际支持的动作准备固定负载并等到就绪，再采样。结束后读取同一采样编号的帧数和 p95，确认清理并停止本次进程。

## 🧩 RevGame 的实际代码

🔎 RevGame 在允许诊断的构建分支登记常驻监看和独立性能会话。以下是该条件分支内部的四行装配。 片段来自固定版本的源码，行上方是说明。

```csharp
// 把性能监视器的寿命交给启动宿主。
RevServices.Register<RevGame.Automation.GamePerformanceMonitor, RevGame.Automation.GamePerformanceMonitor>(owner: this);
// 立刻实例化，挂上监看所需入口。
RevServices.GetRequired<RevGame.Automation.GamePerformanceMonitor>();
// 另登记独立负载和验收会话。
RevServices.Register<RevGame.Automation.GamePlayerPerformanceSession, RevGame.Automation.GamePlayerPerformanceSession>(owner: this);
// 在首个自动化请求前准备好会话对象。
RevServices.GetRequired<RevGame.Automation.GamePlayerPerformanceSession>();
```

[GameBootstrap.cs · 第 147–150 行](https://github.com/Yokino337088/RevGame/blob/083838f919faf9deec5f14318a94526a3191e2b4/RevGame_Client/UnityProject/RevGame.Unity/Assets/GameScripts/Bootstrap/Startup/GameBootstrap.cs#L147-L150)

## 🧪 把结果拿回来

✅ 报告写明构建、分辨率、焦点、负载和预热。p95 表示约 95% 的整帧耗时处在这条线以内。没有有效 GPU 样本时记为缺样。本文的构建示例适用于 Windows 独立 Player。

📚 [RevGame 独立性能会话源码](https://github.com/Yokino337088/RevGame/blob/083838f919faf9deec5f14318a94526a3191e2b4/RevGame_Client/UnityProject/RevGame.Unity/Assets/GameScripts/Automation/Diagnostics/GamePlayerPerformanceSession.cs) · [RevMCP 使用说明](https://github.com/Yokino337088/Revolution/wiki/RevMCP%E4%BD%BF%E7%94%A8%E8%AF%B4%E6%98%8E)

## 🔩 把它接进实际工程

🛠️ 采样能代表谁，先由构建和进程身份决定。Windows 性能验收用指定目标、固定画质和真实资源包。业务负载的就绪条件、终态、采样帧和释放都单独回读。

| 阶段 | 怎么接 | 这一阶段交什么结果 |
| --- | --- | --- |
| 出包 | 按目标准备原生 AB、场景、IL2CPP 工具链。记录 Build ID、平台、编译选项和回执。 | 能找回对应的独立进程与产物。 |
| 识别 | 用独立会话启动并绑定 RevMCP。先读身份、窗口状态和采样能力。 | 复测不会混到 Editor 或另一个测试包。 |
| 热身与采样 | 先准备真实业务负载，等夹具就绪再开采样。统一窗口尺寸、焦点和时间。 | 帧数、平均 FPS、P95 和长帧数能复算。 |
| 退出 | 读取同一运行编号，执行负载清理并等首页，再关本次 Player。 | 无异常残留，下一轮能复用同口径。 |

### 🔎 从已连接 Player 取真实负载

```csharp
// 提供夹具是否就绪、真实棋数和回收结果。
RevRuntimeAutomation.Register("game.performance.state", "只读夹具就绪、实际棋数/攻击、首页回收", empty, _ => State(), true, owner: this);
// 登记同一会话的背景状态查询。
RevRuntimeAutomation.Register("game.performance.background", "只读当前章节背景的实际纹理、图集和显示状态", empty,
    // 读现场的背景实物并将查询归属当前会话。
    _ => BackgroundState(FindBackground()), true, owner: this);
```

[GamePlayerPerformanceSession.cs · 第 67–69 行](https://github.com/Yokino337088/RevGame/blob/01d6ebf1a58d88454f502f232f31ea00763476cc/RevGame_Client/UnityProject/RevGame.Unity/Assets/GameScripts/Automation/Diagnostics/GamePlayerPerformanceSession.cs#L67-L69)

## 🔎 排错与验收

| 现场现象 | 先查哪里 | 通过要看到什么 |
| --- | --- | --- |
| 读到了样本，实际在空大厅 | 检查 ready、棋子/攻击计数和玩法屏幕。 | 样本覆盖期待的真实负载。 |
| GPU 样本为缺省值 | 检查 Frame Timing Stats 与有效样本数。 | 把缺样真实标注，整帧统计仍有来源。 |
| 本来测试包，能力在正式包仍可发现 | 核对构建宏，启动实际发行包做能力发现。 | 正式发行按项目只暴露允许的入口。 |

## 📚 操作细节与既有验证

2026-10-31。适用于Unity 2022.3、Windows x64；CLI/MCP负责构建与调度，游戏内面板只消费同一份运行时采样。本文的手机/WebGL部分是边界说明，不代表已经支持或验收。

## 1. 两种测试包

开发诊断包：IL2CPP + development=true，关闭Script Debugging、Deep Profiling与自动连接Profiler，用于完整指标和功能回归。

性能验收包：IL2CPP + development=false + automation=true + frameTiming=true。本次构建通过extraScriptingDefines加入REV_AUTOMATION，不修改项目永久宏。它是受控内部测试包，不是公开发行包。项目自己的GM、隔离接线、调试面板也必须允许REV_AUTOMATION；只给框架加宏不会让项目的UNITY_EDITOR代码进入Player。

正式发行：automation=false、development=false，且项目永久宏不含REV_AUTOMATION。发布前核对实际能力不存在，不能只靠面板隐藏。

## 2. AI/CLI打包到指定路径

使用Python 3.10+。已有编辑器使用live，不启动第二个Unity争用工程。先确认目标平台支持、Windows IL2CPP模块、Visual C++工具链、启用场景与真实AB资源均就绪。

```powershell
py -3.13 Revolution.RevCLI/rev.py --project D:/Game --mode live --timeout 3600 build player --target StandaloneWindows64 --path D:/Builds/Game/20261031-01/Game.exe --backend il2cpp --automation --frame-timing
```

开发诊断包再加 --development。backend支持current/mono/il2cpp。target须与活动平台一致，否则先调用build.target并等待重载完成。build.player不负责生成项目AB，项目构建管线须在Player之前完成依赖校验和AB构建。

输出必须是专用空目录下的完整路径。允许工程外目录，拒绝覆盖旧包、目录链接及工程Assets/Packages/ProjectSettings/Library/Temp等目录。不要为重试删除用户旧包，另选新目录。

返回真实BuildReport：result、errors、warnings、seconds、bytes、backend、buildId。仅Succeeded且errors=0为成功；输出旁写rev-build.json，包含构建身份、不含凭据。backend、Frame Timing Stats、IL2CPP编译配置在finally恢复；编辑器崩溃时不承诺finally执行，应核对项目设置后继续。

框架通用的 MCP 转发示例见下。RevGame 的编辑器构建走本页前面的项目 RevCLI 入口。

```json
{"target":"editor","action":"build.player","arguments":{"target":"StandaloneWindows64","path":"D:/Builds/Game/20261031-01/Game.exe","backend":"il2cpp","development":false,"automation":true,"frameTiming":true},"intent":"构建独立IL2CPP性能测试包"}
```

构建耗时可能数分钟，客户端使用足够timeout。超时不代表构建没有发生，应读取同一工单和BuildReport，不盲目重复构建。

## 3. 启动、连接、退出

```powershell
py -3.13 Revolution.RevCLI/rev.py player launch --executable D:/Builds/Game/20261031-01/Game.exe --directory D:/Evidence/Game/session-01 --port 18766
py -3.13 Revolution.RevMCP/rev_mcp.py --runtime-endpoint D:/Evidence/Game/session-01/runtime.json serve
py -3.13 Revolution.RevCLI/rev.py player status --directory D:/Evidence/Game/session-01
py -3.13 Revolution.RevCLI/rev.py player stop --directory D:/Evidence/Game/session-01
```

launcher首版只支持本机Windows exe。directory每次用新的空目录。可通过--arguments传JSON字符串数组，例如窗口宽高；不允许覆盖保留的自动化、日志参数或使用batchmode/nographics测渲染。

launch返回endpointPath、pid、sessionId、launchId、buildId等身份，不返回token。runtime.json含本机凭据，只放忽略目录，不入库、不粘贴到报告。启动失败只终止本次创建的子进程；stop通过校验过的HTTP会话调用runtime.quit，不接收任意PID强杀。stopped表示已接受退出且运行时桥已清除本次endpoint；进程最终退出仍需由宿主观察，崩溃不能当正常收尾。

MCP也可直接rev_call target=cli，action=player.launch/player.status/player.stop。launch参数为executable、directory、可选port、arguments、timeout；后两项只需directory。启动后用返回endpoint建立独立Player的MCP会话，不把Editor会话误当Player。多个实例用不同端口和会话目录。

## 4. 必须展示真实调用过程

每次连接先rev_discover，确认运行实例、能力和GM。然后rev_call查询runtime.identity、业务状态与隔离状态。使用rev_run执行带断言和finally的计划。向用户展示实际工具名、关键参数、目的和结果；未执行的步骤标未执行，不把直接CLI/Hub调用冒充MCP工具。

GM仍使用完整注册名称和discover返回的参数schema。运行时桥调用玩家同一业务入口；接受请求不是完成。编译/域重载或切换Player会话后重新发现。Editor的build.*、scene.*、game.perf.*等Editor专用接口不会自动出现在Player中。

## 5. 性能采样API

RevRuntimeAutomation.EnablePerformance启动轻量采样；PerformanceSnapshot返回最近最多2048帧的窗口快照；DisablePerformance释放Recorder。面板建议每0.5秒读取一次，关闭时停止文字更新；正式测量期间隐藏面板。采样器不会修改VSync、帧率上限、分辨率或游戏难度。

runtime.performance.enable / snapshot / disable 对应上述功能。

runtime.performance.begin接收seconds（1～600）和warmup（0～60，默认0），返回唯一runId。runtime.performance.state是只读查询，可用于有界until；runtime.performance.cancel协作取消并保留cancelled状态。begin只接受作业，最终必须核对同一runId、status=completed、success=true、frames>0、seconds达到请求、errors=0、cancelled=false，再另做业务负载和资源回收断言。

```json
{
  "name":"独立Player十秒采样",
  "steps":[
    {"target":"game","action":"runtime.identity","arguments":{},"expect":[{"path":"/data/editor","equals":false},{"path":"/data/backend","equals":"IL2CPP"}]},
    {"target":"game","action":"runtime.performance.begin","arguments":{"seconds":10,"warmup":2}},
    {"target":"game","action":"runtime.performance.state","arguments":{},"until":{"path":"/data/status","equals":"completed","timeoutSeconds":30,"intervalSeconds":1},"expect":[{"path":"/data/success","equals":true},{"path":"/data/errors","equals":0}]}
  ],
  "finally":[
    {"target":"game","action":"runtime.performance.cancel","arguments":{}},
    {"target":"game","action":"runtime.performance.disable","arguments":{}}
  ]
}
```

这是采样链路示例，不包含游戏造局或业务清理；正式计划必须在此前接项目隔离与固定负载，在finally接项目回首页/复位。截图与GIF在计时窗口外采集。

## 6. 指标口径

FPS=窗口帧数/墙钟秒，保留P50/P95/P99/max与超过12.5/16.67/33.33ms的比例。CPU、渲染线程、GPU并行，不能相加，也不从整帧扣EditorLoop计算所谓真实FPS。

Draw Calls/Total Batches/SetPass/三角形/顶点使用ProfilerRecorder。动态/静态合批/Instancing详细计数在Release中可能不可用。每项有available、value、unit；缺样=-1，不是0。主/渲染线程从纳秒转换为毫秒；内存字段为字节，非进程全部内存。GC Allocated In Frame的0值不能在没有有效性探针时用来承诺全局零GC。

GPU只接收新时间戳且正有效值的FrameTiming，记录gpuSamples；无样本保留-1。Frame Timing Stats在非开发包须启用。窗口焦点、分辨率、设备/API、构建ID、VSync和帧率上限随结果记录；unfocusedFrames非0应单独分析，不把后台样本与前台样本混成优化收益。

固定测量每秒预留1000帧容量，超过容量明确失败，不截断。采样循环不排序、不写CSV/JSON、不录制Profiler；结果只在窗口外汇总。查询/面板本身有开销，需独立做开启与关闭对照。

## 7. 接入职责与平台边界

框架提供构建、运行时桥、进程身份、通用计数器与有界测量。项目负责存档隔离、真实业务造局、规则断言、UI/资源预算和正式流程清理。不要把项目GameFlow或81棋夹具搬进框架。

Player HTTP使用127.0.0.1、随机token与session；业务在主线程执行。Windows IL2CPP必须实包验证裁剪、中文参数、JSON、截图与跨场景注册，不把Mono/Editor成功当IL2CPP通过。Android需另验HTTP支持、安装启动和端口转发；WebGL没有此HttpListener通道。

真机验收必须使用真实图形Player，固定输入、画质与资源，分别报告开发包/非开发包、冷启动/稳态/热态、规则通过/性能预算。报告保留全部轮次、取消和失败原因。RevGame不生成ZIP、不导出Profiler录制或内存快照，机器证据放.codex/work。


## 8. 本次接入发现的问题

- 长AB构建的回执可能早于新心跳，连续计划下一步误判桥离线。RevClient现在对仍打开的编辑器有界等待最多15秒恢复心跳；等待不创建/重发工单，也不会另外启动batch Unity。
- BuildPipeline会保存临时PlayerSettings，finally恢复内存值后还需SaveAssets落盘。默认值可能序列化为显式字典项，语义与原设置一致。
- 字体导入器生成的Font.material与普通业务材质需要区别。校验只识别同一Font资产实际持有、使用GUI/Text Shader的材质；不能把Editor HideAndDontSave对象手工塞进Always Included。项目自定义材质仍须满足原Shader门禁。
- Unity 2022.3 Player的总批次原生标记可能名为Batches Count；采样器支持该明确别名，两种名字均缺失仍报N/A。
- RevGame实例关闭了AB自动首包复制，因此ab.build完成不等于资源已发布。Player构建前须由项目管线发布并核对StreamingAssets真实文件。
- 本机VS2026被Unity 2022.3.15f1c1识别为UNKNOWN。vswhere发现VC组件不等于IL2CPP可用；需要实际BuildReport成功才能验收。

Python自动化回归：CLI 32项、MCP 22项通过。运行时代码与构建适配通过工程外Unity程序集编译；独立包端到端记录在RevGame验收报告中，Mono结果不得替代IL2CPP、Android或长期热态验收。
