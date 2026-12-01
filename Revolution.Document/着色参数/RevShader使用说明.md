# RevShader 使用说明

⚡ 十枚棋子共用一份材质，只让其中一枚受击变色。若整队跟着一起闪，先找出谁把某一枚的状态写成了全队默认值。

**状态归业务，画面归对象。谁接管参数，谁负责还原。**

📖 毛泽东在《整顿党的作风》写道“有的放矢”。先确定目标对象与实际参数，每次提交都得对得上。 [篇目与出处](https://www.12371.cn/2021/02/01/ARTI1612139878347284.shtml)

## 🧭 为什么这样设计

🛠️ RevShader 把属性 ID、批量提交和退出恢复统一成运行时门面。单个对象可跟随现有 RevModel，高频路径复用参数缓冲，UI 如需单独改材质则持有明确的副本。

## 🚀 照着做一遍

1. 🎯 确认实际 Shader 已声明且读取要改的属性。用 RevShader.Id 缓存编号。
2. 🎯 单对象使用 RevShader.Bind，填好参数后 Apply，或用 Follow 接只读模型。已有表现帧可以复用 RevShaderBlock 后 ApplyTo。
3. 🎯 停用时归还绑定。自有材质路径先让 UI 解绑，再归还材质租约和贴图。

## 🧩 RevGame 的实际代码

🔎 这是章节战斗背景表现帧的真实参数提交。时钟、入场量和棋盘矩形由同一块缓冲送进 Renderer（负责绘制对象的组件）。 片段来自固定版本的源码，行上方是说明。

```csharp
// 在项目既有的表现帧中执行。
private void UpdateChapterFrame(GameBattleLayout.Regions areas, Vector2 screenSize)
{
    // 章节资源尚未交付就不写参数。
    if (_currentBackground == null)
    {
        // 直接等真实的装配结果。
        return;
    }
    // 写非缩放的当前秒数。
    _backgroundProperties.SetFloat(EffectTimeId, Time.unscaledTime);
// 开发版本加上强度对照入口。
#if UNITY_EDITOR || DEVELOPMENT_BUILD || REV_AUTOMATION
    // 有预览值用预览值，否则用实际材质的强度。
    _backgroundProperties.SetFloat(StrengthId, _previewBackgroundStrength >= 0f ? _previewBackgroundStrength : _currentBackground.Material.GetFloat(StrengthId));
#endif
    // 把入场时间换算成 0 到 1 的过渡量。
    _backgroundProperties.SetFloat(TransitionId, Mathf.Clamp01((Time.unscaledTime - _backgroundArrivalTime) / Mathf.Max(0.1f, backgroundArrivalSeconds)));
    // 先取布局算好的棋盘区域。
    Rect board = areas.Board;
    // 用归一化的位置和大小告诉 Shader 棋盘占哪里。
    _backgroundProperties.SetVector(BoardRectId, new Vector4(board.x / screenSize.x, board.y / screenSize.y, board.width / screenSize.x, board.height / screenSize.y));
    // 填完一组参数再交给实际 Renderer。
    _backgroundProperties.ApplyTo(backgroundRenderer);
}
```

[GamePresentation.Chapters.cs · 第 323–337 行](https://github.com/Yokino337088/RevGame/blob/083838f919faf9deec5f14318a94526a3191e2b4/RevGame_Client/UnityProject/RevGame.Unity/Assets/GameScripts/View/Scene/GamePresentation.Chapters.cs#L323-L337)

## 🧪 把结果拿回来

✅ 用演示 GM 核对只改变一个色块、同值不重复投影与解绑恢复。RevGame 的两条接线另有六章真实 AB（供游戏加载的资源包） 与剧情引用记录。

## 📚 API 与操作参考

**让 C# 把受击、进度、颜色或纹理交给对象自己的 Shader。** 当十个渲染器都用同一份材质，你可以让其中一个变亮，其他九个仍画原来的颜色。共享材质保留原值，退出或回池时再把对象的覆盖归还。

## 从一条参数开始

1. 在目标 Shader 的 `Properties` 找到现有属性名和类型，例如 `_Cutoff` 是 Float 或 Range。确保 Shader 实际读取这个变量。
2. 在表现脚本中引用 `Revolution`。把下面的片段放进已有视图的字段和方法中，`renderer` 是当前对象的 Renderer。
3. 在对象启用时绑定，改变值时提交，停用时释放。域已管对象寿命时，可把绑定交给 `scope.Own(...)`。

```csharp
// 在字段上缓存，运行时直接用整数查属性。
private static readonly int CutoffId = RevShader.Id("_Cutoff");
private RevShaderBinding _shader;

// 在宿主启用时接管一次。
_shader = RevShader.Bind(renderer);

// 在 UI 回调、动画回调或收到业务状态时调用。
_shader.Parameters.SetFloat(CutoffId, 0.4f);
_shader.Apply();

// 在停用、退场或回池时归还。
_shader.Dispose();
_shader = null;
```

同批颜色、数值和纹理都填好后再 `Apply()`。`SetColor` 表示颜色，`SetVector` 适合 UV 和方向，`SetInteger` 对应 ShaderLab 的 Integer，`SetMatrix` 交给代入坐标变换的 Shader，`SetTexture` 借用你已加载的纹理。完整组件可直接照着模板装配。 [C# 视图模板](https://github.com/Yokino337088/Revolution/blob/main/Skills/revolution-framework/templates/RevShaderFloatView.cs.txt)

## 让画面跟着状态自动更新

如果业务已经有 `RevModelView<float>`，把它交给绑定。下面的 `model` 是项目已有模型的写侧，表现只拿 `View`。

```csharp
_shader.Follow(model.View, (block, value) => block.SetFloat(CutoffId, value));
```

这行会立即读取初值。业务通过 `model.Set(...)` 提交变化时，会按同一份完整快照填写参数并发布。它也适合同一份自定义结构里的多个字段。重复提交等值快照由 RevModel 跳过。改回手动播放时调用 `StopFollowing()`，退出或回池调用 `Dispose()`。已有 RevEvent 的项目也可以在原事件回调里填写一组参数、调用一次 `Apply()`。

## 同一块缓冲给多个对象用

适合 Boss 技能粒子、动态背景等已经自行掌管对象和销毁次序的代码。可以把 `new RevShaderBlock()` 直接声明为字段，原生块在主线程首次读写时创建。每个目标填好自己的参数后 `ApplyTo(renderer)`，Unity 在提交时复制内容。换成不同参数集合时先 `Clear()`。离场前用 `RevShader.ClearOverrides(renderer)` 清空已发布覆盖，再释放纹理或对象。

如果一个 Renderer 有多份材质，可在绑定时传从零开始的下标，例如 `RevShader.Bind(renderer, 0)`。某一材质槽的覆盖优先于整对象的覆盖。一个槽由同一位宿主统一写入。

## UI 已经用材质怎么办

对需要自己改材质的 RawImage 或其他绘制接口，用 `RevShader.OwnMaterial(template)` 装配一次。把返回的 `Material` 给 UI，继续按缓存 ID 设参数。关闭时让 UI 先切回原来的引用，再释放这份租约。带遮罩的 UGUI 会产生实际绘制材质，按真实渲染器核对参数更新。素材和纹理仍按项目自己的方式加载和释放。

## 跑一次现成演示

在框架项目打开 `Assets/Revolution.Demo/RevAutomation.Demo/RevAutomationDemo.unity`，进入开发态 Play。通过 GM 入口输入 `Shader演示/上色 0.85`。左色块随模型变暖，右色块保留共用材质的颜色。再输入 `Shader演示/还原`，左边恢复接管前的颜色。`Shader演示/清理` 会归还本轮的对象和材质。

自动化在 RevMCP 先发现同名 GM 和 `demo.shader.state`。以实际参数、右块不变、模型订阅结束、对象归还为断言，配合真实画面验证。

## 改了数却没有变化时

| 看到的现象 | 先看哪里 |
| --- | --- |
| 画面仍是原效果 | 属性名和类型、Shader 是否消费了它、`Apply` 是否执行 |
| 改一个对象却影响一群 | 是否有人把值写到共享材质，或多个宿主交替写同一个槽 |
| 回池后保留上一轮颜色 | 对象归还前是否释放绑定，或由统一写入方清空实际 Renderer 覆盖 |
| UI 遮罩内外表现不同 | 滤镜是否使用了 UGUI 为实际绘制生成的材质 |

[设计与边界](RevShader架构解析.md) · [Unity MaterialPropertyBlock](https://docs.unity3d.com/2022.3/Documentation/ScriptReference/MaterialPropertyBlock.html)
