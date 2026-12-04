// 蓝图声明和播放器入口。把演出的可重用数据与每次装配的目标分开，避免两个演员互踩状态。

using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Revolution.ShowTime
{
    /// <summary>从纯代码声明演出，并为一个场景对象打开独立的播放器。</summary>
    public static class RevShowTime
    {
        /// <summary>从名称开始声明演出。蓝图建好后可以缓存，并由多个播放器复用。</summary>
        public static RevShowTimeBuilder Create(string name) => new RevShowTimeBuilder(name);

        /// <summary>在 Unity 主线程创建播放器。宿主销毁自动停止，也可用 RevScopeHandle.Own 绑定到游戏域。</summary>
        public static RevShowTimePlayer Open(GameObject owner, RevShowTimeClock clock = RevShowTimeClock.Unscaled)
        {
            if (!owner)
            {
                throw new ArgumentException("演出需要一个仍然存活的宿主。", nameof(owner));
            }

            return new RevShowTimePlayer(owner, clock);
        }
    }

    /// <summary>演出选择的时钟类别。</summary>
    public enum RevShowTimeClock
    {
        /// <summary>随游戏 Time.timeScale 一起变速。</summary>
        Scaled,
        /// <summary>菜单和展示可独立于游戏暂停。</summary>
        Unscaled,
        /// <summary>读取 Unity 音频时钟，适合与同一 DSP 起点的声音协调。</summary>
        Dsp,
        /// <summary>使用显式 Advance 逐步推进，适合回放、取样和测试。</summary>
        Manual
    }

    /// <summary>一段展示的三种常用阶段。</summary>
    public enum RevShowTimePhase
    {
        /// <summary>开场加载后首先播放的镜头和动作。</summary>
        Entrance,
        /// <summary>开场完成后的停留片段，可循环或停在末帧。</summary>
        Idle,
        /// <summary>主动退场时播放，结束即归还场景。</summary>
        Exit
    }

    /// <summary>播放器对外可检查的会话状态。</summary>
    public enum RevShowTimeStatus
    {
        /// <summary>当前没有会话或已完成清理。</summary>
        Stopped,
        /// <summary>时间正在推进。</summary>
        Playing,
        /// <summary>用户暂时冻结时间。</summary>
        Paused,
        /// <summary>片段自然结束，画面保留在最后一帧。</summary>
        Holding,
        /// <summary>轨道失败，会话资源已尽力归还。</summary>
        Faulted
    }

    /// <summary>给当前演员、相机和效果各取一个名字。播放器接单时会复制绑定表。</summary>
    public sealed class RevShowTimeBindings
    {
        /// <summary>绑定名按原样查找，同一名称可以替换成另一个对象。</summary>
        private readonly Dictionary<string, Object> _targets = new Dictionary<string, Object>(StringComparer.Ordinal);

        /// <summary>把场景对象、组件或已取得的 Unity 资源放进指定槽位，然后继续链式填写。</summary>
        public RevShowTimeBindings Set(string slot, Object target)
        {
            if (string.IsNullOrWhiteSpace(slot) || !target)
            {
                throw new ArgumentException("绑定需要非空的名字和仍然存活的 Unity 对象。", nameof(slot));
            }

            _targets[slot] = target;
            return this;
        }

        /// <summary>按预期类型读取槽位。失败说明演出声明与场景装配不一致。</summary>
        public T Get<T>(string slot) where T : Object
        {
            if (!string.IsNullOrWhiteSpace(slot) && _targets.TryGetValue(slot, out Object item) && item is T typed && typed)
            {
                return typed;
            }

            throw new ArgumentException($"演出槽位「{slot}」缺少存活的 {typeof(T).Name} 绑定。", nameof(slot));
        }

        /// <summary>冻结一次会话使用的槽位映射。修改调用方的配置表只影响下一次装配。</summary>
        internal RevShowTimeBindings Copy()
        {
            var snapshot = new RevShowTimeBindings();
            foreach (var item in _targets)
            {
                snapshot._targets.Add(item.Key, item.Value);
            }

            return snapshot;
        }
    }

    /// <summary>一个不可变演出蓝图。每次播放为轨道创建自己的基线和事件游标。</summary>
    public sealed class RevShowTimeProgram
    {
        /// <summary>便于调试和验收定位当前演出。</summary>
        public string Name { get; }

        /// <summary>入场、待机、退场按 RevShowTimePhase 编号索引，缺席阶段为空。</summary>
        internal readonly RevShowTimeSegment[] Segments;

        /// <summary>从已校验的构建器收下蓝图。数组内容与下一轮构建隔离。</summary>
        internal RevShowTimeProgram(string name, RevShowTimeSegment[] segments)
        {
            Name = name;
            Segments = (RevShowTimeSegment[])segments.Clone();
        }

        /// <summary>按枚举读取阶段，非法编号与未声明阶段都返回空。</summary>
        internal RevShowTimeSegment Find(RevShowTimePhase phase)
        {
            int index = (int)phase;
            return index >= 0 && index < Segments.Length ? Segments[index] : null;
        }
    }

    /// <summary>为每个阶段填写时长和并行轨道，最后生成供播放器读取的蓝图。</summary>
    public sealed class RevShowTimeBuilder
    {
        /// <summary>当前声明的演出名称。</summary>
        private readonly string _name;
        /// <summary>每个阶段保留最新一次声明。</summary>
        private readonly RevShowTimeSegment[] _segments = new RevShowTimeSegment[3];

        /// <summary>入口先保证名称有效，方便发现和追查本次发布。</summary>
        internal RevShowTimeBuilder(string name)
        {
            this._name = string.IsNullOrWhiteSpace(name) ? throw new ArgumentException("演出需要名称。", nameof(name)) : name;
        }

        /// <summary>声明开场，开场结束后自动进入已声明的待机。</summary>
        public RevShowTimeBuilder Entrance(double seconds, Action<RevShowTimeLane> setup) =>
            Define(RevShowTimePhase.Entrance, seconds, false, setup);

        /// <summary>声明待机，默认循环。设 loop 为 false 时在待机末帧停留。</summary>
        public RevShowTimeBuilder Idle(double seconds, Action<RevShowTimeLane> setup, bool loop = true) =>
            Define(RevShowTimePhase.Idle, seconds, loop, setup);

        /// <summary>声明主动退出的片段，播完自动收尾。</summary>
        public RevShowTimeBuilder Exit(double seconds, Action<RevShowTimeLane> setup) =>
            Define(RevShowTimePhase.Exit, seconds, false, setup);

        /// <summary>复制阶段定义。之后调整构建器不会改变之前生成的产品。</summary>
        public RevShowTimeProgram Build()
        {
            if (_segments[0] == null)
            {
                throw new InvalidOperationException("先声明 Entrance，再构建演出。");
            }

            return new RevShowTimeProgram(_name, _segments);
        }

        /// <summary>在回调结束后冻结本阶段的轨道顺序和长度。</summary>
        private RevShowTimeBuilder Define(RevShowTimePhase phase, double seconds, bool loop, Action<RevShowTimeLane> setup)
        {
            if (!RevShowTimeLane.Finite(seconds) || seconds <= 0d)
            {
                throw new ArgumentOutOfRangeException(nameof(seconds), "阶段时长必须是有限的正秒数。");
            }

            var lane = new RevShowTimeLane(seconds);
            setup?.Invoke(lane);
            _segments[(int)phase] = new RevShowTimeSegment(seconds, loop, lane.Build());
            return this;
        }
    }
}
