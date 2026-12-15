using UnityEngine;
using UnityEngine.EventSystems;

namespace Revolution.ShowTime
{
    /// <summary>由卡片按需安装的 uGUI 拖动转发器。复用同一个节点时重新接线，未绑定时不接管输入。</summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("")]
    public sealed class RevShowTimeDrag : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        /// <summary>当前接收坐标的卡片，页面关闭时清空。</summary>
        internal RevShowTimePortrait Target;

        /// <summary>保留按下时的坐标，避免越过拖动阈值的第一段距离丢失。</summary>
        public void OnBeginDrag(PointerEventData data)
        {
            if (Target != null && Target.TryPoint(data.pressPosition, data.pressEventCamera, out var point))
            {
                Target.BeginDrag(data.pointerId, point);
            }
        }

        /// <summary>使用按下时的事件相机，手指离开卡片也能保持同一坐标系。</summary>
        public void OnDrag(PointerEventData data)
        {
            if (Target != null && Target.TryPoint(data.position, data.pressEventCamera, out var point))
            {
                Target.Drag(data.pointerId, point);
            }
        }

        /// <summary>只结束实际持有卡片的手指。</summary>
        public void OnEndDrag(PointerEventData data) => Target?.EndDrag(data.pointerId);

        /// <summary>隐藏页面时可能收不到抬起回调。</summary>
        private void OnDisable() => Target?.CancelDrag();

        /// <summary>切到后台也释放输入权，回前台可以重新按下。</summary>
        private void OnApplicationFocus(bool focused)
        {
            if (!focused)
            {
                Target?.CancelDrag();
            }
        }
    }
}
