using UnityEngine;

namespace M2
{
    /// <summary>
    /// v0.27.0 (O4): inventář, okno postavy a sklad se kreslí do vyrovnávací textury (jako spodní lišta) a další snímky jen
    /// vykreslí texturu. Okno se znovu nakreslí, když se změní jeho obsah (předměty, vybavení, yang, staty, záložka, poloha,
    /// velikost UI, jazyk), nejpozději jednou za sekundu – a vůbec se necachuje, dokud je nad ním myš, něco se táhne nebo se
    /// okno právě otevírá (animace). Vstupy (kliky, tahání) běží v ostatních událostech vždy živě.
    /// </summary>
    public partial class GameUI
    {
        public static bool WindowCache = true;
        public static int CacheHits, CacheDraws;

        class WinCache { public RenderTexture rt; public int key; public bool valid; }
        System.Action invBody, charBody, storeBody;
        readonly WinCache invCache = new WinCache(), charCache = new WinCache(), storeCache = new WinCache();

        static int Hx(int h, int v) => unchecked(h * 31 + v);
        static int Hx(int h, float v) => unchecked(h * 31 + Mathf.RoundToInt(v * 4f));

        /// <summary>Nakreslí okno přes cache. visual = obdélník okna v GUI souřadnicích (pro test myši), id = id okna (Window).</summary>
        void Cached(WinCache c, int id, Rect visual, int content, System.Action body)
        {
            var e = Event.current;
            if (!WindowCache || e.type != EventType.Repaint) { body(); return; }
            bool animating = winOpenAt.TryGetValue(id, out float t0) && Time.unscaledTime - t0 < WinAnim + 0.05f;
            bool opened = !winSeen.TryGetValue(id, out int last) || last < Time.frameCount - 1;
            bool live = opened || animating || drag != DragKind.None || draggingWindow >= 0 || HudEdit
                        || visual.Contains(e.mousePosition) || testEvents.Count > 0;
            if (live) { c.valid = false; body(); return; }
            int key = Hx(Hx(Hx(Hx(Hx(Hx(Hx(content, visual.x), visual.y), visual.width), visual.height), Screen.width * 10000 + Screen.height), UIStyle.Scale), (Loc.English ? 1 : 0) + 2 * (int)Time.unscaledTime);
            if (c.rt == null || !c.rt.IsCreated() || c.rt.width != Screen.width || c.rt.height != Screen.height)
            {
                if (c.rt != null) c.rt.Release();
                c.rt = new RenderTexture(Screen.width, Screen.height, 0, RenderTextureFormat.ARGB32) { name = "WindowCache" + id };
                c.valid = false;
            }
            if (!c.valid || c.key != key)
            {
                var prev = RenderTexture.active;
                RenderTexture.active = c.rt;
                GL.Clear(true, true, new Color(0, 0, 0, 0));
                try { body(); }
                finally { RenderTexture.active = prev; }
                c.key = key; c.valid = true;
                CacheDraws++;
            }
            else
            {
                CacheHits++;
                winSeen[id] = Time.frameCount;   // okno se nekreslilo, ale pořád je otevřené (jinak by se znovu „otevřelo“ a přeskočilo)
            }
            var m = GUI.matrix;
            GUI.matrix = Matrix4x4.identity;
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), c.rt, ScaleMode.StretchToFill, true);
            GUI.matrix = m;
        }

        static int ItemsKey(System.Collections.Generic.List<InvEntry> list)
        {
            int h = list.Count;
            foreach (var e in list)
            {
                if (e?.item == null) continue;
                h = Hx(Hx(Hx(Hx(Hx(h, e.slot), e.item.id != null ? e.item.id.GetHashCode() : 0), e.item.count), e.item.plus), (e.item.locked ? 1 : 0) + (Trade.Offered(e) ? 2 : 0) + e.item.bonuses.Count * 4 + (e.item.gems != null ? e.item.gems.Count * 64 : 0));
            }
            return h;
        }

        int InvKey()
        {
            var d = player.ch.data;
            int h = Hx(ItemsKey(d.inventory), invTab);
            foreach (var it in d.equipment) h = Hx(Hx(h, it?.id != null && it.Def != null ? it.id.GetHashCode() : 0), it != null ? it.plus + 100 * it.bonuses.Count : -1);
            h = Hx(h, (int)(d.yang % int.MaxValue));
            h = Hx(h, (shopNpc != null ? 1 : 0) + (SettingsUI.BetterArrow ? 2 : 0) + player.ch.inv.pages * 4 + d.job * 64 + d.level * 512);
            return h;
        }

        int CharKey()
        {
            var ch = player.ch; var d = ch.data; var s = ch.stats;
            int h = Hx(Hx(Hx(Hx(Hx(d.level, charTab), Mathf.RoundToInt(ch.hp)), Mathf.RoundToInt(ch.sp)), s.atkMin), s.atkMax);
            h = Hx(Hx(Hx(Hx(Hx(h, s.def), s.maxHP), s.maxSP), s.attackSpeed), s.moveSpeed);
            h = Hx(Hx(Hx(Hx(h, s.str), s.vit), s.dex), s.intel);
            h = Hx(Hx(h, d.statPoints), (int)(d.exp % int.MaxValue));
            return h;
        }

        int StoreKey() => Hx(Hx(ItemsKey(storeInv.Entries), storeTab), (int)(player.ch.data.yang % int.MaxValue));
    }
}
