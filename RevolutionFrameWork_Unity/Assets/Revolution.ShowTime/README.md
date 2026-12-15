# Revolution.ShowTime

ShowTime 是 Revolution 的可选演出扩展。C# 声明入场、待机和退场，运行时把同一份蓝图绑给不同的演员、相机、材质或粒子。支持透视及正交，场景与 UI 仍用各自的渲染方案。

先安装 Revolution 核心，再安装 `https://github.com/Yokino337088/Revolution.git#showtime` 或导入 `Revolution.ShowTime.unitypackage`。

```csharp
using Revolution.ShowTime;

var take = RevShowTime.Create("开场")
    .Entrance(1.2, shot => shot.Move("subject", 0, 1.2, Vector3.left * 2, Vector3.zero))
    .Build();
var player = RevShowTime.Open(gameObject);
player.Play(take, new RevShowTimeBindings().Set("subject", subject));
```

把蓝图缓存起来。关闭界面、退出游戏域或取消展示时调用 `player.Dispose()`，也可以通过 `RevScopeHandle.Own` 登记。同一蓝图回放时创建独立槽位表。普通属性轨可通过 `keepPosition: true` 保留有效的阶段和秒数。含前向轨的蓝图请从头重播。

框架 Demo 仓库可在样板场景运行 `演出/演示 2d` 或 `演出/演示 3d`。项目开发环境用 `RevShowTimeAutomation.Attach` 显式打开 GM 和 MCP 控制，释放时注销。 [从零开始的完整使用说明](https://github.com/Yokino337088/Revolution/wiki/演出系统)

## 0.2.0 · 一次安装，按需装配

```csharp
var preview = RevShowTime.Portrait(view, pivot, card); // Camera、独立转轴、RawImage
preview.EnableDrag();                                  // 需要 uGUI 事件系统
var lights = RevShowTime.Lighting(key, fill, rim);       // 三个不同节点上的方向灯
lights.Blend(.5f);                                      // 0 暖阳，1 月夜
var history = RevShowTime.History(RenderTextureFormat.ARGB32, player);
#if UNITY_EDITOR || DEVELOPMENT_BUILD || REV_AUTOMATION
var tools = RevShowTimeAutomation.AttachStage(player, preview, lights, history);
#endif
```

- 按需要删掉对应行。纯卡片用 `RevShowTimeAutomation.AttachStage(portrait: preview)`。产物仍为一个 ShowTime 包。自定义程序集接卡片时引用 `UnityEngine.UI`。
- 每次相机完成绘制后，可用 `history.Record(view, preview.Texture, actorId, shotId, elapsed)` 留图。自定义合成用 `Begin` 取得可选的 `Previous` 和独立的 `Write`，绘制后 `Commit`，异常或跳过时 `Cancel`。这只管理历史，不替代项目的时域抗锯齿算法。
- `LightColor`、`LightIntensity`、`ShaderColor`、`BlendShape` 支持定位和归还。`Frame<T>` 只在实际提交时回调，`RefreshFrame()` 原地重采，不重放通知。前向轨在整份会话结束时逆序收尾。
- 离开先取消渲染回调并注销 tools，接着释放 player，再释放 history、lights、preview。独立开关卡片或灯光时也先撤销旧工具登记，再用剩余模块重挂。
- 开发态样板执行 `演出/演示 studio`，再试 `python rev.py --project <工程> showtime portrait yaw 30`、`showtime light blend 0.5` 和 `showtime history state`。最后执行 `演出/清理演示`。
