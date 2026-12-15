using System;
using UnityEngine;

namespace Revolution.ShowTime
{
    /// <summary>一次绘制的借用凭据。由 Begin 创建，项目在绘制成功后 Commit，提前退出则 Cancel。</summary>
    public readonly struct RevShowTimeHistoryFrame
    {
        /// <summary>凭据只允许归还给产生它的会话。</summary>
        internal RevShowTimeHistory Owner { get; }
        /// <summary>与当前帧匹配的内部序号，过期回调不能覆盖新帧。</summary>
        internal long Ticket { get; }
        /// <summary>可以读取的上一帧颜色。为空时必须完全跳过历史采样。</summary>
        public RenderTexture Previous { get; }
        /// <summary>项目向此图写入本轮完整结果。永远不与 Previous 指向同一张图。</summary>
        public RenderTexture Write { get; }
        /// <summary>建议的 Halton 偏移，单位为输入像素。宿主自行决定是否注入投影矩阵。</summary>
        public Vector2 Jitter { get; }
        /// <summary>本次拒读原因，空串表示历史可读。</summary>
        public string ResetReason { get; }

        /// <summary>固定这一帧的读写方向，外部不得保存并在归还后继续写入。</summary>
        internal RevShowTimeHistoryFrame(RevShowTimeHistory owner, long ticket, RenderTexture previous, RenderTexture write, Vector2 jitter, string reason)
        {
            Owner = owner;
            Ticket = ticket;
            Previous = previous;
            Write = write;
            Jitter = jitter;
            ResetReason = reason;
        }
    }

    /// <summary>开发工具观察最近一次申请和提交的状态。历史可读不代表项目 Shader 实际采样了它。</summary>
    [Serializable]
    public sealed class RevShowTimeHistoryState
    {
        /// <summary>上一次申请是否允许读取历史，取消和手动复位后为假。</summary>
        public bool canRead;
        /// <summary>是否已有一帧尚未交还。</summary>
        public bool pending;
        /// <summary>最近一次拒读或清空原因。</summary>
        public string reset;
        /// <summary>本会话实际提交的总帧数。</summary>
        public int commits;
        /// <summary>当前输出宽度，尚未分配时为零。</summary>
        public int width;
        /// <summary>当前输出高度，尚未分配时为零。</summary>
        public int height;
    }

    /// <summary>一条相机输出独享两张颜色纹理。只管理资格和寿命，合成算法、深度和运动向量由宿主负责。</summary>
    public sealed class RevShowTimeHistory : IDisposable
    {
        /// <summary>一次绘制开始时的相机信息，避免完成时误读下一镜的姿势。</summary>
        private readonly struct View
        {
            /// <summary>不同相机不能共用时域结果。</summary>
            private readonly Camera _camera;
            /// <summary>记录输出目标身份，包含屏幕与离屏切换。</summary>
            private readonly RenderTexture _target;
            /// <summary>原始视口。</summary>
            private readonly Rect _rect;
            /// <summary>区分透视和正交。</summary>
            private readonly bool _ortho;
            /// <summary>近裁剪面。</summary>
            private readonly float _near;
            /// <summary>远裁剪面。</summary>
            private readonly float _far;
            /// <summary>垂直视野角或正交半高。</summary>
            private readonly float _lens;
            /// <summary>相机世界位置。</summary>
            private readonly Vector3 _position;
            /// <summary>相机世界朝向。</summary>
            private readonly Quaternion _rotation;

            /// <summary>应在投影抖动之前调用。</summary>
            internal View(Camera camera)
            {
                _camera = camera;
                _target = camera.targetTexture;
                _rect = camera.pixelRect;
                _ortho = camera.orthographic;
                _near = camera.nearClipPlane;
                _far = camera.farClipPlane;
                _lens = _ortho ? camera.orthographicSize : camera.fieldOfView;
                _position = camera.transform.position;
                _rotation = camera.transform.rotation;
            }

            /// <summary>渲染空间发生改变，之前的位置不再对应本帧。</summary>
            internal bool Cut(View old) => _camera != old._camera || !ReferenceEquals(_target, old._target) || _rect != old._rect ||
                _ortho != old._ortho || !Mathf.Approximately(_near, old._near) || !Mathf.Approximately(_far, old._far);

            /// <summary>展示镜头的保守阈值。正交比较相对缩放，透视比较角度。</summary>
            internal bool Jump(View old, float maxMove) => (_position - old._position).sqrMagnitude > maxMove * maxMove ||
                Quaternion.Angle(_rotation, old._rotation) > 12f || Mathf.Abs(_lens - old._lens) > (_ortho ? old._lens * .2f : 8f);
        }

        /// <summary>可选的播放器，只读版本号，不拥有播放权。</summary>
        private RevShowTimePlayer _player;
        /// <summary>这一帧开始时的播放版本。</summary>
        private int _revision;
        /// <summary>上一次提交的播放版本。</summary>
        private int _lastRevision;
        /// <summary>两张图采用相同的颜色精度。</summary>
        private readonly RenderTextureFormat _format;
        /// <summary>最近一次成功提交的颜色。</summary>
        private RenderTexture _read;
        /// <summary>未提交的目标图。</summary>
        private RenderTexture _write;
        /// <summary>上次成功绘制的业务状态。</summary>
        private RevShowTimeContinuity _previous;
        /// <summary>本轮待提交的业务状态。</summary>
        private RevShowTimeContinuity _current;
        /// <summary>上次成功绘制的镜头。</summary>
        private View _previousView;
        /// <summary>本轮待提交的镜头。</summary>
        private View _view;
        /// <summary>已失效的原因，成功提交后清空。</summary>
        private string _invalid = "new-session";
        /// <summary>最近一次拒读的原因，给工具观察。</summary>
        private string _reason = "new-session";
        /// <summary>当前是否借出了写入权。</summary>
        private bool _pending;
        /// <summary>每次申请都会换号。</summary>
        private long _ticket;
        /// <summary>已成功提交的帧数。</summary>
        private int _commits;
        /// <summary>八帧抖动序列的当前位置，切镜回零。</summary>
        private int _sample;
        /// <summary>停止后禁止再持有纹理。</summary>
        private bool _disposed;

        /// <summary>按需延迟分配，未启用该效果时显存成本为零。</summary>
        internal RevShowTimeHistory(RenderTextureFormat format, RevShowTimePlayer player)
        {
            _format = format;
            _player = player;
        }

        /// <summary>每帧只申请一次。宽高是输出像素，输入像素默认与输出相同。间隔用秒，位移用世界单位。</summary>
        public RevShowTimeHistoryFrame Begin(Camera camera, string source, string shot, double time, int width, int height,
            int inputWidth = 0, int inputHeight = 0, double maxGap = .12d, float maxMove = .8f)
        {
            EnsureOpen();
            if (_pending)
            {
                throw new InvalidOperationException("上一帧尚未 Commit 或 Cancel。");
            }
            if (!camera || maxMove < 0 || maxGap < 0 || !RevShowTimeLane.Finite(maxGap) || !RevShowTimeLane.Finite(maxMove))
            {
                throw new ArgumentException("需要有效相机和有限的非负跳变阈值。");
            }
            var current = new RevShowTimeContinuity(source, shot, time, inputWidth == 0 ? width : inputWidth, inputHeight == 0 ? height : inputHeight);
            var view = new View(camera);
            EnsureTargets(width, height);
            _current = current;
            _view = view;
            _revision = _player?.Revision ?? 0;
            _reason = _invalid.Length > 0 ? _invalid : current.Reason(_previous, view.Cut(_previousView), view.Jump(_previousView, maxMove), maxGap);
            if (_reason.Length == 0 && _revision != _lastRevision)
            {
                _reason = "playback-change";
            }
            if (_reason.Length > 0)
            {
                _sample = 0;
            }
            var offset = new Vector2(RevShowTimeContinuity.Offset(_sample + 1, 2), RevShowTimeContinuity.Offset(_sample + 1, 3));
            _pending = true;
            return new RevShowTimeHistoryFrame(this, ++_ticket, _reason.Length == 0 ? _read : null, _write, offset, _reason);
        }

        /// <summary>将已经画好的普通二维颜色图直接留作下一帧的历史。需要自定义融合时改用 Begin 与 Commit。</summary>
        public void Record(Camera camera, RenderTexture color, string source, string shot, double time)
        {
            if (!color || !color.IsCreated() || color == _write || color == _read)
            {
                throw new ArgumentException("请传入已经绘制的外部颜色图。", nameof(color));
            }
            var frame = Begin(camera, source, shot, time, color.width, color.height);
            var original = RenderTexture.active;
            try
            {
                Graphics.Blit(color, frame.Write);
            }
            catch
            {
                Cancel(frame);
                throw;
            }
            finally
            {
                RenderTexture.active = original;
            }
            Commit(frame);
        }

        /// <summary>确定本帧已写完或渲染命令已按序提交后再交换。重复、跨会话及过期凭据全部拒绝。</summary>
        public void Commit(RevShowTimeHistoryFrame frame)
        {
            Validate(frame);
            if (!_write || !_write.IsCreated())
            {
                Cancel(frame);
                throw new InvalidOperationException("本帧写入目标已丢失。");
            }
            (_read, _write) = (_write, _read);
            _previous = _current;
            _previousView = _view;
            _lastRevision = _revision;
            _sample = (_sample + 1) % 8;
            _commits++;
            _pending = false;
            _invalid = string.Empty;
        }

        /// <summary>跳过或失败的绘制不允许流入下一帧，保留已分配的两张纹理备用。</summary>
        public void Cancel(RevShowTimeHistoryFrame frame)
        {
            Validate(frame);
            _pending = false;
            _reason = _invalid = "cancelled";
        }

        /// <summary>换装或重播时显式拒读旧历史。正在绘制时先归还帧，避免打断写入。</summary>
        public void Reset()
        {
            EnsureOpen();
            if (_pending)
            {
                throw new InvalidOperationException("请在两帧之间重置历史。");
            }
            _reason = _invalid = "manual";
        }

        /// <summary>读取实际分配、提交和拒读状态，不触碰相机。</summary>
        public RevShowTimeHistoryState Snapshot() => new RevShowTimeHistoryState
        {
            canRead = !_disposed && _reason.Length == 0,
            pending = _pending,
            reset = _reason,
            commits = _commits,
            width = _read ? _read.width : 0,
            height = _read ? _read.height : 0
        };

        /// <summary>宿主先停止录制和提交，再释放两张独占图。所有未归还的票据立即失效。</summary>
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }
            _disposed = true;
            _pending = false;
            RevShowTimeTextures.Release(_read);
            RevShowTimeTextures.Release(_write);
            _read = _write = null;
            _previousView = _view = default;
            _player = null;
        }

        /// <summary>复用匹配的两张纹理。新图必须成对创建成功，失败时保留上一轮资源。</summary>
        private void EnsureTargets(int width, int height)
        {
            bool resized = _read && (_read.width != width || _read.height != height);
            if (!resized && _read && _write && _read.IsCreated() && _write.IsCreated())
            {
                return;
            }
            var first = RevShowTimeTextures.Create("ShowTime History A", width, height, 0, _format);
            RenderTexture second;
            try
            {
                second = RevShowTimeTextures.Create("ShowTime History B", width, height, 0, _format);
            }
            catch
            {
                RevShowTimeTextures.Release(first);
                throw;
            }
            RevShowTimeTextures.Release(_read);
            RevShowTimeTextures.Release(_write);
            _read = first;
            _write = second;
            _invalid = _ticket == 0 ? "new-session" : resized ? "output-size" : "texture-lost";
        }

        /// <summary>先核对身份和序号，旧的异步回调不能结束今天这一帧。</summary>
        private void Validate(RevShowTimeHistoryFrame frame)
        {
            EnsureOpen();
            if (!_pending || frame.Owner != this || frame.Ticket != _ticket)
            {
                throw new InvalidOperationException("时域凭据过期或属于另一份输出。");
            }
        }

        /// <summary>释放是终态，防止已关闭的页面重新分配显存。</summary>
        private void EnsureOpen()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(RevShowTimeHistory));
            }
        }
    }
}
