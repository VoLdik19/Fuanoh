using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using IKey = UnityEngine.InputSystem.Key;
using IMouse = UnityEngine.InputSystem.Mouse;
#endif

namespace M2
{
    /// <summary>
    /// Obal nad vstupem – funguje s novým Input Systemem i se starým Input managerem
    /// (podle nastavení Player → Active Input Handling).
    /// </summary>
    public static class In
    {
#if ENABLE_INPUT_SYSTEM
        static IKey Map(KeyCode k)
        {
            if (k >= KeyCode.A && k <= KeyCode.Z) return IKey.A + (k - KeyCode.A);
            if (k >= KeyCode.Alpha0 && k <= KeyCode.Alpha9) return k == KeyCode.Alpha0 ? IKey.Digit0 : IKey.Digit1 + (k - KeyCode.Alpha1);
            if (k >= KeyCode.F1 && k <= KeyCode.F12) return IKey.F1 + (k - KeyCode.F1);
            switch (k)
            {
                case KeyCode.Space: return IKey.Space;
                case KeyCode.Return: return IKey.Enter;
                case KeyCode.KeypadEnter: return IKey.NumpadEnter;
                case KeyCode.Escape: return IKey.Escape;
                case KeyCode.UpArrow: return IKey.UpArrow;
                case KeyCode.DownArrow: return IKey.DownArrow;
                case KeyCode.LeftArrow: return IKey.LeftArrow;
                case KeyCode.RightArrow: return IKey.RightArrow;
                case KeyCode.BackQuote: return IKey.Backquote;
                case KeyCode.LeftShift: return IKey.LeftShift;
                case KeyCode.Tab: return IKey.Tab;
                case KeyCode.LeftControl: return IKey.LeftCtrl;
                case KeyCode.RightControl: return IKey.RightCtrl;
                case KeyCode.LeftAlt: return IKey.LeftAlt;
                case KeyCode.RightAlt: return IKey.RightAlt;
                case KeyCode.RightShift: return IKey.RightShift;
            }
            return IKey.None;
        }

        public static bool Key(KeyCode k)
        {
            var kb = Keyboard.current; if (kb == null) return false;
            var key = Map(k); return key != IKey.None && kb[key].isPressed;
        }

        public static bool KeyDown(KeyCode k)
        {
            var kb = Keyboard.current; if (kb == null) return false;
            var key = Map(k); return key != IKey.None && kb[key].wasPressedThisFrame;
        }

        static UnityEngine.InputSystem.Controls.ButtonControl Btn(int b)
        {
            var m = IMouse.current; if (m == null) return null;
            return b == 0 ? m.leftButton : b == 1 ? m.rightButton : m.middleButton;
        }

        public static bool Mouse(int b) { var c = Btn(b); return c != null && c.isPressed; }
        public static bool MouseDown(int b) { var c = Btn(b); return c != null && c.wasPressedThisFrame; }
        public static bool MouseUp(int b) { var c = Btn(b); return c != null && c.wasReleasedThisFrame; }
        public static Vector3 MousePos { get { var m = IMouse.current; return m != null ? (Vector3)m.position.ReadValue() : Vector3.zero; } }
        /// <summary>Pohyb myši za snímek v pixelech (funguje i se zamčeným kurzorem).</summary>
        public static Vector2 MouseDelta { get { var m = IMouse.current; return m != null ? m.delta.ReadValue() : Vector2.zero; } }
        public static void WarpMouse(Vector2 screenPos) { var m = IMouse.current; if (m != null) m.WarpCursorPosition(screenPos); }
        public static bool Ctrl => Key(KeyCode.LeftControl) || Key(KeyCode.RightControl);
        public static float Scroll { get { var m = IMouse.current; if (m == null) return 0f; float y = m.scroll.ReadValue().y; return Mathf.Abs(y) >= 10f ? y / 120f : y; } }
#else
        public static bool Key(KeyCode k) => Input.GetKey(k);
        public static bool KeyDown(KeyCode k) => Input.GetKeyDown(k);
        public static bool Mouse(int b) => Input.GetMouseButton(b);
        public static bool MouseDown(int b) => Input.GetMouseButtonDown(b);
        public static bool MouseUp(int b) => Input.GetMouseButtonUp(b);
        public static Vector3 MousePos => Input.mousePosition;
        public static Vector2 MouseDelta => new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")) * 10f;
        public static void WarpMouse(Vector2 screenPos) { }
        public static bool Ctrl => Key(KeyCode.LeftControl) || Key(KeyCode.RightControl);
        public static float Scroll => Input.mouseScrollDelta.y;
#endif
    }
}
