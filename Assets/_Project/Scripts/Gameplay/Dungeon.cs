using System.Collections.Generic;
using UnityEngine;

namespace M2
{
    /// <summary>
    /// Podzemí Nevreth: dungeon za Teleportérem (Lv 20+). Je to třetí mapa (index 2, střed 2000,0).
    /// Chodby a síně jsou vyhloubené do skály (výška terénu = 0 uvnitř obdélníků, jinde skála),
    /// takže hráče zastaví terén a monstra kontrola <see cref="Walkable"/>.
    /// Hráči projdou chodbami se skupinami monster až do síně, kde čeká boss Morvak.
    /// Po jeho smrti se objeví truhla: každý hráč, který byl při zabití v podzemí, si z ní jednou vybere vlastní odměnu.
    /// </summary>
    public static class Dungeon
    {
        public const int MapIndex = 2;
        public const int MinLevel = 20;
        public const float RockHeight = 7f;
        public const string BossId = "boss_nevreth";

        public static Vector3 Origin => new Vector3(MapIndex * WorldMap.MapSpacing, 0, 0);
        public static readonly Vector3 EntranceLocal = new Vector3(0, 0, -100f);
        public static readonly Vector3 BossLocal = new Vector3(-20f, 0, 24f);
        public static readonly Vector3 ChestLocal = new Vector3(-20f, 0, 44f);
        public static readonly Vector3 ExitLocal = new Vector3(0, 0, -108f);
        public static readonly Vector3 BossExitLocal = new Vector3(-33f, 0, 45f);

        /// <summary>Chodby a síně (lokální souřadnice mapy): xMin, zMin, xMax, zMax.</summary>
        public static readonly Vector4[] Areas =
        {
            new Vector4(-9, -113, 9, -92),     // vstupní síň
            new Vector4(-3, -93, 3, -62),      // chodba na sever
            new Vector4(-13, -63, 13, -40),    // síň strážců
            new Vector4(12, -55, 52, -49),     // chodba na východ
            new Vector4(51, -64, 77, -36),     // síň drtiče
            new Vector4(61, -37, 67, 6),       // dlouhá chodba na sever
            new Vector4(48, 5, 82, 30),        // stínová síň
            new Vector4(-2, 14, 49, 20),       // chodba na západ
            new Vector4(-40, 0, -1, 52),       // trůnní síň (boss)
        };

        public static readonly string[] AreaNames =
        {
            "Vstupní síň", "Severní chodba", "Síň strážců", "Východní chodba", "Síň drtiče", "Dlouhá chodba", "Stínová síň", "Západní chodba", "Trůnní síň",
        };

        /// <summary>Chodby a síně podzemní mapy (Nevreth nebo Zapečetěný chrám).</summary>
        public static Vector4[] AreasOf(int mapIndex) => mapIndex == SoulTree.MapIndex ? SoulTree.Areas : mapIndex == Temple.MapIndex ? Temple.Areas : mapIndex == Mine.MapIndex ? Mine.Areas : Areas;

        /// <summary>Jak daleko je bod mimo chodby Nevrethu (záporné = uvnitř).</summary>
        public static float OutsideDistance(float lx, float lz) => OutsideDistance(Areas, lx, lz);

        /// <summary>Jak daleko je bod mimo dané chodby (záporné = uvnitř).</summary>
        public static float OutsideDistance(Vector4[] areas, float lx, float lz)
        {
            float best = float.MaxValue;
            foreach (var a in areas)
            {
                float dx = Mathf.Max(a.x - lx, lx - a.z);
                float dz = Mathf.Max(a.y - lz, lz - a.w);
                float d = dx > 0 || dz > 0 ? new Vector2(Mathf.Max(dx, 0), Mathf.Max(dz, 0)).magnitude : Mathf.Max(dx, dz);
                if (d < best) best = d;
            }
            return best;
        }

        /// <summary>Může tu stát monstrum o poloměru r (světové souřadnice)?</summary>
        public static bool Walkable(Vector3 world, float r)
        {
            var wm = WorldMap.At(world);
            if (wm.IsTemple) return Temple.Walkable(world, r);
            if (wm.IsSoulTree) return SoulTree.Walkable(world, r);
            if (wm.index == Mine.MapIndex) return Mine.Walkable(world, r);
            var l = world - Origin;
            return OutsideDistance(l.x, l.z) <= -r;
        }

        public static bool In(Vector3 world) => WorldMap.At(world).IsDungeon;

        public static string AreaName(Vector3 world)
        {
            if (WorldMap.At(world).IsTemple) return Temple.AreaName(world);
            if (WorldMap.At(world).IsSoulTree) return SoulTree.AreaName(world);
            if (WorldMap.At(world).index == Mine.MapIndex) return Mine.AreaName(world);
            var l = world - Origin;
            for (int i = Areas.Length - 1; i >= 0; i--)
            {
                var a = Areas[i];
                if (l.x >= a.x && l.x <= a.z && l.z >= a.y && l.z <= a.w) return Loc.T(AreaNames[i]);
            }
            return Loc.T("Podzemí Nevreth");
        }

        /// <summary>Posune bod zpět do chodby (dropy, vyvolaná monstra).</summary>
        public static Vector3 ClampInside(Vector3 world, Vector3 fallback)
        {
            if (!In(world) || Walkable(world, 0.4f)) return world;
            return fallback;
        }

        public static Vector3 W(float x, float z) => Origin + new Vector3(x, 0, z);

        /// <summary>Skupiny monster: střed (lokálně) a kdo v ní je. Poslední je boss.</summary>
        public static readonly (Vector3 c, string[] ids)[] Groups =
        {
            (new Vector3(0, 0, -80), new[] { "nev_shade_wolf", "nev_shade_wolf" }),
            (new Vector3(0, 0, -52), new[] { "nev_warden", "nev_warden", "nev_archer" }),
            (new Vector3(-7, 0, -44), new[] { "nev_shade_wolf", "nev_shade_wolf", "nev_shade_wolf" }),
            (new Vector3(32, 0, -52), new[] { "nev_warden", "nev_warden" }),
            (new Vector3(63, 0, -52), new[] { "nev_brute", "nev_warden" }),
            (new Vector3(71, 0, -41), new[] { "nev_archer", "nev_archer" }),
            (new Vector3(64, 0, -15), new[] { "nev_shade_wolf", "nev_shade_wolf", "nev_shade_wolf" }),
            (new Vector3(64, 0, 18), new[] { "nev_brute" }),
            (new Vector3(56, 0, 25), new[] { "nev_warden", "nev_archer", "nev_warden" }),
            (new Vector3(75, 0, 10), new[] { "nev_shade_wolf", "nev_shade_wolf" }),
            (new Vector3(24, 0, 17), new[] { "nev_warden", "nev_warden" }),
            (BossLocal, new[] { BossId, "nev_warden", "nev_warden" }),
        };

        // ---------------------------------------------------------------- stavba
        public static System.Collections.IEnumerator Build(Transform parent, World w)
        {
            var root = new GameObject("Nevreth").transform;
            root.SetParent(parent, false);
            var statics = new GameObject("NevrethStatic").transform;
            statics.SetParent(root, false);
            Color stone = new Color(0.3f, 0.28f, 0.32f), dark = new Color(0.17f, 0.15f, 0.19f);
            // sloupy a pochodně v každé síni
            yield return null;
            for (int i = 0; i < Areas.Length; i++)
            {
                var a = Areas[i];
                bool room = (a.z - a.x) > 12f && (a.w - a.y) > 12f;
                if (!room) continue;
                bool boss = i == Areas.Length - 1;
                for (int k = 0; k < 4; k++)
                {
                    float px = k % 2 == 0 ? a.x + 2.2f : a.z - 2.2f, pz = k < 2 ? a.y + 2.2f : a.w - 2.2f;
                    var p = W(px, pz);
                    Res.Prim(PrimitiveType.Cube, statics, p + new Vector3(0, 2.5f, 0), new Vector3(1.1f, 5f, 1.1f), stone, true);
                    Res.Prim(PrimitiveType.Cube, statics, p + new Vector3(0, 0.25f, 0), new Vector3(1.5f, 0.5f, 1.5f), dark);
                    if (k == 0 || k == 3 || boss)
                    {
                        // pochodeň přišroubovaná na stěnu sloupu, která míří do středu síně
                        Vector3 toC = W((a.x + a.z) / 2f, (a.y + a.w) / 2f) - p; toC.y = 0;
                        Vector3 n = Mathf.Abs(toC.x) > Mathf.Abs(toC.z) ? new Vector3(Mathf.Sign(toC.x), 0, 0) : new Vector3(0, 0, Mathf.Sign(toC.z));
                        MountedTorch(root, statics, p + n * 0.55f + Vector3.up * 2.9f, n, boss);
                    }
                }
                // suť a kosti
                var rng = new System.Random(i * 17 + 3);
                for (int k = 0; k < 5; k++)
                {
                    float px = Mathf.Lerp(a.x + 3, a.z - 3, (float)rng.NextDouble()), pz = Mathf.Lerp(a.y + 3, a.w - 3, (float)rng.NextDouble());
                    float sz = 0.3f + (float)rng.NextDouble() * 0.5f;
                    var r = Res.Prim(PrimitiveType.Cube, statics, W(px, pz) + new Vector3(0, sz * 0.4f, 0), new Vector3(sz, sz * 0.7f, sz * 0.9f), k % 2 == 0 ? stone : dark);
                    r.transform.rotation = Quaternion.Euler(0, (float)rng.NextDouble() * 90f, 0);
                    if (k % 2 == 1)
                        Res.Prim(PrimitiveType.Capsule, statics, W(px + 0.8f, pz), new Vector3(0.08f, 0.3f, 0.08f), new Color(0.85f, 0.82f, 0.72f)).transform.rotation = Quaternion.Euler(90f, (float)rng.NextDouble() * 180f, 0);
                }
            }
            // v0.11: pochodně pevně na skalních stěnách všech chodeb a síní (každých ~8 m, ne v průchodech)
            yield return null;
            WallTorches(root, statics);
            // trůn bosse
            yield return null;
            var throne = W(-20f, 49f);
            yield return null;
            Res.Prim(PrimitiveType.Cube, statics, throne + new Vector3(0, 0.4f, 0), new Vector3(6f, 0.8f, 4f), dark, true);
            yield return null;
            Res.Prim(PrimitiveType.Cube, statics, throne + new Vector3(0, 2.4f, 1.4f), new Vector3(2.6f, 4f, 0.6f), stone, true);
            yield return null;
            Res.Prim(PrimitiveType.Cube, statics, throne + new Vector3(0, 4.6f, 1.4f), new Vector3(3.2f, 0.4f, 0.7f), Res.Emissive(new Color(0.4f, 0.18f, 0.7f), 0.5f));
            // portály ven (do Reeky): ve vstupní síni a v trůnní síni za truhlou
            Vector3 home = DungeonGate.Arrive(MapIndex);   // v0.19.0: ven ke kryptě u brány v Sodenu
            Portal.Create(root, W(ExitLocal.x, ExitLocal.z), home, Loc.T("Východ z podzemí"));
            Portal.Create(root, W(BossExitLocal.x, BossExitLocal.z), home, Loc.T("Východ z podzemí"));
            yield return MeshMerge.Steps(statics);   // v0.15.0 (O1)
            StaticBatchingUtility.Combine(statics.gameObject);
        }

        /// <summary>Rozmístí pochodně po stěnách: držák sedí přímo na skále ve výšce 2,8 m.</summary>
        static void WallTorches(Transform root, Transform statics)
        {
            const float y = 2.8f;
            for (int i = 0; i < Areas.Length; i++)
            {
                var a = Areas[i];
                bool boss = i == Areas.Length - 1;
                var walls = new (Vector2 s, Vector2 e, Vector2 nIn)[]
                {
                    (new Vector2(a.x, a.y), new Vector2(a.z, a.y), new Vector2(0, 1)),
                    (new Vector2(a.x, a.w), new Vector2(a.z, a.w), new Vector2(0, -1)),
                    (new Vector2(a.x, a.y), new Vector2(a.x, a.w), new Vector2(1, 0)),
                    (new Vector2(a.z, a.y), new Vector2(a.z, a.w), new Vector2(-1, 0)),
                };
                foreach (var wl in walls)
                {
                    float len = (wl.e - wl.s).magnitude;
                    if (len < 5f) continue;
                    int cnt = Mathf.Max(1, Mathf.RoundToInt(len / 8f));
                    for (int k = 0; k < cnt; k++)
                    {
                        Vector2 q = Vector2.Lerp(wl.s, wl.e, (k + 0.5f) / cnt);
                        // jen skutečná stěna: kousek za hranou je skála (ne průchod do jiné chodby) a nejsme v rohu
                        Vector2 behind = q - wl.nIn * 1.5f;
                        if (OutsideDistance(behind.x, behind.y) < 1.2f || OutsideDistance(q.x + wl.nIn.x * 0.6f, q.y + wl.nIn.y * 0.6f) > -0.5f) continue;
                        // najít místo, kde svah stěny dosáhne výšky držáku
                        float od = 0f;
                        for (; od < 2.6f; od += 0.05f)
                        {
                            Vector2 t2 = q - wl.nIn * od;
                            if (WorldMap.HeightAt(Origin.x + t2.x, Origin.z + t2.y) >= y) break;
                        }
                        Vector2 mp = q - wl.nIn * Mathf.Max(0f, od - 0.06f);
                        MountedTorch(root, statics, W(mp.x, mp.y) + Vector3.up * y, new Vector3(wl.nIn.x, 0, wl.nIn.y), boss);
                    }
                }
            }
        }

        /// <summary>Nástěnná pochodeň: železná deska a rameno, šikmá násada, ovinutá hlava a plamen se světlem. n = směr od zdi.</summary>
        public static void MountedTorch(Transform root, Transform statics, Vector3 p, Vector3 n, bool purple)
        {
            var rot = Quaternion.LookRotation(n);
            Color iron = new Color(0.16f, 0.16f, 0.18f), woodC = new Color(0.36f, 0.24f, 0.13f);
            Transform Part(PrimitiveType t, Vector3 local, Vector3 scale, Color c, Vector3 euler)
            {
                var g = Res.Prim(t, statics, p + rot * local, scale, c).transform;
                g.rotation = rot * Quaternion.Euler(euler);
                return g;
            }
            Part(PrimitiveType.Cube, new Vector3(0, 0, 0.02f), new Vector3(0.18f, 0.42f, 0.05f), iron, Vector3.zero);          // deska na skále
            Part(PrimitiveType.Cube, new Vector3(0, -0.12f, 0.16f), new Vector3(0.05f, 0.05f, 0.28f), iron, Vector3.zero);     // rameno
            Part(PrimitiveType.Cylinder, new Vector3(0, -0.1f, 0.3f), new Vector3(0.12f, 0.02f, 0.12f), iron, Vector3.zero);   // kroužek
            Part(PrimitiveType.Cylinder, new Vector3(0, 0.02f, 0.33f), new Vector3(0.07f, 0.28f, 0.07f), woodC, new Vector3(18f, 0, 0));   // násada (lehce od zdi)
            Part(PrimitiveType.Cylinder, new Vector3(0, 0.27f, 0.41f), new Vector3(0.13f, 0.08f, 0.13f), new Color(0.25f, 0.18f, 0.12f), new Vector3(18f, 0, 0));
            Torch(root, p + rot * new Vector3(0, 0.44f, 0.46f), purple);
        }

        static void Torch(Transform parent, Vector3 p, bool purple)
        {
            Color fire = purple ? new Color(0.7f, 0.35f, 1f) : new Color(1f, 0.55f, 0.2f);
            Res.Prim(PrimitiveType.Sphere, parent, p, new Vector3(0.24f, 0.36f, 0.24f), Res.Emissive(fire, 4f));
            Atmosphere.AddFire(p + Vector3.up * 0.25f, fire, MapIndex);   // v0.21.0 (G1)
            Res.Prim(PrimitiveType.Sphere, parent, p + Vector3.up * 0.14f, new Vector3(0.12f, 0.22f, 0.12f), Res.Emissive(Color.Lerp(fire, Color.white, 0.5f), 5f));
            var lg = new GameObject("torchLight");
            lg.transform.SetParent(parent, false);
            lg.transform.position = p + Vector3.up * 0.3f;
            var l = lg.AddComponent<Light>();
            l.type = LightType.Point; l.color = fire; l.range = purple ? 17f : 14f; l.intensity = purple ? 3.6f : 3.2f; l.shadows = LightShadows.None;
            lg.AddComponent<Flicker>();
        }

        class Flicker : MonoBehaviour
        {
            Light l; float baseI, seed;
            void Start() { l = GetComponent<Light>(); baseI = l.intensity; seed = Random.value * 10f; }
            void Update() { l.intensity = baseI * (0.85f + Mathf.PerlinNoise(Time.time * 3f, seed) * 0.3f); }
        }

        // ---------------------------------------------------------------- truhla s odměnou
        public static int killSerial;           // kolikátý Morvak padl (lokálně)
        public static int lootedSerial = -1;    // z které truhly si lokální hráč už vybral
        static bool eligible;                   // byl lokální hráč při zabití v podzemí?

        /// <summary>Boss padl (volá se na hostu i na klientech): objeví se truhla.</summary>
        public static void OnBossDied()
        {
            killSerial++;
            var w = World.I;
            eligible = w != null && w.local != null && WorldMap.At(w.local.transform.position).index == MapIndex;
            DungeonChest.Spawn(W(ChestLocal.x, ChestLocal.z), killSerial);
            if (eligible) w.local.ch.Msg(Loc.T("Morvak padl! V trůnní síni se objevila truhla s odměnou."), new Color(1f, 0.8f, 0.4f));
        }

        public static void OnBossSpawned() { DungeonChest.Clear(); }

        public static bool CanLoot(int serial) => eligible && lootedSerial != serial;

        /// <summary>Vlastní odměna z truhly (jako u bossů v Old School RuneScape: každý si losuje sám).</summary>
        public static List<ItemInstance> RollLoot(int job, out int yang)
        {
            var list = new List<ItemInstance>();
            yang = Random.Range(45000, 90001);
            list.Add(new ItemInstance("red_potion_l", 5));
            var table = new (string id, int count, int weight)[]
            {
                ("skill_book", 1, 30), ("reinforce_item", 1, 15), ("enchant_item", 1, 15), ("blessing_scroll", 1, 15), ("mat_black_ore", 3, 15), ("precious_gem", 1, 10), ("focus_rune", 1, 8), ("ancient_rune", 1, 1),
            };
            int rolls = Random.value < 0.35f ? 2 : 1;
            for (int r = 0; r < rolls; r++)
            {
                int total = 0; foreach (var t in table) total += t.weight;
                int pick = Random.Range(0, total);
                foreach (var t in table) { if (pick < t.weight) { list.Add(new ItemInstance(t.id, t.count)); break; } pick -= t.weight; }
            }
            // vzácná odměna: zbraň pro povolání hráče +4
            if (Random.value < 0.08f) list.Add(new ItemInstance(DB.ForJob("battle_sword", job), 1, 4));
            return list;
        }
    }

    /// <summary>Truhla po Morvakovi. Kliknutím k ní hráč dojde a otevře ji.</summary>
    public class DungeonChest : MonoBehaviour
    {
        public static DungeonChest Current, CurrentTemple, CurrentMine, CurrentTree;
        public enum Kind { Nevreth, Temple, Mine, Tree }
        public Kind kind;
        public int serial;
        float lifetime = 240f;
        Transform lid;
        Light glow;

        /// <summary>Truhla po Kharzulovi (Zapečetěný chrám) – jiná odměna a vlastní seznam, kdo byl u bosse.</summary>
        public bool temple;
        /// <summary>v0.28.0 (H1): truhla z těžké verze.</summary>
        public bool hard;
        int Map => kind == Kind.Tree ? SoulTree.MapIndex : kind == Kind.Mine ? Mine.MapIndex : temple ? Temple.MapIndex : Dungeon.MapIndex;
        void HardLoot(LocalPlayer p, System.Collections.Generic.List<ItemInstance> items, ref int yang)
        {
            if (!hard) return;
            HardMode.AddLoot(items, Map, p.ch.data.job, ref yang);
            p.ch.data.stHard++;
            Legend.OnHardChest(p);
            p.ch.Msg(Loc.T("Truhla z těžké verze:"), new Color(1f, 0.45f, 0.4f));
        }

        public static void Spawn(Vector3 pos, int serial, bool temple = false) => Spawn(pos, serial, temple ? Kind.Temple : Kind.Nevreth);

        public static void Spawn(Vector3 pos, int serial, Kind kind)
        {
            bool temple = kind == Kind.Temple;
            Clear(kind);
            var go = new GameObject("DungeonChest");
            go.transform.position = WorldMap.GroundAt(pos);
            go.transform.rotation = Quaternion.Euler(0, 180f, 0);
            var c = go.AddComponent<DungeonChest>();
            c.serial = serial;
            c.temple = temple;
            c.kind = kind;
            c.hard = HardMode.On(c.Map);
            c.BuildVisual();
            var col = go.AddComponent<BoxCollider>();
            col.isTrigger = true; col.size = new Vector3(1.8f, 1.4f, 1.2f); col.center = new Vector3(0, 0.7f, 0);
            go.layer = 2;
            FX.Ring(go.transform.position, 3f, new Color(1f, 0.8f, 0.3f));
            if (kind == Kind.Temple) CurrentTemple = c; else if (kind == Kind.Tree) CurrentTree = c; else if (kind == Kind.Mine) CurrentMine = c; else Current = c;
        }

        public static void Clear(bool temple = false) => Clear(temple ? Kind.Temple : Kind.Nevreth);

        public static void Clear(Kind kind)
        {
            if (kind == Kind.Temple) { if (CurrentTemple != null) Destroy(CurrentTemple.gameObject); CurrentTemple = null; }
            else if (kind == Kind.Tree) { if (CurrentTree != null) Destroy(CurrentTree.gameObject); CurrentTree = null; }
            else if (kind == Kind.Mine) { if (CurrentMine != null) Destroy(CurrentMine.gameObject); CurrentMine = null; }
            else { if (Current != null) Destroy(Current.gameObject); Current = null; }
        }

        void BuildVisual()
        {
            var t = transform;
            Color wood = hard ? new Color(0.3f, 0.08f, 0.09f) : new Color(0.35f, 0.2f, 0.1f), gold = new Color(0.9f, 0.7f, 0.25f);
            if (kind == Kind.Mine) gold = Mine.TierColor(Mine.Tier) * 0.9f;   // kování truhly v barvě stupně (zlato / stříbro / bronz)
            if (kind == Kind.Tree) { wood = new Color(0.24f, 0.32f, 0.2f); gold = new Color(0.4f, 0.95f, 0.8f); }
            Res.Prim(PrimitiveType.Cube, t, new Vector3(0, 0.4f, 0), new Vector3(1.4f, 0.8f, 0.9f), wood);
            for (int s = -1; s <= 1; s += 2) Res.Prim(PrimitiveType.Cube, t, new Vector3(0.45f * s, 0.42f, 0), new Vector3(0.1f, 0.84f, 0.94f), gold);
            lid = new GameObject("lid").transform;
            lid.SetParent(t, false);
            lid.localPosition = new Vector3(0, 0.8f, -0.45f);
            Res.Prim(PrimitiveType.Cube, lid, new Vector3(0, 0.15f, 0.45f), new Vector3(1.44f, 0.3f, 0.94f), wood * 1.15f);
            Res.Prim(PrimitiveType.Cube, lid, new Vector3(0, 0.15f, 0.92f), new Vector3(0.18f, 0.22f, 0.06f), gold);
            var lg = new GameObject("glow");
            lg.transform.SetParent(t, false);
            lg.transform.localPosition = new Vector3(0, 1.4f, 0);
            glow = lg.AddComponent<Light>();
            glow.type = LightType.Point; glow.color = new Color(1f, 0.8f, 0.35f); glow.range = 6f; glow.intensity = 2.5f;
        }

        public bool Lootable => kind == Kind.Tree ? SoulTree.CanLoot(serial) : kind == Kind.Mine ? Mine.CanLoot(serial) : temple ? Temple.CanLoot(serial) : Dungeon.CanLoot(serial);

        void Update()
        {
            lifetime -= Time.deltaTime;
            if (lifetime <= 0f) { Clear(kind); return; }
            bool open = !Lootable;
            lid.localRotation = Quaternion.Slerp(lid.localRotation, Quaternion.Euler(open ? -70f : 0f, 0, 0), Time.deltaTime * 6f);
            glow.intensity = open ? 0.6f : 2f + Mathf.Sin(Time.time * 3f) * 0.6f;
        }

        /// <summary>Lokální hráč otevřel truhlu.</summary>
        public void Open(LocalPlayer p)
        {
            if (temple) { OpenTemple(p); return; }
            if (kind == Kind.Tree) { OpenTree(p); return; }
            if (kind == Kind.Mine) { OpenMine(p); return; }
            if (!Lootable) { p.ch.Msg(Dungeon.lootedSerial == serial ? Loc.T("Tuhle truhlu už jsi vybral.") : Loc.T("Truhla patří těm, kdo byli u Morvakova pádu."), new Color(1f, 0.7f, 0.4f)); return; }
            Dungeon.lootedSerial = serial;
            var items = Dungeon.RollLoot(p.ch.data.job, out int yang);
            HardLoot(p, items, ref yang);
            p.ch.Msg(Loc.T("Otevřel jsi Morvakovu truhlu:"), new Color(1f, 0.85f, 0.4f));
            p.GiveItem(null, yang);
            foreach (var it in items) p.GiveItem(it, 0);
            // EXP z truhly: kus levelu, do Lv 36 se vyplatí (pak už jen malý bonus)
            int lv = p.ch.data.level;
            long chestExp = (long)(DB.ExpToNext(Mathf.Min(lv, 36)) * (lv <= 36 ? 0.18f : 0.04f));
            p.ch.AddExp(chestExp);
            p.ch.Msg(Loc.T("Získal jsi ") + chestExp.ToString("N0") + Loc.T(" EXP z truhly."), new Color(0.7f, 0.9f, 1f));
            CoinShop.Give(p, hard ? HardMode.Coins(CoinShop.NevrethCoins) : CoinShop.NevrethCoins);   // v0.27.0 (E5)
            FX.Burst(transform.position + Vector3.up * 1.2f, new Color(1f, 0.8f, 0.3f), 24, 5f);
            Sfx.Play(SfxId.ChestOpen);
        }

        void OpenMine(LocalPlayer p)
        {
            if (!Lootable) { p.ch.Msg(Mine.lootedSerial == serial ? Loc.T("Tuhle truhlu už jsi vybral.") : Loc.T("Truhla patří těm, kdo byli u Hrudarova pádu."), new Color(1f, 0.7f, 0.4f)); return; }
            Mine.lootedSerial = serial;
            int tier = Mine.Tier;
            var items = Mine.RollLoot(p.ch.data.job, tier, out int yang);
            HardLoot(p, items, ref yang);
            p.ch.Msg(Loc.T("Otevřel jsi truhlu z dolů (") + Mine.TierName(tier) + ", " + Mine.Clock(Mine.FinishTime) + "):", Mine.TierColor(tier));
            p.GiveItem(null, yang);
            foreach (var it in items) p.GiveItem(it, 0);
            long chestExp = Mine.ChestExp(p.ch.data.level, tier);
            p.ch.AddExp(chestExp);
            p.ch.Msg(Loc.T("Získal jsi ") + chestExp.ToString("N0") + Loc.T(" EXP z truhly."), new Color(0.7f, 0.9f, 1f));
            CoinShop.Give(p, hard ? HardMode.Coins(CoinShop.MineCoins(tier)) : CoinShop.MineCoins(tier));
            FX.Burst(transform.position + Vector3.up * 1.2f, Mine.TierColor(tier), 24, 5f);
            Sfx.Play(SfxId.ChestOpen);
        }

        void OpenTree(LocalPlayer p)
        {
            if (!Lootable) { p.ch.Msg(SoulTree.lootedSerial == serial ? Loc.T("Tuhle truhlu už jsi vybral.") : Loc.T("Truhla patří těm, kdo stáli na vrcholu koruny, když Eldrun usnul."), new Color(1f, 0.7f, 0.4f)); return; }
            SoulTree.lootedSerial = serial;
            var items = SoulTree.RollLoot(p.ch.data.job, out int yang);
            p.ch.Msg(Loc.T("Otevřel jsi Eldrunovu truhlu:"), new Color(1f, 0.85f, 0.4f));
            p.GiveItem(null, yang);
            foreach (var it in items) p.GiveItem(it, 0);
            int lv = p.ch.data.level;
            long chestExp = (long)(DB.ExpToNext(lv) * (lv <= 77 ? 0.12f : 0.03f));
            p.ch.AddExp(chestExp);
            p.ch.Msg(Loc.T("Získal jsi ") + chestExp.ToString("N0") + Loc.T(" EXP z truhly."), new Color(0.7f, 0.9f, 1f));
            CoinShop.Give(p, CoinShop.TreeCoins);
            FX.Burst(transform.position + Vector3.up * 1.2f, Forest.Spirit, 28, 5f);
            Sfx.Play(SfxId.ChestOpen);
        }

        void OpenTemple(LocalPlayer p)
        {
            if (!Lootable) { p.ch.Msg(Temple.lootedSerial == serial ? Loc.T("Tuhle truhlu už jsi vybral.") : Loc.T("Truhla patří těm, kdo byli u Kharzulova pádu."), new Color(1f, 0.7f, 0.4f)); return; }
            Temple.lootedSerial = serial;
            var items = Temple.RollLoot(p.ch.data.job, out int yang);
            HardLoot(p, items, ref yang);
            p.ch.Msg(Loc.T("Otevřel jsi Kharzulovu truhlu:"), new Color(1f, 0.85f, 0.4f));
            p.GiveItem(null, yang);
            foreach (var it in items) p.GiveItem(it, 0);
            int lv = p.ch.data.level;
            long chestExp = (long)(DB.ExpToNext(lv) * (lv <= 62 ? 0.12f : 0.03f));
            p.ch.AddExp(chestExp);
            p.ch.Msg(Loc.T("Získal jsi ") + chestExp.ToString("N0") + Loc.T(" EXP z truhly."), new Color(0.7f, 0.9f, 1f));
            CoinShop.Give(p, hard ? HardMode.Coins(CoinShop.TempleCoins) : CoinShop.TempleCoins);
            FX.Burst(transform.position + Vector3.up * 1.2f, new Color(1f, 0.4f, 0.3f), 28, 5f);
            Sfx.Play(SfxId.ChestOpen);
        }
    }
}
