using System;
using PostOffice.Controls;
using UnityEngine;
using UnityEngine.Events;

namespace PostOffice.Game
{
    /// <summary>
    /// кнопка в мире (например, «открыть окно»): нажимается кликом ЛКМ.
    /// работает через DragController: «взять» кнопку = нажать её.
    /// </summary>
    [RequireComponent(typeof(Draggable))]
    public class PressButton : MonoBehaviour, ICustomDrag
    {
        public bool interactable = true;
        [Tooltip("что утапливается при нажатии (необязательно)")]
        public Transform cap;
        public float pressDepth = 0.015f;
        [Tooltip("куда утапливается кнопка (в осях родителя кнопки). по умолчанию - вниз")]
        public Vector3 pressDirection = Vector3.down;
        public UnityEvent onPressed = new UnityEvent();
        public event Action Pressed;
        /// <summary>любая кнопка нажата (звуки, эффекты).</summary>
        public static event Action<PressButton> AnyPressed;

        Draggable draggable;
        Vector3 capRest;
        float pressAnim;

        void Awake()
        {
            draggable = GetComponent<Draggable>();
            if (cap != null) capRest = cap.localPosition;
            SetInteractable(interactable);
        }

        public void SetInteractable(bool value)
        {
            interactable = value;
            if (draggable == null) draggable = GetComponent<Draggable>();
            if (draggable != null) draggable.canBeDragged = value;
        }

        public void BeginCustomDrag(Ray ray)
        {
            if (!interactable) return;
            pressAnim = 1f;
            onPressed.Invoke();
            Pressed?.Invoke();
            AnyPressed?.Invoke(this);
        }

        public void UpdateCustomDrag(Ray ray) { }
        public void EndCustomDrag() { }

        void Update()
        {
            if (cap == null) return;
            pressAnim = Mathf.MoveTowards(pressAnim, 0f, Time.deltaTime * 4f);
            cap.localPosition = capRest + pressDirection.normalized * (pressDepth * pressAnim / Mathf.Max(1e-4f, cap.parent != null ? cap.parent.lossyScale.y : 1f));
        }
    }
}
