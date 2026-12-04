// 将少量开发态命令接回真实播放器，支持查询、受控操作和对称注销。

#if UNITY_EDITOR || DEVELOPMENT_BUILD || REV_AUTOMATION
using System;

namespace Revolution.ShowTime
{
    /// <summary>开发态把一个宿主的播放器接到 RevCLI、GM 和 MCP。由安装它的场景或域负责释放。</summary>
    public sealed class RevShowTimeAutomation : IDisposable
    {
        /// <summary>给实际播放器的有限控制命令。参数由 Revolution 的 DTO 契约提供给 Agent。</summary>
        [Serializable]
        public sealed class Control
        {
            /// <summary>pause / resume / seek / advance / exit / stop。</summary>
            public string operation;
            /// <summary>seek 时填写 Entrance、Idle 或 Exit。</summary>
            [RevAutomationOptional] public string phase;
            /// <summary>seek 和 advance 提供秒数；其它动作留空。</summary>
            [RevAutomationOptional] public double seconds;
        }

        /// <summary>只读查询无参数。将来可新增可选字段而保持空对象调用。</summary>
        [Serializable]
        public sealed class Query { }

        /// <summary>防止两个测试入口同时注册同名动作。</summary>
        private static RevShowTimeAutomation _installed;
        /// <summary>正式播放器，工具只调用它已有的公开接口。</summary>
        private readonly RevShowTimePlayer _player;
        /// <summary>该对象登记的静态命令名称，收尾时一一注销。</summary>
        private static readonly string[] Commands =
        {
            "演出/查询", "演出/暂停", "演出/继续", "演出/定位", "演出/推进", "演出/退场", "演出/停止"
        };
        /// <summary>已安装的 GM 数。安装中途遇到冲突，只归还自己成功登记的命令。</summary>
        private int _registered;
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
            if (_installed != null)
            {
                throw new InvalidOperationException("先释放已有的 ShowTime 自动化绑定。");
            }

            var bridge = new RevShowTimeAutomation(player);
            _installed = bridge;
            try
            {
                RevRuntimeAutomation.Register<Query, RevShowTimeSnapshot>("showtime.state", "读取真实演出阶段、秒数与通知数",
                    _ => player.Snapshot(), readOnly: true, owner: bridge);
                RevRuntimeAutomation.Register<Control, RevShowTimeSnapshot>("showtime.control", "调用播放器的暂停、继续、定位、推进、退场或停止",
                    bridge.Apply, owner: bridge);
                bridge.Register("读取当前演出快照", _ => UnityEngine.JsonUtility.ToJson(player.Snapshot()));
                bridge.Register("冻结时钟并停止本轮瞬时声音", _ => bridge.Run("pause"));
                bridge.Register("从当前阶段秒数接着播放", _ => bridge.Run("resume"));
                bridge.Register("定位到阶段的一帧，不补发旧事件",
                    args => bridge.Run("seek", args.Float(1), args.Str(0)),
                    RevGMArg.Str("阶段"), RevGMArg.Float("阶段秒数"));
                bridge.Register("用手动时钟推进一段时间",
                    args => bridge.Run("advance", args.Float(0)), RevGMArg.Float("推进秒数"));
                bridge.Register("触发退场片段", _ => bridge.Run("exit"));
                bridge.Register("立即停止并归还场景", _ => bridge.Run("stop"));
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
            for (int i = 0; i < _registered; i++)
            {
                RevGM.Unregister(Commands[i]);
            }
        }

        /// <summary>无 Domain Reload 的 Play 也释放旧的静态登记身份。</summary>
        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRegistration() => _installed = null;

        /// <summary>以相同 DTO 调用自动化处理函数，控制台与 Agent 的行为一致。</summary>
        private string Run(string operation, double seconds = 0d, string phase = null) =>
            UnityEngine.JsonUtility.ToJson(Apply(new Control { operation = operation, seconds = seconds, phase = phase }));

        /// <summary>从固定的命令表登记下一条，并保存成功数量以便失败回滚。</summary>
        private void Register(string description, Func<RevGMArgs, string> action, params RevGMArg[] args)
        {
            string name = Commands[_registered];
            if (RevGM.TryGet(name, out _))
            {
                throw new InvalidOperationException($"GM 已经使用名称「{name}」。");
            }

            RevGM.Register(name, description, action, args);
            _registered++;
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
