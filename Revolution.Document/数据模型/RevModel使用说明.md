# RevModel 数据模型 · 使用说明

玩家捡到一枚金币，背包和屏幕上的数字都应该跟着加一。**用 RevModel 记住这个数字，改一次，关心它的界面就会收到通知。**

动手目标 · 复制脚本跑出第一个金币模型 · 让界面自动刷新 · 选对退局回收和保存方式

## 目录

- [它是干什么的](#intro)
- [3 分钟跑起来（可粘贴）](#quickstart)
- [Demo 拆解 · 为什么只会打印三次](#demo)
- [「我想做什么」对照表](#api)
- [接到自己的界面和存档](#wire)
- [实战案例 · RevGame 的音量设置](#revgame)
- [新手排错 · 数字没变、重开没存怎么办](#troubleshooting)

<a id="intro"></a>

## 〇、它是干什么的

把 RevModel 想成几个界面共用的一份金币账本。账本由负责金币规则的业务持有。

> **人话**
>
> **金币有几个地方要显示，真正的数字只留一份。** 玩家捡到金币后，金币业务确认可以加一，把新值交给模型。背包和屏幕上的计数各自读取这份新值。

| 代码里的名字 | 看懂它就够了 |
| --- | --- |
| 写侧 `RevModelStore<T>` | 业务持有的账本。用 `Set` 把新值记进去。`T` 是账本里数据的类型，金币数量可直接用 `int`。 |
| 只读视图 `RevModelView<T>` | 给界面用的读数入口。用 `Read` 读当前值，需要跟着变化时用 `Subscribe`。 |
| 快照 | 模型当前保存的一份值。例如金币数是 `3`。音量和静音也可以合在一起，读一次就能拿到两项。 |

> **先记住三步**
>
> 创建账本 → 界面读取并订阅 → 业务用 `Set` 交付新值。第一次读到什么，由你传入的初始值决定。

<a id="quickstart"></a>

## 一、3 分钟跑起来（可粘贴）

这个金币 Demo 用 Unity Console 代替屏幕计数，只需一个空物体和一个脚本。

1. 打开已导入 Revolution 的 Unity 工程。在 `Assets` 下创建 `RevModelCoinDemo.cs`，把下面这段完整代码粘进去。
2. 在空场景里建一个空的 GameObject，把 `RevModelCoinDemo` 拖到这个物体上。打开 `Window → General → Console`，点击 Play。
3. 确认 Console 里本示例依次打印 `金币：0`、`金币：1`、`金币：2`。连着两次写 `1`，只会看到一条 `金币：1`。

```csharp
using Revolution;
using UnityEngine;

/// <summary>按一次 Play，观察金币读取、变化通知和重复值过滤。</summary>
public sealed class RevModelCoinDemo : MonoBehaviour
{
    /// <summary>进入场景后跑一遍金币流程，示例结束时归还模型和订阅。</summary>
    private void Start()
    {
        using var coins = RevModel.Create(0);
        RevModelView<int> view = coins.View;

        // 先接上变化通知，再主动显示初值。
        using var subscription = view.Subscribe(Render);
        Render();

        coins.Set(1);
        coins.Set(1); // 和当前值一样，这次没有新通知。
        coins.Set(2);

        /// <summary>模拟界面显示，始终从只读视图取当前金币数。</summary>
        void Render()
        {
            Debug.Log($"金币：{view.Read()}");
        }
    }
}
```

> **Console 应该出现**
>
> 三条来自本脚本的消息。最后一次 `Set(2)` 通知到达后，`Render` 读取的是 `2`。

```text
金币：0
金币：1
金币：2
```

<a id="demo"></a>

## 二、Demo 拆解 · 为什么只会打印三次

跟着 Console 的顺序看一遍，再把 Render 换成自己的界面更新。

| 执行到这里 | 发生了什么 |
| --- | --- |
| `RevModel.Create(0)` | 创建金币模型，当前金币为 0。 |
| `view.Subscribe(Render)` 后调用 `Render()` | 订阅只登记后续通知。手动调用这次 `Render()`，所以一开始显示 0。 |
| 第一次 `coins.Set(1)` | 模型先记下 1，再调用 `Render()`，所以打印 1。 |
| 再次 `coins.Set(1)` | 值相同，`Set` 返回 `false`，没有新日志。 |
| `coins.Set(2)` | 值变为 2，再通知一次。 |
| `Start` 方法结束 | `using var` 会在当前方法结束时自动调用 `Dispose()`，先解绑本次订阅，再释放模型。 |

> **动手改一行**
>
> 把最后的 `coins.Set(2)` 改为 `coins.Set(10)`。重新 Play，前两条日志仍是 0 和 1，最后一条变成 10。实际游戏中，捡金币的业务代码会用规则算出这个新值。

> **正式对局要把账本活到退局**
>
> 这个 Demo 故意在 `Start` 内跑完。金币要在整局随时读取时，由对局宿主持有模型，并用 `RevModel.CreateScoped(0, matchScope)` 绑定当前对局。退局时 `RevScope` 会负责收回。

<a id="api"></a>

## 三、「我想做什么」对照表

先决定数据要活多久，再决定界面怎么读它。

| 我想做什么 | 调用什么 | 需要记住 |
| --- | --- | --- |
| 临时记一个数 | `RevModel.Create(initial)` | 创建者在寿命结束时调用 `Dispose()`。常驻服务可在自身的 `Dispose()` 中释放模型。 |
| 进入对局建账，退局回收 | `RevModel.CreateScoped(initial, scope)` | 传入流程开启的域句柄。省略时使用当前有效域。域关闭后旧视图失效。 |
| 重开游戏也能恢复 | `RevModel.CreatePersistent(restore, save, ...)` | 提供读取和写入函数。有显式 `scope` 时归该域，否则归创建者。 |
| 界面先显示，再跟着变 | `view.Read()`、`view.Subscribe(Refresh)` | `Read()` 取当前值。手动订阅会返回一个句柄，关页时释放。 |
| 判断数据有没有改 | `store.Set(next)` | 值变了返回 `true`。相同值返回 `false`。 |
| 网络或异步结果晚回来 | `view.TryRead(out value, out version)`、`store.TrySet(version, next)` | 用原模型和原版本完成条件写入。失效时返回 `false`，同版本的相同值仍算接收成功。 |
| 关窗或结算前存一次 | `store.Flush()` | 持久模型有待保存的值才写入。显式写入失败时由调用者处理。 |

<a id="wire"></a>

## 四、接到自己的界面和存档

继续用这个金币数，从 Console 走到界面，再走到本地存档。

### 4.1 在已有 RevUIPanel 里绑定金币标签

在面板的 `OnOpen` 中，把业务提供的 `RevModelView<int>` 和已经绑定好的文本控件传给下面的方法。先调用 `Refresh()` 显示初始金币。后面的变化自动更新，关闭面板时框架自动解绑。

```csharp
/// <summary>为当前打开的面板接上金币读数，关页时框架会解绑。</summary>
private void BindCoins(RevModelView<int> coins, UnityEngine.UI.Text label)
{
    var binding = CreateStateBinding(coins);
    binding.Bind(value => value, value => label.text = value.ToString());
    binding.Refresh();
}
```

### 4.2 让金币在下次启动时恢复

下面是业务初始化处的接法。`PlayerPrefs` 是 Unity 的本地键值存储。`restore` 在创建时读取一次，`save` 在保存时写入框架传来的最新值。有旧存档的项目继续用原来的键和值类型。

```csharp
const string key = "RevModel.CoinDemo.v1";
RevModelStore<int> coins = RevModel.CreatePersistent(
    restore: () => PlayerPrefs.GetInt(key, 0),
    save: (in int value) =>
    {
        PlayerPrefs.SetInt(key, value);
        PlayerPrefs.Save();
    },
    mode: RevModelSaveMode.Deferred,
    delaySeconds: 2f);
```

| 保存模式 | 什么时候写 | 适合什么 |
| --- | --- | --- |
| `Immediate` | 每次值有变化时立刻尝试。 | 低频记录，例如领完奖励后记已领取。 |
| `Deferred` | 从首次变化起等一个非缩放时间窗口，把窗口内的变化合成一次写入。 | 滑杆、频繁累加的金币或积分。 |
| `Checkpoint` | 由业务在指定时机调用 `Flush()`，例如结算确认。 | 项目有明确的持久化时机。 |

> **能看到新值和存盘是两件事**
>
> 界面提交后马上读到新值。默认启用切后台和正常退出保存，模型释放时也会尝试提交待写数据。写入失败时，可在模型仍活跃时再次 `Flush()`。

<a id="revgame"></a>

## 五、实战案例 · RevGame 的音量设置

金币 Demo 只记一个数。实际设置页把音量和静音一起存进一份快照。

玩家拖滑杆 → 设置服务校验音量 → RevModel 提交设置 → 声音生效，界面读新值

1. `GameAudioSettings` 持有模型。玩家把音量调到 23% 时，服务校验数值范围后，把新音量和当前静音标记一起提交。
2. `AudioSettingsPanel.OnOpen` 从服务拿视图，绑定音量和静音两个字段。初次打开主动显示，提交发生后只更新变化字段。
3. 设置用延迟保存合并拖动期间的变化。关页时主动提交待写设置。再打开时，面板重新绑定并读当前值。

> **真实 Play 里这样验**
>
> 默认显示 60% → 调到 23% 后马上刷新 → 点恢复默认回到 60% → 关页后用测试命令改为 41% → 重开显示 41%。

[RevGame 接入实测](https://github.com/Yokino337088/Revolution/wiki/让游戏数据在更新后自动通知和保存)

<a id="troubleshooting"></a>

## 六、新手排错 · 数字没变、重开没存怎么办

从写入入口往后查，先看模型，再看界面和存档。

| 现象 | 先查这里 |
| --- | --- |
| 一打开数字是空的 | 在 `OnOpen` 建立绑定后调用 `Refresh()`。自己用 `Subscribe` 时，也要先主动读一次。 |
| 每次给相同数值都想刷新 | 相同值会被跳过。需要重新绘制当前界面时，调用绑定的 `Refresh()`。 |
| 重开后是初始值 | 检查是否用 `CreatePersistent`、存档键是否一致、有无保存失败日志。需要当场确认时在模型活着时调用 `Flush()`。 |
| 回大厅后旧任务还想写数据 | 确认任务保存的是原模型和原版本，回到主线程走 `TrySet`，域退出或版本过期时拒绝。 |
| 自定义结构体提交时报类型约束错误 | 先用 `int` 跑 Demo。需要多个字段时，用由数值等非托管值组成的小结构体并实现 `IEquatable<T>`，把观察方关心的字段都纳入比较。 |

[继续读架构解析](RevModel架构解析.md) · [返回文档总入口](../index.html)
