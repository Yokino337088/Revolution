# Revolution.RevCLI 2.0

Python 3.10+ 标准库 CLI，通过 Unity 主线程桥调用编辑器、GM 和测试。新增场景/对象/组件/资产/Importer/Prefab/项目设置、Console/编译、Test Runner、Player 构建、运行时 UI/截图，以及流程引用、断言、有界轮询和 finally 清理。

2026-10-31 增量：`transform.get/set`、`gameobject.primitive`、`shader.list`、`material.inspect/create/clone/set`，完整参数预检、Undo/Prefab与GUID约束；MCP按需发现与紧凑目录，活动窗口预算/缓存/虚拟化。新教程：[通用Unity扩展](../Revolution.Document/自动化工具/RevCLI与RevMCP通用Unity扩展使用说明.html)、[提速与窗口](../Revolution.Document/自动化工具/RevMCP提速与活动窗口优化使用说明.html)；Skill：`Skills/revolution-unity-editor/`。

2026-11-01 运行时：`runtime start` 后用 `game gm` / `game call` / `game gms` 直连游戏调 GM、点 UI，编辑器 Play 与独立 Player（`--session`）通用。怎么在 CLI 和 MCP 之间选，见 [RevCLI 与 RevMCP 怎么选](../Revolution.Document/自动化工具/RevCLI与RevMCP怎么选.md)。

2026-11-01 全链路：`connect` 重启恢复、`scene.compose` 一份 JSON 搭场景、`script.create/attach` 写脚本挂载、`scene.capture` 看画面、动画、烘焙、包管理、Excel 预览、AB 问题清单、`ship` 一键打整包。详见 [全链路开发与重启连接](../Revolution.Document/自动化工具/RevCLI全链路开发与重启连接使用说明.html)；Skill 配方在 `Skills/revolution-unity-editor/references/`。

2026-11-01 增量：编辑器操作（场景/UI 面板/Prefab/资产/构建/打包/AB/Excel/热更）默认走 RevCLI；运行时 GM 也可用 `game gm` 直接调，RevMCP 为可选项。新增 `ui.create`、`rect.get/set`、`prefab.apply/unpack`；`daemon start` 后调用中位数约 201ms（无常驻 329ms）。用解释器路径直调 `rev.py`，不要用 `rev.cmd` 或 `py` 启动器。详见 [CLI 优先工作流](../Revolution.Document/自动化工具/RevCLI优先工作流使用说明.html)。

> **关于名字**：本目录原名 `Revolution.Automation`，因为"automation"容易和游戏内的自动化玩法混在一起，现改名为 `Revolution.RevCLI`。
> 目录、文档、工作流和参数（`--cli-root`）都已同步；Python 包名仍是 `revautomation`，那是内部 import 名，不影响对外使用。
> 发布分支沿用 `automation` 名称，避免已经克隆过的人失效。

开工和电脑重启后，让 AI 跑 `connect`（可重复执行）：它会体检环境、打开 Unity、等编译、起常驻服务并核对能力，不用先手工开 Unity。下面命令从仓库根目录执行：

```powershell
$project = '<本仓库绝对路径>/RevolutionFrameWork_Unity'
$env:PYTHONIOENCODING = 'utf-8'
python Revolution.RevCLI/rev.py --project $project connect
python Revolution.RevCLI/rev.py --project $project doctor
python Revolution.RevCLI/rev.py --project $project --mode live commands --live
python Revolution.RevCLI/rev.py --project $project --mode live editor coverage
python Revolution.RevCLI/rev.py --project $project --mode live scene list
python Revolution.RevCLI/rev.py --project $project --mode live gameobject find --query Canvas
```

## 技术美术

`ta inspect/render/bake/profile/frame-events/frame-analyze/shader-source` 覆盖素材检查、烘焙、GPU 计时和绘制事件分析。先用 `commands --live --query ta.` 查看当前工程能力。`ta frame-analyze` 读取实际 Pass、纹理、渲染状态和工程源码定位。可读颜色目标用 `--set preview=true --save <PNG>` 保存，抓帧需传 `--confirm`。 [帧调试说明](../Skills/revolution-ta/references/frame-analysis.md)

## Unity Console 与编译

```powershell
python Revolution.RevCLI/rev.py --project $project --mode live editor console --severity error --limit 50
python Revolution.RevCLI/rev.py --project $project --mode live editor console --severity warning --query Config --offset 0 --limit 20
python Revolution.RevCLI/rev.py --project $project --mode live editor compilation
```

`editor console` 读取 Console 保留的消息。按级别、消息或源文件筛选后分页，返回 Unity 原文、文件、行列和级别。Unity 面板的搜索、级别过滤和折叠不会限制这项查询。每页都保留完整 JSON，`data.total` 是匹配总数，`data.truncated` 表示还有下一页。

`editor wait` 等待导入与域重载稳定。Unity 报告编译失败时命令以非零退出，本次编辑器进程内已完成的诊断随错误 JSON 一并返回，包含 `data.messages`。用 `editor compilation` 核对 `requestId`、`finished`、`compiling`、`failed` 以及每条诊断。修复后重新执行同一项目的刷新、重编和等待，再核对新的工单。

多步同步操作走 `batch.call`，一次往返顺序执行最多 64 步。支持 `payload` 对象，并兼容已有的 `payloadJson`。用 `id` 命名步骤，通过 `{"$ref":"前序ID#/data/字段"}` 传入结果值，数组、对象和布尔值保留原类型。`expect` 支持 JSON Pointer 的 `equals` 与 `exists`。返回每步 `elapsedMs` 和 `dataJson`。

```powershell
python Revolution.RevCLI/rev.py --project $project --mode live batch call --json Revolution.RevCLI/examples/ui-compose.batch.json --validate-only
python Revolution.RevCLI/rev.py --project $project --mode live --full batch call --json Revolution.RevCLI/examples/ui-compose.batch.json
python Revolution.RevCLI/rev.py --project $project --mode live ui layout --object-path RevBatchCanvas/Icon
```

`--validate-only` 检查结构、前序引用、动作参数名和同帧限制，不创建对象。真正执行时再解析引用值、验证目标与确认权限。默认遇错即停，`stopOnError: false` 可继续独立步骤。RevCLI 有步骤失败时返回非零；已经完成的步骤由调用方按需清理。跨帧等待、Play、编译及构建仍走 `pipeline` 或 RevMCP。

`ui.layout` 读取 RectTransform 到根的父级链、CanvasGroup、最近/根 Canvas 的排序、实际采样纹理及可投影时的四角与屏幕范围。遇到 Prefab Mode 中的对象，使用当前选择的实例 `--id`。该动作只读取状态，不刷新布局。屏幕范围用于定位，真实命中仍查 `ui.dump` / `ui.click`。

## 临时文件用完即删

- 日常查询、UI、GM 和计划直接读取本次响应。AI 使用内联参数或标准输入传计划，需要临时输入文件时放系统临时目录，最后一次读取后在 `finally` 永久删除自己创建的文件。
- 在线 Editor 的 HTTP 请求和回执通过内存传输，域重载用 Unity 会话恢复。显式后台查询的身份回执，以及测试、场景等动作需要跨步骤读取的中间文件，存放在工程外的系统临时目录。项目内的 `Library/RevolutionAutomation` 保留桥接地址、诊断、兼容文件桥和运行时截图。正式 JSON、截图、GIF 或报告使用调用者明确指定的位置。
- 临时截图和兼容工单交付后立即删除。取消、失败也执行收尾，原动作仍在跑时先等终态。窗口关闭时停止活动采集，活动文件供实时窗口读取，读完即删。
- 升级 Unity 桥、RevCLI 和 RevMCP 后重启常驻工具。检查遗留占用用 `storage.status`，用 `storage.prune` 默认预览，`dryRun=false` 应用工具识别的回收。

## 后台工单与 UI 命中

长任务可提交到在线 Editor，拿到工单 ID 后再等待或查询。提交时的 `--timeout` 是任务期限，查询时的 `--timeout` 是本次等待期限。

```powershell
python Revolution.RevCLI/rev.py --project $project --mode live --timeout 300 test run --test-mode EditMode --detach
python Revolution.RevCLI/rev.py --project $project --mode live job <工单ID>
python Revolution.RevCLI/rev.py --project $project --mode live --timeout 60 job <工单ID> --wait
python Revolution.RevCLI/rev.py --project $project --mode live job <工单ID> --cancel
```

提交回执只确认 Editor 接受请求。等待超时或请求取消后可以继续查同一个 ID。首次读取终态会释放内存结果并永久删除 Library 内的临时身份文件。需要保留完整结果时，在领取终态的同一次命令使用 `--output <文件>`。普通同步调用优先走内存。

Play 中可查询屏幕点或指定控件中心的命中顺序。返回每个 Raycaster、命中对象、点击接收对象和可交互状态。坐标以左下为原点。此查询不会发送输入事件。场景查找可以组合组件、Tag 和 Layer。

```powershell
python Revolution.RevCLI/rev.py --project $project --mode live ui raycast --screen-x 780 --screen-y 480
python Revolution.RevCLI/rev.py --project $project --mode live ui raycast --id instance:12345
python Revolution.RevCLI/rev.py --project $project --mode live gameobject find --type Canvas --tag Untagged --layer UI
```

在 `pipeline` 和 `rev_run` 内嵌 `batch.call` 时，批处理步骤 `payload` 中的 `$ref` 由 Unity 解析，作用域为当前批次。外层引用用于批次配置、整个步骤表或旧式 `payloadJson` 字段。

设计参考了 Unity 官方 CLI 的后台工单生命周期、Coplay 的组合式场景查找，以及本地 Unity True CLI 的 EventSystem 命中诊断。 [Unity CLI 工单](https://github.com/Unity-Technologies/skills/blob/main/skills/unity-cli/references/integration-advanced.md) · [Coplay 工具参考](https://github.com/CoplayDev/unity-mcp/blob/beta/website/docs/reference/tools/core/index.md)

commands.json 是离线说明，commands --live 才是实际安装能力。2026-10-22 示例工程有 122 个 Editor 动作，另 3 个 Python 动作为 editor.launch/editor.wait/scenario.validate；20 个 Revolution.Tools 菜单都有映射。覆盖表用于发现漏接线，不意味着所有第三方控件或未来新增功能自动可用。

需要一句话 Agent 测试、GM 动态工具、独立开发版 Player、外部 CLI/Python，使用相邻的 [Revolution.RevMCP](../Revolution.RevMCP/README.md) 与 Skills/revolution-ai-automation。

显式登记的外部工具也可在 RevCLI 离线执行。`rev.py external --manifest <可信清单> discover` 列出可用动作。`rev.py external --manifest <清单> call <动作ID> --json -` 从标准输入读取数据，沿用 RevMCP 的参数和确认校验。可选 Fantasy 的使用示例见 [联动 Skill](../Skills/revolution-framework/references/fantasy-integration.md)。

完整的新手使用说明（操作示例、参数契约、pipeline、旧 scenario、报告与故障处理）：

- [HTML 文档](../Revolution.Document/自动化工具/Revolution自动化工具使用说明.html)
- [Markdown](../Revolution.Document/自动化工具/Revolution自动化工具使用说明.md)
- [RevMCP HTML](../Revolution.Document/自动化工具/RevMCP使用说明.html)

参数可用 call 动作ID --json 参数文件，避免 PowerShell 转义中文和复杂对象。全局选项 --project/--mode/--timeout/--confirm/--output 放在子命令前。Python 直接导入 revautomation.client.RevClient 可复用同一协议。

```powershell
python Revolution.RevCLI/rev.py --project $project --mode live --output result.json call component.get --json inspect.json
python Revolution.RevCLI/rev.py pipeline Revolution.RevCLI/examples/editor-inspect.pipeline.json --validate
python -m unittest discover -s Revolution.RevCLI/tests -v
```

Unity 接线位于 Assets/Revolution/Editor/RevAutomation，运行时共用模块位于 Assets/Revolution/Runtime/RevAutomation。仅复制 Python 不会自动安装 Unity 代码。已有工程使用 live，关闭工程后才可 batch 执行允许的资产动作；游戏 scenario 必须未暂停的图形 Play。

执行结果默认通过终端返回，`--full` 可展开完整 JSON。旧文件桥的临时工单在领取终态后立即永久删除。只有明确传 `scenario run <文件> --report-dir <项目文档目录>` 时才导出报告，导出完成后回收逐轮中间文件。超时后通过原 ID 和实际状态核对，工具不会自动重放变更。

截至 2026-10-22：Python 19 项与 Unity EditMode 24 项通过；真实 MCP 到 Editor 的按钮、GM、断言、PNG、清理链路已运行。详见文档中的脱敏验证记录。

## 🎬 ShowTime 0.2.0 单包展台

框架仓库在 SampleScene 进入 Play 后开启 `runtime start`，再执行 `python rev.py --project <工程> game gm "演出/演示" studio`。自有项目在开发态使用 `RevShowTimeAutomation.AttachStage(player, portrait, lighting, history)` 登记实际持有的对象。只需预览时可单独传 `portrait: preview`。一次只开放一套工具，切换前释放旧登记。每条命令均可在最后追加 `--session <目录>` 指向开发版 Player。

```powershell
python rev.py --project $project showtime advance 2.25
python rev.py --project $project showtime portrait yaw 30
python rev.py --project $project showtime light blend 0.5
python rev.py --project $project showtime history state
python rev.py --project $project game gm "演出/清理演示"
```

### 🕹️ 单一 ShowTime 命令入口

| RevCLI 在 `showtime` 后的参数 | 运行时动作 | GM 完整命令 | 观察结果 |
| --- | --- | --- | --- |
| `state` | `showtime.state` | `演出/查询` | 查看阶段、秒数、`forwardOnly`、`frames` 与 `cues` |
| `refresh` | `showtime.control`，操作 `refresh` | `演出/重采` | 重采当前阶段前向轨，秒数和通知数保持 |
| `portrait state` | `showtime.portrait.state` | `演出/卡片查询` | 输出尺寸、角度、连接和拖动状态 |
| `portrait yaw -30` | `showtime.portrait.yaw`，`degrees` | `演出/卡片转向 -30` | 相对原始姿势的角度，传零回正 |
| `portrait resize 512 512` | `showtime.portrait.resize`，`width`、`height` | `演出/卡片尺寸 512 512` | 各边 1 至 4096 像素，受设备上限约束 |
| `light state` | `showtime.light.state` | `演出/布光查询` | 三盏灯的实际强度与开关状态 |
| `light blend 0.5` | `showtime.light.blend`，`mix` | `演出/布光混合 0.5` | 在两端配方间混合，比例 0 至 1 |
| `light restore` | `showtime.light.restore` | `演出/布光还原` | 回到借用前的灯位，比例为 -1 |
| `history state` | `showtime.history.state` | `演出/历史查询` | 提交次数、读写状态与最近拒读原因 |
| `history reset` | `showtime.history.reset` | `演出/历史重置` | 在两帧之间清空读取资格，未归还时拒绝 |
| `game gm "演出/展台自检"`（直接接在全局参数后） | 样板场景 GM | `演出/展台自检` | 开发态使用隔离对象，成功返回 `stage restored` |

RevMCP 会在第一步之前预检整份计划。先运行同名样板并重新发现动作，确保工作室的卡片、灯光和历史已登记。样板可使用 `python Skills/revolution-showtime/scripts/showtime_plan.py studio` 生成 RevMCP 计划，按授权选择是否执行。`--capture` 在工作室模式使用游戏截图。业务项目替换示例 GM。清理后只关闭本次开启的运行服务和 Play。前向轨拒绝跳秒和继承已有进度，重拍从起点使用相同时钟推进。完整接线见[演出系统](https://github.com/Yokino337088/Revolution/wiki/演出系统)。

## 在线编辑器的组合操作

用 Python 3.10 以上版本，先核对工程路径。下列命令不启动 Unity，不切换 Play，也不出包。旧常驻进程还未加载新版本时加全局 `--no-daemon`。

```powershell
python Revolution.RevCLI/rev.py --project $project --mode live editor read editor.status scene.list editor.compilation
python Revolution.RevCLI/rev.py --project $project --mode live --timeout 420 editor verify-compilation
python Revolution.RevCLI/tests/benchmark_editor_reads.py --project $project --samples 10
```

`editor read` 只接受示例中的三个无参数只读动作，1 至 64 步，同帧返回有序结果。读取上次诊断不能代替主动编译。构建设置单独读。组合编译先确认原工程空闲编辑态，刷新等待后主动重编一次，再等稳定并核对会话、工单、完成标记与错误。成功保留各步耗时，传全局 `--full` 查看各步原文。超时保留已取得的工单号，先查原请求，禁止盲目重发。

对照脚本仅通过项目 RevCLI 查询编辑态。排除首轮预热，逐轮交换顺序，核对所有返回数据，计算进程端到端耗时、输出大小和 CLI 调用数。固定现场且不运行其他任务，记录平台与活动窗口状态。结果不代表帧率或网络请求数。
