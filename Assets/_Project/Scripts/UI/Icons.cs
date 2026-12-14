using System.Collections.Generic;
using UnityEngine;

namespace M2
{
    /// <summary>Procedurálně kreslené ikony předmětů a dovedností (pixel-art).</summary>
    public static class Icons
    {
        static readonly Dictionary<string, Texture2D> cache = new Dictionary<string, Texture2D>();

        public static Texture2D Item(ItemDef d)
        {
            if (d == null) return null;
            if (cache.TryGetValue(d.id, out var t) && t != null) return t;
            // zbraně mají ikonu vyrenderovanou z modelu v Blenderu (Tools/blender/fuanoh_weapons.py)
            // helmy, štíty, boty a náramky z Tools/blender/fuanoh_gear.py, brnění z Tools/blender/fuanoh_armor.py
            // ostatní předměty: stejný model, jaký leží na zemi (Tools/blender/fuanoh_props.py --icons); bez obrázku = kreslená ikona
            string folder = d.type == ItemType.Weapon ? "Icons/Weapons/" :
                d.type == ItemType.Helmet || d.type == ItemType.Shield || d.type == ItemType.Shoes || d.type == ItemType.Bracelet || d.id == "horse_medal" ? "Icons/Gear/" :
                d.type == ItemType.Armor ? "Icons/Armor/" : "Icons/Items/";   // v0.14.0: lektvary, materiály, svitky, knihy, šperky z modelů (fuanoh_props.py --icons)
            if (folder != null)
            {
                var rendered = Resources.Load<Texture2D>(folder + d.id);
                if (rendered != null) { cache[d.id] = rendered; return rendered; }
            }
            int w = 32, h = 32 * d.height;
            t = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp };
            var px = new Color[w * h];
            for (int i = 0; i < px.Length; i++) px[i] = Color.clear;
            var c = d.color;
            Color dark = c * 0.55f; dark.a = 1f;
            Color light = Color.Lerp(c, Color.white, 0.45f);
            void P(int x, int y, Color col) { if (x >= 0 && y >= 0 && x < w && y < h) px[y * w + x] = col; }
            void Rect(int x0, int y0, int x1, int y1, Color col) { for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) P(x, y, col); }
            void Circle(float cx, float cy, float r, Color col) { for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) if ((x - cx) * (x - cx) + (y - cy) * (y - cy) <= r * r) P(x, y, col); }
            void Ring(float cx, float cy, float r, float th, Color col) { for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { float dd = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)); if (dd <= r && dd >= r - th) P(x, y, col); } }
            void Line(float x0, float y0, float x1, float y1, float th, Color col)
            {
                int steps = Mathf.CeilToInt(Mathf.Max(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0)) * 2f) + 1;
                for (int i = 0; i <= steps; i++)
                {
                    float k = i / (float)steps;
                    float x = Mathf.Lerp(x0, x1, k), y = Mathf.Lerp(y0, y1, k);
                    for (int yy = Mathf.FloorToInt(y - th); yy <= Mathf.CeilToInt(y + th); yy++)
                        for (int xx = Mathf.FloorToInt(x - th); xx <= Mathf.CeilToInt(x + th); xx++)
                            if ((xx - x) * (xx - x) + (yy - y) * (yy - y) <= th * th) P(xx, yy, col);
                }
            }
            switch (d.icon)
            {
                case IconShape.Sword:
                    Line(16, 18, 16, h - 4, 2.2f, dark);
                    Line(16, 18, 16, h - 4, 1.3f, light);
                    Line(16, 20, 16, h - 6, 0.5f, Color.white);
                    Rect(8, 15, 24, 17, new Color(0.8f, 0.65f, 0.25f));
                    Rect(15, 5, 17, 14, new Color(0.35f, 0.2f, 0.1f));
                    Circle(16, 4, 2.2f, new Color(0.8f, 0.65f, 0.25f));
                    break;
                case IconShape.Armor:
                    Rect(9, 10, 22, h - 14, c); Rect(5, h - 18, 26, h - 10, dark); Rect(11, h - 12, 20, h - 8, dark);
                    Rect(9, 10, 22, 13, dark); Line(16, 14, 16, h - 16, 0.6f, light);
                    Rect(8, 6, 23, 9, dark);
                    break;
                case IconShape.Helmet:
                    Circle(16, 13, 10, c); Rect(5, 6, 27, 11, dark); Rect(6, 3, 26, 6, Color.clear);
                    Rect(15, 20, 17, 28, new Color(0.8f, 0.2f, 0.15f)); Circle(12, 15, 2, light);
                    break;
                case IconShape.Shield:
                    Circle(16, h / 2f, 13, dark); Circle(16, h / 2f, 11, c); Circle(16, h / 2f, 4, light); Ring(16, h / 2f, 8, 1, dark);
                    break;
                case IconShape.Dagger:
                    Line(16, 26, 16, h - 4, 2.4f, dark);
                    Line(16, 26, 16, h - 4, 1.5f, light);
                    Line(16, 28, 16, h - 6, 0.5f, Color.white);
                    Rect(10, 23, 22, 25, new Color(0.8f, 0.65f, 0.25f));
                    Rect(15, 8, 17, 22, new Color(0.25f, 0.15f, 0.08f));
                    Circle(16, 7, 2.2f, new Color(0.7f, 0.1f, 0.1f));
                    break;
                case IconShape.Bow:
                    for (int i = 0; i < 12; i++)
                    {
                        float a0 = (-70f + i * 140f / 12f) * Mathf.Deg2Rad, a1 = (-70f + (i + 1) * 140f / 12f) * Mathf.Deg2Rad;
                        Line(10 + Mathf.Cos(a0) * 12f, 16 + Mathf.Sin(a0) * 13f, 10 + Mathf.Cos(a1) * 12f, 16 + Mathf.Sin(a1) * 13f, 2f, c);
                    }
                    Line(14f, 3.8f, 14f, 28.2f, 0.5f, Color.white);
                    Line(4, 16, 28, 16, 0.7f, light);
                    Line(24, 13, 28, 16, 0.8f, dark); Line(24, 19, 28, 16, 0.8f, dark);
                    Rect(19, 15, 23, 17, new Color(0.25f, 0.15f, 0.08f));
                    break;
                case IconShape.Fan:
                    for (int i = 0; i < 9; i++)
                    {
                        float a = (-60f + i * 15f) * Mathf.Deg2Rad;
                        Line(16, 14, 16 + Mathf.Sin(a) * 14f, 14 + Mathf.Cos(a) * 14f + 18, 1.6f, i % 2 == 0 ? c : light);
                    }
                    Rect(15, 4, 17, 14, new Color(0.35f, 0.2f, 0.1f));
                    Circle(16, 14, 2f, new Color(0.85f, 0.7f, 0.3f));
                    break;
                case IconShape.Bell:
                    Rect(15, 4, 17, 20, new Color(0.35f, 0.2f, 0.1f));
                    for (int y = 0; y < 22; y++) { float hw = 3f + y * 0.45f; Rect(Mathf.RoundToInt(16 - hw), h - 28 + y, Mathf.RoundToInt(16 + hw), h - 28 + y, y < 3 ? dark : c); }
                    Line(10, h - 22, 13, h - 10, 0.7f, light);
                    Circle(16, h - 4, 2.5f, new Color(0.85f, 0.7f, 0.3f));
                    Line(18, 8, 23, 2, 0.8f, new Color(0.8f, 0.15f, 0.1f));
                    break;
                case IconShape.Shoes:
                    Rect(9, 10, 15, 26, c); Rect(9, 6, 25, 11, dark); Rect(9, 12, 15, 14, light);
                    break;
                case IconShape.Ring:
                    Ring(16, 15, 10, 3.5f, c); Ring(16, 15, 10, 1, dark); Circle(16, 25, 3, light);
                    break;
                case IconShape.Necklace:
                    Ring(16, 18, 11, 1.6f, c); Rect(5, 18, 27, 30, Color.clear); Circle(16, 7, 4, light); Circle(16, 7, 2.5f, c);
                    break;
                case IconShape.Earring:
                    Ring(11, 20, 5, 1.5f, c); Circle(11, 11, 3, light); Ring(22, 20, 5, 1.5f, c); Circle(22, 11, 3, light);
                    break;
                case IconShape.Potion:
                    {
                        // tvar lahvičky podle velikosti: (M) kulatá, (V) hranatá s etiketou, (L) velká baňka s uchy
                        var glass = new Color(0.85f, 0.9f, 0.95f, 0.9f); var cork = new Color(0.5f, 0.3f, 0.15f);
                        if (d.id.EndsWith("_m"))
                        {
                            Rect(8, 3, 24, 19, glass); Rect(9, 4, 23, 16, c); Rect(9, 17, 23, 18, Color.Lerp(c, glass, 0.6f));
                            Rect(9, 8, 23, 12, new Color(0.92f, 0.86f, 0.68f)); Rect(13, 9, 19, 11, dark);
                            Rect(13, 20, 19, 24, glass); Rect(12, 24, 20, 28, cork); Rect(10, 13, 11, 15, Color.white);
                        }
                        else if (d.id.EndsWith("_l"))
                        {
                            Circle(16, 12, 11, glass); Circle(16, 12, 10, c); Rect(6, 15, 26, 22, Color.clear); Circle(16, 15, 7.5f, glass); Circle(16, 13, 7, c);
                            Ring(5, 15, 3.5f, 1.2f, glass); Ring(27, 15, 3.5f, 1.2f, glass);
                            Rect(13, 22, 19, 26, glass); Rect(12, 26, 20, 30, cork); Rect(11, 29, 21, 30, dark);
                            Circle(11, 14, 2.2f, Color.white); Circle(16, 8, 1.2f, light);
                        }
                        else
                        {
                            Circle(16, 11, 9, glass); Circle(16, 11, 8, c); Rect(13, 19, 19, 25, glass); Rect(12, 25, 20, 28, cork); Circle(13, 13, 2, Color.white);
                        }
                    }
                    break;
                case IconShape.Tusk:
                    // zahnutý kel: od kořene (tlustý, tmavší pruh) ke špičce
                    for (int i = 0; i <= 40; i++)
                    {
                        float k = i / 40f;
                        float x = 7f + 17f * k, y = 5f + 22f * Mathf.Sqrt(k) - 6f * k * k;
                        float th = 3.6f * (1f - k) + 0.6f;
                        Circle(x, y, th, k < 0.15f ? dark : Color.Lerp(c, Color.white, k * 0.4f));
                    }
                    Line(9, 8, 19, 22, 0.6f, Color.white);
                    break;
                case IconShape.Gall:
                    {
                        // váček žluči převázaný provázkem, kapka
                        var cord = new Color(0.45f, 0.3f, 0.15f);
                        Circle(16, 12, 9.5f, dark); Circle(16, 12, 8.5f, c); Circle(15, 17, 5f, c);
                        Circle(12, 14, 2.6f, light); Circle(19, 8, 2f, Color.Lerp(c, Color.black, 0.25f));
                        Rect(13, 20, 19, 22, cord); Rect(14, 23, 18, 25, dark);
                        Line(16, 25, 12, 29, 0.8f, cord); Line(16, 25, 20, 29, 0.8f, cord);
                        Circle(25, 5, 2f, new Color(0.75f, 0.85f, 0.2f)); P(25, 8, new Color(0.75f, 0.85f, 0.2f));
                    }
                    break;
                case IconShape.Ore:
                    {
                        // hrubý kus horniny s lesklými žilkami
                        var rock = new Color(0.32f, 0.3f, 0.34f);
                        Circle(12, 12, 7.5f, rock * 0.8f); Circle(20, 14, 8f, rock); Circle(15, 19, 6.5f, rock * 1.15f); Circle(22, 9, 5f, rock * 0.7f);
                        for (int i = 0; i < 4; i++) Circle(10 + i * 4, 9 + (i % 2) * 7, 1.6f, Color.Lerp(c, Color.black, 0.3f));
                        var vein = new Color(0.75f, 0.6f, 1f);
                        Line(9, 10, 15, 16, 0.6f, vein); Line(15, 16, 24, 13, 0.6f, vein); Line(17, 21, 20, 17, 0.5f, vein);
                        P(14, 19, Color.white); P(22, 15, Color.white); P(11, 13, Color.white);
                    }
                    break;
                case IconShape.Rune:
                    {
                        // kamenná destička se zářícím znakem (Runa síly = kříž, Runa změny = dvě šipky)
                        var stone = new Color(0.5f, 0.48f, 0.45f);
                        Rect(7, 3, 25, 29, stone * 0.6f); Rect(8, 4, 24, 28, stone); Rect(8, 27, 24, 28, stone * 1.25f);
                        var glow = Color.Lerp(c, Color.white, 0.25f);
                        if (d.id == "reinforce_item") { Line(16, 8, 16, 24, 1.3f, glow); Line(10, 16, 22, 16, 1.3f, glow); Circle(16, 16, 2.5f, Color.white); }
                        else
                        {
                            Line(11, 11, 21, 11, 1f, glow); Line(18, 8, 21, 11, 1f, glow); Line(18, 14, 21, 11, 1f, glow);
                            Line(11, 21, 21, 21, 1f, glow); Line(14, 18, 11, 21, 1f, glow); Line(14, 24, 11, 21, 1f, glow);
                        }
                    }
                    break;
                case IconShape.Claw:
                    Line(8, 6, 14, 26, 2, c); Line(16, 5, 18, 27, 2, c); Line(24, 6, 22, 26, 2, c); Line(8, 6, 14, 26, 0.6f, light);
                    break;
                case IconShape.Scroll:
                    Rect(7, 8, 25, 24, new Color(0.92f, 0.85f, 0.65f)); Rect(5, 6, 27, 9, c); Rect(5, 23, 27, 26, c);
                    for (int i = 0; i < 4; i++) Rect(10, 12 + i * 3, 22 - (i % 2) * 4, 12 + i * 3, new Color(0.4f, 0.3f, 0.2f));
                    break;
                case IconShape.Book:
                    Rect(7, 5, 25, 27, c); Rect(9, 7, 25, 25, dark); Rect(11, 9, 23, 23, new Color(0.95f, 0.9f, 0.75f)); Rect(7, 5, 9, 27, light);
                    break;
                case IconShape.Gem:
                    for (int y = 0; y < 22; y++) { int half = y < 8 ? 4 + y : 11 - (y - 8) * 11 / 14; Rect(16 - half, 27 - y, 16 + half, 27 - y, y < 8 ? light : c); }
                    Line(10, 19, 16, 5, 0.5f, Color.white);
                    break;
                case IconShape.Coin:
                    Circle(16, 16, 11, dark); Circle(16, 16, 9, c); Rect(14, 10, 18, 22, dark);
                    break;
            }
            t.SetPixels(px);
            t.Apply();
            cache[d.id] = t;
            return t;
        }

        /// <summary>
        /// Ikona dovednosti. Motivy jsou kreslené v mřížce 32×32 jako dřív, ale vykreslují se ve 4× vyšším rozlišení (128×128)
        /// vyhlazeným štětcem a s mipmapami, takže jsou hladké v okně i na liště.
        /// </summary>
        public static Texture2D Skill(SkillId s)
        {
            string key = "skill" + (int)s;
            if (cache.TryGetValue(key, out var t) && t != null) return t;
            const int w = 32, S = 4, W = w * S;
            t = new Texture2D(W, W, TextureFormat.RGBA32, true) { filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp, anisoLevel = 2, hideFlags = HideFlags.DontSave };
            var c = DB.Skills[(int)s].color;
            var px = new Color[W * W];
            var cov = new float[W * W];
            for (int y = 0; y < W; y++)
                for (int x = 0; x < W; x++)
                {
                    float d = Vector2.Distance(new Vector2((x + 0.5f) / S, (y + 0.5f) / S), new Vector2(16f, 16f));
                    Color bg = Color.Lerp(c * 0.6f, new Color(0.08f, 0.06f, 0.05f), d / 22f); bg.a = 1;
                    px[y * W + x] = bg;
                }
            // štětec: měkká čára. Každý bod se spojí s nedávnými body do vzdálenosti 2,3 (ty patří ke stejnému tahu),
            // takže z teček vznikne souvislá hladká čára; tečkované motivy (rozestup 3 a víc) zůstanou tečkované.
            const float R = 0.62f;
            var recent = new Vector2[10];
            int recentN = 0, recentHead = 0;
            void Seg(float ax, float ay, float bx, float by)
            {
                float r = R * S;
                float x0f = (Mathf.Min(ax, bx) + 0.5f) * S - r - 1, x1f = (Mathf.Max(ax, bx) + 0.5f) * S + r + 1;
                float y0f = (Mathf.Min(ay, by) + 0.5f) * S - r - 1, y1f = (Mathf.Max(ay, by) + 0.5f) * S + r + 1;
                int bx0 = Mathf.Max(0, Mathf.FloorToInt(x0f)), bx1 = Mathf.Min(W - 1, Mathf.CeilToInt(x1f));
                int by0 = Mathf.Max(0, Mathf.FloorToInt(y0f)), by1 = Mathf.Min(W - 1, Mathf.CeilToInt(y1f));
                var pa = new Vector2((ax + 0.5f) * S, (ay + 0.5f) * S);
                var ab = new Vector2((bx + 0.5f) * S, (by + 0.5f) * S) - pa;
                float len2 = Mathf.Max(1e-5f, ab.sqrMagnitude);
                for (int bj = by0; bj <= by1; bj++)
                    for (int bi = bx0; bi <= bx1; bi++)
                    {
                        var q = new Vector2(bi + 0.5f, bj + 0.5f) - pa;
                        float tt = Mathf.Clamp01(Vector2.Dot(q, ab) / len2);
                        float bd = (q - ab * tt).magnitude;
                        float bk = Mathf.Clamp01(r + 0.75f - bd);
                        int bidx = bj * W + bi;
                        if (bk > cov[bidx]) cov[bidx] = bk;
                    }
            }
            void P(float px_, float py_)
            {
                Seg(px_, py_, px_, py_);
                for (int k = 0; k < recentN; k++)
                {
                    var o = recent[k];
                    float dd = Vector2.Distance(o, new Vector2(px_, py_));
                    if (dd > 0.01f && dd < 2.3f) Seg(o.x, o.y, px_, py_);
                }
                recent[recentHead] = new Vector2(px_, py_);
                recentHead = (recentHead + 1) % recent.Length;
                if (recentN < recent.Length) recentN++;
            }
            switch (s)
            {
                case SkillId.ThreeWayCut: for (int i = 0; i < 3; i++) for (int k = 4; k < 28; k++) { P(k, k - 6 + i * 6); P(k, k - 5 + i * 6); } break;
                case SkillId.SwordSpin: for (int a = 0; a < 300; a++) { float an = a * Mathf.Deg2Rad; int r = 6 + a / 30; P(16 + (Mathf.Cos(an) * r), 16 + (Mathf.Sin(an) * r)); } break;
                case SkillId.SwordAura: for (int y = 4; y < 28; y++) { P(15, y); P(16, y); } for (int x = 10; x < 22; x++) P(x, 10); for (int a = 0; a < 360; a += 4) P(16 + (Mathf.Cos(a * Mathf.Deg2Rad) * 12), 16 + (Mathf.Sin(a * Mathf.Deg2Rad) * 12)); break;
                case SkillId.Berserk: for (int k = 0; k < 12; k++) { P(8 + k, 26 - k * 2); P(9 + k, 26 - k * 2); P(14 + k, 14 - k / 2); P(24 - k, 26 - k * 2); } break;
                case SkillId.FlyingTalisman: for (int y = 8; y < 26; y++) for (int x = 11; x < 21; x++) if (x == 11 || x == 20 || y == 8 || y == 25 || (y % 5 == 0 && x > 13 && x < 18)) P(x + (26 - y) / 4, y); break;
                case SkillId.ShootingDragon: for (float x = 3; x < 29; x += 0.25f) { float yy = 16 + (Mathf.Sin(x * 0.45f) * 6f); P(x, yy); P(x, yy + 1); if (x > 24 && Mathf.Approximately(x, Mathf.Round(x))) { P(x, yy + 3); P(x, yy - 2); } } break;
                case SkillId.DragonRoar: for (int r = 4; r < 15; r += 4) for (int a = 0; a < 360; a += 6) P(16 + (Mathf.Cos(a * Mathf.Deg2Rad) * r), 16 + (Mathf.Sin(a * Mathf.Deg2Rad) * r)); break;
                case SkillId.Blessing: for (int k = 4; k < 28; k++) { P(15, k); P(16, k); P(k, 18); P(k, 17); } break;
                case SkillId.Reflect: for (int k = 0; k < 12; k++) { P(6 + k, 16 + k); P(6 + k, 16 - k); P(26, 4 + k * 2); P(25, 4 + k * 2); } break;
                case SkillId.DragonAid: for (int a = 0; a < 360; a += 3) { float an = a * Mathf.Deg2Rad; float r = 6f + 6f * Mathf.Abs(Mathf.Sin(an * 2.5f)); P(16 + (Mathf.Cos(an) * r), 16 + (Mathf.Sin(an) * r)); } break;
                case SkillId.Ambush: for (int k = 4; k < 28; k++) { P(k, k); P(k + 1, k); P(28 - k, k); } for (int k = 0; k < 6; k++) P(16, 2 + k); break;
                case SkillId.FastAttack: for (int x = 4; x < 28; x++) { P(x, 16); if (x % 3 == 0) { P(x, 10); P(x, 22); } } for (int k = 0; k < 6; k++) { P(27 - k, 16 + k); P(27 - k, 16 - k); } break;
                case SkillId.RollingDagger: for (int a = 0; a < 360; a += 45) for (int r = 4; r < 13; r++) { float an = (a + r * 4) * Mathf.Deg2Rad; P(16 + (Mathf.Cos(an) * r), 16 + (Mathf.Sin(an) * r)); } break;
                case SkillId.Stealth: for (int a = 0; a < 360; a += 8) { P(16 + (Mathf.Cos(a * Mathf.Deg2Rad) * 10), 16 + (Mathf.Sin(a * Mathf.Deg2Rad) * 5)); } for (int x = 5; x < 28; x += 2) P(x, 16); break;
                case SkillId.PoisonCloud: for (int i = 0; i < 4; i++) for (int a = 0; a < 360; a += 10) P(9 + i * 5 + (Mathf.Cos(a * Mathf.Deg2Rad) * 5), 16 + (i % 2) * 4 + (Mathf.Sin(a * Mathf.Deg2Rad) * 5)); break;
                case SkillId.FingerStrike: for (int y = 6; y < 22; y++) { P(15, y); P(16, y); } for (int k = 0; k < 8; k++) { P(16 + k, 22 + k / 2); P(16 - k, 22 + k / 2); } break;
                case SkillId.DragonSwirl: for (int a = 0; a < 720; a += 4) { float an = a * Mathf.Deg2Rad; float r = 2f + a / 60f; P(16 + (Mathf.Cos(an) * r), 16 + (Mathf.Sin(an) * r)); } break;
                case SkillId.EnchantedBlade: for (int y = 4; y < 28; y++) { P(16, y); P(15, y); } for (int x = 9; x < 23; x++) P(x, 9); for (int k = 0; k < 6; k++) { P(22 + k / 2, 18 + k); P(9 - k / 2, 18 + k); } break;
                case SkillId.Fear: for (int a = 0; a < 360; a += 5) P(16 + (Mathf.Cos(a * Mathf.Deg2Rad) * 11), 16 + (Mathf.Sin(a * Mathf.Deg2Rad) * 11)); P(12, 18); P(13, 18); P(19, 18); P(20, 18); for (int x = 11; x < 22; x++) P(x, 11 + Mathf.Abs(x - 16) / 2); break;
                case SkillId.EnchantedArmor: for (int y = 6; y < 26; y++) { int hw = y < 18 ? 9 : 9 - (y - 18); P(16 - hw, y); P(16 + hw, y); } for (int x = 7; x < 26; x++) P(x, 6); break;
                case SkillId.Dash: for (int x = 4; x < 28; x++) { P(x, 16); P(x, 15); if (x > 20) { P(x, 16 + (x - 20)); P(x, 15 - (x - 20)); } } for (int x = 4; x < 14; x++) { P(x, 10); P(x, 21); } break;
                default:
                    {
                        // druhé skupiny: obecný motiv podle druhu efektu, lehce odlišený číslem dovednosti
                        int v = (int)s % 4;
                        switch (DB.Skills[(int)s].fx)
                        {
                            case 1: { int x = 10 + v; for (int y = 28; y > 3; y--) { x += (y / 4) % 2 == 0 ? 1 : -1; P(x, y); P(x + 1, y); } } break;
                            case 2: for (int r = 5 + v; r < 15; r += 4) for (int a = 0; a < 360; a += 5) P(16 + (Mathf.Cos(a * Mathf.Deg2Rad) * r), 16 + (Mathf.Sin(a * Mathf.Deg2Rad) * r)); break;
                            case 3: for (int k = 0; k < 9; k++) { P(16 - k, 20 + k - v * 4); P(16 + k, 20 + k - v * 4); P(16 - k, 12 + k - v * 4); P(16 + k, 12 + k - v * 4); } break;
                            case 4: for (int i = 0; i <= v % 3; i++) { int o = i * 6 - (v % 3) * 3; for (int x = 4; x < 28; x++) P(x, 16 + o); for (int k = 0; k < 4; k++) { P(27 - k, 16 + o + k); P(27 - k, 16 + o - k); } } break;
                            case 5: for (int a = 0; a < 540; a += 4) { float an = (a + v * 90) * Mathf.Deg2Rad; float r = 3f + a / 45f; P(16 + (Mathf.Cos(an) * r), 16 + (Mathf.Sin(an) * r)); } break;
                            default: for (int i = 0; i <= v % 3; i++) for (int k = 4; k < 28; k++) { P(k, k - 4 + i * 5); P(k + 1, k - 4 + i * 5); } break;
                        }
                    }
                    break;
            }
            var fg = Color.Lerp(c, Color.white, 0.5f);
            for (int pi = 0; pi < px.Length; pi++) if (cov[pi] > 0f) px[pi] = Color.Lerp(px[pi], fg, cov[pi]);
            t.SetPixels(px); t.Apply(true);
            cache[key] = t;
            return t;
        }
    }
}
