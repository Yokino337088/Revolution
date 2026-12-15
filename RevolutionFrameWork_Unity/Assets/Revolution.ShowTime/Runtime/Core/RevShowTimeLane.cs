// 段内采样和事件轨道。在声明时校验时间，在播放时取得原值，定位只写可重建的画面。

using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Revolution.ShowTime
{
    /// <summary>一个阶段的相对时间。从零秒算起，轨道可以并行。</summary>
    public sealed class RevShowTimeLane
    {
        /// <summary>本阶段的结束秒数，超出它的轨道会在建表时拒绝。</summary>
        private readonly double _duration;
        /// <summary>保留声明顺序，给同一秒的轨道一个确定的先后关系。</summary>
        private readonly List<RevShowTimeTrack> _tracks = new List<RevShowTimeTrack>();

        /// <summary>由阶段构建器创建，配置回调结束后复制轨道。</summary>
        internal RevShowTimeLane(double duration) => this._duration = duration;

        /// <summary>按声明顺序提交前向帧。适用于依赖上一帧状态的作者取样与音轨。</summary>
        public RevShowTimeLane Frame<TTarget>(string slot, Action<TTarget, RevShowTimeFrame> sample,
            Action<TTarget> release = null) where TTarget : Object
        {
            if (string.IsNullOrWhiteSpace(slot))
            {
                throw new ArgumentException("前向轨需要绑定槽。", nameof(slot));
            }
            if (sample == null)
            {
                throw new ArgumentNullException(nameof(sample));
            }
            return Add(new RevShowTimeTrack(0d, _duration, false, bindings => bindings.Get<TTarget>(slot), context =>
            {
                var target = context.Bindings.Get<TTarget>(slot);
                return new RevShowTimeBoundTrack(null, frame: frame =>
                {
                    if (!target)
                    {
                        throw new InvalidOperationException($"前向帧轨的目标「{slot}」已经销毁。");
                    }
                    sample(target, frame);
                }, releaseFrame: release == null ? null : () =>
                {
                    if (target)
                    {
                        release(target);
                    }
                });
            }, isFrame: true));
        }

        /// <summary>按显式首尾值移动，坐标相对于绑定对象的父节点。</summary>
        public RevShowTimeLane Move(string slot, double at, double seconds, Vector3 from, Vector3 to, RevEase ease = RevEase.OutQuad) =>
            Value<Transform, Vector3>(slot, at, seconds, from, to, x => x.localPosition, (x, v) => x.localPosition = v,
                Vector3.LerpUnclamped, ease);

        /// <summary>在本地坐标旋转。输入四元数可由 Quaternion.Euler 生成。</summary>
        public RevShowTimeLane Rotate(string slot, double at, double seconds, Quaternion from, Quaternion to, RevEase ease = RevEase.InOutQuad) =>
            Value<Transform, Quaternion>(slot, at, seconds, from, to, x => x.localRotation, (x, v) => x.localRotation = v,
                Quaternion.SlerpUnclamped, ease);

        /// <summary>控制物体或 UI 节点的本地缩放。</summary>
        public RevShowTimeLane Scale(string slot, double at, double seconds, Vector3 from, Vector3 to, RevEase ease = RevEase.OutQuad) =>
            Value<Transform, Vector3>(slot, at, seconds, from, to, x => x.localScale, (x, v) => x.localScale = v,
                Vector3.LerpUnclamped, ease);

        /// <summary>为透视相机写入垂直视野角，单位是度。开始前核对输出相机自己的投影类型。</summary>
        public RevShowTimeLane FieldOfView(string slot, double at, double seconds, float from, float to, RevEase ease = RevEase.InOutQuad)
        {
            if (!Finite(from) || !Finite(to) || from <= 0f || from >= 180f || to <= 0f || to >= 180f)
            {
                throw new ArgumentOutOfRangeException(nameof(from), "透视 FOV 必须在 0 到 180 度之间。");
            }

            return Value<Camera, float>(slot, at, seconds, from, to, x => x.fieldOfView,
                (x, v) => x.fieldOfView = v, Mathf.Lerp, ease, x => !x.orthographic);
        }

        /// <summary>为正交相机写入视口一半的世界高度，常用于 2D 推拉镜头。</summary>
        public RevShowTimeLane OrthographicSize(string slot, double at, double seconds, float from, float to, RevEase ease = RevEase.InOutQuad)
        {
            if (!Finite(from) || !Finite(to) || from <= 0f || to <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(from), "正交尺寸须为有限的正数。");
            }

            return Value<Camera, float>(slot, at, seconds, from, to, x => x.orthographicSize,
                (x, v) => x.orthographicSize = v, Mathf.Lerp, ease, x => x.orthographic);
        }

        /// <summary>给 SpriteRenderer 调色或淡入。停止时归还原始颜色。</summary>
        public RevShowTimeLane Tint(string slot, double at, double seconds, Color from, Color to, RevEase ease = RevEase.Linear) =>
            Value<SpriteRenderer, Color>(slot, at, seconds, from, to, x => x.color, (x, v) => x.color = v, Color.Lerp, ease);

        /// <summary>修改 CanvasGroup 的可见度，停止时恢复宿主设置的 Alpha。</summary>
        public RevShowTimeLane Fade(string slot, double at, double seconds, float from, float to, RevEase ease = RevEase.Linear)
        {
            if (!Finite(from) || !Finite(to) || from < 0f || from > 1f || to < 0f || to > 1f)
            {
                throw new ArgumentOutOfRangeException(nameof(from), "Alpha 需要是 0 至 1 的有限数。");
            }
            return Value<CanvasGroup, float>(slot, at, seconds, from, to,
                x => x.alpha, (x, v) => x.alpha = v, Mathf.Lerp, ease);
        }

        /// <summary>在指定时刻打开或关闭 GameObject，定位和停止时也按原状态还原。</summary>
        public RevShowTimeLane Active(string slot, double at, bool active) =>
            Value<GameObject, bool>(slot, at, 0d, active, active, x => x.activeSelf, (x, v) => x.SetActive(v),
                (a, b, t) => b);

        /// <summary>用 RevShader 临时驱动一个 Renderer 的浮点参数。每次播放归还原有参数覆盖。</summary>
        public RevShowTimeLane ShaderFloat(string slot, double at, double seconds, string property, float from, float to,
            RevEase ease = RevEase.Linear, int materialIndex = -1)
        {
            if (!Finite(from) || !Finite(to) || materialIndex < -1)
            {
                throw new ArgumentException("Shader 轨道需要合法材质槽和有限的参数。");
            }

            int id = RevShader.Id(property);
            return Add(new RevShowTimeTrack(at, seconds, false, bindings =>
            {
                var renderer = bindings.Get<Renderer>(slot);
                Material[] materials = renderer.sharedMaterials;
                if (materialIndex >= materials.Length)
                {
                    throw new ArgumentException($"「{slot}」没有材质槽 {materialIndex}。");
                }
            }, context =>
            {
                var renderer = context.Bindings.Get<Renderer>(slot);
                return new RevShowTimeBoundTrack(t =>
                {
                    var target = context.Shader(renderer, materialIndex);
                    target.Parameters.SetFloat(id, Mathf.LerpUnclamped(from, to, Progress(t, seconds, ease)));
                    target.Apply();
                    return null;
                });
            }));
        }

        /// <summary>给单个渲染器写颜色，支持大于一的发光值。共用已有的参数块，停止时归还。</summary>
        public RevShowTimeLane ShaderColor(string slot, double at, double seconds, string property, Color from, Color to,
            RevEase ease = RevEase.Linear, int materialIndex = -1)
        {
            CheckColor(from);
            CheckColor(to);
            int id = RevShader.Id(property);
            return Add(new RevShowTimeTrack(at, seconds, false, bindings =>
            {
                var materials = bindings.Get<Renderer>(slot).sharedMaterials;
                int first = Math.Max(0, materialIndex);
                int end = materialIndex < 0 ? materials.Length : first + 1;
                if (materialIndex < -1 || first >= materials.Length)
                {
                    throw new ArgumentException($"「{slot}」没有指定的材质槽。");
                }
                for (int i = first; i < end; i++)
                {
                    if (materials[i] && materials[i].HasProperty(id))
                    {
                        return;
                    }
                }
                throw new ArgumentException($"「{slot}」找不到颜色属性 {property}。");
            }, context =>
            {
                var renderer = context.Bindings.Get<Renderer>(slot);
                return new RevShowTimeBoundTrack(t =>
                {
                    var target = context.Shader(renderer, materialIndex);
                    target.Parameters.SetColor(id, Color.LerpUnclamped(from, to, Progress(t, seconds, ease)));
                    target.Apply();
                    return null;
                });
            }));
        }

        /// <summary>指定灯的强度，沿用宿主管线的单位。弹性曲线过冲时也不提交负数。</summary>
        public RevShowTimeLane LightIntensity(string slot, double at, double seconds, float from, float to, RevEase ease = RevEase.Linear)
        {
            if (!Finite(from) || !Finite(to) || from < 0 || to < 0)
            {
                throw new ArgumentException("灯光强度需要有限的非负数。");
            }
            return Value<Light, float>(slot, at, seconds, from, to, x => x.intensity, (x, v) => x.intensity = v, Mathf.Lerp, ease);
        }

        /// <summary>按阶段时间过渡灯色。色温、阴影和遮罩仍由项目管理。</summary>
        public RevShowTimeLane LightColor(string slot, double at, double seconds, Color from, Color to, RevEase ease = RevEase.Linear)
        {
            CheckColor(from);
            CheckColor(to);
            return Value<Light, Color>(slot, at, seconds, from, to, x => x.color, (x, v) => x.color = v, Color.Lerp, ease);
        }

        /// <summary>按形状名而非固定序号绑定口型或眨眼。采用模型原始权重单位，常见范围为 0 到 100。</summary>
        public RevShowTimeLane BlendShape(string slot, double at, double seconds, string shape, float from, float to, RevEase ease = RevEase.Linear)
        {
            if (!Finite(from) || !Finite(to) || string.IsNullOrWhiteSpace(shape))
            {
                throw new ArgumentException("表情轨需要形状名和有限权重。");
            }
            return Add(new RevShowTimeTrack(at, seconds, false, bindings =>
            {
                var mesh = bindings.Get<SkinnedMeshRenderer>(slot).sharedMesh;
                if (!mesh || mesh.GetBlendShapeIndex(shape) < 0)
                {
                    throw new ArgumentException($"「{slot}」没有表情 {shape}。");
                }
            }, context =>
            {
                var face = context.Bindings.Get<SkinnedMeshRenderer>(slot);
                var mesh = face.sharedMesh;
                int index = mesh.GetBlendShapeIndex(shape);
                float original = face.GetBlendShapeWeight(index);
                bool changed = false;
                return new RevShowTimeBoundTrack(t =>
                {
                    if (!face || !mesh || face.sharedMesh != mesh)
                    {
                        throw new InvalidOperationException($"「{slot}」的网格已更换，请重新绑定。");
                    }
                    changed = true;
                    face.SetBlendShapeWeight(index, Mathf.Lerp(from, to, Progress(t, seconds, ease)));
                    return null;
                }, () =>
                {
                    // 回池后若已经换了脸，旧下标不能再拿来操作新脸。
                    if (changed && face && mesh && face.sharedMesh == mesh)
                    {
                        face.SetBlendShapeWeight(index, original);
                    }
                    changed = false;
                });
            }));
        }

        /// <summary>颜色可以超出普通显示范围，但不能含无穷或非数。</summary>
        private static void CheckColor(Color value)
        {
            if (!Finite(value.r) || !Finite(value.g) || !Finite(value.b) || !Finite(value.a))
            {
                throw new ArgumentException("颜色各通道必须是有限数。");
            }
        }

        /// <summary>以绝对局部秒数采样非 Legacy 动画。片段长度默认等于 AnimationClip.length。</summary>
        public RevShowTimeLane Animation(string slot, double at, AnimationClip clip, double seconds = -1d)
        {
            if (!clip || clip.legacy)
            {
                throw new ArgumentException("请给动画轨道一个非 Legacy 的 AnimationClip。", nameof(clip));
            }

            double length = seconds == -1d ? clip.length : seconds;
            return Add(new RevShowTimeTrack(at, length, false, bindings => bindings.Get<Animator>(slot), context =>
            {
                var animator = context.Bindings.Get<Animator>(slot);
                return new RevShowTimeBoundTrack(t =>
                {
                    context.Clip(animator).Sample(clip, Math.Min(t, clip.length));
                    return null;
                });
            }));
        }

        /// <summary>采样一个专属粒子系统。提供整数种子，使定位和复拍得到可重复的粒子进度。</summary>
        public RevShowTimeLane Particles(string slot, double at, double seconds, uint seed = 1)
        {
            if (seed == 0)
            {
                throw new ArgumentOutOfRangeException(nameof(seed), "确定性粒子需要非零种子。");
            }

            return Add(new RevShowTimeTrack(at, seconds, false, bindings => bindings.Get<ParticleSystem>(slot), context =>
            {
                var target = context.Bindings.Get<ParticleSystem>(slot);
                return new RevShowTimeBoundTrack(t =>
                {
                    context.Particles(target, seed).Sample((float)t);
                    return null;
                });
            }));
        }

        /// <summary>通过 RevSound 播放已登记的声音。暂停、定位或退场会停止本演出仍持有的音效句柄。</summary>
        public RevShowTimeLane Sound(double at, string registeredSound)
        {
            if (string.IsNullOrWhiteSpace(registeredSound))
            {
                throw new ArgumentException("填写 RevSound 所使用的声音名称。", nameof(registeredSound));
            }

            return ScopedCue(at, _ =>
            {
                RevSoundHandle handle = RevSound.Play(registeredSound);
                return handle.Stop;
            });
        }

        /// <summary>顺播经过时刻时发送一次通知。定位只建立画面，不执行通知。</summary>
        public RevShowTimeLane Cue(double at, Action<RevShowTimeBindings> callback)
        {
            if (callback == null)
            {
                throw new ArgumentNullException(nameof(callback));
            }

            return ScopedCue(at, bindings =>
            {
                callback(bindings);
                return null;
            });
        }

        /// <summary>用一次性事件安装一个效果或声音，并返回只释放该效果的回调。</summary>
        public RevShowTimeLane ScopedCue(double at, Func<RevShowTimeBindings, Action> activate)
        {
            if (activate == null)
            {
                throw new ArgumentNullException(nameof(activate));
            }

            return Add(new RevShowTimeTrack(at, 0d, true, null,
                context => new RevShowTimeBoundTrack(_ => activate(context.Bindings))));
        }

        /// <summary>给任意 Unity 对象写一个可读属性。按显式首尾值采样，会话结束时把启动前的属性值写回。</summary>
        public RevShowTimeLane Value<TTarget, TValue>(string slot, double at, double seconds, TValue from, TValue to,
            Func<TTarget, TValue> read, Action<TTarget, TValue> write, Func<TValue, TValue, float, TValue> blend,
            RevEase ease = RevEase.Linear, Func<TTarget, bool> validate = null) where TTarget : Object
        {
            if (read == null || write == null || blend == null)
            {
                throw new ArgumentNullException(nameof(read), "属性轨道需要读取、写入和插值函数。");
            }

            return Add(new RevShowTimeTrack(at, seconds, false, bindings =>
            {
                TTarget target = bindings.Get<TTarget>(slot);
                if (validate != null && !validate(target))
                {
                    throw new ArgumentException($"「{slot}」的组件设置与轨道类型不一致。");
                }
            }, context =>
            {
                TTarget target = context.Bindings.Get<TTarget>(slot);
                TValue baseline = read(target);
                bool changed = false;
                return new RevShowTimeBoundTrack(t =>
                {
                    if (!target)
                    {
                        throw new InvalidOperationException($"演出目标「{slot}」已经销毁。");
                    }

                    // 万一用户写入一半抛错，也要尝试把原值归还。
                    changed = true;
                    write(target, blend(from, to, Progress(t, seconds, ease)));
                    return null;
                }, () =>
                {
                    if (changed && target)
                    {
                        write(target, baseline);
                    }
                    changed = false;
                });
            }));
        }

        /// <summary>仅接受阶段范围内的时间。0 秒轨道可用来设置一次状态。</summary>
        private RevShowTimeLane Add(RevShowTimeTrack track)
        {
            if (!Finite(track.At) || !Finite(track.Seconds) || track.At < 0d || track.Seconds < 0d ||
                track.At + track.Seconds > _duration + 1e-8d)
            {
                throw new ArgumentOutOfRangeException(nameof(track), "轨道起点和时长需落在本阶段范围内。");
            }

            _tracks.Add(track);
            return this;
        }

        /// <summary>边界使用线性比例，阶段初末能稳定采到显式首尾值。</summary>
        private static float Progress(double time, double seconds, RevEase ease) =>
            RevEasing.Evaluate(ease, seconds == 0d ? 1f : (float)(time / seconds));

        /// <summary>用于验证来自源码或工具的秒数，拒绝无穷和 NaN。</summary>
        internal static bool Finite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);

        /// <summary>把轨道按开始时间排序。相同时间保留作者声明的顺序。</summary>
        internal RevShowTimeTrack[] Build()
        {
            var result = new List<RevShowTimeTrack>(_tracks.Count);
            foreach (RevShowTimeTrack track in _tracks)
            {
                int index = result.Count;
                while (index > 0 && result[index - 1].At > track.At)
                {
                    index--;
                }
                result.Insert(index, track);
            }
            return result.ToArray();
        }
    }

    /// <summary>阶段级别的不可变数据。</summary>
    internal sealed class RevShowTimeSegment
    {
        /// <summary>该阶段的有效长度，单位秒。</summary>
        internal readonly double Duration;
        /// <summary>达到阶段长度后是否从零开始下一轮。</summary>
        internal readonly bool Loop;
        /// <summary>按开始时间和声明顺序排序的轨道蓝图。</summary>
        internal readonly RevShowTimeTrack[] Tracks;

        /// <summary>接收构建器提供的已冻结轨道。</summary>
        internal RevShowTimeSegment(double duration, bool loop, RevShowTimeTrack[] tracks)
        {
            Duration = duration;
            Loop = loop;
            Tracks = tracks;
        }
    }

    /// <summary>定义轨道如何检查绑定，以及如何创建每次播放自己的状态。</summary>
    internal sealed class RevShowTimeTrack
    {
        /// <summary>在当前阶段中的开始秒数。</summary>
        internal readonly double At;
        /// <summary>可采样的有效时长，事件为零。</summary>
        internal readonly double Seconds;
        /// <summary>是否仅在顺播跨过事件位置时执行。</summary>
        internal readonly bool IsCue;
        /// <summary>只在最终帧提交，跳过段边界和通知对普通轨道的预采样。</summary>
        internal readonly bool IsFrame;
        /// <summary>在换装前运行的只读绑定检查。</summary>
        internal readonly Action<RevShowTimeBindings> Validate;
        /// <summary>每次接单新建一份运行状态。</summary>
        internal readonly Func<RevShowTimeTrackContext, RevShowTimeBoundTrack> Bind;

        /// <summary>让所有内置轨道以同一种插槽和时间契约执行。</summary>
        internal RevShowTimeTrack(double at, double seconds, bool isCue, Action<RevShowTimeBindings> validate,
            Func<RevShowTimeTrackContext, RevShowTimeBoundTrack> bind, bool isFrame = false)
        {
            At = at;
            Seconds = seconds;
            IsCue = isCue;
            IsFrame = isFrame;
            Validate = validate;
            Bind = bind;
        }
    }

    /// <summary>某次播放的轨道实例。通知的收尾和属性的还原分开处理。</summary>
    internal sealed class RevShowTimeBoundTrack
    {
        /// <summary>写入本次样本，或返回通知的解绑动作。</summary>
        private readonly Func<double, Action> _sample;
        /// <summary>属性写入结束时恢复启动前状态。</summary>
        private readonly Action _reset;
        /// <summary>一次通知最近安装的资源或句柄。</summary>
        private Action _release;
        /// <summary>前向帧轨只消费最终提交的阶段位置。</summary>
        private readonly Action<RevShowTimeFrame> _frame;
        /// <summary>本会话首次进入帧轨后可登记一个收尾动作。</summary>
        private readonly Action _releaseFrame;
        /// <summary>帧轨是否已接管过外部状态。</summary>
        private bool _frameSampled;

        /// <summary>把轨道读到的基线留在当前会话，不存入共享蓝图。</summary>
        internal RevShowTimeBoundTrack(Func<double, Action> sample, Action reset = null,
            Action<RevShowTimeFrame> frame = null, Action releaseFrame = null)
        {
            this._sample = sample;
            this._reset = reset;
            _frame = frame;
            _releaseFrame = releaseFrame;
        }

        /// <summary>先登记写入权再运行帧轨，出错时也能进行清理。</summary>
        internal bool SampleFrame(RevShowTimeFrame frame)
        {
            if (_frame == null)
            {
                return false;
            }
            _frameSampled = true;
            _frame(frame);
            return true;
        }

        /// <summary>仅归还实际运行过的帧轨。回绕时延续当前写入权。</summary>
        internal void ReleaseFrame()
        {
            if (!_frameSampled)
            {
                return;
            }
            _frameSampled = false;
            _releaseFrame?.Invoke();
        }

        /// <summary>写入一个画面样本。此路径不会调用通知。</summary>
        internal void Sample(double seconds) => _sample(seconds);

        /// <summary>同一事件进入新一轮前先回收前一轮的应用。</summary>
        internal void Fire()
        {
            StopCue();
            _release = _sample(0d);
        }

        /// <summary>先摘掉回调再执行，失败后不会重复释放同一个句柄。</summary>
        internal void StopCue()
        {
            Action cleanup = _release;
            _release = null;
            cleanup?.Invoke();
        }

        /// <summary>定位、切换或停止时恢复捕获的属性基线。</summary>
        internal void Reset() => _reset?.Invoke();
    }
}
