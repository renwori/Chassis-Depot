using System;
using PostOffice.Controls;
using UnityEngine;

namespace PostOffice.Game
{
    /// <summary>
    /// ставня окна выдачи. обычно открывается сама по кнопке (OpenAuto), а в режиме manual (3-й день, нет света)
    /// её поднимают мышкой: взять и потянуть вверх.
    /// </summary>
    [RequireComponent(typeof(Draggable))]
    public class WindowShutter : MonoBehaviour, ICustomDrag
    {
        [Tooltip("на сколько метров поднимается открытая ставня")]
        public float openHeight = 1.9f;
        [Tooltip("скорость автоматического открытия (м/с)")]
        public float autoSpeed = 1.2f;
        [Tooltip("открывать только руками")]
        public bool manual;

        /// <summary>0 - закрыта, 1 - открыта.</summary>
        public float Open01 => open;
        public bool IsOpen => open > 0.85f;

        public event Action Opened;
        public event Action Closed;

        Draggable draggable;
        Vector3 closedLocal;
        float open, target;
        bool dragging, wasOpen;
        float dragStartOpen, dragStartY;
        Plane dragPlane;

        void Awake()
        {
            draggable = GetComponent<Draggable>();
            closedLocal = transform.localPosition;
            SetManual(manual);
        }

        public void SetManual(bool value)
        {
            manual = value;
            if (draggable == null) draggable = GetComponent<Draggable>();
            if (draggable != null) draggable.canBeDragged = value;
        }

        public void OpenAuto() => target = 1f;
        public void Close() => target = 0f;

        void Update()
        {
            float speed = dragging ? 6f : autoSpeed / Mathf.Max(0.01f, openHeight);
            open = Mathf.MoveTowards(open, target, speed * Time.deltaTime);
            transform.localPosition = closedLocal + Vector3.up * (open * openHeight / Mathf.Max(1e-4f, ParentScaleY));

            bool isOpen = IsOpen;
            if (isOpen && !wasOpen) Opened?.Invoke();
            if (!isOpen && wasOpen) Closed?.Invoke();
            wasOpen = isOpen;
        }

        float ParentScaleY => transform.parent != null ? transform.parent.lossyScale.y : 1f;

        public void BeginCustomDrag(Ray ray)
        {
            if (!manual) return;
            dragPlane = new Plane(transform.forward, transform.position);
            if (!dragPlane.Raycast(ray, out float e)) return;
            dragging = true;
            dragStartOpen = open;
            dragStartY = ray.GetPoint(e).y;
        }

        public void UpdateCustomDrag(Ray ray)
        {
            if (!dragging || !dragPlane.Raycast(ray, out float e)) return;
            target = Mathf.Clamp01(dragStartOpen + (ray.GetPoint(e).y - dragStartY) / openHeight);
        }

        public void EndCustomDrag() => dragging = false;
    }
}
