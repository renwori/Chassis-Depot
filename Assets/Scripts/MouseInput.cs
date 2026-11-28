using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace PostOffice.Controls
{
    /// <summary>
    /// обёртка над мышью. работает и со старым Input Manager, и с новым Input System
    /// (в Unity 6 по умолчанию включён новый) - ничего переключать не нужно.
    /// </summary>
    public static class MouseInput
    {
        public static Vector2 Position
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                var m = Mouse.current;
                return m != null ? m.position.ReadValue() : Vector2.zero;
#else
                return Input.mousePosition;
#endif
            }
        }

        public static bool LeftPressedThisFrame
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                var m = Mouse.current;
                return m != null && m.leftButton.wasPressedThisFrame;
#else
                return Input.GetMouseButtonDown(0);
#endif
            }
        }

        public static bool LeftHeld
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                var m = Mouse.current;
                return m != null && m.leftButton.isPressed;
#else
                return Input.GetMouseButton(0);
#endif
            }
        }

        public static bool RightHeld
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                var m = Mouse.current;
                return m != null && m.rightButton.isPressed;
#else
                return Input.GetMouseButton(1);
#endif
            }
        }

        public static bool RightPressedThisFrame
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                var m = Mouse.current;
                return m != null && m.rightButton.wasPressedThisFrame;
#else
                return Input.GetMouseButtonDown(1);
#endif
            }
        }

        /// <summary>сдвиг мыши за кадр в пикселях (работает и при заблокированном курсоре).</summary>
        public static Vector2 Delta
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                var m = Mouse.current;
                return m != null ? m.delta.ReadValue() : Vector2.zero;
#else
                // оси Mouse X/Y по умолчанию = пиксели * 0.1
                return new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")) * 10f;
#endif
            }
        }

        /// <summary>можно ли вернуть курсор в нужную точку экрана (только в новом Input System).</summary>
        public static bool CanWarp
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                return Mouse.current != null;
#else
                return false;
#endif
            }
        }

        public static void WarpCursor(Vector2 screenPosition)
        {
#if ENABLE_INPUT_SYSTEM
            if (Mouse.current != null) Mouse.current.WarpCursorPosition(screenPosition);
#endif
        }

        /// <summary>прокрутка колёсика: -1, 0 или 1 за кадр.</summary>
        public static float ScrollSteps
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                var m = Mouse.current;
                float y = m != null ? m.scroll.ReadValue().y : 0f;
#else
                float y = Input.mouseScrollDelta.y;
#endif
                return Mathf.Abs(y) < 0.01f ? 0f : Mathf.Sign(y);
            }
        }

        public static bool IsInsideScreen
        {
            get
            {
                Vector2 p = Position;
                return p.x >= 0f && p.y >= 0f && p.x <= Screen.width && p.y <= Screen.height;
            }
        }
    }
}
