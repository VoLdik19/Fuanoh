using System.Collections.Generic;
using UnityEngine;

namespace M2
{
    /// <summary>
    /// v0.25.0: mapa celé říše (tlačítko „Celá říše“ ve velké mapě M). Pergamen kreslený kódem (moře, pobřeží, hory, lesy, poušť,
    /// cesty, spojení Teleportérů, růžice), na něm kulaté výřezy všech lokací s názvem a levely. Ukazuje, kde hráč je a kam vede úkol;
    /// po najetí myší popis lokace, kliknutím se otevře její podrobná mapa.
    /// </summary>
    public partial class GameUI
    {
        bool realmView;
        int bigMapView = -1;          // podrobná mapa jiné lokace (−1 = ta, kde hráč stojí)
        public bool TestRealm { get => realmView; set { realmView = value; if (value) showBigMap = true; } }
        public int TestBigMapView { get => bigMapView; set => bigMapView = value; }
        public int TestRealmHover = -1;

        struct RealmSpot
        {
            public int map; public Vector2 pos; public float r; public string kind, levels, desc; public bool dungeon;
        }

        static RealmSpot[] spots;
        static RealmSpot[] Spots => spots ??= new[]
        {
            new RealmSpot { map = 0, pos = new Vector2(0.24f, 0.40f), r = 0.105f, kind = Loc.T("Vesnice"), levels = "Lv 1–25",
                desc = Loc.T("Výchozí vesnice. Na pláních vlci a kanci, v lesích medvědi, v horách tygři a Zlomená pečeť.") },
            new RealmSpot { map = 1, pos = new Vector2(0.53f, 0.22f), r = 0.095f, kind = Loc.T("Vesnice"), levels = "Lv 26–42",
                desc = Loc.T("Vesnice klanů v horách. Pláně Rudých tesáků, Kaňon Popelavé mlhy a výšiny Kostěného klanu.") },
            new RealmSpot { map = Dungeon.MapIndex, pos = new Vector2(0.385f, 0.215f), r = 0.048f, kind = Loc.T("Dungeon"), levels = "Lv 23–26", dungeon = true,
                desc = Loc.T("Podzemní krypta. Vchod hlídá strážce u brány Sodenu směrem do Reeky.") },
            new RealmSpot { map = WorldMap.ValleyIndex, pos = new Vector2(0.78f, 0.42f), r = 0.108f, kind = Loc.T("Lokace"), levels = "Lv 35–55",
                desc = Loc.T("Údolí orků s tábořišti a třemi Teleportéry. Na severu Zapečetěný chrám, na severovýchodě štola do dolů.") },
            new RealmSpot { map = Temple.MapIndex, pos = new Vector2(0.885f, 0.17f), r = 0.055f, kind = Loc.T("Dungeon"), levels = "Lv 50–60", dungeon = true,
                desc = Loc.T("Tři patra s pastmi a pákami. Na konci čeká Kharzul.") },
            new RealmSpot { map = Mine.MapIndex, pos = new Vector2(0.925f, 0.63f), r = 0.05f, kind = Loc.T("Dungeon pro partu"), levels = "Lv 35+", dungeon = true,
                desc = Loc.T("Doly Černé rudy: výprava na čas. Čím rychleji padne Hrudar, tím lepší truhla.") },
            new RealmSpot { map = Kaleth.MapIndex, pos = new Vector2(0.50f, 0.69f), r = 0.098f, kind = Loc.T("Přístavní město"), levels = "Lv 40+",
                desc = Loc.T("Bez monster: rybaření, hornictví, PvP aréna a světový boss Sahrun, písečný kolos.") },
            new RealmSpot { map = Forest.MapIndex, pos = new Vector2(0.235f, 0.74f), r = 0.108f, kind = Loc.T("Lokace"), levels = "Lv 60–75",
                desc = Loc.T("Prastarý les, kde stromy jen spí. Svítící houby, duchové v mlze a uprostřed Strom duší.") },
            new RealmSpot { map = SoulTree.MapIndex, pos = new Vector2(0.075f, 0.62f), r = 0.052f, kind = Loc.T("Dungeon"), levels = "Lv 70–75", dungeon = true,
                desc = Loc.T("Cesta po větvích obřího stromu až na vrchol koruny k Eldrunovi, strážci lesa.") },
        };

        // cesty pěšky (portály a brány) a spojení Teleportérů
        static readonly (int a, int b)[] RealmRoads = { (0, 1), (1, Dungeon.MapIndex), (1, WorldMap.ValleyIndex), (WorldMap.ValleyIndex, Temple.MapIndex), (WorldMap.ValleyIndex, Mine.MapIndex), (Forest.MapIndex, SoulTree.MapIndex) };
        static readonly (int a, int b)[] RealmTele = { (0, Kaleth.MapIndex), (WorldMap.ValleyIndex, Kaleth.MapIndex), (0, WorldMap.ValleyIndex), (0, Forest.MapIndex), (Kaleth.MapIndex, Forest.MapIndex) };

        static Texture2D realmTex, ringTex, ringDarkTex;
        static readonly Dictionary<int, Texture2D> discTex = new Dictionary<int, Texture2D>();

        static int SpotIndex(int map) { var s = Spots; for (int i = 0; i < s.Length; i++) if (s[i].map == map) return i; return -1; }

        void DrawRealm(Rect r)
        {
            if (realmTex == null) realmTex = BuildRealmTexture(1024);
            if (ringTex == null) { ringTex = BuildRing(new Color(0.85f, 0.68f, 0.32f), new Color(0.32f, 0.2f, 0.08f)); ringDarkTex = BuildRing(new Color(0.62f, 0.22f, 0.18f), new Color(0.2f, 0.06f, 0.05f)); }
            bool repaint = Event.current.type == EventType.Repaint;
            GUI.DrawTexture(r, realmTex);
            UIStyle.DrawBorder(new Rect(r.x - 1, r.y - 1, r.width + 2, r.height + 2), new Color(0.1f, 0.07f, 0.04f));
            UIStyle.DrawBorder(r, UIStyle.goldDim);
            Vector2 P(Vector2 n) => new Vector2(r.x + n.x * r.width, r.y + n.y * r.height);
            var here = WorldMap.At(player.transform.position);
            int navMap = nav.valid ? (WorldMap.At(nav.pos)?.index ?? -1) : -1;
            Vector2 mouse = Event.current.mousePosition;
            int hover = TestRealmHover;
            var all = Spots;
            // titulek v kartuši
            var cart = new Rect(r.x + 14, r.y + 12, 210, 46);
            UIStyle.Fill(cart, new Color(0.25f, 0.16f, 0.07f, 0.82f));
            UIStyle.DrawBorder(cart, new Color(0.85f, 0.68f, 0.32f));
            UIStyle.Shadow(new Rect(cart.x, cart.y + 3, cart.width, 24), "<size=19><b>" + Loc.T("Říše Fuanoh") + "</b></size>", UIStyle.labelCenter, new Color(1f, 0.88f, 0.55f));
            UIStyle.Shadow(new Rect(cart.x, cart.y + 26, cart.width, 16), Loc.T("mapa známých zemí"), UIStyle.labelSmallCenter, new Color(0.9f, 0.8f, 0.6f));

            for (int i = 0; i < all.Length; i++)
            {
                var s = all[i];
                if (s.map >= WorldMap.All.Count) continue;
                var c = P(s.pos); float rad = s.r * r.width;
                var dr = new Rect(c.x - rad, c.y - rad, rad * 2, rad * 2);
                bool over = (mouse - c).magnitude < rad + 4;
                if (over) hover = i;
                if (repaint)
                {
                    // stín, výřez mapy, prstenec
                    GUI.color = new Color(0, 0, 0, 0.35f);
                    GUI.DrawTexture(new Rect(dr.x + 3, dr.y + 5, dr.width, dr.height), Disc(-1));
                    GUI.color = Color.white;
                    GUI.DrawTexture(dr, Disc(s.map));
                    var ring = new Rect(dr.x - rad * 0.12f, dr.y - rad * 0.12f, dr.width * 1.12f, dr.height * 1.12f);
                    if (over) { GUI.color = new Color(1f, 1f, 0.8f); ring = new Rect(ring.x - 3, ring.y - 3, ring.width + 6, ring.height + 6); }
                    GUI.DrawTexture(ring, s.dungeon ? ringDarkTex : ringTex);
                    GUI.color = Color.white;
                }
                // název a levely na pásce pod výřezem
                float lw = Mathf.Max(UIStyle.label.CalcSize(new GUIContent(MapTitle(s.map))).x, UIStyle.labelSmall.CalcSize(new GUIContent(s.levels + " · " + s.kind)).x) + 24;
                var band = new Rect(Mathf.Clamp(c.x - lw / 2, r.x + 4, r.xMax - lw - 4), c.y + rad * 1.02f, lw, s.dungeon ? 30 : 34);
                UIStyle.Fill(band, new Color(0.22f, 0.14f, 0.06f, 0.85f));
                UIStyle.Fill(new Rect(band.x, band.y, band.width, 1.5f), new Color(0.85f, 0.68f, 0.32f));
                UIStyle.Fill(new Rect(band.x, band.yMax - 1.5f, band.width, 1.5f), new Color(0.85f, 0.68f, 0.32f));
                UIStyle.Shadow(new Rect(band.x, band.y + 1, band.width, 18), "<b>" + MapTitle(s.map) + "</b>", s.dungeon ? UIStyle.labelSmallCenter : UIStyle.labelCenter, new Color(1f, 0.9f, 0.65f));
                UIStyle.Shadow(new Rect(band.x, band.yMax - (s.dungeon ? 15 : 16), band.width, 14), s.levels + " · " + s.kind, UIStyle.labelSmallCenter, s.dungeon ? new Color(1f, 0.62f, 0.55f) : new Color(0.8f, 0.92f, 0.7f));
                // cíl úkolu
                if (navMap == s.map)
                {
                    var q = new Vector2(c.x + rad * 0.72f, c.y - rad * 0.72f);
                    NavDiamond(q, 8f);
                    UIStyle.Outline(new Rect(q.x - 60, q.y - 26, 120, 16), Loc.T("cíl úkolu"), UIStyle.labelSmallCenter, new Color(1f, 0.85f, 0.35f), 1f);
                }
                // hráč: šipka na místě, kde ve výřezu stojí
                if (here != null && here.index == s.map)
                {
                    var lp = player.transform.position - here.origin;
                    var pp = new Vector2(c.x + lp.x / here.MapSize * 2f * rad * 0.95f, c.y - lp.z / here.MapSize * 2f * rad * 0.95f);
                    if ((pp - c).magnitude > rad * 0.9f) pp = c + (pp - c).normalized * rad * 0.9f;
                    PlayerArrow(pp, 18f, player.transform.eulerAngles.y);
                    float pulse = Mathf.Repeat(Time.unscaledTime, 1.4f) / 1.4f;
                    if (repaint) { GUI.color = new Color(0.55f, 1f, 0.45f, 1f - pulse); GUI.DrawTexture(new Rect(pp.x - 10 - pulse * 14, pp.y - 10 - pulse * 14, 20 + pulse * 28, 20 + pulse * 28), RingTexThin); GUI.color = Color.white; }
                    UIStyle.Outline(new Rect(c.x - 60, c.y - rad - 22, 120, 18), "<b>" + Loc.T("Jsi zde") + "</b>", UIStyle.labelSmallCenter, new Color(0.6f, 1f, 0.5f), 1f);
                }
                // ostatní hráči ve hře
                if (repaint)
                    foreach (var a in World.I.avatars)
                    {
                        if (a == null || a == player) continue;
                        var am = WorldMap.At(a.transform.position);
                        if (am == null || am.index != s.map) continue;
                        var lp = a.transform.position - am.origin;
                        var ap = new Vector2(c.x + lp.x / am.MapSize * 2f * rad * 0.95f, c.y - lp.z / am.MapSize * 2f * rad * 0.95f);
                        UIStyle.Fill(new Rect(ap.x - 3, ap.y - 3, 6, 6), new Color(0, 0, 0, 0.7f));
                        UIStyle.Fill(new Rect(ap.x - 2, ap.y - 2, 4, 4), new Color(0.3f, 0.9f, 0.35f));
                    }
            }

            // popis lokace pod myší
            if (hover >= 0)
            {
                var s = all[hover];
                var m = WorldMap.All[s.map];
                var sb = new System.Text.StringBuilder();
                sb.Append("<size=15><b>" + MapTitle(s.map) + "</b></size>\n<color=#e8c070>" + s.kind + " · " + s.levels + "</color>\n" + s.desc);
                if (m.zones != null && m.zones.Length > 0 && !s.dungeon)
                {
                    sb.Append("\n\n<color=#c8b48a>" + Loc.T("Oblasti:") + "</color> ");
                    var seen = new HashSet<string>();
                    foreach (var z in m.zones) if (z != null && seen.Add(z.name)) sb.Append((seen.Count > 1 ? ", " : "") + z.name);
                }
                if (m.bossLairs != null && m.bossLairs.Length > 0) sb.Append("\n<color=#ff9a8a>" + Loc.T("Doupata bossů: ") + m.bossLairs.Length + "</color>");
                if (s.map == Kaleth.MapIndex) sb.Append("\n<color=#9ad0ff>" + Loc.T("Cesta: Teleportér (od Lv 40)") + "</color>");
                if (s.map == Forest.MapIndex) sb.Append("\n<color=#9ad0ff>" + Loc.T("Cesta: Teleportér (od Lv 60)") + "</color>");
                sb.Append("\n\n<color=#9be68c>" + Loc.T("Klikni pro podrobnou mapu") + "</color>");
                var content = new GUIContent(sb.ToString());
                float tw = 290, th = UIStyle.label.CalcHeight(content, tw - 20) + 18;
                var c = P(s.pos);
                var tr = new Rect(c.x + s.r * r.width + 14, c.y - th / 2, tw, th);
                if (tr.xMax > r.xMax - 6) tr.x = c.x - s.r * r.width - 14 - tw;
                tr.y = Mathf.Clamp(tr.y, r.y + 6, r.yMax - th - 6);
                UIStyle.DropShadow(tr);
                UIStyle.Fill(tr, new Color(0.12f, 0.08f, 0.05f, 0.95f));
                UIStyle.DrawBorder(tr, new Color(0.85f, 0.68f, 0.32f));
                GUI.Label(new Rect(tr.x + 10, tr.y + 9, tw - 20, th - 12), content, UIStyle.label);
                var ev = Event.current;
                if (ev.type == EventType.MouseDown && ev.button == 0 && TestRealmHover < 0)
                {
                    bigMapView = here != null && here.index == s.map ? -1 : s.map;
                    realmView = false;
                    Sfx.Play(SfxId.UiClick, 0.5f);
                    ev.Use();
                }
            }
        }

        static string MapTitle(int idx)
        {
            if (idx == Dungeon.MapIndex) return Loc.T("Podzemí Nevreth");
            if (idx == Mine.MapIndex) return Loc.T("Doly Černé rudy");
            if (idx == Temple.MapIndex) return Loc.T("Zapečetěný chrám");
            if (idx == WorldMap.ValleyIndex) return Loc.T("Údolí Puertono");
            return idx < WorldMap.All.Count ? WorldMap.All[idx].mapName : "?";
        }

        // ------------------------------------------------------------------ textury
        static Texture2D ringThin;
        static Texture2D RingTexThin => ringThin != null ? ringThin : (ringThin = BuildRing(Color.white, Color.white, 0.86f));

        /// <summary>Kulatý výřez mapy s měkkým okrajem a lehce do sépiova (map −1 = černý kruh na stín).</summary>
        static Texture2D Disc(int map)
        {
            if (discTex.TryGetValue(map, out var t) && t != null) return t;
            const int N = 160;
            t = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            var src = map >= 0 ? WorldMap.All[map].RealmThumb() : null;
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float u = (x + 0.5f) / N, v = (y + 0.5f) / N;
                    float d = new Vector2(u - 0.5f, v - 0.5f).magnitude * 2f;
                    float a = Mathf.Clamp01((1f - d) * N * 0.5f);
                    Color c = Color.black;
                    if (src != null)
                    {
                        // dungeony jsou malé – výřez ze středu, ať je vidět půdorys
                        var sc = src.GetPixelBilinear(0.5f + (u - 0.5f), 0.5f + (v - 0.5f));
                        float lum = sc.r * 0.3f + sc.g * 0.59f + sc.b * 0.11f;
                        c = Color.Lerp(sc, new Color(lum * 1.08f, lum * 0.95f, lum * 0.72f), 0.25f);
                        c *= 1f - 0.35f * d * d;   // tmavší k okraji
                        c.a = 1f;
                    }
                    px[y * N + x] = new Color(c.r, c.g, c.b, a * (map >= 0 ? 1f : 1f));
                }
            t.SetPixels32(px); t.Apply();
            discTex[map] = t;
            return t;
        }

        /// <summary>Zlatý prstenec s tmavým lemem (vnitřek průhledný).</summary>
        static Texture2D BuildRing(Color gold, Color edge, float inner = 0.88f)
        {
            const int N = 192;
            var t = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float d = new Vector2((x + 0.5f) / N - 0.5f, (y + 0.5f) / N - 0.5f).magnitude * 2f;
                    float a = Mathf.Clamp01((1f - d) * N * 0.5f) * Mathf.Clamp01((d - inner) * N * 0.5f);
                    float k = Mathf.InverseLerp(inner, 1f, d);
                    var c = Color.Lerp(gold, edge, Mathf.Abs(k - 0.45f) * 1.6f);
                    c *= 0.85f + 0.3f * Mathf.Sin(Mathf.Atan2(y - N / 2f, x - N / 2f) * 1f + 0.8f) * 0.5f + 0.15f;   // odlesk
                    px[y * N + x] = new Color(c.r, c.g, c.b, a);
                }
            t.SetPixels32(px); t.Apply();
            return t;
        }

        static float Fbm(float x, float y, int o = 4)
        {
            float s = 0, a = 0.5f, f = 1;
            for (int i = 0; i < o; i++) { s += Mathf.PerlinNoise(x * f + 17.3f * i, y * f - 9.1f * i) * a; a *= 0.5f; f *= 2.03f; }
            return s;
        }

        /// <summary>Pobřeží: pod touto výškou (v = 0 nahoře) je moře.</summary>
        static float CoastV(float u) => 0.80f + 0.035f * Mathf.Sin(u * 9.5f + 0.6f) + 0.02f * Mathf.Sin(u * 23f) + (u > 0.38f && u < 0.62f ? -0.025f * Mathf.Sin((u - 0.38f) / 0.24f * Mathf.PI) : 0f);

        /// <summary>Pergamen s krajinou: moře a vlnky, poušť u Kalethu, hory na severu a východě, lesy kolem Reeky, cesty, spojení Teleportérů a růžice.</summary>
        static Texture2D BuildRealmTexture(int N)
        {
            var px = new Color[N * N];
            Color paper = new Color(0.87f, 0.79f, 0.6f), ink = new Color(0.33f, 0.22f, 0.12f);
            Color sea = new Color(0.42f, 0.6f, 0.62f), seaDeep = new Color(0.28f, 0.44f, 0.5f), sand = new Color(0.9f, 0.78f, 0.52f), grass = new Color(0.72f, 0.74f, 0.5f);
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float u = (x + 0.5f) / N, v = 1f - (y + 0.5f) / N;   // v = 0 nahoře
                    float n = Fbm(u * 6f, v * 6f), n2 = Fbm(u * 22f + 3f, v * 22f, 3);
                    Color c = Color.Lerp(paper * 0.93f, paper * 1.04f, n);
                    // zelenější země na západě (Reeka), písek na jihu kolem Kalethu
                    c = Color.Lerp(c, Color.Lerp(c, grass, 0.45f), Mathf.Clamp01(1f - new Vector2((u - 0.25f) * 1.3f, v - 0.42f).magnitude * 3.2f) * (0.6f + n2 * 0.4f));
                    float desert = Mathf.Clamp01(1f - new Vector2((u - 0.5f) * 0.9f, (v - 0.68f) * 1.4f).magnitude * 4.2f);
                    c = Color.Lerp(c, sand, desert * 0.55f);
                    float coast = CoastV(u);
                    if (v > coast)
                    {
                        float depth = Mathf.Clamp01((v - coast) * 7f);
                        c = Color.Lerp(sea, seaDeep, depth) * (0.95f + n2 * 0.1f);
                        // vlnky: krátké oblouky
                        float wy = (v - coast) * 70f + Mathf.Sin(u * 40f) * 0.6f;
                        float wx = Mathf.Repeat(u * 18f + Mathf.Floor(wy) * 0.37f, 1f);
                        if (Mathf.Abs(Mathf.Repeat(wy, 1f) - 0.5f) < 0.07f && wx < 0.35f && depth > 0.15f) c = Color.Lerp(c, new Color(0.85f, 0.92f, 0.9f), 0.35f);
                    }
                    // tmavší lem pobřeží (obě strany)
                    float cd = Mathf.Abs(v - coast);
                    if (cd < 0.004f) c = Color.Lerp(c, ink, 0.8f);
                    else if (v > coast && cd < 0.02f) c = Color.Lerp(c, new Color(0.62f, 0.78f, 0.75f), 0.5f * (1f - cd / 0.02f));
                    // skvrny a stáří papíru, tmavé okraje
                    float stain = Mathf.Clamp01((Fbm(u * 3f + 40f, v * 3f + 11f) - 0.58f) * 4f);
                    c = Color.Lerp(c, c * new Color(0.82f, 0.72f, 0.55f), stain * 0.5f);
                    float e = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v));
                    c *= Mathf.Lerp(0.55f, 1f, Mathf.SmoothStep(0f, 1f, e / 0.09f + (n - 0.5f) * 0.6f));
                    c.a = 1f;
                    px[y * N + x] = c;
                }

            void Put(float u, float v, Color c, float a)
            {
                int x = (int)(u * N), y = (int)((1f - v) * N);
                if (x < 0 || y < 0 || x >= N || y >= N) return;
                px[y * N + x] = Color.Lerp(px[y * N + x], c, a);
            }
            void Disk(float u, float v, float rad, Color c, float a)
            {
                int rr = Mathf.CeilToInt(rad * N);
                for (int dy = -rr; dy <= rr; dy++)
                    for (int dx = -rr; dx <= rr; dx++)
                    {
                        float d = Mathf.Sqrt(dx * dx + dy * dy) / N;
                        if (d <= rad) Put(u + dx / (float)N, v + dy / (float)N, c, a * Mathf.Clamp01((rad - d) * N));
                    }
            }
            void Line(Vector2 a0, Vector2 b0, float w, Color c, float alpha, float dash, float gap)
            {
                float len = (b0 - a0).magnitude;
                int steps = Mathf.CeilToInt(len * N * 1.5f);
                for (int i = 0; i <= steps; i++)
                {
                    float t = i / (float)steps, s = t * len;
                    if (dash > 0 && Mathf.Repeat(s, dash + gap) > dash) continue;
                    var p = Vector2.Lerp(a0, b0, t);
                    // mírně zvlněná cesta
                    var perp = new Vector2(-(b0 - a0).y, (b0 - a0).x).normalized;
                    p += perp * Mathf.Sin(t * Mathf.PI * 2f) * 0.012f * Mathf.Sin(t * Mathf.PI);
                    Disk(p.x, p.y, w, c, alpha);
                }
            }
            // hory: trojúhelníky se stínovanou pravou stranou
            void Mountain(float u, float v, float s)
            {
                int h = Mathf.CeilToInt(s * N), half = Mathf.CeilToInt(s * N * 0.8f);
                for (int dy = 0; dy <= h; dy++)
                {
                    float k = dy / (float)h; int w = Mathf.RoundToInt(half * k);
                    for (int dx = -w; dx <= w; dx++)
                    {
                        Color c = dx > 0 ? new Color(0.5f, 0.42f, 0.32f) : new Color(0.72f, 0.64f, 0.5f);
                        if (dy < h * 0.25f) c = Color.Lerp(c, new Color(0.95f, 0.93f, 0.9f), 0.7f);   // sníh na vrcholu
                        if (Mathf.Abs(dx) >= w - 1 || dy == h) c = new Color(0.3f, 0.21f, 0.12f);
                        Put(u + dx / (float)N, v - s + dy / (float)N, c, 0.9f);
                    }
                }
            }
            void Tree(float u, float v, float s)
            {
                Disk(u, v + s * 0.9f, s * 0.25f, new Color(0.35f, 0.24f, 0.12f), 0.9f);
                Disk(u, v, s, new Color(0.27f, 0.36f, 0.18f), 0.95f);
                Disk(u - s * 0.25f, v - s * 0.25f, s * 0.45f, new Color(0.42f, 0.52f, 0.26f), 0.9f);
            }
            void Palm(float u, float v, float s)
            {
                Line(new Vector2(u, v), new Vector2(u + s * 0.3f, v - s * 1.6f), 0.0016f, new Color(0.45f, 0.3f, 0.15f), 0.95f, 0, 0);
                for (int i = 0; i < 5; i++) { float a = -2.6f + i * 0.55f; Line(new Vector2(u + s * 0.3f, v - s * 1.6f), new Vector2(u + s * 0.3f + Mathf.Cos(a) * s, v - s * 1.6f - Mathf.Sin(a) * s * 0.6f), 0.0015f, new Color(0.3f, 0.45f, 0.2f), 0.95f, 0, 0); }
            }
            var rng = new System.Random(7);
            float R01() => (float)rng.NextDouble();
            bool FreeOf(float u, float v, float pad)
            {
                foreach (var s in Spots) if ((new Vector2(u, v) - s.pos).magnitude < s.r + pad) return false;
                return true;
            }
            // hory na severu (pás) a na východě kolem chrámu, řada odzadu dopředu kvůli překryvu
            var mts = new List<Vector3>();
            for (int i = 0; i < 70; i++) { float u = 0.04f + R01() * 0.92f, v = 0.05f + R01() * 0.08f + (u > 0.65f ? R01() * 0.12f : 0f); mts.Add(new Vector3(u, v, 0.025f + R01() * 0.02f)); }
            for (int i = 0; i < 30; i++) { float u = 0.9f + R01() * 0.08f, v = 0.22f + R01() * 0.5f; mts.Add(new Vector3(u, v, 0.02f + R01() * 0.018f)); }
            for (int i = 0; i < 14; i++) { float u = 0.6f + R01() * 0.12f, v = 0.14f + R01() * 0.12f; mts.Add(new Vector3(u, v, 0.018f + R01() * 0.012f)); }   // Tygří / sodenské hory
            mts.Sort((a, b) => a.y.CompareTo(b.y));
            foreach (var m in mts) if (FreeOf(m.x, m.y - m.z * 0.5f, 0.03f)) Mountain(m.x, m.y + m.z, m.z);
            // lesy kolem Reeky a mezi vesnicemi
            for (int i = 0; i < 160; i++)
            {
                float u = 0.05f + R01() * 0.42f, v = 0.2f + R01() * 0.42f;
                if (Fbm(u * 8f, v * 8f) < 0.48f || !FreeOf(u, v, 0.03f)) continue;
                Tree(u, v, 0.006f + R01() * 0.004f);
            }
            // palmy u Kalethu
            for (int i = 0; i < 26; i++) { float u = 0.33f + R01() * 0.34f, v = CoastV(u) - 0.02f - R01() * 0.06f; if (FreeOf(u, v, 0.02f)) Palm(u, v, 0.014f); }
            // cesty (hnědé čárkované) a spojení Teleportérů (modré tečky)
            Vector2 SP(int map) { var s = Spots[SpotIndex(map)]; return s.pos; }
            foreach (var (a, b) in RealmRoads) Line(SP(a), SP(b), 0.0028f, new Color(0.45f, 0.3f, 0.15f), 0.85f, 0.018f, 0.01f);
            foreach (var (a, b) in RealmTele) Line(SP(a), SP(b), 0.0024f, new Color(0.25f, 0.55f, 0.85f), 0.8f, 0.004f, 0.012f);
            // loďky na moři
            foreach (var (u, v) in new[] { (0.3f, 0.9f), (0.66f, 0.88f), (0.8f, 0.93f) })
            {
                Line(new Vector2(u - 0.016f, v), new Vector2(u + 0.016f, v), 0.003f, new Color(0.38f, 0.24f, 0.12f), 0.95f, 0, 0);
                for (int k = 0; k < 10; k++) Line(new Vector2(u, v - 0.004f), new Vector2(u + 0.012f - k * 0.001f, v - 0.034f + k * 0.0025f), 0.0012f, new Color(0.95f, 0.92f, 0.85f), 0.95f, 0, 0);
            }
            // větrná růžice na moři vlevo dole
            {
                float cu = 0.1f, cv = 0.885f, R = 0.06f;
                for (int k = 0; k < 8; k++)
                {
                    float a = k * Mathf.PI / 4f, len = k % 2 == 0 ? R : R * 0.55f;
                    var tip = new Vector2(cu + Mathf.Sin(a) * len, cv - Mathf.Cos(a) * len);
                    for (int s2 = 0; s2 < 6; s2++)
                    {
                        float w = (1f - s2 / 6f) * 0.006f;
                        Line(new Vector2(cu, cv), tip, w * 0.4f + 0.0008f, k % 2 == 0 ? new Color(0.35f, 0.22f, 0.1f) : new Color(0.7f, 0.55f, 0.3f), 0.9f, 0, 0);
                    }
                }
                Disk(cu, cv, 0.008f, new Color(0.85f, 0.68f, 0.32f), 1f);
                Line(new Vector2(cu - R * 1.15f, cv), new Vector2(cu + R * 1.15f, cv), 0.0008f, ink, 0.6f, 0.004f, 0.004f);
                Line(new Vector2(cu, cv - R * 1.15f), new Vector2(cu, cv + R * 1.15f), 0.0008f, ink, 0.6f, 0.004f, 0.004f);
            }
            // dvojitý rámeček
            for (int i = 0; i < N; i++)
                foreach (int o in new[] { 12, 17 })
                {
                    px[o * N + i] = Color.Lerp(px[o * N + i], ink, 0.75f); px[(N - 1 - o) * N + i] = Color.Lerp(px[(N - 1 - o) * N + i], ink, 0.75f);
                    px[i * N + o] = Color.Lerp(px[i * N + o], ink, 0.75f); px[i * N + N - 1 - o] = Color.Lerp(px[i * N + N - 1 - o], ink, 0.75f);
                }
            var t = new Texture2D(N, N, TextureFormat.RGB24, true) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave, filterMode = FilterMode.Trilinear, anisoLevel = 2 };
            t.SetPixels(px); t.Apply();
            return t;
        }
    }
}
