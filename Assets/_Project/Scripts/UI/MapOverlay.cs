using System.Collections.Generic;
using UnityEngine;

namespace M2
{
    /// <summary>
    /// v0.12.4: textura minimapy a velké mapy se vším, co na mapě stojí (budovy, zdi, palisády, stromy, kameny,
    /// ohraničení doupat, pečeť…). Vzniká jednou za mapu z koliderů statických objektů nad terénní minimapou.
    /// Bez textů – doupata a pečeť mají jen ikonky (viz Icon*).
    /// </summary>
    public static class MapOverlay
    {
        const int Res = 1024;
        static readonly Dictionary<WorldMap, Texture2D> cache = new Dictionary<WorldMap, Texture2D>();
        public static float LastBuildMs;

        public static Texture2D Get(WorldMap map)
        {
            if (map == null || map.minimapTex == null) return null;
            if (cache.TryGetValue(map, out var t) && t != null) return t;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            t = Build(map);
            LastBuildMs = sw.ElapsedMilliseconds;
            cache[map] = t;
            return t;
        }

        public static void Clear()
        {
            foreach (var t in cache.Values) if (t != null) Object.Destroy(t);
            cache.Clear();
        }

        enum Kind { Skip, Building, Wall, Tree, Rock, Prop }

        static Texture2D Build(WorldMap map)
        {
            var px = new Color32[Res * Res];
            // terén: bilineárně zvětšená minimapa, lehce ztlumená a teplejší, aby objekty vynikly
            var src = map.minimapTex;
            for (int y = 0; y < Res; y++)
            {
                float v = (y + 0.5f) / Res;
                for (int x = 0; x < Res; x++)
                {
                    var c = src.GetPixelBilinear((x + 0.5f) / Res, v);
                    c = new Color(c.r * 0.92f + 0.03f, c.g * 0.9f + 0.025f, c.b * 0.82f + 0.02f);
                    px[y * Res + x] = c;
                }
            }
            float k = Res / map.MapSize;
            Vector2 ToPx(Vector3 w) => new Vector2((w.x - map.origin.x + map.half) * k, (w.z - map.origin.z + map.half) * k);

            var cols = Object.FindObjectsByType<Collider>(FindObjectsInactive.Include);
            // nejdřív stromy a kameny (pod), pak zdi a budovy (nad)
            var later = new List<(Collider, Kind)>();
            foreach (var c in cols)
            {
                if (c == null || c.isTrigger || c is CharacterController || c is TerrainCollider) continue;
                if (c is MeshCollider && c.gameObject.name.StartsWith("Terrain")) continue;
                if (c.GetComponentInParent<Monster>(true) != null || c.GetComponentInParent<Avatar>(true) != null || c.GetComponentInParent<Npc>(true) != null
                    || c.GetComponentInParent<GroundItem>(true) != null || c.GetComponentInParent<Portal>(true) != null) continue;
                if (WorldMap.At(c.transform.position) != map) continue;
                var kind = Classify(c);
                if (kind == Kind.Skip) continue;
                if (kind == Kind.Tree || kind == Kind.Rock) Draw(px, c, kind, ToPx, k);
                else later.Add((c, kind));
            }
            foreach (var (c, kind) in later) Draw(px, c, kind, ToPx, k);

            var tex = new Texture2D(Res, Res, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 2, hideFlags = HideFlags.DontSave };
            tex.SetPixels32(px);
            tex.Apply(true, true);
            return tex;
        }

        static string OwnerName(Collider c)
        {
            var t = c.transform;
            if (t.name == "col" && t.parent != null) t = t.parent;
            return t.name.ToLowerInvariant();
        }

        static Kind Classify(Collider c)
        {
            string n = OwnerName(c);
            if (n.Contains("tree") || n.Contains("pine") || n.Contains("bush") || n.Contains("conifer") || n.Contains("birch") || n.Contains("oak")) return Kind.Tree;
            if (n.Contains("rock") || n.Contains("boulder") || n.Contains("menhir") || n.Contains("stone")) return Kind.Rock;
            if (n.Contains("house") || n.Contains("tower") || n.Contains("hut") || n.Contains("tent") || n.Contains("temple") || n.Contains("shrine")) return Kind.Building;
            if (n.Contains("wall") || n.Contains("gate") || n.Contains("palisade") || n.Contains("fence") || n.Contains("rail")) return Kind.Wall;
            var b = c.bounds;
            if (b.size.x > 60f || b.size.z > 60f) return Kind.Skip;   // obří neviditelné hranice
            if (c is BoxCollider && b.size.y > 2.2f && (b.size.x > 3f || b.size.z > 3f)) return Kind.Building;
            return Kind.Prop;
        }

        static Color32 ColorOf(Collider c, Kind kind)
        {
            switch (kind)
            {
                case Kind.Tree: return new Color32(38, 70, 30, 255);
                case Kind.Rock: return new Color32(112, 108, 102, 255);
                case Kind.Building: return new Color32(150, 92, 58, 255);
                case Kind.Wall: return new Color32(96, 72, 50, 255);
            }
            var r = c.GetComponent<Renderer>();
            if (r != null && r.sharedMaterial != null && r.sharedMaterial.HasProperty("_BaseColor"))
            {
                var col = r.sharedMaterial.GetColor("_BaseColor");
                return new Color(col.r * 0.85f, col.g * 0.85f, col.b * 0.85f, 1f);
            }
            return new Color32(120, 100, 80, 255);
        }

        static void Draw(Color32[] px, Collider c, Kind kind, System.Func<Vector3, Vector2> toPx, float k)
        {
            Color32 fill = ColorOf(c, kind);
            Color32 edge = new Color32((byte)(fill.r * 0.45f), (byte)(fill.g * 0.45f), (byte)(fill.b * 0.45f), 255);
            var t = c.transform;
            if (c is BoxCollider bc)
            {
                Vector3 ctr = t.TransformPoint(bc.center);
                Vector3 ax = t.TransformVector(new Vector3(bc.size.x * 0.5f, 0, 0));
                Vector3 az = t.TransformVector(new Vector3(0, 0, bc.size.z * 0.5f));
                Vector2 p = toPx(ctr);
                Vector2 a = new Vector2(ax.x, ax.z) * k, b = new Vector2(az.x, az.z) * k;
                // zdi a tenké věci aspoň 1,5 px, ať nezmizí
                float la = a.magnitude, lb = b.magnitude;
                if (la < 0.8f && la > 0.0001f) a *= 0.8f / la;
                if (lb < 0.8f && lb > 0.0001f) b *= 0.8f / lb;
                bool outline = kind == Kind.Building && la > 1.5f && lb > 1.5f;
                Quad(px, p, a, b, outline ? edge : fill, 0f);
                if (outline) Quad(px, p, a, b, fill, 1f);
                else if (kind == Kind.Building || kind == Kind.Wall) { }
            }
            else if (c is CapsuleCollider || c is SphereCollider)
            {
                float r; Vector3 ctr;
                if (c is CapsuleCollider cc) { r = cc.radius; ctr = t.TransformPoint(cc.center); }
                else { var sc = (SphereCollider)c; r = sc.radius; ctr = t.TransformPoint(sc.center); }
                var ls = t.lossyScale;
                r *= Mathf.Max(Mathf.Abs(ls.x), Mathf.Abs(ls.z));
                if (kind == Kind.Tree) r = Mathf.Max(r * 4.2f, 1.6f);   // kmen → koruna
                float rp = Mathf.Max(r * k, 0.9f);
                Vector2 p = toPx(ctr);
                Disc(px, p, rp, edge);
                if (rp > 1.6f) Disc(px, p, rp - 1f, kind == Kind.Tree ? Shade(fill, p) : fill);
            }
            else
            {
                var b = c.bounds;
                Vector2 p = toPx(b.center);
                Quad(px, p, new Vector2(b.extents.x * k, 0), new Vector2(0, b.extents.z * k), fill, 0f);
            }
        }

        static Color32 Shade(Color32 c, Vector2 p)
        {
            float f = 0.85f + Mathf.PerlinNoise(p.x * 0.31f, p.y * 0.31f) * 0.35f;
            return new Color32((byte)Mathf.Min(255, c.r * f), (byte)Mathf.Min(255, c.g * f), (byte)Mathf.Min(255, c.b * f), 255);
        }

        static void Disc(Color32[] px, Vector2 p, float r, Color32 c)
        {
            int x0 = Mathf.Max(0, Mathf.FloorToInt(p.x - r)), x1 = Mathf.Min(Res - 1, Mathf.CeilToInt(p.x + r));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(p.y - r)), y1 = Mathf.Min(Res - 1, Mathf.CeilToInt(p.y + r));
            float r2 = r * r;
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float dx = x + 0.5f - p.x, dy = y + 0.5f - p.y;
                    if (dx * dx + dy * dy <= r2) px[y * Res + x] = c;
                }
        }

        /// <summary>Vyplní kosodélník střed p, poloosy a, b (zmenšený o inset pixelů).</summary>
        static void Quad(Color32[] px, Vector2 p, Vector2 a, Vector2 b, Color32 c, float inset)
        {
            float la = a.magnitude, lb = b.magnitude;
            if (la < 0.0001f || lb < 0.0001f) return;
            Vector2 ua = a / la, ub = b / lb;
            float ha = la - inset, hb = lb - inset;
            if (ha <= 0f || hb <= 0f) return;
            float ex = Mathf.Abs(a.x) + Mathf.Abs(b.x), ey = Mathf.Abs(a.y) + Mathf.Abs(b.y);
            int x0 = Mathf.Max(0, Mathf.FloorToInt(p.x - ex)), x1 = Mathf.Min(Res - 1, Mathf.CeilToInt(p.x + ex));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(p.y - ey)), y1 = Mathf.Min(Res - 1, Mathf.CeilToInt(p.y + ey));
            // osy nemusí být kolmé (zkosení) – souřadnice v bázi a, b
            float det = ua.x * ub.y - ua.y * ub.x;
            if (Mathf.Abs(det) < 0.05f) return;
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float dx = x + 0.5f - p.x, dy = y + 0.5f - p.y;
                    float s = (dx * ub.y - dy * ub.x) / det, tt = (ua.x * dy - ua.y * dx) / det;
                    if (Mathf.Abs(s) <= ha + 0.35f && Mathf.Abs(tt) <= hb + 0.35f) px[y * Res + x] = c;
                }
        }

        // ---------- ikonky (bez textu) ----------
        static Texture2D lairIcon, sealIcon, arrowIcon, vignette;

        /// <summary>Doupě bosse: tmavě rudý kruh se zlatým okrajem a bílou lebkou.</summary>
        public static Texture2D LairIcon
        {
            get
            {
                if (lairIcon != null) return lairIcon;
                lairIcon = Icon((u, v, d) =>
                {
                    if (d > 1f) return Color.clear;
                    if (d > 0.82f) return new Color(0.08f, 0.04f, 0.03f, 1f);
                    if (d > 0.68f) return new Color(0.95f, 0.72f, 0.35f, 1f);
                    // lebka: hlava (kruh), čelist (obdélník), oči
                    float hx = u, hy = v - 0.1f;
                    bool head = hx * hx + hy * hy < 0.17f;
                    bool jaw = Mathf.Abs(u) < 0.24f && v < -0.12f && v > -0.42f;
                    bool eye = ((u + 0.16f) * (u + 0.16f) + (v - 0.05f) * (v - 0.05f) < 0.012f) || ((u - 0.16f) * (u - 0.16f) + (v - 0.05f) * (v - 0.05f) < 0.012f);
                    bool teeth = jaw && v < -0.25f && Mathf.Repeat(u * 12.5f, 1f) < 0.25f;
                    if ((head || jaw) && !eye && !teeth) return new Color(0.96f, 0.93f, 0.86f, 1f);
                    return new Color(0.55f, 0.06f, 0.05f, 1f);
                });
                return lairIcon;
            }
        }

        /// <summary>Zlomená pečeť: fialový prasklý kruh se zářícím středem.</summary>
        public static Texture2D SealIcon
        {
            get
            {
                if (sealIcon != null) return sealIcon;
                sealIcon = Icon((u, v, d) =>
                {
                    float ang = Mathf.Atan2(v, u);
                    if (d > 1f) return Color.clear;
                    if (d > 0.84f) return new Color(0.06f, 0.03f, 0.1f, 1f);
                    bool crack = Mathf.Abs(Mathf.Sin(ang * 2.5f + 0.6f)) < 0.09f && d > 0.25f;
                    if (d > 0.62f) return crack ? new Color(0.1f, 0.05f, 0.15f, 1f) : new Color(0.72f, 0.5f, 1f, 1f);
                    if (d < 0.3f) return Color.Lerp(Color.white, new Color(0.8f, 0.6f, 1f), d / 0.3f);
                    return crack ? new Color(0.9f, 0.75f, 1f, 1f) : new Color(0.25f, 0.1f, 0.4f, 1f);
                });
                return sealIcon;
            }
        }

        /// <summary>Šipka směru hráče (míří nahoru).</summary>
        public static Texture2D ArrowIcon
        {
            get
            {
                if (arrowIcon != null) return arrowIcon;
                arrowIcon = Icon((u, v, d) =>
                {
                    // trojúhelník se zubem vzadu
                    float w = (1f - (v + 1f) / 2f) * 0.75f;
                    bool tri = v > -0.85f && v < 0.95f && Mathf.Abs(u) < (0.95f - v) * 0.42f && !(v < -0.3f && Mathf.Abs(u) < (-0.3f - v) * 0.9f);
                    bool inner = v > -0.6f && v < 0.72f && Mathf.Abs(u) < (0.72f - v) * 0.34f && !(v < -0.15f && Mathf.Abs(u) < (-0.15f - v) * 1.1f);
                    if (inner) return new Color(0.55f, 1f, 0.45f, 1f);
                    if (tri) return new Color(1f, 1f, 1f, 1f);
                    return Color.clear;
                });
                return arrowIcon;
            }
        }

        /// <summary>Ztmavení okrajů minimapy.</summary>
        public static Texture2D Vignette
        {
            get
            {
                if (vignette != null) return vignette;
                vignette = Icon((u, v, d) =>
                {
                    float e = Mathf.Max(Mathf.Abs(u), Mathf.Abs(v));
                    float a = Mathf.Clamp01((e - 0.72f) / 0.28f);
                    return new Color(0.05f, 0.03f, 0.02f, a * a * 0.65f);
                }, 64);
                return vignette;
            }
        }

        static Texture2D Icon(System.Func<float, float, float, Color> f, int R = 48)
        {
            var t = new Texture2D(R, R, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            var px = new Color[R * R];
            for (int y = 0; y < R; y++)
                for (int x = 0; x < R; x++)
                {
                    // 2× nadvzorkování kvůli hladkým okrajům
                    Color acc = Color.clear;
                    for (int sy = 0; sy < 2; sy++)
                        for (int sx = 0; sx < 2; sx++)
                        {
                            float u = (x + 0.25f + sx * 0.5f) / R * 2f - 1f, v = (y + 0.25f + sy * 0.5f) / R * 2f - 1f;
                            var c = f(u, v, Mathf.Sqrt(u * u + v * v));
                            acc += new Color(c.r * c.a, c.g * c.a, c.b * c.a, c.a);
                        }
                    acc /= 4f;
                    px[y * R + x] = acc.a > 0.001f ? new Color(acc.r / acc.a, acc.g / acc.a, acc.b / acc.a, acc.a) : Color.clear;
                }
            t.SetPixels(px); t.Apply(false);
            return t;
        }
    }
}
