# RevGame 主线程准备和交付

先读项目规则，再查 `GameBootstrap.Update/LateUpdate` 与 `Assets/Revolution/Runtime/RevTask/RevFrameScheduler.cs`。新插件不能替旧项目安装运行时代码。以 [RevGame 36672d96](https://github.com/Yokino337088/RevGame/commit/36672d96) 和 [Revolution f8c4456](https://github.com/Yokino337088/Revolution/commit/f8c4456) 为追溯起点，按目标工程版本适配。

## 先找正式结果的所有者

- 远征 `BattleLogic` 复核域与遮挡，`BattleService.PrepareTactics` 申报射界、覆盖和整队。`Draft.Take` 到点复核版本、眼气与冷却，输入不符整份重算。第一章首回合布阵只准备静态文字，保留首击和预警时刻。
- 无尽 `EndlessLogic` 复核局次与换景，`PrepareMarch` 提前整理出生序和行军前缀。低位槽复用仍按出生编号排队。射线只缓存静态矩形，备用对象不足不得阻塞开战。
- 九路 `PollComputer` 在原等待期用 `RunPredicted` 试算，`AdaptWidth` 在每块一至八点间调整。`FinishSlices` 到原定时刻补尾。只求冠军的剪枝不能用于完整排名。权威帧、棋钟、输入发送、伤害与真实表现不能延后。

## 观察与清理

已有断言交给 GitHub Actions。用户明确委托本地时，先通过项目 RevMCP 发现实际注册和环境，调用同名 GM，用 `finally` 清理隔离会话及临时状态。

| 命令示例 | 核对与清理 |
|---|---|
| `性能/调度自检` | 无参数，独立实例预期 passed 为真、trace 为 123，结束自动关闭 |
| `性能/分片状态` | 无参数，dispatchFrame 对应最近完成的派发。查 limitMs、peakBlockMs、overruns、invalidated 和 longestWait。用 formationPartial、marchImmediate 和编辑器 lastSearchNeededTail 查到期补算 |
| `性能/单核固定输入` | 无参数，仅隔离 Editor。先比整队名单和冷却作废，再看相同输入的局部耗时 |
| `测试/无尽/endless.save-recovery-check` | 无参数，临时存档检查连续出生和低槽复用，核对自动清理 |
| `性能/首战开始 -1 0` | 编辑器隔离大厅，借用上限负一不限、停留零帧。正式开战后读 `性能/首战结果`，最后调用 `性能/首战清理`，后两条均无参数 |

不要混用查询帧和派发帧。独立自检、规则对照和真实设备成绩分开报告。操作顺序、图例与诊断见 [项目 CPU 案例](https://github.com/Yokino337088/RevGame/wiki/备战时先算什么，开战时怎样准时交付) 和 [框架教程](https://github.com/Yokino337088/Revolution/wiki/怎样按帧负载和使用期限调度主线程任务)。

## 无尽战斗对照

在已获委托的隔离实局用 `测试/无尽/endless.feedback` 查 sampleFrame、arena.feedbackFrame 和三类 Written / Read 序号。比较 ringOverwritten、textPeak、refilled、labelFormats 和 spatialBuilds，区分环溢出、待显示文字、额外备用和实际复用。`测试/无尽/endless.ecs-rules` 覆盖同桶击杀与复活。两条均无参数。原帧处理死亡、弹道、受击，只有备用补充走后续低优先级。按项目门禁清理，返回大厅核对 volleyHeld。

## 下一固定步

远征仅轻载提前一轮试盘，无尽只预读有来敌的行，实时复核存活和阻挡。编辑器 `性能/分片状态` 查看 formation 与 march 的 P95Ms、Risk、RecentFit、Probe、AcceptedBatches、DiscardedBatches。未满二十块时不要解释覆盖率。`测试/无尽/endless.march-blockers-check` 无参数，对照逐格扫描和移动失效。详情查项目性能专题的「下一固定步与成本反馈」。

## 准备成本与正式补算

编辑器 `性能/分片状态` 无参数。按同一局起止差值读取 formation 和 march 的 WorkMs、DiscardedMs、TailMs。整队计完整回退或试盘尾部，行军计核对与补排。`性能/调度自检` 的 costs 覆盖作废、取消、补算与复位。

## 活跃特效统一寿命检查

`BattleEffectView.CheckLifetimes` 覆盖投射物和范围效果，`性能/分片状态` 的 watchedEffects 只统计活动检查项。检查提前结束、暂停、同帧复借和退场清零。用 `性能/齐射画面对照` 核对原时刻的三个图层与回池。

## 共享字体版本与飘字缓存失效

`BattleEffectView` 按实际字体共享版本。`性能/分片状态` 的 trackedFonts 包含池中存活实例使用的字体。检查同帧新增字形、相机变化、旧文字回池及换字体复借，不得延迟飘字。

## 驻场棋子增量同步

无尽 `测试/无尽/endless.feedback` 的 arena.stationarySkips 是稳定分支跳过次数。配合 `测试/无尽/endless.guard-view-check` 核对移位、原位升星、受击、锁定和离场后的绑定。按同负载比较 SyncPieces 耗时。

## 无尽手牌按槽刷新

`测试/无尽/endless.feedback` 的 stableCardSlots 统计跳过重绑的槽次。检查同名卡前移、拖动松手、金边恢复、升级、图集迟到和停留一秒后的完整复核。不要延后离散事件或重置进行中的动画。

## 无尽密集渲染分层采样

无参数 GM `性能/无尽渲染造局` 仅隔离布阵使用，等待 24 道剑气、12 盾和 480 敌及血条后调用 `性能/无尽渲染采样`，轮询 `性能/无尽渲染结果`，核对 done、error、coveredPixels 与各组样本。结果图仅留项目忽略目录。退出隔离 Play 并解除测试存档。

## 剑气外圈按贡献计算

无尽剑气在 `EndlessSwordAura.shader` 里先算外圈权重，保留原刃数、半径和旋转时钟。用渲染造局的组合图核对四通道，记录任一通道差异。

## 剑气外切几何对照

隔离渲染造局后，`性能/剑气几何 true` 切换十六边形，`性能/剑气几何 false` 恢复四角。采样中禁止切换，离场自动释放。当前 PC 基线采用四角。

## 敌群图集透明边界实测

`性能/敌群裁边 true` 返回各序列帧的保留面积比例，false 恢复。全为 1 时没有启用裁边，不能把同图结果当优化收益。

## 无尽敌群视口保守裁剪

隔离渲染造局后 `性能/敌群视口 false` 把前 120 名移到屏外并保留全量提交，true 开启保守剔除。检查 culled、enemies、barCount 与组合图，重新造局或退出恢复。

## 剑刃缓存与能量场分层对照

先用隔离渲染造局。`性能/剑气分层 0 1250 0` 是原图，第一参数 256 为四向 RGBA8，512、1024、2048、4096 为 RGHalf。第二参数是相位毫秒 0 至 7200000，第三参数是闪光百分数 0 至 100。`性能/无尽渲染结果` 查询。复验相邻帧、长相位和闪光，结束返回大厅，关闭隔离 Play。

## 逐刃独立方向与长相位验收

`性能/剑气分层 0 3600000 0` 为原图，`性能/剑气分层 262 3600000 0` 为场地实际材质。核对 productionR8、auraCount、auraPeak、图像各通道与时间。257 单通道，258 四向逐刃校正，259 隐式采样，260 单通道圆内，261 原贴图圆内。只在隔离造局用，测完返回大厅。

## 真实交火的相机与图层计时

隔离 Editor 中用 `性能/交火采样 false` 从大厅进第三章，true 从新炎环阵构造三巡回二十级高密度战斗。用 `性能/交火结果` 查 finished、error、rules 与 drawStats。中止调用 `性能/交火停止`，最后回大厅退出隔离。

## 透明绘制的连续分段与复用

隔离编辑器 GM `性能/保序网格检查` 无参数，五个四边形预期四个连续段，清空后一个。诊断排序按相机层次与深度，保留原序号处理同分，遇到未知属性或排序组必须保守回退。

## 三层弹道同帧合批对照

`性能/交火采样 false 1` 为远征，true 1 为无尽。观察 images、projectileInputs、projectileSegments、projectileBuildMs、projectileTrialMs 和 projectileOriginalMs。检查第一帧与末段淡出，不能根据显式段数直接启用。

## 战斗数字与描边同帧对照

`性能/交火采样 false 2` 对照第三章数字，true 2 为隔离无尽。查看 textInputs、textSegments、textBuildMs、textOriginalMs、textTrialMs、unsupportedText、images。用 `性能/交火停止` 取消，不修改正式文字和动画。

## 弹道静态几何缓存

隔离编辑器 `性能/交火采样 false 3` 为远征，true 3 为后期无尽。层一为重建，层三启用缓存。读 projectileGeometryHits、projectileStaticSegments、BuildMs、OriginalMs、TrialMs 与 images。缓存命中不代表实战提速。

## 伤害数字正文和四向描边预烘焙

`性能/交火采样 false 4` 对比原文字与分层预烘焙。远征和无尽后期绘制中位数均上升，六帧边缘均不一致，保留原文字。检查 unsupportedText、bakeMs 和 images，跳过的输入不计为通过。
