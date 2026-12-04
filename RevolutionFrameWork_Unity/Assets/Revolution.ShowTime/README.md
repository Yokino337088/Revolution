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

把蓝图缓存起来。关闭界面、退出游戏域或取消展示时调用 `player.Dispose()`，也可以通过 `RevScopeHandle.Own` 登记。同一蓝图回放时创建独立槽位表。通过 `keepPosition: true` 保留有效的阶段和秒数。

框架 Demo 仓库可在样板场景运行 `演出/演示 2d` 或 `演出/演示 3d`。项目开发环境用 `RevShowTimeAutomation.Attach` 显式打开 GM 和 MCP 控制，释放时注销。 [从零开始的完整使用说明](https://github.com/Yokino337088/Revolution/wiki/演出系统)
