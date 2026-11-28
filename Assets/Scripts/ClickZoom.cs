using System;
using UnityEngine;
using UnityEngine.Events;

namespace PostOffice.Controls
{
    /// <summary>
    /// клик по объекту (монитор, стеллаж) - камера подходит ближе. выйти - пкм или кнопка «Назад».
    /// одновременно активно только одно приближение.
    /// </summary>
    public class ClickZoom : MonoBehaviour, IClickable, IHoverTarget
    {
        [Tooltip("куда встаёт камера (её синяя ось - направление взгляда)")]
        public Transform cameraPose;
        [Range(20f, 100f)] public float fieldOfView = 55f;
        [Tooltip("приближается по клику. выключено - только из кода (меню «Взаимодействовать»)")]
        public bool clickToEnter = true;
        [Tooltip("название для кнопки «Назад» / подсказок")]
        public string displayName = "";
        [Tooltip("что подсвечивать при наведении (пусто - этот объект)")]
        public Transform highlightRoot;

        public string HoverName => displayName;
        public Transform HighlightRoot => highlightRoot;

        public UnityEvent onEnter = new UnityEvent();
        public UnityEvent onExit = new UnityEvent();

        /// <summary>текущее приближение (null - обычный вид).</summary>
        public static ClickZoom Active { get; private set; }
        public static event Action<ClickZoom> ActiveChanged;

        public bool IsActive => Active == this;
        /// <summary>уйти нельзя (ни пкм, ни «Назад») - например, на стартовом экране.</summary>
        public bool locked;

        CameraNavigator nav;
        DragController drag;
        bool prevRmb;
        int workFrame = -10;

        CameraNavigator Nav => nav != null ? nav : (nav = FindAnyObjectByType<CameraNavigator>());
        DragController Drag => drag != null ? drag : (drag = FindAnyObjectByType<DragController>());

        public bool CanClick(Draggable held) => clickToEnter && held == null && Active == null && Nav != null && !Nav.IsMoving;

        public void OnClicked(RaycastHit hit) => Enter();

        public void Enter()
        {
            if (Active == this || cameraPose == null || Nav == null) return;
            if (Active != null) Active.Exit();
            Active = this;
            Nav.BeginOverride(cameraPose.position, cameraPose.rotation, fieldOfView);
            Nav.freezeView = true;
            prevRmb = MouseInput.RightHeld;
            onEnter.Invoke();
            ActiveChanged?.Invoke(this);
        }

        /// <summary>войти в приближение сразу, без плавного перелёта камеры.</summary>
        public void EnterInstant()
        {
            if (Active == this || cameraPose == null || Nav == null) return;
            if (Active != null) Active.Exit();
            Active = this;
            Nav.SnapOverride(cameraPose.position, cameraPose.rotation, fieldOfView);
            Nav.freezeView = true;
            prevRmb = MouseInput.RightHeld;
            onEnter.Invoke();
            ActiveChanged?.Invoke(this);
        }

        public void Exit()
        {
            if (Active != this) return;
            Active = null;
            // инструмент стола нельзя унести - возвращаем на место
            if (Drag != null && Drag.Held != null && Drag.Held.GetComponent<AreaLimit>() != null) Drag.CancelHold();
            if (Nav != null) Nav.EndAllOverrides();
            onExit.Invoke();
            ActiveChanged?.Invoke(null);
        }

        /// <summary>выйти из любого приближения.</summary>
        public static void ExitActive()
        {
            if (Active != null) Active.Exit();
        }

        void Update()
        {
            if (Active != this) return;
            bool rmb = MouseInput.RightHeld;
            bool pressed = rmb && !prevRmb;
            prevRmb = rmb;
            if (TapedBox.Active != null) workFrame = Time.frameCount;
            if (Time.frameCount - workFrame <= 2) return; // пкм только что отменила разрез
            // пкм занята: осмотр предмета в руке или отмена разреза/заклеивания
            if (pressed && !locked && (Drag == null || !Drag.IsHolding) && TapedBox.Active == null) Exit();
        }

        void OnDisable()
        {
            if (Active == this) { Active = null; ActiveChanged?.Invoke(null); }
        }
    }
}
