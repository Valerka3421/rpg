using UnityEngine;
using UnityEngine.EventSystems;

namespace Aethelgard.UI
{
    /// <summary>
    /// Фрейм древа навыков: содержимое (Content) масштабируется колесом мыши
    /// (к точке под курсором) и сдвигается перетаскиванием с зажатой ЛКМ.
    /// События приходят и от дочерних узлов — EventSystem поднимает их по
    /// иерархии до первого обработчика (скролл и drag всплывают, клик — нет).
    /// </summary>
    public class TreeViewport : MonoBehaviour,
        IBeginDragHandler, IDragHandler, IEndDragHandler, IScrollHandler
    {
        public const float MinZoom = 0.35f, MaxZoom = 2.5f;

        public RectTransform Content = null!;
        public Vector2 FrameSize;      // размер фрейма, px дизайна
        public Vector2 ContentSize;    // размер карты, px (без масштаба)

        public float Zoom { get; private set; } = 1f;
        public Vector2 Pan { get; private set; }   // центр карты относительно центра фрейма

        /// <summary>Кадр, в котором закончилось перетаскивание (клик после
        /// перетаскивания не должен выбирать узел).</summary>
        public int DragEndFrame { get; private set; } = -10;

        private Vector2 _press;
        private bool _moved;

        public void Setup(RectTransform content, Vector2 frameSize, Vector2 contentSize)
        {
            Content = content;
            FrameSize = frameSize;
            ContentSize = contentSize;
            Content.anchorMin = Content.anchorMax = Content.pivot = new Vector2(0.5f, 0.5f);
            Content.sizeDelta = contentSize;
            Apply();
        }

        /// <summary>Зум к точке frameLocal (локальные координаты фрейма): точка
        /// карты под курсором остаётся на месте.</summary>
        public void ZoomAt(float zoom, Vector2 frameLocal)
        {
            float old = Zoom;
            Zoom = Mathf.Clamp(zoom, MinZoom, MaxZoom);
            if (Mathf.Approximately(old, Zoom)) return;
            Pan = frameLocal - (frameLocal - Pan) * (Zoom / old);
            Apply();
        }

        public void SetView(float zoom, Vector2 pan)
        {
            Zoom = Mathf.Clamp(zoom, MinZoom, MaxZoom);
            Pan = ClampPan(pan);
            Apply();
        }

        /// <summary>Вся карта целиком (начальный вид).</summary>
        public void FitAll()
        {
            Zoom = Mathf.Min(FrameSize.x / ContentSize.x, FrameSize.y / ContentSize.y);
            Pan = Vector2.zero;
            Apply();
        }

        public Vector2 ClampPan(Vector2 pan)
        {
            var half = ContentSize * (Zoom * 0.5f) - FrameSize * 0.5f;
            return new Vector2(
                half.x <= 0f ? 0f : Mathf.Clamp(pan.x, -half.x, half.x),
                half.y <= 0f ? 0f : Mathf.Clamp(pan.y, -half.y, half.y));
        }

        private void Apply()
        {
            Content.localScale = new Vector3(Zoom, Zoom, 1f);
            Content.anchoredPosition = Pan;
        }

        private Vector2 Local(PointerEventData e)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                (RectTransform)transform, e.position, e.enterEventCamera, out var local);
            return local;
        }

        public void OnBeginDrag(PointerEventData e)
        {
            _press = Local(e);
            _moved = false;
        }

        public void OnDrag(PointerEventData e)
        {
            Vector2 now = Local(e);
            if (!_moved && (now - _press).sqrMagnitude >= 36f) _moved = true;
            if (_moved) SetView(Zoom, Pan + (Vector2)(e.delta / CanvasScale()));
        }

        public void OnEndDrag(PointerEventData e)
        {
            if (_moved) DragEndFrame = Time.frameCount;
            _moved = false;
        }

        public void OnScroll(PointerEventData e)
        {
            if (Mathf.Approximately(e.scrollDelta.y, 0f)) return;
            ZoomAt(Zoom * (e.scrollDelta.y > 0f ? 1.15f : 1f / 1.15f), Local(e));
        }

        private float CanvasScale()
        {
            var canvas = GetComponentInParent<Canvas>();
            return canvas != null && canvas.scaleFactor > 0f ? canvas.scaleFactor : 1f;
        }
    }
}
