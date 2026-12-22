using System.Collections.Generic;
using UnityEngine;

namespace M2
{
    /// <summary>Akce ve hře, kterým jde v Nastavení → Ovládání přiřadit jinou klávesu (v0.12.4).</summary>
    public enum Act
    {
        MoveUp, MoveDown, MoveLeft, MoveRight, Attack, Pickup, Mount,
        Slot1, Slot2, Slot3, Slot4, SlotF1, SlotF2, SlotF3, SlotF4,
        Inventory, Character, Skills, Quests, Map, Help, PerfPanel, Names, Friends,
        CamLeft, CamRight, ZoomIn, ZoomOut, TiltUp, TiltDown,
        Photo, Screenshot,
        Count
    }

    /// <summary>
    /// Klávesové zkratky: klávesa + modifikátory (Ctrl, Shift, Alt). Ukládají se do PlayerPrefs („bind_&lt;akce&gt;“).
    /// Modifikátory se porovnávají přesně, takže G (náklon kamery) a Ctrl+G (kůň) se nepletou.
    /// Šipky u chůze, ~ u sbírání a tlačítka gamepadu fungují vždy navíc.
    /// </summary>
    public static class Keybinds
    {
        public struct Bind
        {
            public KeyCode key; public bool ctrl, shift, alt;
            public Bind(KeyCode k, bool c = false, bool s = false, bool a = false) { key = k; ctrl = c; shift = s; alt = a; }
            public bool None => key == KeyCode.None;
            public override string ToString() => (ctrl ? "ctrl+" : "") + (shift ? "shift+" : "") + (alt ? "alt+" : "") + key;
            public bool Same(Bind o) => key == o.key && ctrl == o.ctrl && shift == o.shift && alt == o.alt;
        }

        static readonly Bind[] Defaults =
        {
            new Bind(KeyCode.W), new Bind(KeyCode.S), new Bind(KeyCode.A), new Bind(KeyCode.D),
            new Bind(KeyCode.Space), new Bind(KeyCode.Z), new Bind(KeyCode.G, c: true),
            new Bind(KeyCode.Alpha1), new Bind(KeyCode.Alpha2), new Bind(KeyCode.Alpha3), new Bind(KeyCode.Alpha4),
            new Bind(KeyCode.F1), new Bind(KeyCode.F2), new Bind(KeyCode.F3), new Bind(KeyCode.F4),
            new Bind(KeyCode.I), new Bind(KeyCode.C), new Bind(KeyCode.V), new Bind(KeyCode.N), new Bind(KeyCode.M), new Bind(KeyCode.H),
            new Bind(KeyCode.F3, c: true), new Bind(KeyCode.LeftAlt), new Bind(KeyCode.O),
            new Bind(KeyCode.Q), new Bind(KeyCode.E), new Bind(KeyCode.R), new Bind(KeyCode.F), new Bind(KeyCode.T), new Bind(KeyCode.G),
            new Bind(KeyCode.F10), new Bind(KeyCode.F12),   // v0.28.0 (K2)
        };

        static Bind[] binds;

        static void Ensure()
        {
            if (binds != null) return;
            binds = new Bind[(int)Act.Count];
            for (int i = 0; i < binds.Length; i++)
            {
                binds[i] = Defaults[i];
                string s = PlayerPrefs.GetString("bind_" + (Act)i, "");
                if (s.Length > 0 && TryParse(s, out var b)) binds[i] = b;
            }
        }

        public static Bind Get(Act a) { Ensure(); return binds[(int)a]; }
        public static Bind Default(Act a) => Defaults[(int)a];

        /// <summary>Nastaví klávesu akci. Když ji už měla jiná akce, ta zůstane bez klávesy – vrací ji (jinak Count).</summary>
        public static Act Set(Act a, Bind b)
        {
            Ensure();
            Act clash = Act.Count;
            if (!b.None)
                for (int i = 0; i < binds.Length; i++)
                    if (i != (int)a && binds[i].Same(b)) { binds[i] = new Bind(KeyCode.None); Save((Act)i); clash = (Act)i; }
            binds[(int)a] = b;
            Save(a);
            return clash;
        }

        public static void ResetAll()
        {
            Ensure();
            for (int i = 0; i < binds.Length; i++) { binds[i] = Defaults[i]; PlayerPrefs.DeleteKey("bind_" + (Act)i); }
            PlayerPrefs.Save();
        }

        static void Save(Act a)
        {
            var b = binds[(int)a];
            if (b.Same(Defaults[(int)a])) PlayerPrefs.DeleteKey("bind_" + a); else PlayerPrefs.SetString("bind_" + a, b.ToString());
            PlayerPrefs.Save();
        }

        static bool TryParse(string s, out Bind b)
        {
            b = new Bind(KeyCode.None);
            foreach (var part in s.Split('+'))
            {
                if (part == "ctrl") b.ctrl = true;
                else if (part == "shift") b.shift = true;
                else if (part == "alt") b.alt = true;
                else if (System.Enum.TryParse(part, out KeyCode k)) b.key = k;
                else return false;
            }
            return true;
        }

        static bool IsCtrl(KeyCode k) => k == KeyCode.LeftControl || k == KeyCode.RightControl;
        static bool IsShift(KeyCode k) => k == KeyCode.LeftShift || k == KeyCode.RightShift;
        static bool IsAlt(KeyCode k) => k == KeyCode.LeftAlt || k == KeyCode.RightAlt;
        public static bool Shift => In.Key(KeyCode.LeftShift) || In.Key(KeyCode.RightShift);
        public static bool Alt => In.Key(KeyCode.LeftAlt) || In.Key(KeyCode.RightAlt);

        static bool ModsOk(Bind b)
        {
            if (!IsCtrl(b.key) && b.ctrl != In.Ctrl) return false;
            if (!IsShift(b.key) && b.shift != Shift) return false;
            if (!IsAlt(b.key) && b.alt != Alt) return false;
            return true;
        }

        /// <summary>Akce právě stisknutá (klávesa nebo tlačítko gamepadu). Během zachytávání nové klávesy nic.</summary>
        public static bool Down(Act a)
        {
            if (Capturing) return false;
            var b = Get(a);
            if (!b.None && In.KeyDown(b.key) && ModsOk(b)) return true;
            return In.PadDown(a);
        }

        /// <summary>Akce držená.</summary>
        public static bool Held(Act a)
        {
            if (Capturing) return false;
            var b = Get(a);
            if (!b.None && In.Key(b.key) && (ModsOk(b) || LooseHeld(a, b))) return true;
            return In.PadHeld(a);
        }

        /// <summary>v0.29.1: držená akce (chůze, kamera, útok) běží dál i s Altem, Shiftem nebo Ctrl navíc – jinak se postava
        /// zastavila, když hráč držel Alt (jména v okolí). Neplatí, když tu klávesu s tím modifikátorem má jiná akce (G × Ctrl+G).</summary>
        static bool LooseHeld(Act a, Bind b)
        {
            if ((b.ctrl && !In.Ctrl) || (b.shift && !Shift) || (b.alt && !Alt)) return false;
            for (int i = 0; i < binds.Length; i++) if (i != (int)a && binds[i].key == b.key && ModsOk(binds[i])) return false;
            return true;
        }

        // ---------- zachytávání nové klávesy (Nastavení → Ovládání) ----------
        public static bool Capturing => capture != Act.Count;
        static Act capture = Act.Count;
        public static Act CaptureTarget => capture;
        public static void StartCapture(Act a) { capture = a; }
        public static void CancelCapture() { capture = Act.Count; }

        /// <summary>Klávesy, které jde přiřadit (Esc a Enter ne – zavírají okna a otevírají chat).</summary>
        static readonly List<KeyCode> Capturable = BuildCapturable();
        static List<KeyCode> BuildCapturable()
        {
            var l = new List<KeyCode>();
            for (var k = KeyCode.A; k <= KeyCode.Z; k++) l.Add(k);
            for (var k = KeyCode.Alpha0; k <= KeyCode.Alpha9; k++) l.Add(k);
            for (var k = KeyCode.F1; k <= KeyCode.F12; k++) l.Add(k);
            for (var k = KeyCode.Keypad0; k <= KeyCode.Keypad9; k++) l.Add(k);
            l.AddRange(new[] { KeyCode.Space, KeyCode.Tab, KeyCode.BackQuote, KeyCode.Minus, KeyCode.Equals, KeyCode.LeftBracket, KeyCode.RightBracket,
                KeyCode.Semicolon, KeyCode.Quote, KeyCode.Comma, KeyCode.Period, KeyCode.Slash, KeyCode.Backslash, KeyCode.Backspace,
                KeyCode.Insert, KeyCode.Delete, KeyCode.Home, KeyCode.End, KeyCode.PageUp, KeyCode.PageDown,
                KeyCode.UpArrow, KeyCode.DownArrow, KeyCode.LeftArrow, KeyCode.RightArrow,
                KeyCode.LeftAlt, KeyCode.RightAlt, KeyCode.LeftShift, KeyCode.RightShift, KeyCode.LeftControl, KeyCode.RightControl,
                KeyCode.KeypadPlus, KeyCode.KeypadMinus, KeyCode.KeypadMultiply, KeyCode.KeypadDivide, KeyCode.KeypadPeriod });
            return l;
        }

        static readonly KeyCode[] Modifiers = { KeyCode.LeftAlt, KeyCode.RightAlt, KeyCode.LeftShift, KeyCode.RightShift, KeyCode.LeftControl, KeyCode.RightControl };
        static KeyCode heldMod = KeyCode.None;

        /// <summary>
        /// Volat každý snímek, když se zachytává. Vrací true, když je hotovo (přiřazeno nebo zrušeno Esc).
        /// Samotný modifikátor (Alt, Shift, Ctrl) se přiřadí až po puštění, jinak se bere jako součást zkratky.
        /// </summary>
        public static bool PollCapture(out Act clash)
        {
            clash = Act.Count;
            if (!Capturing) return true;
            if (In.KeyDown(KeyCode.Escape)) { capture = Act.Count; heldMod = KeyCode.None; return true; }
            foreach (var k in Capturable)
            {
                if (System.Array.IndexOf(Modifiers, k) >= 0) continue;
                if (In.KeyDown(k))
                {
                    var b = new Bind(k, In.Ctrl, Shift, Alt);
                    clash = Set(capture, b);
                    capture = Act.Count; heldMod = KeyCode.None;
                    return true;
                }
            }
            foreach (var m in Modifiers)
            {
                if (In.KeyDown(m)) heldMod = m;
                if (heldMod == m && !In.Key(m))
                {
                    clash = Set(capture, new Bind(m));
                    capture = Act.Count; heldMod = KeyCode.None;
                    return true;
                }
            }
            return false;
        }

        // ---------- zobrazení ----------
        public static string KeyName(KeyCode k)
        {
            if (k >= KeyCode.Alpha0 && k <= KeyCode.Alpha9) return ((int)(k - KeyCode.Alpha0)).ToString();
            if (k >= KeyCode.Keypad0 && k <= KeyCode.Keypad9) return "Num" + (int)(k - KeyCode.Keypad0);
            switch (k)
            {
                case KeyCode.None: return "—";
                case KeyCode.Space: return Loc.T("Mezerník");
                case KeyCode.BackQuote: return "~";
                case KeyCode.LeftAlt: return Loc.T("Levý Alt");
                case KeyCode.RightAlt: return Loc.T("Pravý Alt");
                case KeyCode.LeftShift: return Loc.T("Levý Shift");
                case KeyCode.RightShift: return Loc.T("Pravý Shift");
                case KeyCode.LeftControl: return Loc.T("Levý Ctrl");
                case KeyCode.RightControl: return Loc.T("Pravý Ctrl");
                case KeyCode.UpArrow: return "↑";
                case KeyCode.DownArrow: return "↓";
                case KeyCode.LeftArrow: return "←";
                case KeyCode.RightArrow: return "→";
                case KeyCode.Minus: return "-";
                case KeyCode.Equals: return "=";
                case KeyCode.LeftBracket: return "[";
                case KeyCode.RightBracket: return "]";
                case KeyCode.Semicolon: return ";";
                case KeyCode.Quote: return "'";
                case KeyCode.Comma: return ",";
                case KeyCode.Period: return ".";
                case KeyCode.Slash: return "/";
                case KeyCode.Backslash: return "\\";
            }
            return k.ToString();
        }

        public static string Name(Bind b) => b.None ? "—" : (b.ctrl ? "Ctrl+" : "") + (b.shift ? "Shift+" : "") + (b.alt ? "Alt+" : "") + KeyName(b.key);
        public static string Name(Act a) => Name(Get(a));

        public static string Label(Act a)
        {
            switch (a)
            {
                case Act.MoveUp: return Loc.T("Chůze dopředu");
                case Act.MoveDown: return Loc.T("Chůze dozadu");
                case Act.MoveLeft: return Loc.T("Chůze doleva");
                case Act.MoveRight: return Loc.T("Chůze doprava");
                case Act.Attack: return Loc.T("Útok");
                case Act.Pickup: return Loc.T("Sebrat předmět");
                case Act.Mount: return Loc.T("Nasednout / sesednout");
                case Act.Slot1: return Loc.T("Rychlý slot") + " 1";
                case Act.Slot2: return Loc.T("Rychlý slot") + " 2";
                case Act.Slot3: return Loc.T("Rychlý slot") + " 3";
                case Act.Slot4: return Loc.T("Rychlý slot") + " 4";
                case Act.SlotF1: return Loc.T("Rychlý slot") + " 5";
                case Act.SlotF2: return Loc.T("Rychlý slot") + " 6";
                case Act.SlotF3: return Loc.T("Rychlý slot") + " 7";
                case Act.SlotF4: return Loc.T("Rychlý slot") + " 8";
                case Act.Inventory: return Loc.T("Inventář");
                case Act.Character: return Loc.T("Postava");
                case Act.Skills: return Loc.T("Dovednosti");
                case Act.Quests: return Loc.T("Úkoly");
                case Act.Map: return Loc.T("Mapa");
                case Act.Help: return Loc.T("Nápověda");
                case Act.PerfPanel: return Loc.T("Panel výkonu");
                case Act.Names: return Loc.T("Jména v okolí (držet)");
                case Act.Friends: return Loc.T("Přátelé");
                case Act.CamLeft: return Loc.T("Kamera doleva");
                case Act.CamRight: return Loc.T("Kamera doprava");
                case Act.ZoomIn: return Loc.T("Přiblížit");
                case Act.ZoomOut: return Loc.T("Oddálit");
                case Act.TiltUp: return Loc.T("Náklon nahoru");
                case Act.TiltDown: return Loc.T("Náklon dolů");
                case Act.Photo: return Loc.T("Režim fotek (skrýt UI)");
                case Act.Screenshot: return Loc.T("Uložit snímek");
            }
            return a.ToString();
        }
    }
}
