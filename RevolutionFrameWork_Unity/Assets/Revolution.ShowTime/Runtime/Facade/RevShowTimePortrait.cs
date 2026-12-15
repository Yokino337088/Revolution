using System;
using UnityEngine;
using UnityEngine.UI;

namespace Revolution.ShowTime
{
    /// <summary>供页面和自动化查询的卡片即时状态。宽高为实际纹理像素。</summary>
    [Serializable]
    public sealed class RevShowTimePortraitState
    {
        /// <summary>输出宽度。</summary>
        public int width;
        /// <summary>输出高度。</summary>
        public int height;
        /// <summary>相对于开页姿势的绕局部 Y 轴角度。</summary>
        public float yaw;
        /// <summary>是否有一根指针持有本次拖动。</summary>
        public bool dragging;
        /// <summary>相机和可选图片仍然引用有效输出图。</summary>
        public bool connected;
    }

    /// <summary>页面通过 RevShowTime.Portrait 借相机、旋转父节点和可选 RawImage。关页时先停止触摸转发，再 Dispose。</summary>
    public sealed class RevShowTimePortrait : IDisposable
    {
        /// <summary>由项目设置剔除层和背景的专用相机，保持原有开关。</summary>
        private readonly Camera _camera;
        /// <summary>演员外层的旋转轴，动画继续操作其子节点。</summary>
        private readonly Transform _pivot;
        /// <summary>可为空，方便自定义 UI 直接展示 Texture。</summary>
        private readonly RawImage _card;
        /// <summary>按需连接的输入适配器，关闭时解除引用并禁用。</summary>
        private RevShowTimeDrag _drag;
        /// <summary>原相机目标，退出时接回。</summary>
        private readonly RenderTexture _previousTarget;
        /// <summary>页面原有图片，不负责销毁。</summary>
        private readonly Texture _previousImage;
        /// <summary>开页时演员的本地朝向。</summary>
        private readonly Quaternion _origin;
        /// <summary>借用登记，防止多张卡互相覆盖。</summary>
        private readonly RevShowTimeLease _lease;
        /// <summary>当前持有拖动的指针，鼠标负编号也有效。</summary>
        private int? _pointer;
        /// <summary>按下时在卡片上的横坐标，以整张图宽为一单位。</summary>
        private float _startX;
        /// <summary>按下时已旋转的角度。</summary>
        private float _startYaw;
        /// <summary>本次输出相对原始朝向的角度。</summary>
        private float _yaw;
        /// <summary>释放后不允许重用本会话。</summary>
        private bool _disposed;

        /// <summary>供自定义 UI 借读。调整尺寸后重新取引用，调用者不要释放。</summary>
        public RenderTexture Texture { get; private set; }

        /// <summary>记录旧引用后连接首次输出。分配失败则立刻归还组件。</summary>
        internal RevShowTimePortrait(Camera camera, Transform pivot, RawImage card, int width, int height)
        {
            if (!camera || !pivot || camera.transform.IsChildOf(pivot))
            {
                throw new ArgumentException("需要独立相机和演员的旋转父节点，镜头不能跟着演员一起转。");
            }
            _camera = camera;
            _pivot = pivot;
            _card = card;
            _previousTarget = camera.targetTexture;
            _previousImage = card ? card.texture : null;
            _origin = pivot.localRotation;
            _lease = new RevShowTimeLease(camera, pivot, card);
            try
            {
                Resize(width, height);
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        /// <summary>同尺寸复用。显存丢失可按原尺寸重建，分配失败仍保留旧图。</summary>
        public void Resize(int width, int height)
        {
            RequireAttached();
            var old = Texture;
            if (old && old.IsCreated() && old.width == width && old.height == height)
            {
                return;
            }
            var next = RevShowTimeTextures.Create("ShowTime Portrait", width, height, 24, RenderTextureFormat.ARGB32);
            // 两端都接好之后才允许释放旧图，避免 UI 在重分配时悬空。
            Texture = next;
            _camera.targetTexture = next;
            if (_card)
            {
                _card.texture = next;
            }
            _pointer = null;
            RevShowTimeTextures.Release(old);
        }

        /// <summary>给专用 RawImage 开启拖动。场景需有 EventSystem 和 GraphicRaycaster，卡片允许射线命中。</summary>
        public void EnableDrag()
        {
            RequireAttached();
            if (!_card)
            {
                throw new InvalidOperationException("自动拖动需要 RawImage。自定义界面可直接转发 BeginDrag、Drag 和 EndDrag。");
            }
            if (!_card.TryGetComponent(out _drag))
            {
                _drag = _card.gameObject.AddComponent<RevShowTimeDrag>();
            }
            _drag.Target = this;
            _drag.enabled = true;
        }

        /// <summary>把屏幕坐标换算成卡片坐标。Overlay 用 null，其余模式传事件相机。拖出边界时返回值允许超出 0 到 1。</summary>
        public bool TryPoint(Vector2 screen, Camera eventCamera, out Vector2 point)
        {
            point = default;
            if (_disposed || !_card || !RectTransformUtility.ScreenPointToLocalPointInRectangle(_card.rectTransform, screen, eventCamera, out var local))
            {
                return false;
            }
            Rect rect = _card.rectTransform.rect;
            if (rect.width <= 0 || rect.height <= 0)
            {
                return false;
            }
            point = new Vector2((local.x - rect.xMin) / rect.width, (local.y - rect.yMin) / rect.height);
            return RevShowTimeLane.Finite(point.x) && RevShowTimeLane.Finite(point.y);
        }

        /// <summary>仅接受卡片内的首次按下。第二根手指不会抢走当前操作。</summary>
        public bool BeginDrag(int pointer, Vector2 point)
        {
            RequireAttached();
            if (_pointer.HasValue || !(point.x >= 0 && point.x <= 1 && point.y >= 0 && point.y <= 1))
            {
                return false;
            }
            _pointer = pointer;
            _startX = point.x;
            _startYaw = _yaw;
            return true;
        }

        /// <summary>用相对起点的绝对位移计算角度。默认整幅转 120 度，向右四分之一幅转 30 度。</summary>
        public bool Drag(int pointer, Vector2 point, float degreesPerWidth = 120f)
        {
            RequireAttached();
            if (_pointer != pointer)
            {
                return false;
            }
            ApplyYaw(_startYaw + (point.x - _startX) * degreesPerWidth);
            return true;
        }

        /// <summary>抬起时只清除本人。页面失焦时可以直接调用 CancelDrag。</summary>
        public void EndDrag(int pointer)
        {
            if (_pointer == pointer)
            {
                CancelDrag();
            }
        }

        /// <summary>失焦、禁用或输入取消时释放指针，停在最后的角度。</summary>
        public void CancelDrag() => _pointer = null;

        /// <summary>设置相对于原朝向的度数，同时结束上一次拖动，传 0 回正。</summary>
        public void SetYaw(float degrees)
        {
            RequireAttached();
            ApplyYaw(degrees);
            CancelDrag();
        }

        /// <summary>返回实际接线和逻辑角度，不触发重绘或重分配。</summary>
        public RevShowTimePortraitState Snapshot() => new RevShowTimePortraitState
        {
            width = Texture ? Texture.width : 0,
            height = Texture ? Texture.height : 0,
            yaw = _yaw,
            dragging = _pointer.HasValue,
            connected = Texture && Texture.IsCreated() && _camera && _pivot && _camera.targetTexture == Texture &&
                        (ReferenceEquals(_card, null) || (_card && _card.texture == Texture))
        };

        /// <summary>归还仍指向本图的连接。别的页面已经接走的目标不回写。</summary>
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }
            _disposed = true;
            CancelDrag();
            if (_drag && _drag.Target == this)
            {
                _drag.Target = null;
                _drag.enabled = false;
            }
            if (_camera && Texture && _camera.targetTexture == Texture)
            {
                _camera.targetTexture = _previousTarget;
            }
            if (_card && Texture && _card.texture == Texture)
            {
                _card.texture = _previousImage;
            }
            if (_pivot)
            {
                _pivot.localRotation = _origin;
            }
            RevShowTimeTextures.Release(Texture);
            Texture = null;
            _lease.Dispose();
        }

        /// <summary>任何变更前检查组件还在，且宿主没有把输出转接到别处。</summary>
        private void RequireAttached()
        {
            if (_disposed || !_camera || !_pivot || (!ReferenceEquals(_card, null) && !_card))
            {
                throw new ObjectDisposedException(nameof(RevShowTimePortrait));
            }
            if (Texture && (_camera.targetTexture != Texture || (_card && _card.texture != Texture)))
            {
                throw new InvalidOperationException("预览输出已被重新绑定，请先释放原卡片。");
            }
        }

        /// <summary>从开页旋转重新计算，避免每次移动累计四元数误差。</summary>
        private void ApplyYaw(float degrees)
        {
            if (!RevShowTimeLane.Finite(degrees))
            {
                throw new ArgumentOutOfRangeException(nameof(degrees));
            }
            _yaw = degrees % 360f;
            _pivot.localRotation = _origin * Quaternion.AngleAxis(_yaw, Vector3.up);
        }
    }
}
