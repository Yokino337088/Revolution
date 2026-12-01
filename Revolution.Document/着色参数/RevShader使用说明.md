# RevShader 使用说明

⚡ 同一套战斗背景和剧情画面要用相同的素材，还得各走各的参数。战斗里的棋盘遮罩如果跟着共享材质一起闯进剧情，玩家抬眼就能看出穿帮。

**谁在画，谁提交参数。谁借了覆盖或材质，谁负责归还。**

📖 “调查就是解决问题。” —— 毛泽东《反对本本主义》

🔎 判断项目用没用 RevShader，先找到真正创建缓冲、提交绘制、归还材质的调用。

## 📍 先对照实际接入位置

📌 对照 RevGame `01d6ebf`，接入发布点为 `083838f`。下面两处是游戏运行时的直接调用；第三处是随框架交付的演示。

| 场景 | 实际调用 | 谁掌管什么 |
| --- | --- | --- |
| RevGame 章节战斗背景 | RevShaderBlock、ApplyTo(backgroundRenderer)、RevShader.ClearOverrides | 对象级参数覆盖。回合订阅沿用 RevEvent，章节资源由 ChapterBackgroundLease 管。 |
| RevGame 剧情的章节背景 | RevShader.OwnMaterial(source)、RevShaderMaterial.Dispose() | 一张 RawImage 独有材质。SetTexture、SetFloat 和 SetVector 由 Unity Material 执行。 |
| Revolution 框架双面片演示 | RevShader.Bind、RevShaderBinding.Follow | 一个 Renderer 跟随 RevModel；还原时取回接管前的属性块。 |

## 🚀 先用一只 Renderer 跑起来

🎯 给一个渲染器写好一组数值，画面确实看到，再把它关掉并检查是否恢复。按渲染对象和用途选择入口。

1. 🎯 从自己要改的 Shader Properties 找到属性名和真实类型。Float、颜色、向量、纹理分别对应 SetFloat、SetColor、SetVector、SetTexture。ShaderLab Integer 走 SetInteger。
2. 🎯 给 Renderer 的单对象变化用 Bind，填完 Parameters 再 Apply；有 RevModel 时用 Follow 交投影函数。已有统一表现 tick 时复用 RevShaderBlock。RawImage 要独立材质时用 OwnMaterial。
3. 🎯 在停用、回池或退出对应域时释放。使用 Bind 的所有者 Dispose 自动还原，使用 RevShaderBlock 的统一写入者显式清 Renderer，剧情先摘 UI 引用再归还租约。

## 🧭 为什么模块分三条路

🛠️ 游戏数据先由游戏决定，表现把同一份状态变成适合着色的数值。框架负责参数缓冲、对象覆盖的归属和专用材质寿命。Unity 仍负责提交原生 MaterialPropertyBlock 或用 Material 实际绘制，素材租约按场景和页面持有。

| 框架入口 | 怎么用 | 归还约定 |
| --- | --- | --- |
| RevShader.Id | 把已确认的属性名变成当前进程内的整数 ID，装配时缓存。 | 存档、表格、Prefab 继续保存属性名。 |
| RevShader.Bind / RevShaderBinding.Follow | 单 Renderer 或一个材质槽的覆盖独占。Follow 立即投影当前值，并在模型提交变化时重投影。 | 显式 Dispose 或由 scope.Own 接管。 |
| RevShaderBlock | 缓存成组参数，实际通过 ApplyTo(renderer) 提交。可用 ReadFrom 检查已写值。 | 一轮只用一个写入者。退出时用 ClearOverrides 清 Unity，然后 Clear 本地缓冲。 |
| RevShader.OwnMaterial | 由同一模板克隆一份本对象独有的材质，用返回的 Material 配参。 | 把材质从 Renderer 或 UI 上摘掉，再 Dispose RevShaderMaterial。 |

📌 一个 Renderer/槽位指定一个写入者。要单独接管第一个材质槽可用 `RevShader.Bind(renderer, 0)`，它保存有效初值。把原值抓取、属性 ID 解析和材质克隆放在装配期。URP/HDRP 下还要以相同负载核对属性块对 SRP Batcher（管线的渲染批处理）的影响。

🔬 往下再看一层。战斗中的 ApplyTo 把参数块交给 Unity Renderer.SetPropertyBlock。剧情中的 OwnMaterial 创建租约，租约构造时复制模板、释放时销毁自己的材质。 [ApplyTo 的实际实现](https://github.com/Yokino337088/Revolution/blob/fd02de078e5db93d1e04bb30738a15ed257de71b/RevolutionFrameWork_Unity/Assets/Revolution/Runtime/RevShader/RevShaderBlock.cs#L44-L55) · [材质租约的实际实现](https://github.com/Yokino337088/Revolution/blob/fd02de078e5db93d1e04bb30738a15ed257de71b/RevolutionFrameWork_Unity/Assets/Revolution/Runtime/RevShader/RevShader.cs#L47-L84)

## ⚔️ RevGame 实践一 · 战斗背景的参数从哪来

🔎 业务的回合、章号、异步资源和画面更新已有真实分工。RevShader 在其中负责把一组合好的参数交给一个 Renderer。战斗和剧情先分别接线，就能从代码看出谁改了什么。

### 1. 回合事件只负责通知

🎯 试想第 4 章的沼泽图。玩家踏进准备阶段后，章号来自战斗服务，切图走现有加载流程。先看到这个调用，你就能沿请求追到实际背景。

```csharp
    // 监听实际准备回合事件，归属当前 GamePresentation。
    RevEvent.AddEventListener<int>(Events.PhaseEnterPrepare, OnChapterPrepare, owner: this);
}
// 回合推进触发这个表现入口。
private void OnChapterPrepare(int round)
{
    // 从业务服务读取当前场景阶段。
    GameFlow flow = RevServices.Get<GameFlow>();

    // 只有战斗画面才接受章节背景交接。
    if (flow != null && flow.Screen == GameScreen.Battle)
    {
        // 按战斗服务真实章号进入背景加载。
        ApplyChapterBackground(RevServices.GetRequired<IBattleService>().Chapter);
    }
}
```

[GamePresentation.Chapters.cs · 第 134–144 行](https://github.com/Yokino337088/RevGame/blob/01d6ebf1a58d88454f502f232f31ea00763476cc/RevGame_Client/UnityProject/RevGame.Unity/Assets/GameScripts/View/Scene/GamePresentation.Chapters.cs#L134-L144)

### 2. 先把新图交给 Renderer，再归还旧批资源

🎯 旧纹理还在画，提前释放就会给白块制造机会。成功装配分支先接新 Sprite 和 sharedMaterial，当场提交新参数，再归还旧租约。

```csharp
// 保留还在被使用的旧资源租约。
ChapterBackgroundLease oldLease = _currentBackground;
// 将新租约登记为当前背景。
_currentBackground = lease;
// 解除这一轮的待完成标记。
_pendingBackground = null;
// 登记真实已经接管的章号。
_activeBackgroundChapter = chapter;
// 把本章 Sprite 交给绘制组件。
backgroundRenderer.sprite = sprite;
// 共享材质负责底层 Shader 与默认设置。
backgroundRenderer.sharedMaterial = lease.Material;

// 第一章使用其特殊的原始比例和位置。
if (chapter == 1)
{
    // 恢复适合第一章底图的比例。
    backgroundRenderer.transform.localScale = _originalBackgroundScale;
    // 恢复原始锚点。
    backgroundRenderer.transform.position = _originalBackgroundPosition;
}
// 记下背景真正就绪的时钟起点。
_backgroundArrivalTime = Time.unscaledTime;
// 执行本章首批参数提交。
UploadChapterStyle();
// 用新图实际形状调整相机。
FitCamera();
// 只给第 2 至 6 章绑定棋盘深度比较。
_backgroundBoard?.BindBackgroundDepth(chapter > 1 ? boardCamera : null, backgroundRenderer.transform.position.z);
// 等新画面接管后再还旧租约。
oldLease?.Dispose();
```

[GamePresentation.Chapters.cs · 第 229–246 行](https://github.com/Yokino337088/RevGame/blob/01d6ebf1a58d88454f502f232f31ea00763476cc/RevGame_Client/UnityProject/RevGame.Unity/Assets/GameScripts/View/Scene/GamePresentation.Chapters.cs#L229-L246)

### 3. RevShaderBlock 在哪里生效

🎯 第一次装配时组一整套值。`RevShaderBlock` 是框架模块的参数缓冲，`ApplyTo` 才真正提交给 Unity。第 1 章从 Sprite 图集取图，后续章用独立原画。第四章网格和运动图集按现场资源检查决定是否启用。

```csharp
// 完整提交当前章节的首批 Shader 参数。
private void UploadChapterStyle()
{
    // 检查当前表现宿主是否需要创建一块缓冲。
    if (_backgroundProperties == null)
    {
        // 创建 RevShader 提供的参数块。
        _backgroundProperties = new RevShaderBlock();
    }
    // 进新章时清掉上一章的覆盖键。
    _backgroundProperties.Clear();
    // 选择第一章 Sprite 图集或后续章节独立贴图。
    Texture2D artTexture = _activeBackgroundChapter == 1 ? _currentBackground.Sprite.texture : _currentBackground.Texture;
    // 写入背景 Shader 自己的纹理属性。
    _backgroundProperties.SetTexture(ChapterTextureId, artTexture);
    // 把游戏的非缩放表现时间交给着色。
    _backgroundProperties.SetFloat(EffectTimeId, Time.unscaledTime);
    // 写棋盘区域的背景保护强度。
    _backgroundProperties.SetFloat(BoardProtectionId, backgroundBoardProtection);
    // 用原画尺寸保持自身比例。
    _backgroundProperties.SetFloat(AspectId, _currentBackground.Sprite.rect.width / _currentBackground.Sprite.rect.height);
    // 默认让背景沿场景时钟推进。
    _backgroundProperties.SetFloat(PreviewTimeId, -1f);
    // 只有当前租约真的有沼泽水流网格才进入该分支。
    if (_currentBackground.HasSwampFlowGrid)
    {
        // 把第四章顶点水流路径标记为当前对象的覆盖。
        _backgroundProperties.SetFloat(ChapterBackgroundLease.SwampVertexFlowId, 1f);
    }
    // 取得本章对应的预烘运动图集。
    Texture2D motion = GetCurrentMotionAtlas();
    // 按平台、设备档位和章节确定预烘策略。
    _defaultBakedBackground = ChapterBackgroundMotionBake.ShouldUseInWorld(
        // 设备档位和图集实际存在性参与决定。
        Application.platform, GameBattleDevicePolicy.Current.Tier, _activeBackgroundChapter, motion);
    // 实际有对应图集时才写开关。
    if (motion != null)
    {
        // 写活动预算下的预烘状态。
        _backgroundProperties.SetFloat(ChapterBackgroundMotionBake.EnabledId, _defaultBakedBackground ? 1f : 0f);
    }
    // 由 RevShaderBlock 只提交这一个背景 Renderer。
    _backgroundProperties.ApplyTo(backgroundRenderer);
    // 旧章的 UV 缓存清空。
    _lastBackgroundUv = Vector4.zero;

    // 第一章继续按自身图集矩形定位原画。
    if (_activeBackgroundChapter == 1)
    {
        // 把实际 Sprite 的 UV 落到参数。
        UpdateBackgroundAtlasUv();
    }
}
```

[GamePresentation.Chapters.cs · 第 285–320 行](https://github.com/Yokino337088/RevGame/blob/01d6ebf1a58d88454f502f232f31ea00763476cc/RevGame_Client/UnityProject/RevGame.Unity/Assets/GameScripts/View/Scene/GamePresentation.Chapters.cs#L285-L320)

### 4. 每帧复用，退场恢复

🎯 表现帧继续用这一块缓冲，写时间、过渡与归一化棋盘矩形后交 Unity。本章退出时，清空 Renderer 上的覆盖、清本地缓冲、再归还当前素材；单独盯着 `Clear()` 就会漏掉已经提交给 Unity 的那份。

```csharp
        // 在游戏已有的表现帧阶段更新背景。
        private void UpdateChapterFrame(GameBattleLayout.Regions areas, Vector2 screenSize)
        {
            // 尚未有完成交割的背景则退出。
            if (_currentBackground == null)
            {
                // 跳过无目标的帧。
                return;
            }
            // 更新共享缓冲中的表现时间。
            _backgroundProperties.SetFloat(EffectTimeId, Time.unscaledTime);
// 调试档才有强度覆盖入口。
#if UNITY_EDITOR || DEVELOPMENT_BUILD || REV_AUTOMATION
            // 已有预览值优先，否则使用当前模板的强度。
            _backgroundProperties.SetFloat(StrengthId, _previewBackgroundStrength >= 0f ? _previewBackgroundStrength : _currentBackground.Material.GetFloat(StrengthId));
// 结束仅诊断可见的路径。
#endif
            // 按就绪时间和持续期更新进入过渡。
            _backgroundProperties.SetFloat(TransitionId, Mathf.Clamp01((Time.unscaledTime - _backgroundArrivalTime) / Mathf.Max(0.1f, backgroundArrivalSeconds)));
            // 读取游戏当前真实棋盘区域。
            Rect board = areas.Board;
            // 把像素坐标除以实际屏幕宽高，得到 Shader 所需矩形。
            _backgroundProperties.SetVector(BoardRectId, new Vector4(board.x / screenSize.x, board.y / screenSize.y, board.width / screenSize.x, board.height / screenSize.y));
            // 在一组数据完整后提交至同一背景 Renderer。
            _backgroundProperties.ApplyTo(backgroundRenderer);
        }
```

[GamePresentation.Chapters.cs · 第 323–337 行](https://github.com/Yokino337088/RevGame/blob/01d6ebf1a58d88454f502f232f31ea00763476cc/RevGame_Client/UnityProject/RevGame.Unity/Assets/GameScripts/View/Scene/GamePresentation.Chapters.cs#L323-L337)

### 退场的实际清理

🎯 这里最容易把两种清理混为一谈。`RevShader.ClearOverrides` 清 Unity 对象上的覆盖，缓冲的 `Clear` 清下次准备的数据，租约的 `Dispose` 才归还贴图、Sprite 和材质等资源引用。

```csharp
// 背景退出走实际的恢复入口。
private void RestoreOriginalBackground()
{
    // 仅在绘制对象仍存在时撤下引用。
    if (backgroundRenderer != null)
    {
        // 先摘掉当前章的 Sprite。
        backgroundRenderer.sprite = null;
        // 还原原始材质模板。
        backgroundRenderer.sharedMaterial = _originalBackgroundMaterial;
        // 恢复背景初始比例。
        backgroundRenderer.transform.localScale = _originalBackgroundScale;
        // 恢复初始位置。
        backgroundRenderer.transform.position = _originalBackgroundPosition;
        // 通过 RevShader 清除已经写进 Renderer 的覆盖。
        RevShader.ClearOverrides(backgroundRenderer);
    }
    // 清掉宿主持有的 RevShaderBlock 内容。
    _backgroundProperties?.Clear();
    // 最后归还当前章节的真实资源租约。
    _currentBackground?.Dispose();
    // 去掉对旧租约的引用。
    _currentBackground = null;
    // 标记目前没有活跃章节。
    _activeBackgroundChapter = 0;
    // 清空上轮 UV 缓存。
    _lastBackgroundUv = Vector4.zero;
    // 释放对项目缓冲对象的引用。
    _backgroundProperties = null;
    // 恢复预烘策略的初始标记。
    _defaultBakedBackground = false;
}
```

[GamePresentation.Chapters.cs · 第 356–374 行](https://github.com/Yokino337088/RevGame/blob/01d6ebf1a58d88454f502f232f31ea00763476cc/RevGame_Client/UnityProject/RevGame.Unity/Assets/GameScripts/View/Scene/GamePresentation.Chapters.cs#L356-L374)

## 💬 RevGame 实践二 · 剧情 RawImage 怎么独立用材质

🔎 剧情拿战斗材质作模板，实际绘制要用自己的材质。RevShader 在 `OwnMaterial` 这一行接管实例生命周期。紧跟着取到 `UnityEngine.Material`，C# 设的贴图、UV 和其他参数由 Unity 自己写入。只看 `SetFloat` 几行，确实看不出来模块管的是哪一步。

### 1. 从已交接背景或独立预览拿到真实素材

🎯 属于当前章的战斗背景已经可用时借模板，独立预览自己申请章节租约。跨帧时用 generation 判断旧请求有没有过期。

```csharp
// 找到当前世界表现对象。
GamePresentation presentation = FindObjectOfType<GamePresentation>();
// 取得战斗背景的真实绘制组件。
SpriteRenderer renderer = presentation?.BackgroundRenderer;
// 核对图、材质和已交割章号。
if (renderer != null && renderer.sprite != null && renderer.sharedMaterial != null && presentation.BackgroundChapter == chapter)
{
    // 把当前世界材质当作剧情的模板。
    BindChapter(renderer.sharedMaterial, renderer.sprite, renderer.sprite.texture, chapter);
}
// 独立预览允许自行加载缺少的章节。
else if (preview)
{
    // 按在场配置或项目默认配置选择资源。
    var style = presentation == null ? GamePresentation.DefaultBackgroundStyle(chapter) : presentation.BackgroundStyle(chapter);
    // 创建本次预览独立持有的租约。
    var lease = new ChapterBackgroundLease(chapter, style);
    // 先登记所有者，关窗就能归还。
    _chapterLease = lease;
    // 等待真实素材加载完毕。
    await lease.LoadAsync(chapter);
    // 跨帧回来先检查是否已关窗或换页。
    if (generation != _generation)
    {
        // 放弃过期的 UI 装配。
        return;
    }
    // 从实际 Sprite 或独立资源取得纹理。
    Texture texture = lease.Sprite == null ? lease.Texture : lease.Sprite.texture;
    // 把确认可用的本轮资源交给材质绑定。
    BindChapter(lease.Material, lease.Sprite, texture, chapter);
}
```

[StoryBackdrop.cs · 第 85–103 行](https://github.com/Yokino337088/RevGame/blob/01d6ebf1a58d88454f502f232f31ea00763476cc/RevGame_Client/UnityProject/RevGame.Unity/Assets/GameScripts/View/Scene/StoryBackdrop.cs#L85-L103)

### 2. 只有分配和归还走 RevShader，写值用 Unity

🎯 `_chapterMaterial` 持有一份材质租约。材质克隆完成后，后续都针对自己的实例写。第 1 章核对图集坐标，后续章写自己的画幅与预览状态。剧情默认关闭棋盘保护，这份设置不会写回战斗模板。

```csharp
// 把一章可用的材质与贴图装到剧情 RawImage。
private void BindChapter(Material source, Sprite sprite, Texture texture, int chapter)
{
    // 有 Sprite 就取图集外框，无 Sprite 使用全纹理。
    Vector4 uv = sprite == null ? new Vector4(0, 0, 1, 1) : DataUtility.GetOuterUV(sprite);
    // 以原画或 Sprite 真实尺寸确定宽高比。
    _sourceAspect = sprite == null ? (float)texture.width / texture.height : sprite.rect.width / sprite.rect.height;
    // 把纹理绑定给剧情的 UI。
    _image.texture = texture;
    // 让 RawImage 使用刚才计算的 UV 范围。
    _image.uvRect = new Rect(uv.x, uv.y, uv.z - uv.x, uv.w - uv.y);
    // 调用 RevShader，复制模板并取得材质租约。
    _chapterMaterial = RevShader.OwnMaterial(source);
    // 从租约取真正由 Unity 绘制的 Material。
    Material chapterMaterial = _chapterMaterial.Material;
    // Unity 写 UI 通用取样纹理。
    chapterMaterial.SetTexture("_MainTex", texture);
    // Unity 写章节 Shader 的显式纹理。
    chapterMaterial.SetTexture("_ChapterTex", texture);
    // 第一章需要额外的图集矩形。
    if (chapter == 1)
    {
        // Unity 将实际图集矩形写到材质。
        chapterMaterial.SetVector("_ArtUvRect", new Vector4(uv.x, uv.y, uv.z - uv.x, uv.w - uv.y));
    }
    // 独立原画走下面的路径。
    else
    {
        // 写章节画幅。
        chapterMaterial.SetFloat("_Aspect", _sourceAspect);
        // 以完成过渡的状态显示。
        chapterMaterial.SetFloat("_Transition", 1);
        // 正常播放，不锁到预览帧。
        chapterMaterial.SetFloat("_PreviewTime", -1);
    }
    // 只在当前 Shader 声明了棋盘保护时提交。
    if (chapterMaterial.HasProperty("_BoardProtection"))
    {
        // 剧情画面把棋盘保护强度归零。
        chapterMaterial.SetFloat("_BoardProtection", 0);
    }
    // 仅对支持场景时钟的材质配置时钟。
    if (chapterMaterial.HasProperty("_EffectTime"))
    {
        // 按现有项目 Shader 约定使用剧情正常时钟。
        chapterMaterial.SetFloat("_EffectTime", -1);
    }
    // 最后把独立材质交给当前 RawImage。
    _image.material = chapterMaterial;
}
```

[StoryBackdrop.cs · 第 120–150 行](https://github.com/Yokino337088/RevGame/blob/01d6ebf1a58d88454f502f232f31ea00763476cc/RevGame_Client/UnityProject/RevGame.Unity/Assets/GameScripts/View/Scene/StoryBackdrop.cs#L120-L150)

### 3. 先解绑 UI，再释放两层租约

🎯 同一个函数服务关窗、重开和销毁。解绑实际 UI 引用以后，可释放材质克隆，最后处理预览租约。独立首页和章节 0 分支保留其自己的资源句柄路径。

```csharp
// 剧情背景集中撤回持有内容。
public void Release()
{
    // 让正在等待的旧请求失效。
    _generation++;
    // 撤掉已就绪标记。
    Ready = false;
    // 只有还存在 UI 时移除其绘制引用。
    if (_image != null)
    {
        // 从 RawImage 摘下贴图。
        _image.texture = null;
        // 从当前绘制对象摘下材质。
        _image.material = null;
    }
    // 独立剧情材质走资源系统手动引用。
    if (_standaloneMaterial != null)
    {
        // 用本章已登记的地址找到持有项。
        var (root, name) = StandaloneMaterial(Chapter);
        // 归还这一份 RevResManager 引用。
        RevResManager.Release(root, name, RevResLifetime.Manual);
        // 丢弃已归还的句柄。
        _standaloneMaterial = null;
    }
    // 释放由 RevShader 创建的材质克隆。
    _chapterMaterial?.Dispose();
    // 清空克隆租约字段。
    _chapterMaterial = null;
    // 释放本轮独立预览的章节资源。
    _chapterLease?.Dispose();
    // 不再保有预览租约。
    _chapterLease = null;
}
```

[StoryBackdrop.cs · 第 166–185 行](https://github.com/Yokino337088/RevGame/blob/01d6ebf1a58d88454f502f232f31ea00763476cc/RevGame_Client/UnityProject/RevGame.Unity/Assets/GameScripts/View/Scene/StoryBackdrop.cs#L166-L185)

## 🧪 在框架 Demo 跑通 Bind 和 Follow

🔎 要用模型数据变化驱动单个对象，可以从框架真实演示入手。Revolution Demo 的两块面片共用一个材质，只让左边跟模型。保持右边作对照，能直接看出有没有写穿共享模板。

### 1. 一次准备、一次订阅

🎯 打开 `Assets/Revolution.Demo/RevAutomation.Demo/RevAutomationDemo.unity`；这个片段是当前框架实际跑的接线。

```csharp
// 收到演示的上色指令后处理能量值。
private void Paint(float level)
{
    // 校验输入在约定范围内且可参与插值。
    if (float.IsNaN(level) || level < 0f || level > 1f)
    {
        // 向命令调用者报告非法能量。
        throw new RevGMUsageException("能量必须在0和1之间。");
    }

    // 确认对照面片和共享材质已装配。
    EnsureVisuals();
    // 把能量写进真实模型。
    _model.Set(level);
    // 只在第一次接管左面片时订阅。
    if (_binding == null)
    {
        // RevShader.Bind 捕获左面片的原有状态。
        _binding = RevShader.Bind(_left);
        // 订阅模型读视图，首次同步当前值，之后跟随已提交更新。
        _binding.Follow(_model.View, Project);
    }
}

// 把同一份模型快照投影为画面属性。
private void Project(RevShaderBlock block, float level)
{
    // 计数供演示检查重复输入的实际投影次数。
    _projectionCount++;
    // 在左面片基色和充能色之间插值。
    block.SetColor(TintId, Color.Lerp(BaselineColor, ChargedColor, level));
    // 同时写入诊断用数值。
    block.SetFloat(LevelId, level);
}
```

[RevShaderDemo.cs · 第 83–105 行](https://github.com/Yokino337088/Revolution/blob/fd02de078e5db93d1e04bb30738a15ed257de71b/RevolutionFrameWork_Unity/Assets/Revolution.Demo/RevAutomation.Demo/RevShaderDemo.cs#L83-L105)

### 2. 恢复后观察真正的旧色

🎯 解绑以后 Demo 仍再写一次模型。此时左边保持恢复后的青色，用变化动作验证订阅确实已解除。

```csharp
// 执行演示的恢复指令。
private void Restore()
{
    // 先查看当前有没有活跃接管。
    if (_binding == null)
    {
        // 没有接管时保持现状。
        return;
    }

    // 释放绑定并交回接管之前的有效覆盖。
    _binding.Dispose();
    // 删掉这一轮的持有引用。
    _binding = null;
    // 再提交不同模型值，让读者检查解除后的画面。
    _model.Set(_model.Read() < .5f ? 1f : 0f);
}
```

[RevShaderDemo.cs · 第 203–213 行](https://github.com/Yokino337088/Revolution/blob/fd02de078e5db93d1e04bb30738a15ed257de71b/RevolutionFrameWork_Unity/Assets/Revolution.Demo/RevAutomation.Demo/RevShaderDemo.cs#L203-L213)

### 🎮 真正操作一次 Demo

1. 🎚️ 在开发态进入 Play，用 GM（开发调试指令）执行 `Shader演示/上色 0.875`。预期左色变化，右块留在共享蓝色。

2. ↩️ 执行 `Shader演示/还原`。左面片恢复青色，提交另一个模型值后仍保持该状态。

3. 🧹 执行 `Shader演示/清理`。在 RevMCP 发现后查 `demo.shader.state`，确认临时面片、模型和材质收场。

📸 **下面两张图来自框架 Demo。** 截取条件为 Windows Editor、DX11、Built-in 管线。左图为模型上色，右图为解除绑定后的原始覆盖。

| 跟随模型后 | 解绑还原后 |
| --- | --- |
| ![左块橙色、右块蓝色](https://raw.githubusercontent.com/wiki/Yokino337088/Revolution/assets/revshader/charged.png) | ![左块青色、右块仍蓝色](https://raw.githubusercontent.com/wiki/Yokino337088/Revolution/assets/revshader/restored.png) |

🧪 复做演示时，在同一会话里检查重复输入、非法值、材质槽还原以及自有材质隔离。右侧对照面片应始终保留共享原色。 [Demo 接入提交](https://github.com/Yokino337088/Revolution/commit/fee92688b6a8959acf2f053a054138923c7b9163)

## 🔎 RevGame 的验证与常见问题

🎮 在独立隔离会话按项目规范进入 Play，先发现 RevMCP 能力。在正常章节入口进入战斗，核对真实背景状态和画面。剧情的临时资源归还用独立预览验证，引用数看本轮起点、增量和退回点。

| 现场现象 | 先查哪里 | 通过要看到什么 |
| --- | --- | --- |
| 对照面片同时变色 | 比较 sharedMaterial 与目标实际覆盖，确认写到左 Renderer 的属性块。 | 上色后左边暖、右边原色；还原后左边回青。 |
| 第一章图集白块或裁错 | 对照 _ChapterTex 实际纹理、_ArtUvRect 以及 Sprite 外框。 | 实际帧采用所属图集区间。 |
| 关剧情后素材一直不还 | 在隔离独立预览，关前、开后、关后各用 story.background-refs 查询同章材质和贴图。 | 孤立预览读到引用基线 → 增加 → 回基线。 |
| 切章后旧参数盖住新图 | 用 game.performance.background 查当前章实际纹理和显示状态，配合真实抓帧。 | 章号、活动资源和可见画面一致。 |
| 换管线后性能改变 | 对照对应平台、渲染管线、对象量和相同动态状态下的批次与整帧。 | 找到一致负载下的有效样本，性能报告记录条件。 |

📋 复验 RevGame 时记录目标构建、实际资源模式、章号、画面和引用查询回执。运行数据随实测条件交付。 [RevGame 接入提交](https://github.com/Yokino337088/RevGame/commit/083838f919faf9deec5f14318a94526a3191e2b4)

📚 [C# 视图模板](https://github.com/Yokino337088/Revolution/blob/main/Skills/revolution-framework/templates/RevShaderFloatView.cs.txt) · [框架接线规范](https://github.com/Yokino337088/Revolution/blob/main/Skills/revolution-framework/references/revshader.md) · [架构解析](https://github.com/Yokino337088/Revolution/blob/main/Revolution.Document/%E7%9D%80%E8%89%B2%E5%8F%82%E6%95%B0/RevShader%E6%9E%B6%E6%9E%84%E8%A7%A3%E6%9E%90.md)
