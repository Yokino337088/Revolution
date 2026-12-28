// 用代码生成两种样板舞台。美术资源不参与这一组演出调度和退出验收。

#if UNITY_EDITOR || DEVELOPMENT_BUILD || REV_AUTOMATION
using System;
using System.Collections.Generic;
using Revolution.ShowTime;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Revolution.Demo.ShowTime
{
    /// <summary>两套由代码搭出的舞台。框架样板场景用 GM 打开，适合从零验证绑定、时钟和恢复。</summary>
    public sealed class ShowTimeDemo : MonoBehaviour
    {
        /// <summary>样板场景中当前运行的演示，退出 Play 不沿用旧引用。</summary>
        private static ShowTimeDemo _current;
        /// <summary>镜头 FOV 与正交尺寸沿用相同的故事节拍。</summary>
        private RevShowTimeProgram _program;
        /// <summary>装配的当前演员和上一个已归还的演员。</summary>
        private Transform _actor;
        /// <summary>只读验收上一个演员的位置是否恢复。</summary>
        private Transform _previousActor;
        /// <summary>运行时持有的播放器和开发态入口。</summary>
        private RevShowTimePlayer _player;
        /// <summary>用途结束时先注销工具，再释放播放器。</summary>
        private RevShowTimeAutomation _automation;
        /// <summary>只在 studio 样板借用镜头，普通演示不开额外纹理。</summary>
        private RevShowTimePortrait _portrait;
        /// <summary>卡片像素比例发生改变时同步到画布布局。</summary>
        private UnityEngine.UI.AspectRatioFitter _fit;
        /// <summary>角色动作之外的交互旋转轴，换演员后继续使用。</summary>
        private Transform _pivot;
        /// <summary>由工作室样板负责释放的三点布光。</summary>
        private RevShowTimeLighting _lighting;
        /// <summary>在专用相机完成绘制后保存结果的历史会话。</summary>
        private RevShowTimeHistory _history;
        /// <summary>每次换演员更新编号，避免同款外观重新进场时误读上次历史。</summary>
        private string _source = "actor-0";
        /// <summary>本次舞台换装的次数，只在换装成功时增长。</summary>
        private int _swaps;
        /// <summary>实际出图镜头，演出修改的是它的投影。</summary>
        private Camera _view;
        /// <summary>切换演示后归还场景原相机的开启状态。</summary>
        private Camera[] _originalCameras;
        /// <summary>记录并恢复调用方原本打开的运行时音频监听器。</summary>
        private AudioListener[] _originalListeners;
        /// <summary>演示声音来自现场合成音频，退出时随舞台关闭。</summary>
        private AudioSource _voice;
        /// <summary>显式销毁运行时克隆出来的非场景资源。</summary>
        private readonly List<UnityEngine.Object> _media = new List<UnityEngine.Object>();
        /// <summary>2D 或 3D 模式名。</summary>
        private string _mode;
        /// <summary>用于在截图里显示当前演出，而非依赖专用 UI Prefab。</summary>
        private GUIStyle _heading;

        /// <summary>仅在仓库的 SampleScene 安装示例指令，换场后注销。</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void RegisterDemo()
        {
            SceneManager.sceneUnloaded -= OnSampleUnloaded;
            if (SceneManager.GetActiveScene().path != "Assets/Scenes/SampleScene.unity")
            {
                return;
            }

            SceneManager.sceneUnloaded += OnSampleUnloaded;
            RevGM.Register("演出/演示", "打开 2d、3d 或带卡片和布光的 studio 手动舞台",
                args => StartDemo(args.Str(0)), RevGMArg.Enum("维度", "2d", "3d", "studio"));
            RevGM.Register("演出/换演员", "保持当前阶段和时间，换成另一个独立对象",
                _ => GetDemo().ReplaceActor());
            RevGM.Register("演出/无效绑定", "故意漏相机，确认当前演出能继续",
                _ => GetDemo().CheckRejectedSwap());
            RevGM.Register("演出/清理演示", "释放本示例的场景及音频，归还原相机", _ =>
            {
                CloseDemo();
                return "closed";
            });
            RevGM.Register("演出/自检", "用同一蓝图验证双实例、边界事件及退出还原", _ => CheckIsolation());
            RevGM.Register("演出/轨道自检", "核对淡入、材质、粒子、动画及域关闭后的实际恢复", _ => ShowTimeTrackChecks.Run());
            RevGM.Register("演出/展台自检", "核对前向轨、表情、布光、卡片与历史归还", _ => ShowTimeStageChecks.Run());
        }

        /// <summary>只在示例场景被卸载时解除该场景登记的 GM。</summary>
        private static void OnSampleUnloaded(Scene scene)
        {
            if (scene.path != "Assets/Scenes/SampleScene.unity")
            {
                return;
            }

            SceneManager.sceneUnloaded -= OnSampleUnloaded;
            RevGM.Unregister("演出/演示");
            RevGM.Unregister("演出/换演员");
            RevGM.Unregister("演出/无效绑定");
            RevGM.Unregister("演出/清理演示");
            RevGM.Unregister("演出/自检");
            RevGM.Unregister("演出/轨道自检");
            RevGM.Unregister("演出/展台自检");
        }

        /// <summary>关闭旧舞台后调用正常的装配路径，初次失败也尽力恢复相机。</summary>
        private static string StartDemo(string requestedMode)
        {
            CloseDemo();
            var stage = new GameObject("ShowTime " + requestedMode);
            stage.transform.position = new Vector3(0f, -40f, 0f);
            var demo = stage.AddComponent<ShowTimeDemo>();
            _current = demo;
            try
            {
                demo.Open(requestedMode);
                return "opened " + requestedMode;
            }
            catch
            {
                CloseDemo();
                throw;
            }
        }

        /// <summary>每次命令从实际会话读取实例，缺少前置时给出人能懂的提示。</summary>
        private static ShowTimeDemo GetDemo()
        {
            if (!_current)
            {
                throw new RevGMUsageException("先运行 演出/演示 2d 或 3d。");
            }
            return _current;
        }

        /// <summary>同步归还工具和相机，再让 Unity 销毁本轮舞台对象。</summary>
        private static void CloseDemo()
        {
            ShowTimeDemo released = _current;
            _current = null;
            if (released)
            {
                released.Release();
                released.gameObject.SetActive(false);
                Destroy(released.gameObject);
            }
        }

        /// <summary>创建独立镜头和演员，把真实变换绑定给同一个纯代码蓝图。</summary>
        private void Open(string requestedMode)
        {
            _mode = requestedMode;
            bool is2D = _mode == "2d";
            _originalCameras = Camera.allCameras;
            foreach (Camera camera in _originalCameras)
            {
                camera.enabled = false;
            }

            var original = new List<AudioListener>();
            foreach (var listener in FindObjectsOfType<AudioListener>())
            {
                if (!listener.enabled)
                {
                    continue;
                }
                original.Add(listener);
                listener.enabled = false;
            }
            _originalListeners = original.ToArray();

            _player = RevShowTime.Open(gameObject, RevShowTimeClock.Manual);
            BuildStage(is2D);
            if (_mode == "studio")
            {
                OpenStudio();
            }
            _actor = MakeActor(is2D, false);
            _voice = gameObject.AddComponent<AudioSource>();
            _voice.playOnAwake = false;
            _voice.spatialBlend = 0f;
            _voice.clip = MakeTone();

            _program = RevShowTime.Create(_mode == "2d" ? "Signal bloom" : "Orbit chamber")
                .Entrance(2, lane =>
                {
                    lane.Move("actor", 0, 2, new Vector3(-2f, 0f, 0f), Vector3.zero);
                    lane.Scale("actor", 0, 2, Vector3.one * 0.55f, Vector3.one);
                    if (is2D)
                    {
                        lane.OrthographicSize("camera", 0, 2, 6f, 4f);
                    }
                    else
                    {
                        lane.FieldOfView("camera", 0, 2, 50f, 38f);
                    }
                    lane.ScopedCue(0.35, _ =>
                    {
                        _voice.Play();
                        return _voice.Stop;
                    });
                })
                .Idle(2, lane => lane
                    .Move("actor", 0, 1, Vector3.zero, Vector3.up * 0.28f, RevEase.InOutQuad)
                    .Move("actor", 1, 1, Vector3.up * 0.28f, Vector3.zero, RevEase.InOutQuad))
                .Exit(0.75, lane => lane.Scale("actor", 0, 0.75, Vector3.one, Vector3.one * 0.05f))
                .Build();
            _player.Play(_program, Bind(_actor));
            _automation = RevShowTimeAutomation.AttachStage(_player, _portrait, _lighting, _history);
            RevRuntimeAutomation.Register<RevShowTimeAutomation.Query, DemoState>("showtime.demo.state", "核对实际舞台、演员、镜头与音源",
                _ => Observe(), readOnly: true, owner: this);
        }

        /// <summary>运行时实际绑定的对象和属性，用于测试数值与截图相互校验。</summary>
        [Serializable]
        public sealed class DemoState
        {
            /// <summary>当前显示 2d 或 3d 样板。</summary>
            public string mode;
            /// <summary>演员的局部横向位置。</summary>
            public float actorX;
            /// <summary>上一个演员的局部横向位置，验证重绑已归还原值。</summary>
            public float previousX;
            /// <summary>当前实际出图相机的垂直视野或正交尺寸。</summary>
            public float lens;
            /// <summary>实际运行时音源是否在播放。</summary>
            public bool audioPlaying;
            /// <summary>运行时音频的采样位置。</summary>
            public int audioSamples;
        }

        /// <summary>从组件读真实值，拒绝用预期画面或缓存数值报通过。</summary>
        private DemoState Observe() => new DemoState
        {
            mode = _mode,
            actorX = _actor.localPosition.x,
            previousX = _previousActor ? _previousActor.localPosition.x : 0f,
            lens = _view.orthographic ? _view.orthographicSize : _view.fieldOfView,
            audioPlaying = _voice.isPlaying,
            audioSamples = _voice.timeSamples
        };

        /// <summary>一次热换的最小实例，只替换演员槽位并保留播放时间。</summary>
        private string ReplaceActor()
        {
            Transform next = MakeActor(_mode == "2d", true);
            _player.Play(_program, Bind(next), keepPosition: true);
            _previousActor = _actor;
            _previousActor.gameObject.SetActive(false);
            _actor = next;
            _source = "actor-" + (++_swaps);
            return "swapped";
        }

        /// <summary>故意漏掉相机槽，并核对现有会话的定位或姿态仍然有效。</summary>
        private string CheckRejectedSwap()
        {
            var before = _player.Snapshot();
            Vector3 pose = _actor.localPosition;
            try
            {
                _player.Play(_program, new RevShowTimeBindings().Set("actor", _actor), keepPosition: true);
            }
            catch (ArgumentException)
            {
                var after = _player.Snapshot();
                if (after.phase == before.phase && after.seconds == before.seconds && _actor.localPosition == pose)
                {
                    return "kept";
                }
            }

            throw new InvalidOperationException("拒绝换装后，旧演出的阶段、时间或姿态改变。");
        }

        /// <summary>不同演员的槽位表各自创建，镜头仍由示例宿主持有。</summary>
        private RevShowTimeBindings Bind(Transform model) => new RevShowTimeBindings().Set("actor", model).Set("camera", _view);

        /// <summary>生成镜头、舞台和点缀，无需预制体或外部美术资源。</summary>
        private void BuildStage(bool is2D)
        {
            var camera = Node("ShowTime Camera");
            _view = camera.AddComponent<Camera>();
            camera.AddComponent<AudioListener>();
            _view.clearFlags = CameraClearFlags.SolidColor;
            _view.backgroundColor = new Color(0.026f, 0.067f, 0.114f);
            _view.nearClipPlane = .05f;
            _view.orthographic = is2D;
            _view.orthographicSize = 4.6f;
            _view.fieldOfView = 41f;
            camera.transform.localPosition = is2D ? new Vector3(0f, 0f, -12f) : new Vector3(0f, 2.4f, -8f);
            if (!is2D)
            {
                camera.transform.localRotation = Quaternion.Euler(14f, 0f, 0f);
                var key = Node("Key").AddComponent<Light>();
                key.type = LightType.Point;
                key.color = new Color(.70f, .90f, 1f);
                key.range = 18f;
                key.intensity = 2.2f;
                key.transform.localPosition = new Vector3(-3f, 4f, -4f);
                var rim = Node("Fill").AddComponent<Light>();
                rim.type = LightType.Point;
                rim.color = new Color(1f, .60f, .34f);
                rim.range = 14f;
                rim.intensity = 1.7f;
                rim.transform.localPosition = new Vector3(3f, 2f, 2f);
                if (_mode == "studio")
                {
                    key.enabled = false;
                    rim.enabled = false;
                }
                var pedestal = Shape(PrimitiveType.Cylinder, "Plinth", transform, new Color(.13f, .25f, .32f));
                pedestal.localPosition = Vector3.down * 1.38f;
                pedestal.localScale = new Vector3(3.7f, .22f, 3.7f);
            }

            var rings = Node("Orbit guides").transform;
            rings.localPosition = is2D ? new Vector3(0f, 0f, 1f) : Vector3.down * 1.15f;
            if (!is2D)
            {
                rings.localRotation = Quaternion.Euler(90f, 0f, 0f);
            }

            DrawRing(rings, is2D ? 2.2f : 2.1f, new Color(.24f, .89f, .87f), .018f);
            DrawRing(rings, is2D ? 2.7f : 2.45f, new Color(.20f, .48f, .65f), .01f);
            DrawRing(rings, is2D ? 3.2f : 2.85f, new Color(.16f, .31f, .49f), .012f);
        }

        /// <summary>额外展示如何在同一份播放器上按需装配三个可独立释放的功能。</summary>
        private void OpenStudio()
        {
            // 空白样板场景没有输入系统时只补本舞台的一份。正式页面由项目的 RevUI 管理。
            if (!FindObjectOfType<UnityEngine.EventSystems.EventSystem>(true))
            {
                var events = Node("Preview Input");
                events.AddComponent<UnityEngine.EventSystems.EventSystem>();
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
                var module = Type.GetType("UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem");
                if (module == null)
                {
                    throw new InvalidOperationException("当前工程需要启用 Input System 的 UI 输入模块。");
                }
                events.AddComponent(module);
#else
                events.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();
#endif
            }
            _pivot = Node("Turntable").transform;
            var canvas = Node("Preview UI").AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.gameObject.AddComponent<UnityEngine.UI.GraphicRaycaster>();
            var card = new GameObject("Preview Card", typeof(RectTransform), typeof(UnityEngine.UI.RawImage)).GetComponent<UnityEngine.UI.RawImage>();
            card.transform.SetParent(canvas.transform, false);
            card.rectTransform.anchorMin = Vector2.zero;
            card.rectTransform.anchorMax = Vector2.one;
            card.rectTransform.sizeDelta = Vector2.zero;
            // 让方形卡在不同画幅下居中，不拉宽真实角色。
            _fit = card.gameObject.AddComponent<UnityEngine.UI.AspectRatioFitter>();
            _fit.aspectMode = UnityEngine.UI.AspectRatioFitter.AspectMode.FitInParent;
            _fit.aspectRatio = 1f;
            _portrait = RevShowTime.Portrait(_view, _pivot, card, 768, 768);
            _portrait.EnableDrag();
            _lighting = RevShowTime.Lighting(Lamp("Studio Key"), Lamp("Studio Fill"), Lamp("Studio Rim"));
            _lighting.Blend(0);
            _history = RevShowTime.History(RenderTextureFormat.ARGB32, _player);
            // 内置管线与 SRP 各使用自己的绘制完成入口。两者都只记录专用相机。
            Camera.onPostRender += AfterCamera;
            UnityEngine.Rendering.RenderPipelineManager.endCameraRendering += AfterPipeline;
        }

        /// <summary>这些灯随示例场景销毁，冷暖比例沿用扩展的默认配方。</summary>
        private Light Lamp(string label)
        {
            var lamp = Node(label).AddComponent<Light>();
            lamp.type = LightType.Directional;
            return lamp;
        }

        /// <summary>内置管线在相机完成后复制最终颜色，不主动触发第二次渲染。</summary>
        private void AfterCamera(Camera camera)
        {
            if (!UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline)
            {
                RecordCamera(camera);
            }
        }

        /// <summary>由支持相机结束回调的 SRP 转发同一条路径。</summary>
        private void AfterPipeline(UnityEngine.Rendering.ScriptableRenderContext context, Camera camera) => RecordCamera(camera);

        /// <summary>示例只存颜色，不做时域抗锯齿。手动演出暂停时画面仍可随输入旋转。</summary>
        private void RecordCamera(Camera camera)
        {
            if (camera == _view && _portrait != null && camera.targetTexture == _portrait.Texture)
            {
                float aspect = (float)_portrait.Texture.width / _portrait.Texture.height;
                if (!Mathf.Approximately(_fit.aspectRatio, aspect))
                {
                    _fit.aspectRatio = aspect;
                }
                _history.Record(camera, _portrait.Texture, _source, "studio", Time.unscaledTimeAsDouble);
            }
        }

        /// <summary>绘制固定点数的线环，使用当前工程可用的非照明着色器。</summary>
        private void DrawRing(Transform parent, float radius, Color color, float width)
        {
            var ring = Node("Orbit");
            ring.transform.SetParent(parent, false);
            var line = ring.AddComponent<LineRenderer>();
            line.useWorldSpace = false;
            line.loop = true;
            line.positionCount = 96;
            line.widthMultiplier = width;
            line.sharedMaterial = MaterialFor(Shader.Find("Sprites/Default"), Color.white);
            line.startColor = line.endColor = color;
            for (int i = 0; i < line.positionCount; i++)
            {
                float angle = 2f * Mathf.PI * i / line.positionCount;
                line.SetPosition(i, new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * radius);
            }
        }

        /// <summary>按维度创建精灵演员或几何演员。修改后的颜色用于目测热换。</summary>
        private Transform MakeActor(bool is2D, bool replacement)
        {
            Transform root = Node(replacement ? "Amber actor" : "Cyan actor").transform;
            if (_pivot)
            {
                root.SetParent(_pivot, false);
            }
            root.localPosition = new Vector3(replacement ? 2f : -2f, 0f, 0f);
            Color tint = replacement ? new Color(1f, .61f, .29f) : new Color(.20f, .83f, .81f);
            if (is2D)
            {
                var sprite = root.gameObject.AddComponent<SpriteRenderer>();
                sprite.sprite = MakeSprite(tint);
            }
            else
            {
                Transform core = Shape(PrimitiveType.Cube, "Crystal", root, tint);
                core.localRotation = Quaternion.Euler(31f, 25f, 43f);
                core.localScale = new Vector3(1f, 1.12f, .95f);
                for (int i = 0; i < 5; i++)
                {
                    float radians = i * 2f * Mathf.PI / 5f;
                    Transform satellite = Shape(PrimitiveType.Sphere, "Satellite", root, Color.Lerp(tint, Color.white, .35f));
                    satellite.localPosition = new Vector3(Mathf.Cos(radians), .35f * Mathf.Cos(radians * 2), Mathf.Sin(radians)) * 1.5f;
                    satellite.localScale = Vector3.one * (.15f + i * .035f);
                }
            }

            return root;
        }

        /// <summary>创建绘图节点，跟随舞台一起回收。</summary>
        private GameObject Node(string name)
        {
            var item = new GameObject(name);
            item.transform.SetParent(transform, false);
            return item;
        }

        /// <summary>使用 Unity 原语作为展示几何，展示由材质和时间轴提供。</summary>
        private Transform Shape(PrimitiveType type, string name, Transform parent, Color color)
        {
            GameObject item = GameObject.CreatePrimitive(type);
            item.name = name;
            item.transform.SetParent(parent, false);
            Shader shader = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline
                ? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard")
                : Shader.Find("Standard");
            item.GetComponent<Renderer>().sharedMaterial = MaterialFor(shader, color);
            var collider = item.GetComponent<Collider>();
            if (collider)
            {
                collider.enabled = false;
            }
            return item.transform;
        }

        /// <summary>创建本次演出自有的材质并记到回收表。</summary>
        private Material MaterialFor(Shader shader, Color color)
        {
            var material = new Material(shader) { color = color };
            _media.Add(material);
            return material;
        }

        /// <summary>直接画带透明边缘的晶体精灵，因此包内不依赖美术文件。</summary>
        private Sprite MakeSprite(Color tint)
        {
            const int size = 96;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            _media.Add(texture);
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + .5f) / size * 2f - 1f;
                    float dy = (y + .5f) / size * 2f - 1f;
                    float edge = Mathf.Abs(dx) * 1.4f + Mathf.Abs(dy);
                    Color color = Color.Lerp(tint * .55f, Color.white, Mathf.Clamp01(.92f - Mathf.Abs(dx + .1f) * 2.2f + dy * .28f));
                    color.a = Mathf.Clamp01((.94f - edge) * 44f);
                    pixels[y * size + x] = color;
                }
            }

            texture.SetPixels(pixels);
            texture.Apply(false, true);
            Sprite sprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(.5f, .5f), 35f);
            _media.Add(sprite);
            return sprite;
        }

        /// <summary>合成一声渐弱的提示音，示例可以验证 AudioSource 播放标志和声音清理。</summary>
        private AudioClip MakeTone()
        {
            const int frequency = 22050;
            var tone = AudioClip.Create("ShowTime cue", frequency * 3, 1, frequency, false);
            _media.Add(tone);
            var samples = new float[frequency * 3];
            for (int i = 0; i < samples.Length; i++)
            {
                float time = (float)i / frequency;
                samples[i] = .16f * Mathf.Sin(time * 440f * Mathf.PI * 2f) * Mathf.Exp(-time * 1.7f) * Mathf.Min(1f, time * 100f);
            }
            tone.SetData(samples, 0);
            return tone;
        }

        /// <summary>截图上写出维度和实际阶段。演出定位仍来自同一个播放器。</summary>
        private void OnGUI()
        {
            if (_player == null)
            {
                return;
            }
            if (_heading == null)
            {
                _heading = new GUIStyle(GUI.skin.label) { fontSize = 30, fontStyle = FontStyle.Bold };
                _heading.normal.textColor = new Color(.84f, .96f, .98f);
            }

            RevShowTimeSnapshot state = _player.Snapshot();
            GUI.Label(new Rect(30f, 22f, 720f, 50f), "SHOWTIME  /  " + _mode.ToUpperInvariant(), _heading);
            GUI.Label(new Rect(33f, 75f, 720f, 25f), state.program + "    /    " + state.phase + "    " + state.seconds.ToString("0.00") + " s");
        }

        /// <summary>停止本轮播放器并销毁自有素材，最后还原别人的相机和声音监听状态。</summary>
        private void Release()
        {
            RevRuntimeAutomation.UnregisterAllOf(this);
            _automation?.Dispose();
            _automation = null;
            _player?.Dispose();
            _player = null;
            Camera.onPostRender -= AfterCamera;
            UnityEngine.Rendering.RenderPipelineManager.endCameraRendering -= AfterPipeline;
            _history?.Dispose();
            _history = null;
            _lighting?.Dispose();
            _lighting = null;
            _portrait?.Dispose();
            _portrait = null;
            foreach (var asset in _media)
            {
                Destroy(asset);
            }
            _media.Clear();
            RestoreEnabled(_originalCameras);
            RestoreEnabled(_originalListeners);
            _originalCameras = null;
            _originalListeners = null;
        }

        /// <summary>示例仅记录过之前确实启用的组件，因此逐个恢复启用即可。</summary>
        private static void RestoreEnabled(Behaviour[] components)
        {
            if (components == null)
            {
                return;
            }
            foreach (var component in components)
            {
                if (component)
                {
                    component.enabled = true;
                }
            }
        }

        /// <summary>切场或停止 Play 也走与 GM 清理相同的归还。</summary>
        private void OnDestroy() => Release();

        /// <summary>两个玩家复用一份蓝图，检查步长、边界通知、定位和停止的真实结果。</summary>
        private static string CheckIsolation()
        {
            var left = new GameObject("ShowTime verify A");
            var right = new GameObject("ShowTime verify B");
            try
            {
                var program = RevShowTime.Create("isolation")
                    .Entrance(1, lane => lane.Move("actor", 0, 1, Vector3.zero, Vector3.right, RevEase.Linear).Cue(1, _ => { }))
                    .Idle(1, lane => lane.Cue(0, _ => { })).Build();
                using (var a = RevShowTime.Open(left, RevShowTimeClock.Manual))
                using (var b = RevShowTime.Open(right, RevShowTimeClock.Manual))
                {
                    a.Play(program, new RevShowTimeBindings().Set("actor", left.transform));
                    b.Play(program, new RevShowTimeBindings().Set("actor", right.transform));
                    a.Advance(1);
                    b.Advance(0.25);
                    var end = a.Snapshot();
                    a.Advance(1);
                    var loop = a.Snapshot();
                    a.Seek(RevShowTimePhase.Entrance, 0.5);
                    a.Stop();
                    if (end.phase != "Idle" || end.cues != 2 || loop.cycles != 1 || loop.cues != 3 ||
                        !Mathf.Approximately(right.transform.localPosition.x, 0.25f) ||
                        left.transform.localPosition != Vector3.zero || a.HasPresentation)
                    {
                        throw new InvalidOperationException("独立实例、事件边界或清理断言失败。");
                    }
                }
                return "isolated";
            }
            finally
            {
                Destroy(left);
                Destroy(right);
            }
        }
    }
}
#endif
