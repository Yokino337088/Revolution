// 将少量开发态命令接回真实播放器，支持查询、受控操作和对称注销。

#if UNITY_EDITOR || DEVELOPMENT_BUILD || REV_AUTOMATION
using System;
using System.Collections.Generic;

namespace Revolution.ShowTime
{
    /// <summary>开发态把一个宿主的播放器接到 RevCLI、GM 和 MCP。由安装它的场景或域负责释放。</summary>
    public sealed class RevShowTimeAutomation : IDisposable
    {
        /// <summary>给实际播放器的有限控制命令。参数由 Revolution 的 DTO 契约提供给 Agent。</summary>
        [Serializable]
        public sealed class Control
        {
            /// <summary>pause / resume / seek / advance / refresh / exit / stop。</summary>
            public string operation;
            /// <summary>seek 时填写 Entrance、Idle 或 Exit。</summary>
            [RevAutomationOptional] public string phase;
            /// <summary>seek 和 advance 提供秒数；其它动作留空。</summary>
            [RevAutomationOptional] public double seconds;
        }

        /// <summary>只读查询无参数。将来可新增可选字段而保持空对象调用。</summary>
        [Serializable]
        public sealed class Query
        {
        }

        /// <summary>预览卡片绝对旋转角。</summary>
        [Serializable]
        public sealed class Yaw
        {
            /// <summary>相对开页姿势的角度，传零回正。</summary>
            public float degrees;
        }

        /// <summary>卡片实际输出像素。</summary>
        [Serializable]
        public sealed class Size
        {
            /// <summary>纹理宽度。</summary>
            public int width;
            /// <summary>纹理高度。</summary>
            public int height;
        }

        /// <summary>布光过渡的绝对比例。</summary>
        [Serializable]
        public sealed class Mix
        {
            /// <summary>从起始配方的 0 到目标配方的 1。</summary>
            public float mix;
        }

        /// <summary>防止两个测试入口同时注册同名动作。</summary>
        private static RevShowTimeAutomation _installed;
        /// <summary>正式播放器，工具只调用它已有的公开接口。</summary>
        private readonly RevShowTimePlayer _player;
        /// <summary>逐项记录成功登记的 GM 对象，安装失败或关页时仅归还自己的命令。</summary>
        private readonly List<RevGMCommand> _commands = new List<RevGMCommand>();
        /// <summary>当前注册权是否已归还。</summary>
        private bool _disposed;

        /// <summary>记录测试要观察的播放器。登记由 Attach 统一执行。</summary>
        private RevShowTimeAutomation(RevShowTimePlayer player) => this._player = player;

        /// <summary>打开一份可测试的播放控制台。不要在多个并行演出各挂一份，选择本轮待观测的播放器。</summary>
        public static RevShowTimeAutomation Attach(RevShowTimePlayer player)
        {
            if (player == null)
            {
                throw new ArgumentNullException(nameof(player));
            }
            return AttachStage(player);
        }

        /// <summary>只发布传入模块的能力。多舞台并存时选一个暴露给工具，切换前先 Dispose 旧注册。</summary>
        public static RevShowTimeAutomation AttachStage(RevShowTimePlayer player = null, RevShowTimePortrait portrait = null,
            RevShowTimeLighting lighting = null, RevShowTimeHistory history = null)
        {
            if (player == null && portrait == null && lighting == null && history == null)
            {
                throw new ArgumentException("请指定本次要控制的演出或舞台。");
            }
            if (_installed != null)
            {
                throw new InvalidOperationException("先释放已有的 ShowTime 自动化绑定。");
            }

            var bridge = new RevShowTimeAutomation(player);
            _installed = bridge;
            try
            {
                if (player != null)
                {
                    RevRuntimeAutomation.Register<Query, RevShowTimeSnapshot>("showtime.state", "读取真实演出阶段、秒数与通知数",
                        _ => player.Snapshot(), readOnly: true, owner: bridge);
                    RevRuntimeAutomation.Register<Control, RevShowTimeSnapshot>("showtime.control", "调用播放器的暂停、继续、定位、推进、重采、退场或停止",
                        bridge.Apply, owner: bridge);
                    bridge.Register("演出/查询", "读取当前演出快照", _ => UnityEngine.JsonUtility.ToJson(player.Snapshot()));
                    bridge.Register("演出/暂停", "冻结时钟并停止本轮瞬时声音", _ => bridge.Run("pause"));
                    bridge.Register("演出/继续", "从当前阶段秒数接着播放", _ => bridge.Run("resume"));
                    bridge.Register("演出/定位", "定位到阶段的一帧，不补发旧事件",
                        args => bridge.Run("seek", args.Float(1), args.Str(0)),
                        RevGMArg.Str("阶段"), RevGMArg.Float("阶段秒数"));
                    bridge.Register("演出/推进", "用手动时钟推进一段时间",
                        args => bridge.Run("advance", args.Float(0)), RevGMArg.Float("推进秒数"));
                    bridge.Register("演出/退场", "触发退场片段", _ => bridge.Run("exit"));
                    bridge.Register("演出/停止", "立即停止并归还场景", _ => bridge.Run("stop"));
                    bridge.Register("演出/重采", "重采当前前向轨，不推进时钟或重发通知", _ => bridge.Run("refresh"));
                }
                if (portrait != null)
                {
                    bridge.Bind<Query, RevShowTimePortraitState>("portrait.state", "卡片查询", "读取卡片连接、尺寸和角度",
                        _ => portrait.Snapshot(), _ => new Query(), true);
                    bridge.Bind<Yaw, RevShowTimePortraitState>("portrait.yaw", "卡片转向", "相对开页的角度，零为回正", request =>
                    {
                        portrait.SetYaw(request.degrees);
                        return portrait.Snapshot();
                    }, args => new Yaw { degrees = args.Float(0) }, false, RevGMArg.Float("角度"));
                    bridge.Bind<Size, RevShowTimePortraitState>("portrait.resize", "卡片尺寸", "重建卡片纹理，宽高为像素", request =>
                    {
                        portrait.Resize(request.width, request.height);
                        return portrait.Snapshot();
                    }, args => new Size { width = args.Int(0), height = args.Int(1) }, false, RevGMArg.Int("宽"), RevGMArg.Int("高"));
                }
                if (lighting != null)
                {
                    bridge.Bind<Query, RevShowTimeLightingState>("light.state", "布光查询", "读取实际灯光强度",
                        _ => lighting.Snapshot(), _ => new Query(), true);
                    bridge.Bind<Mix, RevShowTimeLightingState>("light.blend", "布光混合", "设置两套布光间的比例", request =>
                    {
                        lighting.Blend(request.mix);
                        return lighting.Snapshot();
                    }, args => new Mix { mix = args.Float(0) }, false, RevGMArg.Float("比例"));
                    bridge.Bind<Query, RevShowTimeLightingState>("light.restore", "布光还原", "恢复本次借用之前的灯位", _ =>
                    {
                        lighting.Restore();
                        return lighting.Snapshot();
                    }, _ => new Query(), false);
                }
                if (history != null)
                {
                    bridge.Bind<Query, RevShowTimeHistoryState>("history.state", "历史查询", "查看时域历史拒读原因和提交总数",
                        _ => history.Snapshot(), _ => new Query(), true);
                    bridge.Bind<Query, RevShowTimeHistoryState>("history.reset", "历史重置", "在帧间主动拒读上帧", _ =>
                    {
                        history.Reset();
                        return history.Snapshot();
                    }, _ => new Query(), false);
                }
                return bridge;
            }
            catch
            {
                bridge.Dispose();
                throw;
            }
        }

        /// <summary>关闭域或切出测试环境时只注销自己的命令，播放器仍由调用方持有。</summary>
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            if (ReferenceEquals(_installed, this))
            {
                _installed = null;
            }

            RevRuntimeAutomation.UnregisterAllOf(this);
            foreach (var command in _commands)
            {
                if (RevGM.TryGet(command.Name, out var current) && ReferenceEquals(current, command))
                {
                    RevGM.Unregister(command.Name);
                }
            }
            _commands.Clear();
        }

        /// <summary>无 Domain Reload 的 Play 也释放旧的静态登记身份。</summary>
        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRegistration() => _installed = null;

        /// <summary>以相同 DTO 调用自动化处理函数，控制台与 Agent 的行为一致。</summary>
        private string Run(string operation, double seconds = 0d, string phase = null) =>
            UnityEngine.JsonUtility.ToJson(Apply(new Control { operation = operation, seconds = seconds, phase = phase }));

        /// <summary>工具和 GM 共用同一业务函数，只读标记仅用于无副作用的快照。</summary>
        private void Bind<TInput, TOutput>(string action, string gm, string description, Func<TInput, TOutput> run,
            Func<RevGMArgs, TInput> parse, bool readOnly, params RevGMArg[] args)
        {
            RevRuntimeAutomation.Register<TInput, TOutput>("showtime." + action, description, run, readOnly: readOnly, owner: this);
            Register("演出/" + gm, description, input => UnityEngine.JsonUtility.ToJson(run(parse(input))), args);
        }

        /// <summary>名称冲突时在写入之前退出，之前成功安装的命令由外层统一撤销。</summary>
        private void Register(string name, string description, Func<RevGMArgs, string> action, params RevGMArg[] args)
        {
            if (RevGM.TryGet(name, out _))
            {
                throw new InvalidOperationException($"GM 已经使用名称「{name}」。");
            }

            RevGM.Register(name, description, action, args);
            if (RevGM.TryGet(name, out var installed))
            {
                _commands.Add(installed);
            }
        }

        /// <summary>把白名单动作转回公开播放器，成功时返回本次操作后的可断言状态。</summary>
        private RevShowTimeSnapshot Apply(Control request)
        {
            switch (request.operation)
            {
                case "pause": _player.Pause(); break;
                case "resume": _player.Resume(); break;
                case "stop": _player.Stop(); break;
                case "exit": _player.Exit(); break;
                case "advance": _player.Advance(request.seconds); break;
                case "refresh":
                    _player.RefreshFrame();
                    break;
                case "seek":
                    if (!Enum.TryParse(request.phase, true, out RevShowTimePhase phase) ||
                        !string.Equals(phase.ToString(), request.phase, StringComparison.OrdinalIgnoreCase))
                    {
                        throw new ArgumentException("阶段请使用 Entrance、Idle 或 Exit。");
                    }
                    _player.Seek(phase, request.seconds);
                    break;
                default: throw new ArgumentException("未知的 ShowTime 控制动作。");
            }
            return _player.Snapshot();
        }
    }
}
#endif
