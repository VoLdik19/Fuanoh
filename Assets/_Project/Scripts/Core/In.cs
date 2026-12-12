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
            if (k >= KeyCode.Keypad0 && k <= KeyCode.Keypad9) return IKey.Numpad0 + (k - KeyCode.Keypad0);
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
                case KeyCode.Minus: return IKey.Minus;
                case KeyCode.Equals: return IKey.Equals;
                case KeyCode.LeftBracket: return IKey.LeftBracket;
                case KeyCode.RightBracket: return IKey.RightBracket;
                case KeyCode.Semicolon: return IKey.Semicolon;
                case KeyCode.Quote: return IKey.Quote;
                case KeyCode.Comma: return IKey.Comma;
                case KeyCode.Period: return IKey.Period;
                case KeyCode.Slash: return IKey.Slash;
                case KeyCode.Backslash: return IKey.Backslash;
                case KeyCode.Backspace: return IKey.Backspace;
                case KeyCode.Insert: return IKey.Insert;
                case KeyCode.Delete: return IKey.Delete;
                case KeyCode.Home: return IKey.Home;
                case KeyCode.End: return IKey.End;
                case KeyCode.PageUp: return IKey.PageUp;
                case KeyCode.PageDown: return IKey.PageDown;
                case KeyCode.KeypadPlus: return IKey.NumpadPlus;
                case KeyCode.KeypadMinus: return IKey.NumpadMinus;
                case KeyCode.KeypadMultiply: return IKey.NumpadMultiply;
                case KeyCode.KeypadDivide: return IKey.NumpadDivide;
                case KeyCode.KeypadPeriod: return IKey.NumpadPeriod;
            }
            return IKey.None;
        }

        public static bool Key(KeyCode k)
        {
            var pb = PadBtn(k); if (pb != null && pb.isPressed) return true;
            var kb = Keyboard.current; if (kb == null) return false;
            var key = Map(k); return key != IKey.None && kb[key].isPressed;
        }

        public static bool KeyDown(KeyCode k)
        {
            var pb = PadBtn(k); if (pb != null && pb.wasPressedThisFrame) return true;
            var kb = Keyboard.current; if (kb == null) return false;
            var key = Map(k); return key != IKey.None && kb[key].wasPressedThisFrame;
        }

        // ---------- gamepad (v0.12.3, od v0.12.4 podle akcí – přebindování kláves gamepad nemění) ----------
        // A = útok (mezerník), B = sebrat (Z), X/Y/LB/RB = rychlá lišta 1–4, s drženým LT = F1–F4,
        // Start = menu (Esc), Select/View = inventář (I), kříž: ↑ mapa, ↓ úkoly, ← postava, → dovednosti,
        // levá páčka = chůze, pravá páčka = kamera (s drženým RT přiblížení), stisk pravé páčky = nasednout/sesednout.
        static UnityEngine.InputSystem.Controls.ButtonControl PadBtn(KeyCode k)
        {
            var g = Gamepad.current; if (g == null) return null;
            return k == KeyCode.Escape ? g.startButton : null;
        }

        static UnityEngine.InputSystem.Controls.ButtonControl PadAct(Act a)
        {
            var g = Gamepad.current; if (g == null) return null;
            bool lt = g.leftTrigger.ReadValue() > 0.5f;
            switch (a)
            {
                case Act.Attack: return g.buttonSouth;
                case Act.Pickup: return g.buttonEast;
                case Act.Mount: return g.rightStickButton;
                case Act.Slot1: return lt ? null : g.buttonWest;
                case Act.Slot2: return lt ? null : g.buttonNorth;
                case Act.Slot3: return lt ? null : g.leftShoulder;
                case Act.Slot4: return lt ? null : g.rightShoulder;
                case Act.SlotF1: return lt ? g.buttonWest : null;
                case Act.SlotF2: return lt ? g.buttonNorth : null;
                case Act.SlotF3: return lt ? g.leftShoulder : null;
                case Act.SlotF4: return lt ? g.rightShoulder : null;
                case Act.Inventory: return g.selectButton;
                case Act.Map: return g.dpad.up;
                case Act.Quests: return g.dpad.down;
                case Act.Character: return g.dpad.left;
                case Act.Skills: return g.dpad.right;
            }
            return null;
        }
        public static bool PadDown(Act a) { var b = PadAct(a); return b != null && b.wasPressedThisFrame; }
        public static bool PadHeld(Act a) { var b = PadAct(a); return b != null && b.isPressed; }
        static float Dz(float v) => Mathf.Abs(v) < 0.2f ? 0f : v;
        static Vector2 Dz(Vector2 v) => v.magnitude < 0.2f ? Vector2.zero : v;
        public static bool PadConnected => Gamepad.current != null;
        /// <summary>Levá páčka (chůze), s mrtvou zónou.</summary>
        public static Vector2 PadMove { get { var g = Gamepad.current; return g != null ? Dz(g.leftStick.ReadValue()) : Vector2.zero; } }
        /// <summary>Pravá páčka (kamera), s mrtvou zónou.</summary>
        public static Vector2 PadLook { get { var g = Gamepad.current; return g != null ? Dz(g.rightStick.ReadValue()) : Vector2.zero; } }
        public static bool PadZoomHeld { get { var g = Gamepad.current; return g != null && g.rightTrigger.ReadValue() > 0.5f; } }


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
        public static bool PadConnected => false;
        public static Vector2 PadMove => Vector2.zero;
        public static Vector2 PadLook => Vector2.zero;
        public static bool PadZoomHeld => false;
        public static bool PadDown(Act a) => false;
        public static bool PadHeld(Act a) => false;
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
