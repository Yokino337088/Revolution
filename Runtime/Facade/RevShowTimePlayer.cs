// 在同一控制路径处理跨段、暂停和退出。播放器负责帧驱动，会话负责原值和可回收对象。

using System;
using UnityEngine;

namespace Revolution.ShowTime
{
    /// <summary>读取一次播放的可序列化快照，供日志、界面与开发态自动化使用。</summary>
    [Serializable]
    public sealed class RevShowTimeSnapshot
    {
        /// <summary>正在持有的蓝图名称，停止后为空。</summary>
        public string program;
        /// <summary>Playing、Paused、Holding、Stopped 或 Faulted。</summary>
        public string status;
        /// <summary>当前阶段名称，停止后为空。</summary>
        public string phase;
        /// <summary>当前阶段的局部秒数。</summary>
        public double seconds;
        /// <summary>当前阶段声明的长度，单位秒。</summary>
        public double duration;
        /// <summary>待机累计已经回绕的次数。</summary>
        public int cycles;
        /// <summary>本会话已经执行的一次性通知数量，便于验证定位没有补发旧通知。</summary>
        public int cues;
        /// <summary>最近一次采样或清理的失败原因，正常时为空。</summary>
        public string error;
    }

    /// <summary>由宿主持有的纯 C# 播放器。开场、待机和退场共用同一时间轴，停止后归还本会话接管的对象。</summary>
    public sealed class RevShowTimePlayer : IDisposable
    {
        /// <summary>宿主销毁意味着该播放器必须停止和释放。</summary>
        private readonly GameObject _owner;
        /// <summary>决定谁提供下一帧的时间差。</summary>
        private readonly RevShowTimeClock _clock;
        /// <summary>用于按身份移除 RevMono 的晚帧回调。</summary>
        private readonly Action _tick;
        /// <summary>当前持有的轨道实例，空表示没有接管画面。</summary>
        private RevShowTimeSession _session;
        /// <summary>供 DSP 时钟计算上一帧到这一帧的秒数。</summary>
        private double _lastDsp;
        /// <summary>分开标记播放、暂停与保持末帧。</summary>
        private RevShowTimeStatus _status;
        /// <summary>回调期间拒绝同步重入，避免改到正在遍历的轨道。</summary>
        private bool _busy;
        /// <summary>整份播放器已归还，不能再次播放。</summary>
        private bool _disposed;
        /// <summary>本会话或最近一次清理的失败描述。</summary>
        private string _error = string.Empty;

        /// <summary>模块只通过 RevShowTime.Open 创建播放器，驱动由框架 RevMono 提供。</summary>
        internal RevShowTimePlayer(GameObject owner, RevShowTimeClock clock)
        {
            if (!Enum.IsDefined(typeof(RevShowTimeClock), clock))
            {
                throw new ArgumentOutOfRangeException(nameof(clock));
            }

            this._owner = owner;
            this._clock = clock;
            _tick = Tick;
        }

        /// <summary>当前真正持有一份演出，包括暂停和停在末帧的状态。</summary>
        public bool HasPresentation => _session != null;

        /// <summary>从共享蓝图和场景槽位创建或替换会话。缺绑定会在归还当前会话前被拒绝。</summary>
        public void Play(RevShowTimeProgram program, RevShowTimeBindings bindings, bool keepPosition = false)
        {
            EnsureCanChange();
            if (program == null || bindings == null)
            {
                throw new ArgumentNullException(program == null ? nameof(program) : nameof(bindings));
            }

            RevShowTimeBindings inputs = bindings.Copy();
            RevShowTimeSession.Validate(program, inputs);
            RevShowTimeSession previous = _session;
            var previousStatus = _status;
            bool retain = keepPosition && previous != null && program.Find(previous.Phase) != null;
            RevShowTimePhase phase = retain ? previous.Phase : RevShowTimePhase.Entrance;
            double position = retain ? Math.Min(previous.Seconds, program.Find(phase).Duration) : 0d;

            _busy = true;
            try
            {
                Drop();
                _session = new RevShowTimeSession(program, inputs);
                _error = string.Empty;
                _status = retain && previousStatus == RevShowTimeStatus.Paused ? RevShowTimeStatus.Paused : RevShowTimeStatus.Playing;
                _lastDsp = AudioSettings.dspTime;
                if (retain)
                {
                    _session.Position(phase, position);
                }
                else
                {
                    _session.Enter(phase);
                }

                if (!RevMono.AddLateUpdate(_tick, this))
                {
                    throw new InvalidOperationException("无法登记本演出的帧驱动。");
                }
            }
            catch (Exception failure)
            {
                Fault(failure);
                throw;
            }
            finally
            {
                _busy = false;
            }
        }

        /// <summary>冻结局部时钟，并停止本会话持有的瞬时声音或通知。恢复时从当前画面继续。</summary>
        public void Pause()
        {
            EnsureCanChange();
            if (_session == null || _status != RevShowTimeStatus.Playing)
            {
                return;
            }

            Run(() =>
            {
                _status = RevShowTimeStatus.Paused;
                _session.StopCues();
            });
        }

        /// <summary>从当前位置继续推进。暂停期间耗掉的 DSP 时间不会算入进度。</summary>
        public void Resume()
        {
            EnsureCanChange();
            if (_session != null && _status == RevShowTimeStatus.Paused)
            {
                _status = RevShowTimeStatus.Playing;
                _lastDsp = AudioSettings.dspTime;
            }
        }

        /// <summary>定位到某阶段的一帧。保留是否暂停，恢复视觉基线并且跳过已经过了的通知或声音。</summary>
        public void Seek(RevShowTimePhase phase, double seconds)
        {
            EnsureCanChange();
            RequireSession();
            RevShowTimeSegment chosen = _session.Program.Find(phase);
            if (chosen == null || !RevShowTimeLane.Finite(seconds) || seconds < 0d || seconds > chosen.Duration)
            {
                throw new ArgumentOutOfRangeException(nameof(seconds), "定位需要已声明阶段和范围内的秒数。");
            }

            Run(() =>
            {
                if (_status == RevShowTimeStatus.Holding)
                {
                    _status = RevShowTimeStatus.Paused;
                }
                _session.Position(phase, seconds);
                _lastDsp = AudioSettings.dspTime;
            });
        }

        /// <summary>手动时钟向前走指定秒数。使用与自动播放相同的跨阶段、事件与收尾路径。</summary>
        public void Advance(double seconds)
        {
            EnsureCanChange();
            if (_clock != RevShowTimeClock.Manual || !RevShowTimeLane.Finite(seconds) || seconds < 0d)
            {
                throw new ArgumentException("Advance 需要手动时钟和有限的非负秒数。", nameof(seconds));
            }

            Run(() => AdvanceCore(seconds));
        }

        /// <summary>从当前画面开始退场，退场结束归还演员、相机和音轨。省略退场时立即归还。</summary>
        public void Exit()
        {
            EnsureCanChange();
            RequireSession();
            Run(() =>
            {
                if (_session.Program.Find(RevShowTimePhase.Exit) == null)
                {
                    Drop();
                    return;
                }

                if (_session.Phase != RevShowTimePhase.Exit)
                {
                    _session.StopCues();
                    _session.Enter(RevShowTimePhase.Exit);
                }
                _status = RevShowTimeStatus.Playing;
                _lastDsp = AudioSettings.dspTime;
            });
        }

        /// <summary>立即恢复本会话接管的场景状态。之后仍可以给同一宿主重新播放。</summary>
        public void Stop()
        {
            EnsureCanChange();
            Run(() =>
            {
                Drop();
                _error = string.Empty;
            });
        }

        /// <summary>一次性拷贝可观察状态。调用方改写快照不会影响播放器。</summary>
        public RevShowTimeSnapshot Snapshot() => new RevShowTimeSnapshot
        {
            program = _session?.Program.Name ?? string.Empty,
            status = _status.ToString(),
            phase = _session == null ? string.Empty : _session.Phase.ToString(),
            seconds = _session?.Seconds ?? 0d,
            duration = _session?.Segment.Duration ?? 0d,
            cycles = _session?.Cycles ?? 0,
            cues = _session?.Cues ?? 0,
            error = _error
        };

        /// <summary>最终释放本播放器。宿主销毁和域关闭都走这个入口。</summary>
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }
            EnsureNotBusy();
            _disposed = true;
            Run(Drop);
        }

        /// <summary>真实晚帧读取时间。手动模式仅保留宿主寿命检查。</summary>
        private void Tick()
        {
            try
            {
                if (!_owner)
                {
                    Dispose();
                    return;
                }
                if (_status != RevShowTimeStatus.Playing || _clock == RevShowTimeClock.Manual)
                {
                    return;
                }

                double dsp = AudioSettings.dspTime;
                double elapsed = _clock == RevShowTimeClock.Dsp ? Math.Max(0d, dsp - _lastDsp) :
                    _clock == RevShowTimeClock.Scaled ? Time.deltaTime : Time.unscaledDeltaTime;
                _lastDsp = dsp;
                _busy = true;
                AdvanceCore(elapsed);
            }
            catch (Exception failure)
            {
                // RevMono 的其它监听应继续运行，演出失败后的清理由本播放器负责。
                Fault(failure);
            }
            finally
            {
                _busy = false;
            }
        }

        /// <summary>按剩余时间一次跨过一个阶段，所有零秒事件只由入段处理。</summary>
        private void AdvanceCore(double seconds)
        {
            int crossings = 0;
            while (_session != null && seconds > 0d && _status == RevShowTimeStatus.Playing)
            {
                double remaining = _session.Segment.Duration - _session.Seconds;
                if (seconds < remaining)
                {
                    _session.AdvanceTo(_session.Seconds + seconds);
                    return;
                }

                _session.AdvanceTo(_session.Segment.Duration);
                seconds -= remaining;

                // 防止编辑器长时间挂起后补放无限事件。超过上限时保留故障快照并完成收尾。
                if (++crossings > 1024)
                {
                    throw new InvalidOperationException("一次追帧跨过的演出段过多。");
                }

                if (_session.Phase == RevShowTimePhase.Exit)
                {
                    Drop();
                }
                else if (_session.Phase == RevShowTimePhase.Entrance && _session.Program.Find(RevShowTimePhase.Idle) != null)
                {
                    _session.Enter(RevShowTimePhase.Idle);
                }
                else if (_session.Segment.Loop)
                {
                    _session.NextLoop();
                }
                else
                {
                    _status = RevShowTimeStatus.Holding;
                }
            }
        }

        /// <summary>从帧循环摘下播放器，再释放本会话。先摘表可避免清理回调看到已作废的句柄。</summary>
        private void Drop()
        {
            RevMono.RemoveLateUpdate(_tick);
            RevShowTimeSession released = _session;
            _session = null;
            _status = RevShowTimeStatus.Stopped;
            released?.Dispose();
        }

        /// <summary>读取异常原因后兜底释放，原错误优先，清理错误也进入日志。</summary>
        private void Fault(Exception failure)
        {
            try
            {
                Drop();
            }
            catch (Exception cleanup)
            {
                RevLog.Exception(cleanup, "演出故障收尾失败", "ShowTime");
            }
            _status = RevShowTimeStatus.Faulted;
            _error = failure.Message;
            RevLog.Exception(failure, "演出播放失败", "ShowTime");
        }

        /// <summary>受控修改只在当前同步调用里生效，异常时沿统一收尾路径。</summary>
        private void Run(Action action)
        {
            _busy = true;
            try
            {
                action();
            }
            catch (Exception failure)
            {
                Fault(failure);
                throw;
            }
            finally
            {
                _busy = false;
            }
        }

        /// <summary>没装配的播放器无法定位或退场。先播放一份蓝图。</summary>
        private void RequireSession()
        {
            if (_session == null)
            {
                throw new InvalidOperationException("当前没有演出会话。");
            }
        }

        /// <summary>只允许打开的宿主向播放器发送指令。</summary>
        private void EnsureCanChange()
        {
            EnsureNotBusy();
            if (_disposed || !_owner)
            {
                throw new ObjectDisposedException(nameof(RevShowTimePlayer));
            }
        }

        /// <summary>阻止从同一帧的通知或属性写入回调同步改变轨道表。</summary>
        private void EnsureNotBusy()
        {
            if (_busy)
            {
                throw new InvalidOperationException("请在通知回调返回后再改变当前演出。");
            }
        }
    }

    /// <summary>本次会话的绑定、阶段游标和还原基线。蓝图本身不持有这些值。</summary>
    internal sealed class RevShowTimeSession : IDisposable
    {
        /// <summary>每个阶段的已绑定轨道，和蓝图按下标对应。</summary>
        private readonly RevShowTimeBoundTrack[][] _bound = new RevShowTimeBoundTrack[3][];
        /// <summary>负责本次共享的 Animator、材质和粒子写入权。</summary>
        private readonly RevShowTimeTrackContext _context;
        /// <summary>不可变蓝图，供跨段及定位查找。</summary>
        internal RevShowTimeProgram Program { get; }
        /// <summary>当前正在采样的阶段。</summary>
        internal RevShowTimePhase Phase { get; private set; }
        /// <summary>进入阶段后已推进的秒数。</summary>
        internal double Seconds { get; private set; }
        /// <summary>已经完成的待机循环数。</summary>
        internal int Cycles { get; private set; }
        /// <summary>已经实际执行的通知数。</summary>
        internal int Cues { get; private set; }
        /// <summary>当前阶段的长度和循环配置。</summary>
        internal RevShowTimeSegment Segment => Program.Find(Phase);

        /// <summary>抢占旧会话之前检查全部命名槽和组件类型。</summary>
        internal static void Validate(RevShowTimeProgram program, RevShowTimeBindings bindings)
        {
            foreach (RevShowTimeSegment segment in program.Segments)
            {
                if (segment == null)
                {
                    continue;
                }
                foreach (RevShowTimeTrack track in segment.Tracks)
                {
                    track.Validate?.Invoke(bindings);
                }
            }
        }

        /// <summary>旧会话归还后读取新基线。绑定时期只读对象，不执行动画和声音。</summary>
        internal RevShowTimeSession(RevShowTimeProgram program, RevShowTimeBindings bindings)
        {
            Program = program;
            _context = new RevShowTimeTrackContext(bindings);
            for (int i = 0; i < _bound.Length; i++)
            {
                var segment = program.Segments[i];
                if (segment == null)
                {
                    continue;
                }

                _bound[i] = new RevShowTimeBoundTrack[segment.Tracks.Length];
                for (int j = 0; j < segment.Tracks.Length; j++)
                {
                    _bound[i][j] = segment.Tracks[j].Bind(_context);
                }
            }
        }

        /// <summary>从当前画面进入一段。先采样零秒画面，再执行零秒的通知。</summary>
        internal void Enter(RevShowTimePhase phase)
        {
            Phase = phase;
            Seconds = 0d;
            Evaluate(phase, 0d);
            FireBetween(-1d, 0d);
        }

        /// <summary>向前推进到段内时刻。跨事件时先建立该时刻的画面，再执行事件。</summary>
        internal void AdvanceTo(double time)
        {
            FireBetween(Seconds, time);
            Evaluate(Phase, time);
            Seconds = time;
        }

        /// <summary>循环回零时归还前一轮视觉覆盖，复原开场末帧作为待机的底画。</summary>
        internal void NextLoop()
        {
            Cycles++;
            ResetVisuals();
            Establish(Phase);
            Enter(Phase);
        }

        /// <summary>定位重新建立阶段初值，跳过旧声音和通知。</summary>
        internal void Position(RevShowTimePhase phase, double time)
        {
            StopCues();
            ResetVisuals();
            Establish(phase);
            Phase = phase;
            Seconds = time;
            Cycles = 0;
            Evaluate(phase, time);
        }

        /// <summary>定位或循环时建立先前阶段的末帧。正常退场则从玩家当前看到的画面开始。</summary>
        private void Establish(RevShowTimePhase phase)
        {
            for (int i = 0; i < (int)phase; i++)
            {
                RevShowTimeSegment segment = Program.Segments[i];
                if (segment != null)
                {
                    Evaluate((RevShowTimePhase)i, segment.Duration);
                }
            }
        }

        /// <summary>多个轨道同时命中时按蓝图次序写，后开始的轨道能接管同一属性。</summary>
        private void Evaluate(RevShowTimePhase phase, double time)
        {
            RevShowTimeTrack[] definitions = Program.Find(phase).Tracks;
            RevShowTimeBoundTrack[] tracks = _bound[(int)phase];
            for (int i = 0; i < tracks.Length && definitions[i].At <= time; i++)
            {
                RevShowTimeTrack track = definitions[i];
                if (!track.IsCue)
                {
                    tracks[i].Sample(Math.Min(time - track.At, track.Seconds));
                }
            }
        }

        /// <summary>游标左侧不重复执行，且同一时刻的通知沿声明顺序派发。</summary>
        private void FireBetween(double after, double through)
        {
            RevShowTimeTrack[] definitions = Segment.Tracks;
            RevShowTimeBoundTrack[] tracks = _bound[(int)Phase];
            double sampledAt = double.NaN;
            for (int i = 0; i < definitions.Length && definitions[i].At <= through; i++)
            {
                RevShowTimeTrack track = definitions[i];
                if (!track.IsCue || track.At <= after)
                {
                    continue;
                }

                if (sampledAt != track.At)
                {
                    sampledAt = track.At;
                    Evaluate(Phase, track.At);
                }

                tracks[i].Fire();
                Cues++;
            }
        }

        /// <summary>停止所有还没有结束的声音或通知，不清除屏幕上的姿态。</summary>
        internal void StopCues()
        {
            Exception first = null;
            Visit(track => track.StopCue(), ref first);
            if (first != null)
            {
                throw first;
            }
        }

        /// <summary>先归还共享资源的写入，再把每个属性恢复到该会话的原值。</summary>
        private void ResetVisuals()
        {
            Exception first = _context.Reset();
            Visit(track => track.Reset(), ref first);
            if (first != null)
            {
                throw first;
            }
        }

        /// <summary>互不依赖的回收全部尝试一次，即使某个调用方的回调失败。</summary>
        private void Visit(Action<RevShowTimeBoundTrack> reset, ref Exception first)
        {
            for (int i = _bound.Length - 1; i >= 0; i--)
            {
                RevShowTimeBoundTrack[] tracks = _bound[i];
                if (tracks == null)
                {
                    continue;
                }
                for (int j = tracks.Length - 1; j >= 0; j--)
                {
                    try
                    {
                        reset(tracks[j]);
                    }
                    catch (Exception failure)
                    {
                        first ??= failure;
                    }
                }
            }
        }

        /// <summary>先停止通知，然后恢复视觉。析构出错也尝试完成后续清理。</summary>
        public void Dispose()
        {
            Exception first = null;
            Visit(track => track.StopCue(), ref first);
            try
            {
                ResetVisuals();
            }
            catch (Exception failure)
            {
                first ??= failure;
            }
            if (first != null)
            {
                throw first;
            }
        }
    }
}
