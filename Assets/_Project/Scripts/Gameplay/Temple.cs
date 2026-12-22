using System.Collections.Generic;
using UnityEngine;

namespace M2
{
    /// <summary>
    /// Zapečetěný chrám (v0.10): 5. mapa (index 4, střed 4000,0), Lv 50–60 (v0.29.0). Vstup přes pečeť u schodů chrámu v Údolí orků
    /// (od Lv 50 a po úkolu kapitoly 6, který pečeť otevře). Chodby a síně jsou vyhloubené do skály stejně jako Podzemí Nevreth.
    /// Tři patra na jedné mapě (spojují je schodišťové portály):
    ///  1. Síně stráží (Lv 51–56) – orkové kněží a kamenní strážci,
    ///  2. Pasti (Lv 55–59) – padající kameny a ohnivé trysky v rytmu, páky otevírají zamčené dveře, kámen Fuanoh Lv 57,
    ///  3. Svatyně – boss Kharzul (Lv 60) s fázemi podle HP, truhla jen pro ty, kdo byli u něj, znovu po 30 minutách.
    /// Rytmus pastí jde podle hodin hostitele (<see cref="Clock"/>), takže je všichni hráči vidí stejně; zranění si každý počítá sám.
    /// </summary>
    public static class Temple
    {
        public const int MapIndex = 4;
        public const int MinLevel = 50;
        public const string BossId = "boss_temple";

        public static Vector3 Origin => new Vector3(MapIndex * WorldMap.MapSpacing, 0, 0);
        public static Vector3 W(float x, float z) => Origin + new Vector3(x, 0, z);
        public static Vector3 W(Vector3 l) => Origin + new Vector3(l.x, 0, l.z);

        // ------------------------------------------------------------------ rozložení (lokální souřadnice mapy)
        public static readonly Vector3 EntranceLocal = new Vector3(-125f, 0, -206f);
        public static readonly Vector3 ExitLocal = new Vector3(-125f, 0, -221f);
        public static readonly Vector3 F1DownLocal = new Vector3(-140f, 0, -42f);     // 1. patro → 2. patro
        public static readonly Vector3 F1ArriveLocal = new Vector3(-131f, 0, -56f);
        public static readonly Vector3 F2UpLocal = new Vector3(45f, 0, -221f);        // 2. patro → 1. patro
        public static readonly Vector3 F2ArriveLocal = new Vector3(45f, 0, -207f);
        public static readonly Vector3 F2DownLocal = new Vector3(24f, 0, 6f);         // 2. patro → svatyně
        public static readonly Vector3 F2BackLocal = new Vector3(38f, 0, -8f);
        public static readonly Vector3 F3UpLocal = new Vector3(0, 0, 80f);            // svatyně → 2. patro
        public static readonly Vector3 F3ArriveLocal = new Vector3(0, 0, 92f);
        public static readonly Vector3 BossLocal = new Vector3(0, 0, 162f);
        public static readonly Vector3 ChestLocal = new Vector3(0, 0, 192f);
        public static readonly Vector3 BossExitLocal = new Vector3(-34f, 0, 198f);
        /// <summary>Zamčené dveře mezi Síní pák a Síní Fuanohu (xMin, zMin, xMax, zMax).</summary>
        public static readonly Vector4 DoorRect = new Vector4(170.5f, -93f, 179.5f, -86f);
        public static readonly Vector3[] LeverLocal = { new Vector3(153f, 0, -134f), new Vector3(197f, 0, -134f) };
        /// <summary>Střed a poloměr arény bosse (kde se mohou objevit ohnivé kruhy a rozpadlá podlaha).</summary>
        public const float ArenaRadius = 36f;

        public static readonly Vector4[] Areas =
        {
            // 1. patro – Síně stráží
            new Vector4(-140, -226, -110, -194),  // 0 vstupní síň
            new Vector4(-128, -196, -122, -160),  // 1 chodba akolytů
            new Vector4(-152, -162, -98, -122),   // 2 síň kněží
            new Vector4(-99, -146, -60, -140),    // 3 kněžská chodba
            new Vector4(-61, -162, -23, -120),    // 4 síň strážců
            new Vector4(-46, -121, -40, -82),     // 5 severní chodba
            new Vector4(-72, -84, -14, -36),      // 6 velká síň
            new Vector4(-112, -63, -71, -57),     // 7 západní chodba
            new Vector4(-150, -82, -111, -34),    // 8 schodiště do hlubin
            // 2. patro – Pasti
            new Vector4(30, -226, 60, -194),      // 9 podesta
            new Vector4(41, -196, 49, -132),      // 10 chodba padajících kamenů
            new Vector4(18, -134, 80, -96),       // 11 strážní síň
            new Vector4(79, -119, 150, -111),     // 12 ohnivá chodba
            new Vector4(149, -138, 201, -90),     // 13 síň pák
            new Vector4(171, -91, 179, -40),      // 14 zamčená chodba
            new Vector4(140, -42, 212, 12),       // 15 síň Fuanohu
            new Vector4(60, -20, 141, -12),       // 16 chodba plamenů
            new Vector4(18, -42, 61, 14),         // 17 schodiště do svatyně
            // 3. patro – Svatyně
            new Vector4(-15, 76, 15, 104),        // 18 předsíň svatyně
            new Vector4(-4, 103, 4, 126),         // 19 chodba ke svatyni
            new Vector4(-42, 124, 42, 206),       // 20 svatyně pečeti
        };

        static readonly string[] AreaNames =
        {
            "Vstupní síň", "Chodba akolytů", "Síň kněží", "Kněžská chodba", "Síň strážců", "Severní chodba", "Velká síň", "Západní chodba", "Schodiště do hlubin",
            "Podesta", "Chodba padajících kamenů", "Strážní síň", "Ohnivá chodba", "Síň pák", "Zamčená chodba", "Síň Fuanohu", "Chodba plamenů", "Schodiště do svatyně",
            "Předsíň svatyně", "Chodba ke svatyni", "Svatyně pečeti",
        };

        public static int AreaFloor(int i) => i <= 8 ? 1 : i <= 17 ? 2 : 3;

        /// <summary>Patro (1–3) v bodě; 0 = mimo chrám.</summary>
        public static int FloorAt(Vector3 world)
        {
            if (WorldMap.At(world).index != MapIndex) return 0;
            int a = AreaIndex(world);
            return a >= 0 ? AreaFloor(a) : 0;
        }

        static int AreaIndex(Vector3 world)
        {
            var l = world - Origin;
            for (int i = Areas.Length - 1; i >= 0; i--)
            {
                var a = Areas[i];
                if (l.x >= a.x && l.x <= a.z && l.z >= a.y && l.z <= a.w) return i;
            }
            return -1;
        }

        public static string AreaName(Vector3 world)
        {
            int i = AreaIndex(world);
            if (i < 0) return Loc.T("Zapečetěný chrám");
            return Loc.T(AreaNames[i]) + " (" + AreaFloor(i) + Loc.T(". patro") + ")";
        }

        public static bool DoorOpen => Clock < doorOpenUntil;

        /// <summary>Může tu stát postava/monstrum o poloměru r? Zavřené dveře jsou jako skála.</summary>
        public static bool Walkable(Vector3 world, float r)
        {
            var l = world - Origin;
            if (Dungeon.OutsideDistance(Areas, l.x, l.z) > -r) return false;
            if (!DoorOpen && l.x > DoorRect.x - r && l.x < DoorRect.z + r && l.z > DoorRect.y - r && l.z < DoorRect.w + r) return false;
            return true;
        }

        // ------------------------------------------------------------------ monstra
        /// <summary>Skupiny monster (lokálně). Boss je ve skupině s BossId na prvním místě.</summary>
        public static readonly (Vector3 c, string[] ids)[] Groups =
        {
            // 1. patro
            (new Vector3(-125, 0, -178), new[] { "temple_acolyte", "temple_acolyte" }),
            (new Vector3(-118, 0, -142), new[] { "temple_priest", "temple_acolyte", "temple_acolyte" }),
            (new Vector3(-142, 0, -132), new[] { "stone_guardian" }),
            (new Vector3(-80, 0, -143), new[] { "temple_acolyte", "temple_acolyte" }),
            (new Vector3(-45, 0, -150), new[] { "stone_guardian", "temple_priest" }),
            (new Vector3(-32, 0, -128), new[] { "temple_priest", "temple_priest" }),
            (new Vector3(-43, 0, -100), new[] { "temple_acolyte", "temple_acolyte" }),
            (new Vector3(-55, 0, -70), new[] { "stone_guardian", "stone_guardian" }),
            (new Vector3(-28, 0, -48), new[] { "temple_priest", "temple_acolyte", "temple_priest" }),
            (new Vector3(-60, 0, -44), new[] { "stone_elder" }),
            (new Vector3(-92, 0, -60), new[] { "temple_acolyte", "temple_priest" }),
            (new Vector3(-128, 0, -72), new[] { "stone_elder", "temple_priest" }),
            // 2. patro
            (new Vector3(45, 0, -176), new[] { "rune_warden", "rune_warden" }),
            (new Vector3(32, 0, -112), new[] { "flame_priest", "rune_warden" }),
            (new Vector3(66, 0, -104), new[] { "obsidian_golem" }),
            (new Vector3(160, 0, -112), new[] { "obsidian_golem", "rune_warden" }),
            (new Vector3(190, 0, -100), new[] { "flame_priest", "flame_priest" }),
            (new Vector3(175, 0, -62), new[] { "temple_reaper" }),
            (new Vector3(152, 0, -26), new[] { "rune_warden", "flame_priest" }),
            (new Vector3(198, 0, -28), new[] { "obsidian_golem", "temple_reaper" }),
            (new Vector3(150, 0, 2), new[] { "temple_reaper", "rune_warden" }),
            (new Vector3(30, 0, -30), new[] { "temple_reaper", "temple_reaper" }),
            // 3. patro
            (new Vector3(0, 0, 114), new[] { "temple_reaper", "temple_reaper" }),
            (BossLocal, new[] { BossId, "stone_elder", "stone_elder" }),
        };
        /// <summary>Kámen Fuanoh Lv 57 v Síni Fuanohu.</summary>
        public static readonly Vector3 MetinLocal = new Vector3(184f, 0, 0f);

        // ------------------------------------------------------------------ pasti
        public struct RockTrap { public Vector3 p; public float period, phase; }
        public struct FireJet { public float x0, x1, z0, z1, period, phase; }
        public const float RockRadius = 2.4f, RockWarn = 1.1f, RockFall = 0.3f;
        public const float FireWarn = 0.8f, FireBurn = 1.3f;
        public const float RockDamage = 0.28f, FireTickDamage = 0.09f, FireTick = 0.4f;   // podíl max. HP

        public static readonly RockTrap[] Rocks = BuildRocks();
        public static readonly FireJet[] Fires = BuildFires();

        static RockTrap[] BuildRocks()
        {
            var l = new List<RockTrap>();
            // chodba padajících kamenů: střídavě u levé a pravé stěny, druhá polovina chodby je volná
            for (int i = 0; i < 7; i++)
                l.Add(new RockTrap { p = new Vector3(i % 2 == 0 ? 43.2f : 46.8f, 0, -190f + i * 8.5f), period = 3.2f, phase = i * 0.55f });
            l.Add(new RockTrap { p = new Vector3(90f, 0, -14.2f), period = 3.6f, phase = 0.4f });
            l.Add(new RockTrap { p = new Vector3(116f, 0, -17.8f), period = 3.6f, phase = 2.1f });
            return l.ToArray();
        }

        static FireJet[] BuildFires()
        {
            var l = new List<FireJet>();
            // ohnivá chodba: trysky přes celou šířku, hoří postupně jako vlna – mezi nimi se dá proběhnout
            for (int i = 0; i < 5; i++)
            {
                float x = 92f + i * 12f;
                l.Add(new FireJet { x0 = x - 1.6f, x1 = x + 1.6f, z0 = -119f, z1 = -111f, period = 3.6f, phase = i * 0.9f });
            }
            foreach (var (x, ph) in new[] { (74f, 0f), (104f, 1.3f), (130f, 2.6f) })
                l.Add(new FireJet { x0 = x - 1.6f, x1 = x + 1.6f, z0 = -20f, z1 = -12f, period = 4f, phase = ph });
            return l.ToArray();
        }

        /// <summary>Fáze pasti 0..period (posunutá o phase).</summary>
        public static float TrapT(float period, float phase) => Mathf.Repeat(Clock + phase, HardMode.On(MapIndex) ? period * 0.75f : period);   // v0.28.0 (H1): v těžké verzi běží pasti rychleji

        // ------------------------------------------------------------------ hodiny a stav (host je autorita)
        static float clockOffset;
        public static float Clock => Time.time + clockOffset;
        static float doorOpenUntil = -1f;
        static readonly float[] leverAt = { -100f, -100f };
        public const float DoorOpenSeconds = 180f;
        public const float LeverWindowParty = 2.5f, LeverWindowSolo = 14f;

        public static bool LeverOn(int i) => Clock - leverAt[i] < LeverWindow;
        /// <summary>V partě (víc hráčů ve 2. patře) musí páky přepnout dva hráči současně; sám hráč stihne doběhnout k druhé páce.</summary>
        public static float LeverWindow => PlayersOnFloor(2) >= 2 ? LeverWindowParty : LeverWindowSolo;

        public static int PlayersOnFloor(int floor)
        {
            int n = 0;
            if (World.I == null) return 0;
            foreach (var a in World.I.avatars) if (a != null && FloorAt(a.Pos) == floor) n++;
            return n;
        }

        public static int PlayersInTemple()
        {
            int n = 0;
            if (World.I == null) return 0;
            foreach (var a in World.I.avatars) if (a != null && WorldMap.At(a.Pos).index == MapIndex) n++;
            return n;
        }

        /// <summary>Hráč zatáhl za páku (lokálně v singleplayeru a na hostu, klient posílá žádost hostu).</summary>
        public static void RequestLever(int i, LocalPlayer p)
        {
            if (World.I != null && World.I.authority) HostPullLever(i, p.playerId);
            else Net.I?.ClientSendLever(i);
            Sfx.Play(SfxId.Equip, 0.8f);
        }

        public static void HostPullLever(int i, int playerId)
        {
            if (i < 0 || i > 1) return;
            leverAt[i] = Clock;
            if (!DoorOpen && LeverOn(0) && LeverOn(1))
            {
                doorOpenUntil = Clock + DoorOpenSeconds;
                Announce(Loc.T("Obě páky jsou přepnuté – kamenné dveře se se skřípotem otevírají!"));
            }
            BroadcastState();
        }

        static void Announce(string text)
        {
            var w = World.I;
            if (w != null && w.local != null && FloorAt(w.local.Pos) == 2) w.local.ch.Msg(text, new Color(1f, 0.75f, 0.45f));
        }

        public static void BroadcastState()
        {
            Net.I?.HostSendTemple(new TempleStateMsg { clock = Clock, l0 = leverAt[0], l1 = leverAt[1], door = doorOpenUntil });
        }

        /// <summary>Klient: stav od hostu (hodiny, páky, dveře).</summary>
        public static void ApplyState(TempleStateMsg m)
        {
            float off = m.clock - Time.time;
            clockOffset = Mathf.Abs(off - clockOffset) > 0.5f ? off : Mathf.Lerp(clockOffset, off, 0.3f);
            bool wasOpen = DoorOpen;
            leverAt[0] = m.l0; leverAt[1] = m.l1; doorOpenUntil = m.door;
            if (!wasOpen && DoorOpen) Announce(Loc.T("Obě páky jsou přepnuté – kamenné dveře se se skřípotem otevírají!"));
        }

        public static void ResetState()
        {
            clockOffset = 0f; doorOpenUntil = -1f; leverAt[0] = leverAt[1] = -100f;
            hazards.Clear(); bossPhase = 0;
        }

        // ------------------------------------------------------------------ vstup
        public static bool CanEnter(LocalPlayer p, out string why)
        {
            why = null;
            var d = p.ch.data;
            if (!d.templeUnlocked) { why = Loc.T("Pečeť chrámu drží. Polovina klíče nestačí – nejdřív splň úkoly kapitoly 6 (Stařenka v Reece)."); return false; }
            if (d.level < MinLevel) { why = Loc.T("Pečeť tě odhodila. Do chrámu se dá vstoupit až od levelu 50."); return false; }
            return true;
        }

        public static long Now => System.DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        public static void Enter(LocalPlayer p)
        {
            p.TeleportTo(W(EntranceLocal.x + Random.Range(-2f, 2f), EntranceLocal.z + Random.Range(-1f, 1f)), 0f);
            FX.Ring(p.transform.position, 4f, new Color(1f, 0.3f, 0.25f));
            Sfx.Play(SfxId.Teleport);
            p.ch.Msg(Loc.T("Vstoupil jsi do Zapečetěného chrámu. Síně stráží – 1. patro."), new Color(1f, 0.6f, 0.5f));
            Net.I?.SendPlayerState(p, true);
        }

        // ------------------------------------------------------------------ stavba
        static readonly Color basalt = new Color(0.22f, 0.19f, 0.21f);
        static readonly Color basaltDark = new Color(0.13f, 0.11f, 0.12f);
        static readonly Color rune = new Color(1f, 0.22f, 0.16f);
        static readonly Color bone = new Color(0.8f, 0.74f, 0.6f);

        public static TempleDoor door;
        public static readonly TempleLever[] levers = new TempleLever[2];

        public static System.Collections.IEnumerator Build(Transform parent, World w)
        {
            ResetState();
            var root = new GameObject("SealedTemple").transform;
            root.SetParent(parent, false);
            var statics = new GameObject("TempleStatic").transform;
            statics.SetParent(root, false);
            yield return null;
            for (int i = 0; i < Areas.Length; i++)
            {
                yield return null;
                var a = Areas[i];
                bool room = (a.z - a.x) > 12f && (a.w - a.y) > 12f;
                bool sanctum = i == Areas.Length - 1;
                if (!room) { CorridorTorches(root, a); continue; }
                // sloupy s rudými runami a pochodně v rozích síní
                float inset = sanctum ? 5f : 2.4f;
                for (int k = 0; k < 4; k++)
                {
                    float px = k % 2 == 0 ? a.x + inset : a.z - inset, pz = k < 2 ? a.y + inset : a.w - inset;
                    Pillar(statics, W(px, pz), sanctum ? 9f : 6f);
                    var cen = W((a.x + a.z) / 2f, (a.y + a.w) / 2f);
                    var p = W(px, pz);
                    Torch(root, p + Vector3.up * 3.3f + (cen - p).normalized * 0.9f, sanctum);
                }
                // runový kruh uprostřed síně a modla orčího boha
                var c = W((a.x + a.z) / 2f, (a.y + a.w) / 2f);
                if (!sanctum && i != 9 && i != 17 && i != 8 && i != 0) RuneCircle(statics, c + new Vector3(0, 0.03f, 0), 3.2f);
                var rng = new System.Random(i * 31 + 7);
                for (int k = 0; k < 6; k++)
                {
                    float px = Mathf.Lerp(a.x + 3, a.z - 3, (float)rng.NextDouble()), pz = Mathf.Lerp(a.y + 3, a.w - 3, (float)rng.NextDouble());
                    float sz = 0.3f + (float)rng.NextDouble() * 0.55f;
                    var r = Res.Prim(PrimitiveType.Cube, statics, W(px, pz) + new Vector3(0, sz * 0.4f, 0), new Vector3(sz, sz * 0.7f, sz * 0.9f), k % 2 == 0 ? basalt : basaltDark);
                    r.transform.rotation = Quaternion.Euler(0, (float)rng.NextDouble() * 90f, 0);
                    if (k % 3 == 1) Res.Prim(PrimitiveType.Capsule, statics, W(px + 0.8f, pz), new Vector3(0.08f, 0.3f, 0.08f), bone).transform.rotation = Quaternion.Euler(90f, (float)rng.NextDouble() * 180f, 0);
                }
            }
            yield return null;
            Idol(statics, W(-43f, -40f));
            yield return null;
            Idol(statics, W(-125f, -224f));
            yield return null;
            Idol(statics, W(176f, 10f));
            // svatyně: oltář se zlomenou pečetí za místem bosse a rudý kruh arény
            yield return null;
            var altar = W(0, 202f);
            yield return null;
            Res.Prim(PrimitiveType.Cube, statics, altar + new Vector3(0, 0.5f, 0), new Vector3(10f, 1f, 3.5f), basaltDark, true);
            yield return null;
            Res.Prim(PrimitiveType.Cube, statics, altar + new Vector3(0, 3.2f, 0.8f), new Vector3(3.2f, 5.4f, 0.8f), basalt, true);
            yield return null;
            var seal = Res.Prim(PrimitiveType.Cylinder, statics, altar + new Vector3(0, 3.6f, 0.35f), new Vector3(2.6f, 0.05f, 2.6f), Res.Emissive(new Color(0.75f, 0.12f, 0.08f), 1.1f));
            seal.transform.localRotation = Quaternion.Euler(90f, 0, 0);
            yield return null;
            RuneCircle(statics, W(BossLocal) + new Vector3(0, 0.03f, 0), 14f);
            yield return null;
            RuneCircle(statics, W(BossLocal) + new Vector3(0, 0.03f, 0), 26f);
            // schodišťové portály mezi patry a východy ven
            yield return null;
            var valley = WorldMap.All[WorldMap.ValleyIndex];
            Vector3 outside = OrcValleyBuilder.TempleStairs + new Vector3(0, 0, -6f);
            Portal.Create(root, W(ExitLocal), outside, Loc.T("Východ do Údolí orků"));
            Portal.Create(root, W(BossExitLocal), outside, Loc.T("Východ do Údolí orků"));
            yield return null;
            Stair(root, W(F1DownLocal), W(F2ArriveLocal), Loc.T("Dolů: Pasti (2. patro)"), Loc.T("Sestoupil jsi do 2. patra – Pasti. Dávej pozor na značky na zemi."), null);
            yield return null;
            Stair(root, W(F2UpLocal), W(F1ArriveLocal), Loc.T("Nahoru: Síně stráží (1. patro)"), Loc.T("Vrátil ses do 1. patra – Síně stráží."), null);
            yield return null;
            Stair(root, W(F2DownLocal), W(F3ArriveLocal), Loc.T("Dolů: Svatyně pečeti"), Loc.T("Sestoupil jsi do Svatyně pečeti. Kharzul čeká."), null);
            yield return null;
            Stair(root, W(F3UpLocal), W(F2BackLocal), Loc.T("Nahoru: Pasti (2. patro)"), Loc.T("Vrátil ses do 2. patra – Pasti."), null);
            // dveře, páky a pasti (pohyblivé části)
            door = TempleDoor.Create(root, W((DoorRect.x + DoorRect.z) / 2f, (DoorRect.y + DoorRect.w) / 2f), DoorRect.z - DoorRect.x);
            yield return null;
            for (int i = 0; i < 2; i++) levers[i] = TempleLever.Create(root, W(LeverLocal[i]), i);
            yield return null;
            TrapNozzles(statics);
            new GameObject("TempleRuntime").AddComponent<TempleRuntime>().transform.SetParent(root, false);
            yield return MeshMerge.Steps(statics);   // v0.15.0 (O1)
            StaticBatchingUtility.Combine(statics.gameObject);
        }

        static void Stair(Transform root, Vector3 at, Vector3 dest, string label, string text, System.Func<LocalPlayer, bool> canUse)
        {
            var p = Portal.Create(root, at, dest, label, new Color(1f, 0.32f, 0.22f));
            p.exactDest = true; p.arriveText = text; p.canUse = canUse;
        }

        static void Pillar(Transform s, Vector3 p, float h)
        {
            Res.Prim(PrimitiveType.Cube, s, p + new Vector3(0, h / 2f, 0), new Vector3(1.3f, h, 1.3f), basalt, true);
            Res.Prim(PrimitiveType.Cube, s, p + new Vector3(0, 0.3f, 0), new Vector3(1.8f, 0.6f, 1.8f), basaltDark);
            Res.Prim(PrimitiveType.Cube, s, p + new Vector3(0, h - 0.2f, 0), new Vector3(1.7f, 0.4f, 1.7f), basaltDark);
            // rudé runy na čtyřech stranách
            for (int k = 0; k < 4; k++)
            {
                var dir = Quaternion.Euler(0, k * 90f, 0) * Vector3.forward;
                var r = Res.Prim(PrimitiveType.Cube, s, p + new Vector3(0, h * 0.55f, 0) + dir * 0.66f, new Vector3(0.22f, 0.7f, 0.04f), Res.Emissive(rune, 1.6f));
                r.transform.rotation = Quaternion.LookRotation(dir);
            }
        }

        static void RuneCircle(Transform s, Vector3 c, float r)
        {
            int n = Mathf.Max(12, Mathf.RoundToInt(r * 4f));
            var m = Res.Emissive(rune, 1.3f);
            for (int i = 0; i < n; i++)
            {
                float a = i / (float)n * Mathf.PI * 2f;
                var seg = Res.Prim(PrimitiveType.Cube, s, c + new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r), new Vector3(0.12f, 0.02f, r * Mathf.PI * 2f / n * (i % 4 == 0 ? 0.5f : 0.85f)), m);
                seg.transform.rotation = Quaternion.Euler(0, -a * Mathf.Rad2Deg, 0);
            }
        }

        /// <summary>Socha orčího boha: kamenné kvádry, kostěné kly a rudé oči.</summary>
        static void Idol(Transform s, Vector3 p)
        {
            Res.Prim(PrimitiveType.Cube, s, p + new Vector3(0, 0.6f, 0), new Vector3(2.6f, 1.2f, 2.6f), basaltDark, true);
            Res.Prim(PrimitiveType.Cube, s, p + new Vector3(0, 2.6f, 0), new Vector3(1.6f, 2.8f, 1.2f), basalt, true);
            Res.Prim(PrimitiveType.Cube, s, p + new Vector3(0, 4.5f, 0), new Vector3(1.3f, 1.1f, 1.1f), basalt);
            for (int sx = -1; sx <= 1; sx += 2)
            {
                Res.Prim(PrimitiveType.Sphere, s, p + new Vector3(sx * 0.3f, 4.65f, -0.56f), Vector3.one * 0.18f, Res.Emissive(rune, 3f));
                var t = Res.MeshObj("tusk", Res.Cone(), s, p + new Vector3(sx * 0.42f, 4.05f, -0.5f), new Vector3(0.18f, 0.6f, 0.18f), Res.Lit(bone));
                t.transform.rotation = Quaternion.Euler(-20f, 0, sx * -15f);
            }
        }

        static void CorridorTorches(Transform root, Vector4 a)
        {
            bool alongX = (a.z - a.x) > (a.w - a.y);
            float len = alongX ? a.z - a.x : a.w - a.y;
            int n = Mathf.Max(1, Mathf.FloorToInt(len / 18f));
            for (int i = 0; i < n; i++)
            {
                float t = (i + 0.5f) / n;
                Vector3 p = alongX ? W(Mathf.Lerp(a.x, a.z, t), a.y + 0.6f) : W(a.x + 0.6f, Mathf.Lerp(a.y, a.w, t));
                Torch(root, p + Vector3.up * 3f, false);
            }
        }

        static void Torch(Transform parent, Vector3 p, bool big)
        {
            Color fire = big ? new Color(1f, 0.3f, 0.18f) : new Color(1f, 0.5f, 0.2f);
            Atmosphere.AddFire(p + Vector3.up * 0.3f, fire, MapIndex, big ? 3.2f : 2.2f);   // v0.21.0 (G1)
            Res.Prim(PrimitiveType.Cube, parent, p + new Vector3(0, -0.3f, 0), new Vector3(0.12f, 0.5f, 0.12f), new Color(0.25f, 0.16f, 0.1f));
            Res.Prim(PrimitiveType.Sphere, parent, p, new Vector3(0.3f, 0.4f, 0.3f), Res.Emissive(fire, 3f));
            var lg = new GameObject("torchLight");
            lg.transform.SetParent(parent, false);
            lg.transform.position = p + Vector3.up * 0.3f;
            var l = lg.AddComponent<Light>();
            l.type = LightType.Point; l.color = fire; l.range = big ? 20f : 13f; l.intensity = big ? 3.2f : 2.4f; l.shadows = LightShadows.None;
            lg.AddComponent<Flicker>();
        }

        class Flicker : MonoBehaviour
        {
            Light l; float baseI, seed;
            void Start() { l = GetComponent<Light>(); baseI = l.intensity; seed = Random.value * 10f; }
            void Update() { l.intensity = baseI * (0.85f + Mathf.PerlinNoise(Time.time * 3f, seed) * 0.3f); }
        }

        /// <summary>Trysky na stěnách u ohnivých pastí a praskliny ve stropě nad kameny (jen statické dekorace).</summary>
        static void TrapNozzles(Transform s)
        {
            foreach (var f in Fires)
            {
                float x = (f.x0 + f.x1) / 2f;
                foreach (float z in new[] { f.z0 + 0.3f, f.z1 - 0.3f })
                {
                    var p = W(x, z);
                    Res.Prim(PrimitiveType.Cube, s, p + new Vector3(0, 0.9f, 0), new Vector3(1.2f, 1.8f, 0.6f), basaltDark, true);
                    var mouth = Res.Prim(PrimitiveType.Cylinder, s, p + new Vector3(0, 1.1f, 0) + new Vector3(0, 0, z < (f.z0 + f.z1) / 2f ? 0.35f : -0.35f), new Vector3(0.45f, 0.1f, 0.45f), Res.Emissive(new Color(1f, 0.4f, 0.1f), 1.2f));
                    mouth.transform.rotation = Quaternion.Euler(90f, 0, 0);
                }
            }
        }

        // ------------------------------------------------------------------ boss Kharzul
        static int bossPhase;           // 0 = klid, 1–3 = fáze podle HP
        static float slamT, ringT, summonT, crackT;
        static int cracks;

        public static void OnBossSpawned()
        {
            bossPhase = 0; cracks = 0;
            ClearHazards(true);
            DungeonChest.Clear(true);
        }

        /// <summary>Odolnost bosse podle počtu hráčů v chrámu: každý další hráč = boss dostává o ~30 % menší zranění.</summary>
        public static float BossDamageTakenMul() => 1f / (1f + 0.45f * Mathf.Max(0, PlayersInTemple() - 1));

        /// <summary>Chování bosse (jen autorita, volá Monster v boji).</summary>
        public static void BossThink(Monster m, float dt)
        {
            if (m.state == MobState.Return || m.state == MobState.Idle)
            {
                if (bossPhase != 0)
                {
                    bossPhase = 0; cracks = 0; m.speedMul = m.cdMul = 1f;
                    ClearHazards(true);
                    Net.I?.HostSendHazard(new HazardMsg { k = -2 });
                }
                return;
            }
            float hp = m.HP01;
            bool hard = m.HardNow;   // v0.28.0 (H1)
            int phase = hp > 0.66f ? 1 : hp > 0.33f ? 2 : 3;
            if (phase != bossPhase)
            {
                bossPhase = phase;
                if (phase == 2) { BossShout(m, Loc.T("Kharzul: „Strážci, vstaňte!“")); Summon(m, 3); summonT = 14f; }
                if (phase == 3) { BossShout(m, Loc.T("Kharzul: „Pečeť se láme… celý chrám se zřítí s vámi!“")); m.speedMul = 1.35f; m.cdMul = 0.7f; crackT = 1f; }
                slamT = 2.5f; ringT = 3f;
            }
            slamT -= dt; ringT -= dt; summonT -= dt; crackT -= dt;
            // všechny fáze: plošný úder se značkou pod cílem
            if (slamT <= 0f && m.target != null)
            {
                slamT = phase == 1 ? 6.5f : phase == 2 ? 7.5f : 5f;
                var tp = m.target.Pos;
                SpawnHazard(HazardKind.Slam, tp, 0f, 5f, 1.4f, 0.2f, 0.35f);
                m.netAnim = 2;
            }
            if (phase >= 2)
            {
                // ohnivé kruhy kolem bosse (mezikruží – uvnitř i venku je bezpečno)
                if (ringT <= 0f)
                {
                    ringT = phase == 2 ? 6f : 5f;
                    var c = m.transform.position;
                    float r0 = Random.value < 0.5f ? 3f : 8f;
                    SpawnHazard(HazardKind.Fire, c, r0, r0 + 4.5f, 1.3f, 3f, 0.08f);
                    if (hard) SpawnHazard(HazardKind.Fire, c, r0 + 8f, r0 + 12f, 1.3f, 3f, 0.08f);   // bezpečný je jen pruh mezi kruhy
                }
                if (phase == 2 && summonT <= 0f) { summonT = 16f; Summon(m, 2); }
            }
            if (phase >= (hard ? 2 : 3) && crackT <= 0f && cracks < (hard ? 11 : 7))
            {
                // ničí arénu: kusy podlahy se propadnou a zůstane žhavá láva až do konce boje
                crackT = 8f;
                cracks++;
                var a = Random.insideUnitCircle * (ArenaRadius - 8f);
                var p = W(BossLocal.x + a.x, BossLocal.z + a.y);
                SpawnHazard(HazardKind.Lava, p, 0f, 4.5f, 2f, 9999f, 0.06f);
            }
        }

        static void BossShout(Monster m, string text)
        {
            ShowShout(text);
            Net.I?.HostSendHazard(new HazardMsg { k = -1, t = text });
        }

        static void ShowShout(string text)
        {
            var w = World.I;
            if (w != null && w.local != null && FloorAt(w.local.Pos) == 3) w.local.ch.Msg(text, new Color(1f, 0.4f, 0.35f));
        }

        /// <summary>v0.28.0: hláška všem hráčům na mapě (volá hostitel).</summary>
        public static void Shout(int map, string text)
        {
            ShowOn(map, text);
            Net.I?.HostSendHazard(new HazardMsg { k = -3, x = map, t = text });
        }

        static void ShowOn(int map, string text)
        {
            var w = World.I;
            if (w != null && w.local != null && WorldMap.At(w.local.Pos)?.index == map) w.local.ch.Msg(text, new Color(1f, 0.5f, 0.4f));
        }

        /// <summary>Klient: zóna nebo hláška bosse od hostu.</summary>
        public static void ReceiveHazard(HazardMsg m)
        {
            if (m.k == -2) { ClearHazards(true); return; }
            if (m.k == -3) { ShowOn(Mathf.RoundToInt(m.x), m.t); return; }
            if (m.k < 0) { ShowShout(m.t); return; }
            // hodiny hostitele zná klient jen z chrámu; mimo něj začíná zóna ve chvíli, kdy zpráva dorazí
            float start = Mathf.Abs(m.s - Clock) < 2f ? m.s : Clock;
            AddHazard((HazardKind)m.k, new Vector3(m.x, 0, m.z), m.r0, m.r1, start, m.w, m.d, m.p);
        }

        static void Summon(Monster m, int count)
        {
            var g = new MonsterGroup { center = m.transform.position, mobIds = new[] { "stone_guardian" }, temporary = true };
            int alive = 0;
            foreach (var mm in World.I.monsters.Values) if (mm != null && !mm.dead && mm.group != null && mm.group.temporary && mm.def.id == "stone_guardian" && FloorAt(mm.transform.position) == 3) alive++;
            for (int i = 0; i < count && alive < 6; i++, alive++)
            {
                float a = Random.Range(0, Mathf.PI * 2);
                Vector3 p = m.transform.position + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * Random.Range(4f, 7f);
                p = Dungeon.ClampInside(p, m.transform.position);
                var s = World.I.SpawnMonster("stone_guardian", WorldMap.GroundAt(p), g);
                if (s != null && m.target != null) s.SetTarget(m.target, false);
            }
            FX.Ring(m.transform.position, 6f, new Color(1f, 0.3f, 0.2f));
        }

        // ------------------------------------------------------------------ nebezpečné zóny (útoky bosse)
        public enum HazardKind { Slam = 0, Fire = 1, Lava = 2, Soul = 3, Rock = 4 }
        /// <summary>Jednorázový úder na konci varování (ostatní zóny zraňují, dokud trvají).</summary>
        static bool Blow(HazardKind k) => k == HazardKind.Slam || k == HazardKind.Soul || k == HazardKind.Rock;

        public class Hazard
        {
            public HazardKind kind;
            public Vector3 pos;
            public float r0, r1, start, warn, dur, pct;
            public bool hit;
            public float tickT;
            public GameObject vis;
            public Transform fill, rock;
        }

        static readonly List<Hazard> hazards = new List<Hazard>();
        public static int HazardCount => hazards.Count;
        public static int CountHazards(HazardKind k) { int n = 0; foreach (var h in hazards) if (h.kind == k) n++; return n; }

        /// <summary>Host vytvoří zónu a pošle ji klientům. warn = značka na zemi, pak dur sekund účinku (Slam: jednorázový úder).</summary>
        public static void SpawnHazard(HazardKind kind, Vector3 pos, float r0, float r1, float warn, float dur, float pct)
        {
            float start = Clock;
            AddHazard(kind, pos, r0, r1, start, warn, dur, pct);
            Net.I?.HostSendHazard(new HazardMsg { k = (int)kind, x = pos.x, z = pos.z, r0 = r0, r1 = r1, s = start, w = warn, d = dur, p = pct });
        }

        public static void AddHazard(HazardKind kind, Vector3 pos, float r0, float r1, float start, float warn, float dur, float pct)
        {
            var h = new Hazard { kind = kind, pos = WorldMap.GroundAt(pos), r0 = r0, r1 = r1, start = start, warn = warn, dur = dur, pct = pct };
            SoundCues.Add(kind == HazardKind.Slam ? SoundCues.Kind.Boss : SoundCues.Kind.Trap, h.pos);   // v0.25.1 (D4)
            h.vis = new GameObject("Hazard" + kind);
            h.vis.transform.position = h.pos + Vector3.up * 0.06f;
            Color edge = kind == HazardKind.Soul ? new Color(0.7f, 0.35f, 1f, 0.6f) : Blow(kind) ? new Color(1f, 0.25f, 0.15f, 0.55f) : new Color(1f, 0.45f, 0.1f, 0.5f);
            Res.MeshObj("edge", Annulus(Mathf.Max(0f, r1 - 0.25f), r1), h.vis.transform, Vector3.zero, Vector3.one, Res.Transparent(edge));
            if (r0 > 0f) Res.MeshObj("edgeIn", Annulus(r0, r0 + 0.25f), h.vis.transform, Vector3.zero, Vector3.one, Res.Transparent(edge));
            h.fill = Res.MeshObj("fill", Annulus(r0, r1), h.vis.transform, Vector3.up * 0.01f, Vector3.one, Res.Transparent(kind == HazardKind.Soul ? new Color(0.6f, 0.2f, 1f, 0.28f) : new Color(1f, 0.2f, 0.1f, 0.28f))).transform;
            h.fill.localScale = new Vector3(0.05f, 1f, 0.05f);
            if (kind == HazardKind.Rock)   // v0.28.0: balvan, který je při dopadu vidět
            {
                h.rock = Res.Prim(PrimitiveType.Cube, h.vis.transform, Vector3.up * 9f, new Vector3(1.5f, 1.3f, 1.6f), new Color(0.3f, 0.26f, 0.24f)).transform;
                h.rock.localRotation = Quaternion.Euler(pos.x * 40f, pos.z * 55f, 20f);
            }
            hazards.Add(h);
        }

        public static void ClearHazards(bool broadcastLava)
        {
            foreach (var h in hazards) if (h.vis != null) Object.Destroy(h.vis);
            hazards.Clear();
        }

        static readonly Dictionary<long, Mesh> annuli = new Dictionary<long, Mesh>();

        /// <summary>Plochý mezikruh (r0 = 0 → kruh) v rovině XZ.</summary>
        public static Mesh Annulus(float r0, float r1)
        {
            long key = Mathf.RoundToInt(r0 * 100f) * 100000L + Mathf.RoundToInt(r1 * 100f);
            if (annuli.TryGetValue(key, out var cached) && cached != null) return cached;
            const int n = 48;
            var v = new Vector3[n * 2]; var t = new int[n * 6];
            for (int i = 0; i < n; i++)
            {
                float a = i / (float)n * Mathf.PI * 2f;
                var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                v[i * 2] = d * r0; v[i * 2 + 1] = d * r1;
                int j = (i + 1) % n;
                t[i * 6] = i * 2; t[i * 6 + 1] = j * 2 + 1; t[i * 6 + 2] = i * 2 + 1;
                t[i * 6 + 3] = i * 2; t[i * 6 + 4] = j * 2; t[i * 6 + 5] = j * 2 + 1;
            }
            var m = new Mesh { name = "annulus", vertices = v, triangles = t };
            m.RecalculateNormals(); m.RecalculateBounds();
            annuli[key] = m;
            return m;
        }

        /// <summary>Každý snímek: vzhled zón a zranění lokálního hráče (každý klient si počítá sám sebe).</summary>
        public static void UpdateHazards(LocalPlayer lp, float dt)
        {
            float now = Clock;
            for (int i = hazards.Count - 1; i >= 0; i--)
            {
                var h = hazards[i];
                float t = now - h.start;
                if (t > h.warn + h.dur + 0.4f) { if (h.vis != null) Object.Destroy(h.vis); hazards.RemoveAt(i); continue; }
                if (h.vis == null) continue;
                bool active = t >= h.warn && t <= h.warn + h.dur;
                float k = t < h.warn ? Mathf.Clamp01(t / h.warn) : 1f;
                h.fill.localScale = h.r0 > 0f ? Vector3.one : new Vector3(Mathf.Max(0.05f, k), 1f, Mathf.Max(0.05f, k));
                if (h.rock != null) h.rock.localPosition = Vector3.up * Mathf.Lerp(9f, 0.4f, Mathf.Clamp01((t - h.warn + 0.4f) / 0.4f));
                if (active && !Blow(h.kind) && Random.value < dt * 6f)
                {
                    var a = Random.insideUnitCircle.normalized * Random.Range(Mathf.Max(0.3f, h.r0), h.r1);
                    FX.Burst(h.pos + new Vector3(a.x, 0.3f, a.y), h.kind == HazardKind.Lava ? new Color(1f, 0.35f, 0.08f) : new Color(1f, 0.55f, 0.15f), 3, 2.5f);
                }
                if (t >= h.warn && Blow(h.kind) && !h.hit)
                {
                    h.hit = true;
                    bool soul = h.kind == HazardKind.Soul, close = lp != null && (lp.transform.position - h.pos).sqrMagnitude < 30f * 30f;
                    FX.Ring(h.pos, h.r1, soul ? new Color(0.7f, 0.35f, 1f) : new Color(1f, 0.5f, 0.2f));
                    FX.Burst(h.pos + Vector3.up * 0.4f, soul ? new Color(0.7f, 0.4f, 1f) : new Color(0.6f, 0.5f, 0.45f), 18, 6f);
                    if (h.kind == HazardKind.Rock && close) Sfx.Play(SfxId.MetinBreak, 0.35f, h.pos);
                    if (close) CameraRig.Shake(h.kind == HazardKind.Slam ? 0.2f : 0.1f);
                    if (lp != null && Inside(h, lp.transform.position)) lp.TakeTrapDamage(h.pct, soul ? (SoulTree.In(h.pos) ? Loc.T("Padající plod") : Loc.T("Výbuch duše")) : h.kind == HazardKind.Rock ? Loc.T("Padající kámen") : SoulTree.In(h.pos) ? Loc.T("Kořeny ze země") : Loc.T("Úder Kharzula"));
                }
                if (active && !Blow(h.kind) && lp != null && Inside(h, lp.transform.position))
                {
                    h.tickT -= dt;
                    if (h.tickT <= 0f) { h.tickT = 0.5f; lp.TakeTrapDamage(h.pct, h.kind == HazardKind.Lava ? Loc.T("Láva") : SoulTree.In(h.pos) ? Loc.T("Trní") : Loc.T("Oheň")); }
                }
            }
        }

        static bool Inside(Hazard h, Vector3 p)
        {
            Vector3 d = p - h.pos; d.y = 0;
            float r = d.magnitude;
            return r >= h.r0 && r <= h.r1;
        }

        // ------------------------------------------------------------------ truhla po bossovi
        public static int killSerial;
        public static int lootedSerial = -1;
        static bool eligible;

        public static void OnBossDied()
        {
            killSerial++;
            bossPhase = 0;
            ClearHazards(true);
            var w = World.I;
            eligible = w != null && w.local != null && FloorAt(w.local.Pos) == 3;
            DungeonChest.Spawn(W(ChestLocal), killSerial, true);
            if (eligible)
            {
                w.local.ch.Msg(Loc.T("Kharzul padl! U oltáře se objevila truhla s odměnou. Až všichni chrám opustí, probudí se znovu."), new Color(1f, 0.8f, 0.4f));
                w.local.ch.Changed();
            }
        }

        public static bool CanLoot(int serial) => eligible && lootedSerial != serial;

        /// <summary>Vlastní odměna z truhly: výbava do Lv 60 s vyšším vylepšením (v0.29.0; výbava pečeti padá v těžké verzi a v Lese šepotů) a šance na Knihu mistrovství.</summary>
        public static List<ItemInstance> RollLoot(int job, out int yang)
        {
            var list = new List<ItemInstance>();
            yang = Random.Range(150000, 250001);
            list.Add(new ItemInstance("red_potion_l", 10));
            string[] gear = { DB.ForJob("obsidian_sword", job), "obsidian_plate", "temple_shield", DB.ForJob("obsidian_sword", job) };
            list.Add(new ItemInstance(gear[Random.Range(0, gear.Length)], 1, Random.Range(3, 7)));
            if (Random.value < 0.35f) list.Add(new ItemInstance(Random.value < 0.5f ? "rune_helmet" : "rune_shoes", 1, Random.Range(2, 6)));
            if (Random.value < 0.15f) list.Add(new ItemInstance("master_book"));
            var table = new (string id, int count, int weight)[]
            {
                ("precious_gem", 1, 30), ("reinforce_item", 1, 20), ("enchant_item", 1, 20), ("blessing_scroll", 2, 20), ("mat_black_ore", 5, 10), ("focus_rune", 1, 12), ("ancient_rune", 1, 3),
            };
            int total = 0; foreach (var t in table) total += t.weight;
            int pick = Random.Range(0, total);
            foreach (var t in table) { if (pick < t.weight) { list.Add(new ItemInstance(t.id, t.count)); break; } pick -= t.weight; }
            return list;
        }
    }

    /// <summary>Pasti, páky, dveře a zóny bosse – běží každý snímek (vizuál jen když je hráč v chrámu).</summary>
    public class TempleRuntime : MonoBehaviour
    {
        GameObject[] rockMarks, rocks; bool[] rockHit;
        GameObject[] fireMarks, fireFlames; Light[] fireLights; float[] fireTick;
        float sendT;

        void Start()
        {
            int n = Temple.Rocks.Length;
            rockMarks = new GameObject[n]; rocks = new GameObject[n]; rockHit = new bool[n];
            for (int i = 0; i < n; i++)
            {
                var p = WorldMap.GroundAt(Temple.W(Temple.Rocks[i].p));
                rockMarks[i] = Res.MeshObj("rockMark", Temple.Annulus(0f, Temple.RockRadius), transform, p + Vector3.up * 0.05f, Vector3.one, Res.Transparent(new Color(1f, 0.2f, 0.1f, 0.35f)));
                rocks[i] = new GameObject("rock");
                rocks[i].transform.SetParent(transform, false);
                Res.Prim(PrimitiveType.Cube, rocks[i].transform, Vector3.zero, new Vector3(1.6f, 1.2f, 1.4f), new Color(0.24f, 0.21f, 0.22f)).transform.localRotation = Quaternion.Euler(20f, 35f, 10f);
                Res.Prim(PrimitiveType.Cube, rocks[i].transform, new Vector3(0.4f, 0.3f, 0.2f), new Vector3(0.9f, 0.8f, 0.9f), new Color(0.3f, 0.26f, 0.27f)).transform.localRotation = Quaternion.Euler(-15f, 10f, 30f);
                rocks[i].SetActive(false); rockMarks[i].SetActive(false);
            }
            int f = Temple.Fires.Length;
            fireMarks = new GameObject[f]; fireFlames = new GameObject[f]; fireLights = new Light[f]; fireTick = new float[f];
            for (int i = 0; i < f; i++)
            {
                var j = Temple.Fires[i];
                var c = WorldMap.GroundAt(Temple.W((j.x0 + j.x1) / 2f, (j.z0 + j.z1) / 2f));
                fireMarks[i] = Res.Prim(PrimitiveType.Cube, transform, c + Vector3.up * 0.04f, new Vector3(j.x1 - j.x0, 0.02f, j.z1 - j.z0), Res.Transparent(new Color(1f, 0.45f, 0.1f, 0.3f)));
                fireFlames[i] = new GameObject("flames");
                fireFlames[i].transform.SetParent(transform, false);
                fireFlames[i].transform.position = c;
                // jazyky plamenů (kužely) přes celou šířku chodby: rudé venku, žluté jádro
                int nk = Mathf.Max(3, Mathf.RoundToInt((j.z1 - j.z0) / 1.6f));
                var outer = Res.Emissive(new Color(1f, 0.32f, 0.06f), 1.4f);
                var inner = Res.Emissive(new Color(1f, 0.7f, 0.25f), 1.2f);
                for (int k = 0; k < nk; k++)
                {
                    float z = Mathf.Lerp(j.z0 + 0.7f, j.z1 - 0.7f, k / (float)(nk - 1)) + Temple.Origin.z - c.z;
                    float hgt = 1.6f + (k % 3) * 0.45f;
                    Res.MeshObj("flame", Res.Cone(), fireFlames[i].transform, new Vector3((k % 2 - 0.5f) * 0.6f, 0, z), new Vector3(0.9f, hgt, 0.9f), outer);
                    Res.MeshObj("core", Res.Cone(), fireFlames[i].transform, new Vector3((k % 2 - 0.5f) * 0.6f, 0, z), new Vector3(0.45f, hgt * 0.6f, 0.45f), inner);
                }
                var lg = new GameObject("fireLight");
                lg.transform.SetParent(fireFlames[i].transform, false);
                lg.transform.localPosition = new Vector3(0, 2f, 0);
                fireLights[i] = lg.AddComponent<Light>();
                fireLights[i].type = LightType.Point; fireLights[i].color = new Color(1f, 0.5f, 0.15f); fireLights[i].range = 12f; fireLights[i].intensity = 4f; fireLights[i].shadows = LightShadows.None;
                fireMarks[i].SetActive(false); fireFlames[i].SetActive(false);
            }
        }

        void Update()
        {
            var w = World.I;
            if (w == null) return;
            float dt = Time.deltaTime;
            // host: hodiny a stav pák/dveří pro klienty jednou za sekundu
            if (w.authority)
            {
                sendT -= dt;
                if (sendT <= 0f) { sendT = 1f; Temple.BroadcastState(); }
            }
            var lp = w.local;
            bool here = lp != null && WorldMap.At(lp.transform.position).index == Temple.MapIndex;
            if (Temple.door != null) Temple.door.SetOpen(Temple.DoorOpen);
            for (int i = 0; i < 2; i++) if (Temple.levers[i] != null) Temple.levers[i].SetOn(Temple.LeverOn(i));
            if (!here) { HideTraps(); return; }
            Vector3 pp = lp.transform.position;
            // padající kameny
            for (int i = 0; i < Temple.Rocks.Length; i++)
            {
                var r = Temple.Rocks[i];
                var p = rockMarks[i].transform.position;
                bool near = (p - pp).sqrMagnitude < 60f * 60f;
                float t = Temple.TrapT(r.period, r.phase);
                bool warn = t < Temple.RockWarn;
                bool fall = t >= Temple.RockWarn && t < Temple.RockWarn + Temple.RockFall;
                bool lie = t >= Temple.RockWarn + Temple.RockFall && t < Temple.RockWarn + 1.2f;
                rockMarks[i].SetActive(near && (warn || fall));
                if (warn) { float k = 0.15f + 0.85f * t / Temple.RockWarn; rockMarks[i].transform.localScale = new Vector3(k, 1f, k); rockHit[i] = false; }
                if (warn && (p - pp).sqrMagnitude < 14f * 14f) SoundCues.Add(SoundCues.Kind.Trap, p, "rock" + i);   // v0.25.1 (D4)
                rocks[i].SetActive(near && (fall || lie));
                if (fall) rocks[i].transform.position = p + Vector3.up * Mathf.Lerp(9f, 0.6f, (t - Temple.RockWarn) / Temple.RockFall);
                if (lie)
                {
                    rocks[i].transform.position = p + Vector3.up * 0.6f;
                    if (!rockHit[i])
                    {
                        rockHit[i] = true;
                        if (near)
                        {
                            FX.Burst(p + Vector3.up * 0.5f, new Color(0.5f, 0.45f, 0.42f), 14, 5f);
                            if ((p - pp).sqrMagnitude < 15f * 15f) CameraRig.Shake(0.12f);
                            Sfx.Play(SfxId.MetinBreak, 0.35f, p);
                        }
                        Vector3 d = pp - p; d.y = 0;
                        if (d.magnitude < Temple.RockRadius && !lp.IsDead) lp.TakeTrapDamage(Temple.RockDamage, Loc.T("Padající kámen"));
                    }
                }
            }
            // ohnivé trysky
            for (int i = 0; i < Temple.Fires.Length; i++)
            {
                var j = Temple.Fires[i];
                var c = fireMarks[i].transform.position;
                bool near = (c - pp).sqrMagnitude < 60f * 60f;
                float t = Temple.TrapT(j.period, j.phase);
                bool warn = t < Temple.FireWarn;
                bool burn = t >= Temple.FireWarn && t < Temple.FireWarn + Temple.FireBurn;
                fireMarks[i].SetActive(near && (warn || burn));
                fireFlames[i].SetActive(near && burn);
                if (warn && (c - pp).sqrMagnitude < 14f * 14f) SoundCues.Add(SoundCues.Kind.Trap, c, "fire" + i);   // v0.25.1 (D4)
                if (burn && near)
                {
                    float fl = 0.85f + Mathf.PerlinNoise(Time.time * 8f, i) * 0.3f;
                    fireFlames[i].transform.localScale = new Vector3(1f, fl, 1f);
                    fireLights[i].intensity = 3f + fl * 2f;
                }
                Vector3 lpl = pp - Temple.Origin;
                bool inside = lpl.x >= j.x0 && lpl.x <= j.x1 && lpl.z >= j.z0 && lpl.z <= j.z1;
                if (burn && inside && !lp.IsDead)
                {
                    fireTick[i] -= dt;
                    if (fireTick[i] <= 0f) { fireTick[i] = Temple.FireTick; lp.TakeTrapDamage(Temple.FireTickDamage, Loc.T("Oheň")); }
                }
                else fireTick[i] = 0f;
            }
        }

        void HideTraps()
        {
            if (rockMarks == null) return;
            foreach (var g in rockMarks) if (g.activeSelf) g.SetActive(false);
            foreach (var g in rocks) if (g.activeSelf) g.SetActive(false);
            foreach (var g in fireMarks) if (g.activeSelf) g.SetActive(false);
            foreach (var g in fireFlames) if (g.activeSelf) g.SetActive(false);
        }
    }

    /// <summary>Kamenné dveře s rudými runami; po přepnutí obou pák zajedou do podlahy.</summary>
    public class TempleDoor : MonoBehaviour
    {
        float baseY; float k;

        public static TempleDoor Create(Transform parent, Vector3 center, float width)
        {
            center = WorldMap.GroundAt(center);
            var go = new GameObject("TempleDoor");
            go.transform.SetParent(parent, false);
            go.transform.position = center;
            var d = go.AddComponent<TempleDoor>();
            d.baseY = center.y;
            Res.Prim(PrimitiveType.Cube, go.transform, new Vector3(0, 3.2f, 0), new Vector3(width + 0.6f, 6.4f, 1.6f), new Color(0.16f, 0.13f, 0.15f));
            for (int i = -1; i <= 1; i++)
                Res.Prim(PrimitiveType.Cube, go.transform, new Vector3(i * 2.6f, 3.4f, -0.82f), new Vector3(0.3f, 3.2f, 0.06f), Res.Emissive(new Color(1f, 0.22f, 0.16f), 1.8f));
            var ring = Res.Prim(PrimitiveType.Cylinder, go.transform, new Vector3(0, 4.6f, -0.84f), new Vector3(2.2f, 0.04f, 2.2f), Res.Emissive(new Color(1f, 0.3f, 0.2f), 1.4f));
            ring.transform.localRotation = Quaternion.Euler(90f, 0, 0);
            return d;
        }

        public void SetOpen(bool open)
        {
            float target = open ? 1f : 0f;
            if (Mathf.Approximately(k, target)) return;
            k = Mathf.MoveTowards(k, target, Time.deltaTime * 0.6f);
            var p = transform.position; p.y = baseY - k * 6.6f;
            transform.position = p;
        }
    }

    /// <summary>Páka ve Síni pák. Kliknutím k ní hráč dojde a přepne ji (rozhoduje host).</summary>
    public class TempleLever : MonoBehaviour
    {
        public int index;
        Transform handle, marker, ring; Light glow;
        Material runeMat, ringMat, gemMat;
        bool lastOn = true; float pulse;

        static void Emit(Material m, Color c, float k)
        {
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            m.SetColor("_EmissionColor", c * k);
        }
        static readonly Color Red = new Color(1f, 0.3f, 0.2f), Green = new Color(0.4f, 1f, 0.5f);

        /// <summary>v0.27.0: páka, která na první pohled láká k použití – kamenný podstavec s žhnoucí runou, kovová
        /// vidlice s osou, rukojeť s koženým úchopem, nad ní pulzující krystal a na zemi kruh. Po přepnutí zezelená a ztichne.</summary>
        public static TempleLever Create(Transform parent, Vector3 pos, int index)
        {
            pos = WorldMap.GroundAt(pos);
            var go = new GameObject("TempleLever" + index);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var l = go.AddComponent<TempleLever>();
            l.index = index;
            Color stone = new Color(0.24f, 0.21f, 0.23f), stoneD = new Color(0.17f, 0.15f, 0.16f), iron = new Color(0.32f, 0.3f, 0.3f), brass = new Color(0.78f, 0.6f, 0.3f);
            var t = go.transform;
            // stupňovitý podstavec
            Res.Prim(PrimitiveType.Cube, t, new Vector3(0, 0.12f, 0), new Vector3(1.7f, 0.24f, 1.7f), stoneD);
            Res.Prim(PrimitiveType.Cube, t, new Vector3(0, 0.55f, 0), new Vector3(1.2f, 0.7f, 1.2f), stone);
            Res.Prim(PrimitiveType.Cube, t, new Vector3(0, 0.95f, 0), new Vector3(1.36f, 0.12f, 1.36f), stoneD);
            // žhnoucí runa vpředu i vzadu (kosočtverec)
            l.runeMat = new Material(Res.Emissive(Red, 1.6f));   // vlastní kopie – Res.Emissive je sdílený
            foreach (float z in new[] { -0.61f, 0.61f })
            {
                var r = Res.Prim(PrimitiveType.Cube, t, new Vector3(0, 0.56f, z), new Vector3(0.3f, 0.3f, 0.03f), l.runeMat);
                r.transform.localRotation = Quaternion.Euler(0, 0, 45f);
            }
            // drážka v horní desce a kovová vidlice s osou
            Res.Prim(PrimitiveType.Cube, t, new Vector3(0, 1.015f, 0), new Vector3(0.22f, 0.02f, 1.0f), new Color(0.05f, 0.04f, 0.05f));
            foreach (float x in new[] { -0.2f, 0.2f })
                Res.Prim(PrimitiveType.Cube, t, new Vector3(x, 1.2f, 0), new Vector3(0.07f, 0.4f, 0.34f), iron);
            var axle = Res.Prim(PrimitiveType.Cylinder, t, new Vector3(0, 1.25f, 0), new Vector3(0.12f, 0.24f, 0.12f), brass);
            axle.transform.localRotation = Quaternion.Euler(0, 0, 90f);
            // rukojeť: kovová tyč, kožený úchop, mosazná hlavice
            l.handle = Res.Pivot("handle", t, new Vector3(0, 1.25f, 0));
            Res.Prim(PrimitiveType.Cylinder, l.handle, new Vector3(0, 0.55f, 0), new Vector3(0.11f, 0.55f, 0.11f), iron);
            Res.Prim(PrimitiveType.Cylinder, l.handle, new Vector3(0, 1.0f, 0), new Vector3(0.16f, 0.2f, 0.16f), new Color(0.35f, 0.2f, 0.1f));
            Res.Prim(PrimitiveType.Sphere, l.handle, new Vector3(0, 1.26f, 0), Vector3.one * 0.26f, Res.Lit(brass, 0.6f));
            // kruh na zemi a vznášející se krystal nad pákou – ukazují, že se s pákou dá něco dělat
            l.ringMat = new Material(Res.Emissive(Red, 1.2f));
            l.ring = Res.Pivot("ring", t, new Vector3(0, 0.03f, 0));
            for (int k = 0; k < 12; k++)
            {
                float a = k * Mathf.PI * 2f / 12f;
                var seg = Res.Prim(PrimitiveType.Cube, l.ring, new Vector3(Mathf.Cos(a) * 1.25f, 0, Mathf.Sin(a) * 1.25f), new Vector3(0.12f, 0.03f, 0.5f), l.ringMat);
                seg.transform.localRotation = Quaternion.Euler(0, -a * Mathf.Rad2Deg, 0);
            }
            l.gemMat = new Material(Res.Emissive(Red, 2.2f));
            l.marker = Res.Pivot("marker", t, new Vector3(0, 3.1f, 0));
            var gem = Res.Prim(PrimitiveType.Cube, l.marker, Vector3.zero, new Vector3(0.24f, 0.24f, 0.24f), l.gemMat);
            gem.transform.localRotation = Quaternion.Euler(45f, 0, 45f);
            var tip = Res.Prim(PrimitiveType.Cube, l.marker, new Vector3(0, -0.32f, 0), new Vector3(0.12f, 0.12f, 0.12f), l.gemMat);
            tip.transform.localRotation = Quaternion.Euler(45f, 0, 45f);
            var lg = new GameObject("glow"); lg.transform.SetParent(t, false); lg.transform.localPosition = new Vector3(0, 2f, 0);
            l.glow = lg.AddComponent<Light>(); l.glow.type = LightType.Point; l.glow.range = 6f; l.glow.intensity = 0.8f; l.glow.color = Red;
            l.handle.localRotation = Quaternion.Euler(-40f, 0, 0);
            var col = go.AddComponent<BoxCollider>();
            col.isTrigger = true; col.size = new Vector3(1.8f, 3.4f, 1.8f); col.center = new Vector3(0, 1.7f, 0);
            go.layer = 2;
            return l;
        }

        public void SetOn(bool on)
        {
            handle.localRotation = Quaternion.Slerp(handle.localRotation, Quaternion.Euler(on ? 50f : -40f, 0, 0), Time.deltaTime * 8f);
            pulse += Time.deltaTime;
            float p = on ? 1f : 0.55f + 0.45f * Mathf.Sin(pulse * 4f);
            Color c = on ? Green : Red;
            glow.color = c;
            glow.intensity = on ? 2.5f : 0.6f + 0.6f * p;
            if (on != lastOn || !on)
            {
                Emit(runeMat, c, 1.6f * p);
                Emit(ringMat, c, on ? 0.8f : 1.4f * p);
                Emit(gemMat, c, 2.2f * p);
            }
            lastOn = on;
            // krystal se vznáší a točí, dokud páka čeká; po přepnutí klesne a zmenší se
            marker.localPosition = new Vector3(0, (on ? 2.7f : 3.1f) + Mathf.Sin(pulse * 2f) * (on ? 0.03f : 0.15f), 0);
            marker.localRotation = Quaternion.Euler(0, pulse * (on ? 20f : 90f), 0);
            marker.localScale = Vector3.one * Mathf.MoveTowards(marker.localScale.x, on ? 0.6f : 1f, Time.deltaTime * 2f);
            ring.localScale = Vector3.one * (on ? 1f : 1f + 0.06f * Mathf.Sin(pulse * 4f));
        }

        public void Pull(LocalPlayer p)
        {
            if (Temple.DoorOpen) { p.ch.Msg(Loc.T("Dveře už jsou otevřené.")); return; }
            Temple.RequestLever(index, p);
            bool party = Temple.PlayersOnFloor(2) >= 2;
            p.ch.Msg(party ? Loc.T("Páka přepnuta! Druhou páku musí spolubojovník přepnout současně (do 2 s).")
                           : Loc.T("Páka přepnuta! Rychle k druhé páce – vydrží jen pár sekund."), new Color(1f, 0.85f, 0.5f));
            FX.Burst(transform.position + Vector3.up * 1.4f, new Color(1f, 0.4f, 0.25f), 8, 3f);
        }
    }
}
