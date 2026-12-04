// 持有环境的动画、材质与粒子写入权，使热换和关域能把它们还给原主人。

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace Revolution.ShowTime
{
    /// <summary>一个演出会话的外部写入权。同一目标共用一个手动驱动或参数绑定。</summary>
    internal sealed class RevShowTimeTrackContext
    {
        /// <summary>独占 Renderer 槽位的参数块，停播时归还。</summary>
        private readonly Dictionary<(Renderer, int), RevShaderBinding> _shaders = new Dictionary<(Renderer, int), RevShaderBinding>();
        /// <summary>动画输入可重复使用，避免两个片段在同一 Animator 上抢输出。</summary>
        private readonly Dictionary<Animator, ClipDriver> _clips = new Dictionary<Animator, ClipDriver>();
        /// <summary>实际使用过的专属粒子及采样状态。</summary>
        private readonly Dictionary<ParticleSystem, ParticleDriver> _particles = new Dictionary<ParticleSystem, ParticleDriver>();

        /// <summary>切换前已经复制并校验的本次会话绑定。</summary>
        internal RevShowTimeBindings Bindings { get; }

        /// <summary>只持有当前会话的对象，避免蓝图跨演员时串绑定。</summary>
        internal RevShowTimeTrackContext(RevShowTimeBindings bindings) => Bindings = bindings;

        /// <summary>同一 Renderer 和槽位的多条参数轨共用一个 RevShader 绑定。</summary>
        internal RevShaderBinding Shader(Renderer target, int index)
        {
            var key = (target, index);
            if (!_shaders.TryGetValue(key, out var binding))
            {
                binding = RevShader.Bind(target, index);
                _shaders.Add(key, binding);
            }

            return binding;
        }

        /// <summary>首次需要动画采样时再创建图，空阶段无需建立 PlayableGraph。</summary>
        internal ClipDriver Clip(Animator target)
        {
            if (!_clips.TryGetValue(target, out var driver))
            {
                driver = new ClipDriver(target);
                _clips.Add(target, driver);
            }

            return driver;
        }

        /// <summary>同一粒子在一份会话中取相同种子，退出后归还原设置。</summary>
        internal ParticleDriver Particles(ParticleSystem target, uint seed)
        {
            if (!_particles.TryGetValue(target, out var driver))
            {
                driver = new ParticleDriver(target);
                _particles.Add(target, driver);
            }

            driver.UseSeed(seed);
            return driver;
        }

        /// <summary>归还本次实际接管的资源。某一资源出错也继续清理其它资源。</summary>
        internal Exception Reset()
        {
            Exception error = null;
            Release(_clips.Values, ref error);
            Release(_particles.Values, ref error);
            Release(_shaders.Values, ref error);
            _clips.Clear();
            _particles.Clear();
            _shaders.Clear();
            return error;
        }

        /// <summary>逐个释放，保留第一条错误供快照和日志诊断。</summary>
        private static void Release<T>(IEnumerable<T> values, ref Exception error) where T : IDisposable
        {
            foreach (T value in values)
            {
                try
                {
                    value.Dispose();
                }
                catch (Exception failure)
                {
                    error ??= failure;
                }
            }
        }

        /// <summary>在一个 Animator 内复用输入片段，使用可手动采样的输出图。</summary>
        internal sealed class ClipDriver : IDisposable
        {
            /// <summary>本次演出独占的 Animator，释放时还原其动画事件开关。</summary>
            private readonly Animator _target;
            /// <summary>Animator 原先是否派发片段内的 Unity AnimationEvent。</summary>
            private readonly bool _fireEvents;
            /// <summary>每个用到的输入片段对应混合器的槽位。</summary>
            private readonly Dictionary<AnimationClip, int> _ports = new Dictionary<AnimationClip, int>();
            /// <summary>用于释放时归还可见骨骼姿态。</summary>
            private readonly LocalPose[] _poses;
            /// <summary>由当前演出独占的 Unity 动画图。</summary>
            private readonly PlayableGraph _graph;
            /// <summary>输入在采样时切换，每次只写一个片段。</summary>
            private readonly AnimationMixerPlayable _mixer;
            /// <summary>当前混合器权重为 1 的输入槽。</summary>
            private int _current = -1;

            /// <summary>保存本地骨骼姿态，再创建只由演出时间控制的图。</summary>
            internal ClipDriver(Animator animator)
            {
                if (!animator)
                {
                    throw new InvalidOperationException("动画轨道的 Animator 已销毁。");
                }

                _target = animator;
                _fireEvents = animator.fireEvents;
                var bones = animator.GetComponentsInChildren<Transform>(true);
                _poses = new LocalPose[bones.Length];
                for (int i = 0; i < bones.Length; i++)
                {
                    _poses[i] = new LocalPose(bones[i]);
                }

                _graph = PlayableGraph.Create("ShowTime");
                try
                {
                    _graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                    _mixer = AnimationMixerPlayable.Create(_graph);
                    AnimationPlayableOutput.Create(_graph, "ShowTime", animator).SetSourcePlayable(_mixer);
                    // 片段只负责采样姿态。通知走显式 Cue，定位旧帧不会补发内嵌 AnimationEvent。
                    animator.fireEvents = false;
                    _graph.Play();
                }
                catch
                {
                    animator.fireEvents = _fireEvents;
                    _graph.Destroy();
                    throw;
                }
            }

            /// <summary>直接设定片段秒数再评估一帧，不依赖之前播到哪一个时间点。</summary>
            internal void Sample(AnimationClip clip, double seconds)
            {
                if (!_ports.TryGetValue(clip, out int port))
                {
                    port = _ports.Count;
                    _mixer.SetInputCount(port + 1);
                    var input = AnimationClipPlayable.Create(_graph, clip);
                    input.SetSpeed(0);
                    _graph.Connect(input, 0, _mixer, port);
                    _ports.Add(clip, port);
                }

                if (_current != port)
                {
                    if (_current >= 0)
                    {
                        _mixer.SetInputWeight(_current, 0f);
                    }

                    _current = port;
                    _mixer.SetInputWeight(_current, 1f);
                }

                _mixer.GetInput(port).SetTime(seconds);
                _graph.Evaluate(0f);
            }

            /// <summary>停止图，归还接管前的本地骨骼变换。普通 Animator 可继续自己的更新。</summary>
            public void Dispose()
            {
                try
                {
                    _graph.Destroy();
                }
                finally
                {
                    if (_target)
                    {
                        _target.fireEvents = _fireEvents;
                    }
                    foreach (LocalPose pose in _poses)
                    {
                        pose.Restore();
                    }
                }
            }
        }

        /// <summary>停止演出时用于归还一个 Unity 变换的本地姿态。</summary>
        private readonly struct LocalPose
        {
            /// <summary>姿态原来的组件。销毁后忽略写回。</summary>
            private readonly Transform _node;
            /// <summary>原来的位置、缩放和方向。</summary>
            private readonly Vector3 _position;
            /// <summary>接管前的本地尺寸。</summary>
            private readonly Vector3 _scale;
            /// <summary>接管前的本地方向。</summary>
            private readonly Quaternion _rotation;

            /// <summary>在动作第一次采样前取得基线。</summary>
            internal LocalPose(Transform node)
            {
                this._node = node;
                _position = node.localPosition;
                _scale = node.localScale;
                _rotation = node.localRotation;
            }

            /// <summary>保留节点原先的本地姿态。</summary>
            internal void Restore()
            {
                if (!_node)
                {
                    return;
                }

                _node.localPosition = _position;
                _node.localRotation = _rotation;
                _node.localScale = _scale;
            }
        }

        /// <summary>把专属粒子推进到目标时间，倒回时以相同种子重放。</summary>
        internal sealed class ParticleDriver : IDisposable
        {
            /// <summary>本次演出接管的粒子系统。</summary>
            private readonly ParticleSystem _target;
            /// <summary>进入演出之前的自动种子开关。</summary>
            private readonly bool _originalAuto;
            /// <summary>进入演出之前的随机种子。</summary>
            private readonly uint _originalSeed;
            /// <summary>进入演出之前已有粒子是否播放。</summary>
            private readonly bool _originalPlaying;
            /// <summary>原组件是否已暂停，而不是清空后停止。</summary>
            private readonly bool _originalPaused;
            /// <summary>接管前的模拟时间。</summary>
            private readonly float _originalTime;
            /// <summary>上次求值的秒数，负数表示需要从预热开始计算。</summary>
            private float _last = -1f;
            /// <summary>当前轨道需要的种子。</summary>
            private uint _seed;

            /// <summary>读出可恢复的设置，轨道开始前不修改场景对象。</summary>
            internal ParticleDriver(ParticleSystem target)
            {
                if (!target)
                {
                    throw new InvalidOperationException("粒子轨道的目标已销毁。");
                }

                this._target = target;
                _originalAuto = target.useAutoRandomSeed;
                _originalSeed = target.randomSeed;
                _originalPlaying = target.isPlaying;
                _originalPaused = target.isPaused;
                _originalTime = target.time;
            }

            /// <summary>阶段换了种子时，从零秒重新采样。</summary>
            internal void UseSeed(uint value)
            {
                if (_seed != value)
                {
                    _seed = value;
                    _last = -1f;
                }
            }

            /// <summary>正向只推进差值，后退清空重算，便于先后两次截取同一个时刻。</summary>
            internal void Sample(float time)
            {
                if (_last < 0f || _last > time)
                {
                    _target.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    _target.useAutoRandomSeed = false;
                    _target.randomSeed = _seed;
                    _target.Simulate(time, true, true, false);
                }
                else if (time > _last)
                {
                    _target.Simulate(time - _last, true, false, false);
                }
                _last = time;
            }

            /// <summary>释放粒子写入权，恢复种子设置和之前的播放意图。</summary>
            public void Dispose()
            {
                if (!_target)
                {
                    return;
                }

                _target.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                _target.randomSeed = _originalSeed;
                _target.useAutoRandomSeed = _originalAuto;
                // 停止的系统可能保留旧的 time。只有真实运行或暂停的系统才需要重建。
                if (_originalTime > 0f && (_originalPlaying || _originalPaused))
                {
                    _target.Simulate(_originalTime, true, true, false);
                }
                if (_originalPlaying)
                {
                    _target.Play(true);
                }
            }
        }
    }
}
