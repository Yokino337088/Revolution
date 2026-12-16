# RevModel 数据模型 · 使用说明

⚡ 设置页改了全屏，存档和窗口各记了一份。测试局把另一份顺手写回玩家档，下一次打开就得猜。

**一份业务状态认一个写主。现实变化从同一份快照通知出去。**

📖 “捉住了这个主要矛盾，一切问题就迎刃而解了。” —— 毛泽东《矛盾论》

🔎 先查哪一步决定整个流程的成败。

## 🎛️ 画质与特效偏好

宿主用非空设备键创建 RevVisualSettings，隔离预览用空键。面板以 Choice 绘制选择，用 Effective 呈现实际档位。手动提交 Set，设备变化调用 SetDevice。临时上限只收紧生效值。界面关闭时退订 Changed 并 Flush，宿主退出时 Dispose。帧率请求由项目的显示服务持有。开发环境可用无参 GM「画面/预算规则检查」核对内存模型。 [接入示例与排错](https://github.com/Yokino337088/Revolution/wiki/画质与特效偏好如何跟随设备)

## 🧭 为什么这样设计

🛠️ RevModel 以强类型快照组织提交和观察。逻辑宿主决定谁可写，UI 只读 View。测试可用内存模型，正常运行可以接上检查点持久化。

## 🚀 照着做一遍

1. 🎯 先列需要一起变化的字段，定义能按值比较的快照。创建模型并由业务服务保存写侧。
2. 🎯 由业务提交完整状态。消费者持有 View 并订阅变化，退出时取消订阅。
3. 🎯 需要存档时通过明确的恢复与写入适配器创建持久模型。业务测试沿隔离模型，核对真实持久化时机。

## 🧩 RevGame 的实际代码

🔎 RevGame 从启动参数判断是否隔离。正常桌面恢复到持久模型，测试用内存状态。 片段来自固定版本的源码，行上方是说明。

```csharp
// 这一段只用于非 Editor 的桌面 Player。
#if UNITY_STANDALONE && !UNITY_EDITOR
// 读取本次进程的实际启动参数。
string[] arguments = Environment.GetCommandLineArgs();
// 带测试会话标记时使用隔离状态。
bool persist = Array.IndexOf(arguments, "-revTestSession") < 0;
// 从系统读取当前窗口模式。
bool fullscreen = Screen.fullScreenMode != FullScreenMode.Windowed;
// 全屏时保留默认窗口尺寸，否则记录当前窗口。
Vector2Int fallback = fullscreen ? defaultWindowSize : new Vector2Int(Screen.width, Screen.height);
// 根据是不是隔离决定状态的存储所有者。
_preferences = persist
    // 正常路线从既有设置恢复并交给持久化适配器。
    ? RevModel.CreatePersistent(() => ReadPreferences(fullscreen, fallback, defaultWindowSize), WritePreferences,
        // 写入走明确的检查点，暂停不自动写这份设置。
        RevModelSaveMode.Checkpoint, flushOnPause: false)
    // 测试路线只在内存中创建快照。
    : RevModel.Create(new DisplayPreferences(fullscreen, ValidWindowSize(fallback, defaultWindowSize)));
```

[GameDisplaySettings.cs · 第 78–86 行](https://github.com/Yokino337088/RevGame/blob/083838f919faf9deec5f14318a94526a3191e2b4/RevGame_Client/UnityProject/RevGame.Unity/Assets/GameScripts/Services/Progression/GameDisplaySettings.cs#L78-L86)

## 🧪 把结果拿回来

✅ 用正常启动与隔离测试启动分别改变窗口。核对界面更新一致，测试运行不会改变玩家的持久设置。

## 🔩 把它接进实际工程

🛠️ 用模型保存一份业务事实，页面只订阅读视图。把提交、通知、落盘和申请系统显示变化分清时机，测试数据在隔离模式单独建模。保存失败后还能按原所有者重试。

| 阶段 | 怎么接 | 这一阶段交什么结果 |
| --- | --- | --- |
| 建模 | 选包含实际值的快照，写入只放在业务动作入口。用户设置分应用状态和按实际成功读回的值。 | 能说清谁唯一负责写。 |
| 通知 | 写入通过 RevModel 版本化，界面订阅读视图，复制或限制可变输入。 | 重复写相同状态时根据模型规则处理。 |
| 保存 | 根据业务语义选延迟保存或明确 Checkpoint。测试模式创建同形状的内存模型。 | 实测回执能识别是否写了用户存档。 |
| 退出 | 在阶段交接和真正完成的保存点记录状态，解绑订阅者并复查反序列化。 | 重新打开读到的是成功提交那一份数据。 |

### 🔎 从实际显示尺寸写回快照

```csharp
// 读取当前保存的显示快照作为判定基线。
DisplayPreferences current = _preferences.Read();
// 切换进行中或目标等于当前状态时提前回去。
if (Switching || fullscreen == current.Fullscreen)
{
    // 这一轮保持现有显示请求。
    return;
}
// 只有窗口态才从实际屏幕拿正常窗口尺寸。
if (Screen.fullScreenMode == FullScreenMode.Windowed)
{
    // 读 Unity 当前窗口宽高。
    var size = new Vector2Int(Screen.width, Screen.height);
    // 把校过的尺寸提交到同一模型。
    _preferences.Set(new DisplayPreferences(current.Fullscreen, ValidWindowSize(size, current.WindowSize)));
}
// 提出目标全屏模式的切换请求。
RequestMode(fullscreen);
```

[GameDisplaySettings.cs · 第 104–114 行](https://github.com/Yokino337088/RevGame/blob/01d6ebf1a58d88454f502f232f31ea00763476cc/RevGame_Client/UnityProject/RevGame.Unity/Assets/GameScripts/Services/Progression/GameDisplaySettings.cs#L104-L114)

## 🔎 排错与验收

| 现场现象 | 先查哪里 | 通过要看到什么 |
| --- | --- | --- |
| 界面亮了，重开丢设置 | 查提交后是否调用了保存检查点以及写入结果。 | 重启后取到同一份成功结果。 |
| 不停刷新，数据似乎没变 | 查可变引用是不是被原地更新，检查版本和观察者。 | 订阅在明确变化后得到一次可读快照。 |
| 测试串到用户存档 | 查测试会话标记和模型创建分支。 | 隔离会话结束后原值保持可读。 |

## 📚 API 与操作参考

点一下「捡金币」，屏幕上的数字从 **0** 变成 **1**。跟完这个小例子，你就能看清金币数在哪一行改变，屏幕上的字又在哪一行改变。

动手目标 · 一个按钮加一个数字，亲眼看见数据怎么更新到界面

## 目录

- [点一次按钮，发生了什么](#intro)
- [动手跑一遍 · 让按钮真的改屏幕数字](#quickstart)
- [刚打开怎么显示，之后怎么刷新](#demo)
- [换到真实项目 · 音量设置也是这三步](#revgame)
- [把这套接法用到自己的功能](#wire)

<a id="intro"></a>

## 〇、点一次按钮，发生了什么

想成两样东西就行。一个是账本上真正有多少金币，一个是屏幕上写了多少。

点「捡金币」 → 账本记下 1 → RevModel 通知刷新 → 屏幕显示 1

1. **按钮先叫 `PickUpCoin()`。** 它从账本读出 `0`，加一放进 `nextCount`，然后执行 `_coins.Set(nextCount)`，把 `1` 记进去。**这一行改的是金币数据。**
2. **RevModel 先记下 `1`，再叫 `RefreshCoinText()`。** 因为我们提前用 `_view.Subscribe(RefreshCoinText)` 告诉它，金币变化后就叫一下这个函数。
3. **`RefreshCoinText()` 再从账本读出 `1`。** 它把 `1` 写进 `_coinText.text`，原来写着 `0` 的控件就显示 `1`。**这一行改的是屏幕文字。**

> **记住这两行**
>
> `_coins.Set(...)` 是改账本。`_coinText.text = ...` 是改屏幕。**把两行接在一起的，是 `Subscribe` 登记的刷新函数。** 屏幕上的文字这一块，就是常说的「表现层」。

<a id="quickstart"></a>

## 一、动手跑一遍 · 让按钮真的改屏幕数字

在已经导入 Revolution 的 Unity 工程里，准备一个按钮、一段文字和一个脚本。

1. 在空场景中用 `GameObject → UI → Legacy → Button` 建按钮。Unity 会帮你建好 Canvas 和 EventSystem。可以把按钮下的文字改成 `Pick up`。
2. 选中 Canvas，再用 `GameObject → UI → Legacy → Text` 建一个独立文字。把文字的 `Rect Transform` 中 `Pos Y` 改为 `70`，让数字显示在按钮上方。
3. 在 `Assets` 下创建 `RevModelCoinDemo.cs`，粘贴下面的完整代码。把脚本挂到一个空 GameObject 上，在 Inspector 里把按钮拖进 `Pickup Button`，把文字拖进 `Coin Text`。
4. 点 Play，先看到 **0**。在 Game 窗口点击按钮一次，数字变成 **1**，再点一次变成 **2**。

```csharp
using Revolution;
using UnityEngine;
using UnityEngine.UI;

/// <summary>点一次按钮，金币加一，屏幕上的数字跟着更新。</summary>
public sealed class RevModelCoinDemo : MonoBehaviour
{
    /// <summary>从场景拖进来的捡金币按钮。</summary>
    [SerializeField] private Button _pickupButton;

    /// <summary>从场景拖进来的金币数字文字。</summary>
    [SerializeField] private Text _coinText;

    /// <summary>保存真正的金币数。捡金币的逻辑负责修改它。</summary>
    private RevModelStore<int> _coins;

    /// <summary>刷新文字用的只读入口。</summary>
    private RevModelView<int> _view;

    /// <summary>保存这次刷新登记，销毁时用它取消通知。</summary>
    private RevModelSubscription _subscription;

    /// <summary>把按钮和模型接好，再把初始的 0 写到屏幕上。</summary>
    private void Start()
    {
        _coins = RevModel.Create(0);
        _view = _coins.View;
        _subscription = _view.Subscribe(RefreshCoinText);
        _pickupButton.onClick.AddListener(PickUpCoin);
        RefreshCoinText();
    }

    /// <summary>点按钮时，先算出新金币数，再交给模型。</summary>
    private void PickUpCoin()
    {
        int nextCount = _coins.Read() + 1;
        _coins.Set(nextCount);
    }

    /// <summary>从模型读最新金币数，改掉屏幕上的文字。</summary>
    private void RefreshCoinText()
    {
        int currentCount = _view.Read();
        _coinText.text = currentCount.ToString();
    }

    /// <summary>销毁演示物体时先拆掉按钮和通知，再释放模型。</summary>
    private void OnDestroy()
    {
        if (_pickupButton != null)
        {
            _pickupButton.onClick.RemoveListener(PickUpCoin);
        }

        _subscription.Dispose();
        _coins?.Dispose();
    }
}
```

<a id="demo"></a>

## 二、刚打开怎么显示，之后怎么刷新

### 刚打开时，用一次 RefreshCoinText 画出 0

`Subscribe` 的意思是「以后有变化，叫一下这个函数」。刚建好的金币数是 `0`，还没有发生变化。所以 `Start()` 最后主动调用一次 `RefreshCoinText()`，屏幕一开始就有数字。

### 以后点按钮，由 RevModel 叫刷新函数

按钮点下去，每次都走 `PickUpCoin()`。函数只算新数、写账本。账本更新后，RevModel 根据之前的 `Subscribe` 调用刷新函数。**所以加金币的代码里不用自己再写一遍改文字。**

> **数字不动时，先找断在哪一段**
>
> 在 `PickUpCoin()` 的 `Set` 后加一句 `Debug.Log(_coins.Read());`。如果 Console 已打印 `1`，屏幕还是 `0`，先检查 `Subscribe` 那行有没有执行，以及 `Coin Text` 有没有拖到正确的文字控件。

也可以把 `_coins.Set(nextCount)` 临时改成 `_coins.Set(0)` 再点按钮。初值已经是 `0`，RevModel 判断账本没变，这次就不会通知刷新。

<a id="revgame"></a>

## 三、换到真实项目 · 音量设置也是这三步

| 金币 Demo | RevGame 设置页 |
| --- | --- |
| 点按钮，决定加一枚金币 | 拖动滑杆，设置服务决定新音量。 |
| `Set` 把数字记进模型 | `GameAudioSettings.SetVolume` 把新音量和当前静音状态一起交给模型。 |
| 收到通知，`RefreshCoinText` 写数字 | 设置页用 `CreateStateBinding` 接通知。音量字段变了，框架调用 `RenderVolume`，它把百分比写到文字控件。 |

设置页打开时也会先读一次当前音量。之后拖到 23%，页面收到通知才将字段显示成 `23%`。关闭设置页时，这次的通知接线会自动拆掉。再打开时，页面会重新接线并读到当前值。

[RevGame 实测案例](https://github.com/Yokino337088/Revolution/wiki/让游戏数据在更新后自动通知和保存)

<a id="wire"></a>

## 四、把这套接法用到自己的功能

- 先挑一个要显示的数据，比如血量或金币。把它放在负责这个规则的业务里，界面读这份数。
- 在玩家动作真的成功后更新数据。比如捡金币成功后再 `Set`，屏幕由刷新函数统一更新。
- 只活一局的数，用 `RevModel.CreateScoped` 交给对局管理。要重开游戏还记得的数，用 `RevModel.CreatePersistent` 接已有存档。页面上的数字刷新和写入存档是两个时机。

[架构解析与保存细节](RevModel架构解析.md) · [返回文档总入口](../index.html)
