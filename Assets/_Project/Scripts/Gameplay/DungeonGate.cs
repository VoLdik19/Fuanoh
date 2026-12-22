using UnityEngine;

namespace M2
{
    /// <summary>
    /// v0.19.0: vchody do dungeonů s NPC strážcem (místo Teleportéra).
    ///  • Podzemí Nevreth – kamenná krypta u brány do Reeky na jihu mapy Soden (vně hradeb).
    ///  • Doly Černé rudy – štola ve skále a chatka strážce na severovýchodě Údolí Puertono.
    /// Strážce vysvětlí, co v dungeonu je a od jakého levelu, a na přání hráče ho přenese dovnitř.
    /// Okolí vchodu je srovnané (<see cref="Flatten"/>) a bezpečné (monstra sem nechodí ani se nespawnují).
    /// Východy a oživení po smrti v dungeonu vedou zpět ke vchodu (<see cref="Arrive"/>).
    /// </summary>
    public static class DungeonGate
    {
        public const float SafeRadius = 14f, FlatInner = 11f, FlatOuter = 26f;

        /// <summary>Vchod: mapa, kde stojí, lokální poloha budovy a natočení její přední strany (0 = k +Z).</summary>
        static Vector3 LocalOf(int dungeon) => dungeon == SoulTree.MapIndex ? new Vector3(0, 0, 16f) : dungeon == Mine.MapIndex ? new Vector3(250f, 0, 250f) : new Vector3(18f, 0, -184f);
        static float YawOf(int dungeon) => dungeon == SoulTree.MapIndex ? 180f : dungeon == Mine.MapIndex ? 225f : 270f;
        public static int MapOf(int dungeon) => dungeon == SoulTree.MapIndex ? Forest.MapIndex : dungeon == Mine.MapIndex ? WorldMap.ValleyIndex : 1;
        public static readonly int[] Dungeons = { Dungeon.MapIndex, Mine.MapIndex, SoulTree.MapIndex };

        static Vector3 MapOrigin(int map) => new Vector3(map * WorldMap.MapSpacing, 0, 0);
        public static Vector3 Center(int dungeon) => MapOrigin(MapOf(dungeon)) + LocalOf(dungeon);
        static Quaternion Rot(int dungeon) => Quaternion.Euler(0, YawOf(dungeon), 0);
        /// <summary>Kde stojí strážce (před vchodem).</summary>
        public static Vector3 GuardPos(int dungeon) => WorldMap.GroundAt(Center(dungeon) + Rot(dungeon) * new Vector3(2.4f, 0, 5f));
        /// <summary>Kam hráč dorazí při odchodu z dungeonu nebo po oživení.</summary>
        public static Vector3 Arrive(int dungeon) => WorldMap.GroundAt(Center(dungeon) + Rot(dungeon) * new Vector3(-1.5f, 0, 8.5f));

        public static string GuardName(int dungeon) => dungeon == SoulTree.MapIndex ? Loc.T("Strážkyně stromu") : dungeon == Mine.MapIndex ? Loc.T("Strážce dolů") : Loc.T("Strážce podzemí");

        /// <summary>Je bod (světově) v bezpečném kruhu u některého vchodu?</summary>
        public static bool SafeAt(Vector3 world) => GateAt(world) >= 0;

        /// <summary>Dungeon, u jehož vchodu bod (světově) leží, jinak -1.</summary>
        public static int GateAt(Vector3 world)
        {
            foreach (var d in Dungeons)
            {
                Vector3 v = world - Center(d); v.y = 0;
                if (v.sqrMagnitude < SafeRadius * SafeRadius) return d;
            }
            return -1;
        }

        public static bool NearGate(Vector3 world, float r)
        {
            foreach (var d in Dungeons)
            {
                Vector3 v = world - Center(d); v.y = 0;
                if (v.sqrMagnitude < r * r) return true;
            }
            return false;
        }

        /// <summary>Srovná terén kolem vchodu (lokální souřadnice mapy). raw = výška terénu bez vchodu.</summary>
        public static float Flatten(int mapIndex, float x, float z, float h, System.Func<float, float, float> raw)
        {
            foreach (var d in Dungeons)
            {
                if (MapOf(d) != mapIndex) continue;
                var c = LocalOf(d);
                float dist = Mathf.Sqrt((x - c.x) * (x - c.x) + (z - c.z) * (z - c.z));
                if (dist >= FlatOuter) continue;
                float hc = raw(c.x, c.z);
                h = Mathf.Lerp(hc, h, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(FlatInner, FlatOuter, dist)));
            }
            return h;
        }

        // ------------------------------------------------------------------ vstup
        public static string Description(int dungeon)
        {
            if (dungeon == SoulTree.MapIndex)
                return Loc.T("Za mnou se otevírá Strom duší. Cesta vede z kořenů dutinou kmene a po větvích až na vrchol koruny. Hlídají ji strážci větví, bludné plamínky a kořenáči. Nahoře bdí Eldrun, strážce lesa – a ten už nepozná přítele od nepřítele.\n\nVstup je od levelu 70. Nechoď sám.");
            if (dungeon == Mine.MapIndex)
                return Loc.T("Za mnou jsou Doly Černé rudy. Kostěný klan tam dole těží rudu pro orky a hlídají ho kopáči, vrhači, rudní golemi a dozorci. Na konci štol sedí jejich pán Hrudar.\n\nVstup je od levelu 35. Jakmile vstoupíš, máš 15 minut, abys Hrudara porazil. Čím rychleji, tím lepší truhla: zlatá do 7 minut, stříbrná do 10, bronzová do 15. Nejlépe jdi s partou.");
            return Loc.T("Tahle krypta vede do Podzemí Nevreth, starého vězení pod říší. V chodbách číhají stínoví vlci, strážci, lučištníci a kamenní drtiči. V trůnní síni čeká Morvak, pán Nevrethu.\n\nVstup je od levelu 20 a jen pro ty, kdo vědí, co leží pod námi (úkol „Co je pod námi“). Kdo je u Morvakova pádu, dostane truhlu s odměnou.");
        }

        public static string Question(int dungeon) => Loc.T("Chceš vstoupit?");

        /// <summary>Strážce přenese hráče dovnitř (vrací false a důvod, když to nejde).</summary>
        public static bool TryEnter(LocalPlayer p, int dungeon, out string why, bool hard = false)
        {
            why = null;
            if (dungeon == SoulTree.MapIndex)
            {
                if (!SoulTree.CanEnter(p, out why)) return false;
                SoulTree.Enter(p);
                return true;
            }
            if (dungeon == Mine.MapIndex)
            {
                if (!Mine.CanEnter(p, out why)) return false;
                HardMode.Request(p, dungeon, hard, () => Mine.Enter(p));   // v0.28.0 (H1)
                return true;
            }
            if (p.ch.data.level < Dungeon.MinLevel) { why = Loc.T("Do Podzemí Nevreth tě pustím až od levelu 20."); return false; }
            if (!p.ch.data.nevrethUnlocked) { why = Loc.T("Nevreth je zapečetěný. Nejdřív zjisti, co leží pod Reekou (úkol „Co je pod námi“)."); return false; }
            HardMode.Request(p, dungeon, hard, () => EnterNevreth(p));
            return true;
        }

        static void EnterNevreth(LocalPlayer p)
        {
            p.TeleportTo(Dungeon.W(Dungeon.EntranceLocal.x + Random.Range(-2f, 2f), Dungeon.EntranceLocal.z + Random.Range(-1f, 1f)), 0f);
            p.ch.Msg(Loc.T("Sestoupil jsi do Podzemí Nevreth. Na konci chodeb čeká Morvak, pán Nevrethu."), new Color(0.75f, 0.6f, 1f));
            Sfx.Play(SfxId.Teleport);
            Net.I?.SendPlayerState(p, true);
        }

        // ------------------------------------------------------------------ stavba
        static readonly Color timber = new Color(0.36f, 0.24f, 0.13f), timberDark = new Color(0.24f, 0.16f, 0.09f);
        static readonly Color rock = new Color(0.33f, 0.3f, 0.28f), rockDark = new Color(0.22f, 0.2f, 0.19f);
        static readonly Color stone = new Color(0.46f, 0.43f, 0.4f), stoneDark = new Color(0.3f, 0.28f, 0.27f);

        /// <summary>Postaví vchody, které stojí na mapě mapIndex (volá stavba obsahu mapy).</summary>
        public static System.Collections.IEnumerator BuildFor(int mapIndex, Transform parent, World w)
        {
            foreach (var d in Dungeons)
            {
                if (MapOf(d) != mapIndex) continue;
                var root = new GameObject("DungeonGate " + d).transform;
                root.SetParent(parent, false);
                var statics = new GameObject("GateStatic").transform;
                statics.SetParent(root, false);
                if (d == SoulTree.MapIndex)
                {
                    var sg = Npc.Create(root, NpcKind.DungeonGuard, GuardName(d), GuardPos(d), YawOf(d) + 15f, new Color(0.2f, 0.42f, 0.36f), null, "npc_old_woman");
                    sg.gateDungeon = d;
                    w.npcs.Add(sg);
                    continue;   // vchod je v samotném stromu (Forest.Build)
                }
                if (d == Mine.MapIndex) BuildMine(root, statics); else BuildCrypt(root, statics);
                var g = Npc.Create(root, NpcKind.DungeonGuard, GuardName(d), GuardPos(d), YawOf(d) + 20f, d == Mine.MapIndex ? new Color(0.42f, 0.3f, 0.2f) : new Color(0.28f, 0.24f, 0.38f), null, "npc_soden_guard");
                g.gateDungeon = d;
                g.rig.SetEquipment(d == Mine.MapIndex ? "battle_sword" : "full_moon_sword", 0, null, 0, "horned_helmet", "lion_shield");
                w.npcs.Add(g);
                yield return MeshMerge.Steps(statics);
                StaticBatchingUtility.Combine(statics.gameObject);
            }
        }

        static Transform Part(Transform s, PrimitiveType t, Vector3 c, Quaternion rot, Vector3 local, Vector3 size, Material m, bool col = false, Vector3 euler = default)
        {
            var g = Res.Prim(t, s, c + rot * local, size, m, col).transform;
            g.rotation = rot * Quaternion.Euler(euler);
            return g;
        }
        static Transform Part(Transform s, PrimitiveType t, Vector3 c, Quaternion rot, Vector3 local, Vector3 size, Color col, bool collide = false, Vector3 euler = default)
            => Part(s, t, c, rot, local, size, Res.Lit(col), collide, euler);

        /// <summary>Štola ve skále: skalní výchoz, dřevěná výdřeva, tmavý vstup, koleje s vozíkem, lucerny; vedle chatka strážce.</summary>
        static void BuildMine(Transform root, Transform s)
        {
            int d = Mine.MapIndex;
            var c = WorldMap.GroundAt(Center(d));
            var rot = Rot(d);
            // skalní výchoz za vchodem (vyšší vzadu, ať to vypadá jako svah hory)
            Part(s, PrimitiveType.Cube, c, rot, new Vector3(0, 2.6f, -3.4f), new Vector3(9f, 6f, 6f), rock, true, new Vector3(0, 4f, 0));
            Part(s, PrimitiveType.Cube, c, rot, new Vector3(-4.2f, 1.8f, -2.6f), new Vector3(4f, 4.6f, 5f), rockDark, true, new Vector3(6f, 22f, 4f));
            Part(s, PrimitiveType.Cube, c, rot, new Vector3(4.4f, 1.5f, -2.4f), new Vector3(4.2f, 4f, 5f), rockDark, true, new Vector3(-5f, -18f, -3f));
            Part(s, PrimitiveType.Cube, c, rot, new Vector3(0.6f, 5.4f, -4.6f), new Vector3(6f, 2.4f, 4.4f), rock, false, new Vector3(8f, 30f, 6f));
            // tmavý otvor a výdřeva
            Part(s, PrimitiveType.Cube, c, rot, new Vector3(0, 1.45f, -0.35f), new Vector3(2.6f, 2.9f, 0.1f), Res.Lit(new Color(0.03f, 0.025f, 0.03f), 0f));
            for (int sd = -1; sd <= 1; sd += 2)
                Part(s, PrimitiveType.Cube, c, rot, new Vector3(sd * 1.5f, 1.6f, -0.1f), new Vector3(0.34f, 3.2f, 0.34f), timber, true);
            Part(s, PrimitiveType.Cube, c, rot, new Vector3(0, 3.3f, -0.1f), new Vector3(3.8f, 0.36f, 0.42f), timberDark);
            Part(s, PrimitiveType.Cube, c, rot, new Vector3(0, 3.62f, -0.1f), new Vector3(1.4f, 0.32f, 0.08f), new Color(0.62f, 0.5f, 0.32f));   // cedule
            // koleje ven ze štoly a vozík
            for (int sd = -1; sd <= 1; sd += 2)
                Part(s, PrimitiveType.Cube, c, rot, new Vector3(sd * 0.55f, 0.07f, 2.4f), new Vector3(0.09f, 0.08f, 5.4f), new Color(0.2f, 0.2f, 0.22f));
            for (float z = 0.2f; z < 5f; z += 1.2f)
                Part(s, PrimitiveType.Cube, c, rot, new Vector3(0, 0.03f, z), new Vector3(1.5f, 0.06f, 0.26f), timberDark);
            Part(s, PrimitiveType.Cube, c, rot, new Vector3(0, 0.62f, 3.6f), new Vector3(0.9f, 0.6f, 1.3f), timber);
            Part(s, PrimitiveType.Cube, c, rot, new Vector3(0, 0.98f, 3.6f), new Vector3(0.72f, 0.14f, 1.05f), Res.Emissive(new Color(0.5f, 0.28f, 0.85f), 0.6f));   // svítící ruda
            // lucerny po stranách vchodu
            VillageBuilder.Lantern(s, root, WorldMap.GroundAt(c + rot * new Vector3(-2.6f, 0, 1.2f)), true);
            VillageBuilder.Lantern(s, root, WorldMap.GroundAt(c + rot * new Vector3(2.6f, 0, 1.2f)), false);
            // chatka strážce vedle štoly
            VillageBuilder.House(s, WorldMap.GroundAt(c + rot * new Vector3(-8.4f, 0, 2.2f)), YawOf(d) + 90f, new Color(0.42f, 0.28f, 0.18f), 4.2f, 3.6f);
            Props.Place("barrel", s, WorldMap.GroundAt(c + rot * new Vector3(4f, 0, 2f)), 0f, 1f, Color.white, 0.32f, 1f);
            Props.Place("barrel", s, WorldMap.GroundAt(c + rot * new Vector3(4.7f, 0, 2.6f)), 40f, 0.9f, Color.white, 0.3f, 1f);
        }

        /// <summary>Kamenná krypta: sokl, zdi, tmavá střecha, fialově svítící vstup se schody dolů, dvě pánve s ohněm.</summary>
        static void BuildCrypt(Transform root, Transform s)
        {
            int d = Dungeon.MapIndex;
            var c = WorldMap.GroundAt(Center(d));
            var rot = Rot(d);
            var purple = new Color(0.62f, 0.3f, 1f);
            Part(s, PrimitiveType.Cube, c, rot, new Vector3(0, 0.25f, -1f), new Vector3(7f, 0.6f, 7f), stoneDark, true);
            Part(s, PrimitiveType.Cube, c, rot, new Vector3(0, 2f, -1.6f), new Vector3(5.6f, 3.2f, 5.2f), stone, true);
            var roof = Res.MeshObj("cryptRoof", Res.Roof(), s, c + rot * new Vector3(0, 3.55f, -1.6f), new Vector3(7f, 1.7f, 6.6f), Res.Lit(new Color(0.2f, 0.18f, 0.26f), 0.3f));
            roof.transform.rotation = rot;
            // rohové pilíře
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    Part(s, PrimitiveType.Cube, c, rot, new Vector3(sx * 2.85f, 1.9f, -1.6f + sz * 2.65f), new Vector3(0.5f, 3.4f, 0.5f), stoneDark);
            // vstup: tmavý otvor, rám, svítící runa nad ním
            Part(s, PrimitiveType.Cube, c, rot, new Vector3(0, 1.55f, 1.02f), new Vector3(1.9f, 2.4f, 0.1f), Res.Lit(new Color(0.03f, 0.02f, 0.05f), 0f));
            for (int sd = -1; sd <= 1; sd += 2)
                Part(s, PrimitiveType.Cube, c, rot, new Vector3(sd * 1.15f, 1.55f, 1.06f), new Vector3(0.35f, 2.7f, 0.3f), stoneDark);
            Part(s, PrimitiveType.Cube, c, rot, new Vector3(0, 2.95f, 1.06f), new Vector3(2.7f, 0.35f, 0.32f), stoneDark);
            Part(s, PrimitiveType.Cube, c, rot, new Vector3(0, 2.95f, 1.24f), new Vector3(0.5f, 0.2f, 0.04f), Res.Emissive(purple, 2.5f));
            Part(s, PrimitiveType.Cube, c, rot, new Vector3(0, 0.9f, 1f), new Vector3(1.7f, 1.3f, 0.06f), Res.Emissive(purple * 0.5f, 0.8f));   // slabá záře zevnitř
            // schody k vchodu
            for (int i = 0; i < 3; i++)
                Part(s, PrimitiveType.Cube, c, rot, new Vector3(0, 0.08f + i * 0.12f, 2.6f - i * 0.45f), new Vector3(2.6f, 0.16f + i * 0.24f, 0.5f), stone);
            // pánve s fialovým ohněm
            for (int sd = -1; sd <= 1; sd += 2)
            {
                var bp = WorldMap.GroundAt(c + rot * new Vector3(sd * 2.4f, 0, 3.2f));
                Res.Prim(PrimitiveType.Cylinder, s, bp + Vector3.up * 0.45f, new Vector3(0.22f, 0.45f, 0.22f), stoneDark);
                Res.Prim(PrimitiveType.Cylinder, s, bp + Vector3.up * 0.95f, new Vector3(0.7f, 0.08f, 0.7f), stoneDark);
                Res.Prim(PrimitiveType.Sphere, root, bp + Vector3.up * 1.15f, new Vector3(0.36f, 0.5f, 0.36f), Res.Emissive(purple, 3.5f));
                VillageBuilder.AddLight(root, bp + Vector3.up * 1.6f, purple, 9f, 2.2f);
            }
        }
    }
}
