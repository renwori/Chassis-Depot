using PostOffice.Controls;
using UnityEngine;

namespace PostOffice.Game
{
    /// <summary>
    /// Крутилка радио. Работает только после приближения камеры (ClickZoom).
    /// Вращение влево до упора выключает радио, вращение вправо переключает треки.
    /// </summary>
    public class RadioKnob : MonoBehaviour, IClickable, IHoverTarget, ICustomDrag
    {
        public Radio radio;
        [Tooltip("если true - обычный клик включает/выключает радио; иначе переключает трек")]
        public bool powerKnob;
        public string label = "Радио";

        [Header("вращение")]
        [Tooltip("на сколько градусов поворачивается крутилка от центра до упора")]
        public float dialRange = 60f;
        [Tooltip("чувствительность: доля полного хода на пиксель мыши")]
        public float dragSensitivity = 0.0045f;
        [Tooltip("порог, после которого считается «до упора влево» / «до упора вправо»")]
        [Range(0.5f, 0.99f)] public float threshold = 0.85f;

        public bool interactable { get; private set; }

        Collider knobCollider;
        Draggable draggable;
        float dial;
        float lastPointerX;
        bool dragging;
        bool moved;

        void Awake()
        {
            knobCollider = GetComponent<Collider>();
            draggable = GetComponent<Draggable>();
        }

        void Start()
        {
            if (radio == null) radio = GetComponentInParent<Radio>();
            dial = radio != null && !radio.Powered ? -1f : 0f;
            ApplyVisual();
        }

        /// <summary>нажимать/крутить можно только когда камера приблизилась к радио.</summary>
        public void SetInteractable(bool value)
        {
            interactable = value;
            if (knobCollider == null) knobCollider = GetComponent<Collider>();
            if (knobCollider != null) knobCollider.enabled = value;
            if (draggable == null) draggable = GetComponent<Draggable>();
            if (draggable != null) draggable.canBeDragged = value;
            if (!value) dragging = false;
        }

        public bool CanClick(Draggable held) => radio != null && interactable;

        public void OnClicked(RaycastHit hit)
        {
            if (!interactable) return;
            ApplyClick();
        }

        public void BeginCustomDrag(Ray ray)
        {
            if (!interactable || radio == null) return;
            dragging = true;
            moved = false;
            lastPointerX = MouseInput.Position.x;
        }

        public void UpdateCustomDrag(Ray ray)
        {
            if (!dragging || radio == null) return;

            float x = MouseInput.Position.x;
            float dx = x - lastPointerX;
            lastPointerX = x;
            if (Mathf.Abs(dx) > 0.01f) moved = true;

            dial = Mathf.Clamp(dial + dx * dragSensitivity, -1f, 1f);
            ApplyVisual();

            // До упора влево - выключить.
            if (dial <= -threshold && radio.Powered) radio.SetPower(false);

            // Из выключенного состояния поворот вправо включает радио.
            if (dial > -0.5f && !radio.Powered) radio.SetPower(true);

            // До упора вправо - следующий трек; крутилка возвращается в центр.
            if (dial >= threshold)
            {
                if (!radio.Powered) radio.SetPower(true);
                radio.NextTrack();
                dial = 0f;
                ApplyVisual();
            }
        }

        public void EndCustomDrag()
        {
            if (!dragging) return;
            dragging = false;

            if (!moved)
            {
                ApplyClick();
                return;
            }

            if (dial <= -threshold)
            {
                radio.SetPower(false);
                dial = -1f;
            }
            else
            {
                dial = 0f;
            }
            ApplyVisual();
        }

        void ApplyClick()
        {
            if (radio == null) return;
            if (!radio.Powered)
            {
                radio.SetPower(true);
                dial = 0f;
                ApplyVisual();
            }
            else if (powerKnob)
            {
                radio.SetPower(false);
                dial = -1f;
                ApplyVisual();
            }
            else
            {
                radio.NextTrack();
            }
        }

        void ApplyVisual()
        {
            // Ось вращения самой крутилки — локальная X, не Z.
            // Y и Z фиксированы под посадку ручки в модели радио.
            transform.localRotation = Quaternion.Euler(-dial * dialRange, -90f, 90f);
        }

        public string HoverName => radio == null ? null : label + " - крутить: влево выкл., вправо трек";
        public Transform HighlightRoot => transform;
    }
}
