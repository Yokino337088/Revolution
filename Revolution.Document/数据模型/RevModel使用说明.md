# RevModel 数据模型使用说明

RevModel 持有游戏运行中的一份数据快照。开发者定义字段、初值和哪些操作能提交。框架在真实变化后递增版本、刷新观察者、安排保存，并在所属域退出时释放数据。

## 一局内的数据

把经常一起变动的字段放进同一个小值类型。状态在业务提交点一次写入。下面的棋局模型用一个整型表示棋子数，和进局时拿到的 RevScope 同寿命。

```csharp
RevModelStore<int> pieces = RevModel.CreateScoped(0, matchScope, observerCapacity: 1);
RevModelView<int> view = pieces.View;

// 可在面板、长生命周期观察方或测试中持有一次订阅。
using RevModelSubscription subscription = view.Subscribe(Refresh);
Refresh();

void Refresh()
{
    RenderCount(view.Read());
}

// 业务先确认落子成功，再提交新数量。
pieces.Set(1);
```

| 数据的寿命 | 创建方式 | 持有者 |
| --- | --- | --- |
| 本局、房间或某个页面流程 | `RevModel.CreateScoped(initial, scope)` | `RevScope`。省略参数时继承当前有效域 |
| 跨场景共享状态或独立试验 | `RevModel.Create(initial)` | 创建者。常驻服务在 `Dispose` 时释放写侧 |
| 玩家偏好、教学进度等可持久化数据 | `RevModel.CreatePersistent(restore, save, ...)` | 有显式域时随域退出，否则由服务持有 |

## 让界面随着数据更新

面板在 `OnOpen` 接收业务服务交付的只读视图。绑定读取一次快照，按字段比较后更新控件。按钮仍然走业务服务的指令。

```csharp
protected override void OnOpen()
{
    RevModelView<int> count = RevServices.GetRequired<MatchHudService>().PieceCount;
    RevUIStateBinding<int> binding = CreateStateBinding(count);
    binding.Bind(value => value, RenderCount);
    binding.Refresh();
}
```

`Refresh` 负责初次显示。后面的提交自动刷新，关窗或交割取消时自动解绑。观察回调按接入顺序执行。回调中取消的登记立即失效，新登记从下一次提交开始。监听访问同一份已提交数据，回调中要处理下一条业务命令时，由流程在此轮结束后发起。

## 接回已有存档

下例沿用已有的键和值格式。适配器接手格式、默认值、损坏检查和迁移。恢复函数只运行一次。

```csharp
const string key = "Game.Score.v1";
RevModelStore<int> score = RevModel.CreatePersistent(
    () => PlayerPrefs.GetInt(key, 0),
    (in int value) =>
    {
        PlayerPrefs.SetInt(key, value);
        PlayerPrefs.Save();
    },
    mode: RevModelSaveMode.Deferred,
    delaySeconds: 2f);
```

| 模式 | 提交时机 |
| --- | --- |
| `Immediate` | 每次真实变化后立即尝试保存，适用于低频记账 |
| `Deferred` | 第一次变化启动非缩放计时窗口，窗口内合并，保存最新快照 |
| `Checkpoint` | 在业务的安全点显式调用 `Flush()` |

默认情况下，三种模式都会在应用切后台及退出时刷新脏状态，模型释放时也会尝试提交。关闭应用事件接线时传 `flushOnPause: false`，可由项目明确控制应用事件。后台和定时触发的失败会写日志并保留待保存标记。显式 `Flush` 在失败时抛出异常，可交给交割流程重试。需要在失败后保持活跃并重试时，先成功 `Flush` 再结束模型寿命。

## 处理迟到结果

发请求之前，用 `view.TryRead(out snapshot, out version)` 取同一实例的快照和版本，并保留该实例的写侧。返回后到 Unity 主线程，先核对业务许可和房间身份，再用 `store.TrySet(version, next)`。域已退出、写侧已关闭或期间发生过改变时，结果会被拒绝。每个实例独立计数，版本要与原实例一起使用。

## 写入边界和性能

- `T` 使用实现 `IEquatable<T>` 的小型 `unmanaged` 值类型。多个需一起生效的字段在同一个快照内提交。相等比较应覆盖所有对外可观察的字段。
- `Set` 返回是否实际改变。 `TrySet` 返回条件写入是否被接收。版本吻合的重复写入会被接收，版本保持原值。
- 造模、建立监听及存储读写发生在各自生命周期。预热后的快照读取、变化提交、相同值写入及已登记观察派发可以独立测量托管分配。
- 使用现有 `RevDataTableManager` 读取策划配置。棋盘索引、实体组件列和整局回放由各自领域结构维护。需要给 UI 或跨系统使用时，在实际业务提交点公开小快照。

[RevModel 架构解析](RevModel架构解析.md) · [官方编程范式](../编程范式/Revolution官方编程架构规范.md)
