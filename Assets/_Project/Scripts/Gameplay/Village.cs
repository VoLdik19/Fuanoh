using System.Collections.Generic;
using UnityEngine;

namespace M2
{
    public enum NpcKind { Blacksmith, WeaponShop, ArmorShop, GeneralStore, Guard, Villager, Teleporter, SkillTeacher, OldWoman, Storekeeper, Stablemaster, DungeonGuard, NoticeBoard, Fisherman, Miner, ArenaMaster, Cook }

    public class Npc : MonoBehaviour
    {
        public NpcKind kind;
        public string npcName;
        public string[] shopItems;
        public HumanoidRig rig;
        /// <summary>v0.19.0: strážce vchodu – do kterého dungeonu (index mapy) pouští, jinak -1.</summary>
        public int gateDungeon = -1;
        /// <summary>v0.29.1: značka úkolu (! / ?), počítá ji GameUI 4× za sekundu.</summary>
        [System.NonSerialized] public Quests.Mark mark;
        float idleT;
        Transform staff;   // hůl Teleportéra / Stařenky: stojí svisle a jen sleduje ruku (nejde skrz předloktí)

        static Transform MakeStaff(Npc n)
        {
            var s = new GameObject("staff").transform;
            s.SetParent(n.transform, false);
            n.staff = s;
            return s;
        }

        public static Npc Create(Transform parent, NpcKind kind, string name, Vector3 pos, float rotY, Color c, string[] shop = null, string model = null)
        {
            var go = new GameObject("NPC " + name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0, rotY, 0);
            var n = go.AddComponent<Npc>();
            n.kind = kind; n.npcName = name; n.shopItems = shop;
            n.rig = HumanoidRig.Build(go.transform, c, c * 0.5f, 1f);
            // model z Blenderu (Models/Humans/npc_*); oblečení už má v sobě, z primitiv zůstanou jen věci v rukou
            bool m = model != null && n.rig.UseModel("Models/Humans/" + model);
            if (kind == NpcKind.Teleporter)
            {
                // dlouhý plášť a hůl s modrým krystalem
                if (!m) Res.Prim(PrimitiveType.Cube, n.rig.torso, new Vector3(0, -0.2f, 0), new Vector3(0.6f, 0.9f, 0.4f), c * 0.8f);
                var st = MakeStaff(n);
                Res.Prim(PrimitiveType.Cylinder, st, new Vector3(0, -0.12f, 0), new Vector3(0.055f, 0.85f, 0.055f), new Color(0.35f, 0.22f, 0.1f));   // 1,7 m, ruka ve 2/3
                Res.Prim(PrimitiveType.Cylinder, st, new Vector3(0, 0.62f, 0), new Vector3(0.09f, 0.05f, 0.09f), new Color(0.75f, 0.6f, 0.25f));    // kovové pouzdro
                Res.Prim(PrimitiveType.Sphere, st, new Vector3(0, 0.76f, 0), Vector3.one * 0.17f, Res.Emissive(new Color(0.4f, 0.8f, 1f), 2f));
            }
            if (kind == NpcKind.SkillTeacher)
            {
                // starý mistr: dlouhý šat, bílé vousy a svitek
                if (!m)
                {
                    Res.Prim(PrimitiveType.Cube, n.rig.torso, new Vector3(0, -0.25f, 0), new Vector3(0.62f, 1f, 0.42f), c * 0.8f);
                    Res.Prim(PrimitiveType.Cube, n.rig.head, new Vector3(0, -0.08f, 0.13f), new Vector3(0.16f, 0.22f, 0.05f), new Color(0.92f, 0.92f, 0.9f));
                }
                Res.Prim(PrimitiveType.Cylinder, n.rig.weaponHolder, new Vector3(0, 0.1f, 0), new Vector3(0.1f, 0.2f, 0.1f), new Color(0.9f, 0.85f, 0.65f));
            }
            if (kind == NpcKind.OldWoman)
            {
                // shrbená stařenka: šátek, šedé vlasy, hůl
                n.rig.torso.localRotation = Quaternion.Euler(18f, 0, 0);
                if (!m)
                {
                    Res.Prim(PrimitiveType.Cube, n.rig.torso, new Vector3(0, -0.3f, 0), new Vector3(0.6f, 0.9f, 0.42f), c * 0.85f);
                    Res.Prim(PrimitiveType.Sphere, n.rig.head, new Vector3(0, 0.16f, -0.02f), new Vector3(0.34f, 0.28f, 0.34f), new Color(0.75f, 0.74f, 0.72f));
                    Res.Prim(PrimitiveType.Sphere, n.rig.head, new Vector3(0, 0.2f, -0.03f), new Vector3(0.36f, 0.22f, 0.36f), new Color(0.5f, 0.25f, 0.3f));
                }
                var st = MakeStaff(n);
                Res.Prim(PrimitiveType.Cylinder, st, new Vector3(0, -0.38f, 0), new Vector3(0.05f, 0.5f, 0.05f), new Color(0.4f, 0.27f, 0.14f));
                Res.Prim(PrimitiveType.Sphere, st, new Vector3(0, 0.12f, 0), new Vector3(0.08f, 0.07f, 0.08f), new Color(0.32f, 0.2f, 0.1f));   // suk nahoře
                go.transform.localScale = Vector3.one * 0.9f;
            }
            if (kind == NpcKind.Storekeeper)
            {
                // kniha se záznamy o uložených věcech
                Res.Prim(PrimitiveType.Cube, n.rig.weaponHolder, new Vector3(0, 0.02f, 0.08f), new Vector3(0.16f, 0.04f, 0.22f), new Color(0.45f, 0.18f, 0.12f));
                Res.Prim(PrimitiveType.Cube, n.rig.weaponHolder, new Vector3(0, 0.02f, 0.08f), new Vector3(0.14f, 0.045f, 0.2f), new Color(0.92f, 0.88f, 0.78f));
            }
            if (kind == NpcKind.Guard) n.rig.SetEquipment("bamboo_sword", 0, null, 0, "iron_helmet", "round_shield");
            if (kind == NpcKind.Blacksmith)
            {
                // zástěra a kladivo
                if (!m) Res.Prim(PrimitiveType.Cube, n.rig.torso, new Vector3(0, 0.15f, 0.16f), new Vector3(0.45f, 0.7f, 0.02f), new Color(0.3f, 0.2f, 0.12f));
                Res.Prim(PrimitiveType.Cube, n.rig.weaponHolder, new Vector3(0, 0, 0.25f), new Vector3(0.05f, 0.05f, 0.5f), new Color(0.35f, 0.22f, 0.1f));
                Res.Prim(PrimitiveType.Cube, n.rig.weaponHolder, new Vector3(0, 0, 0.5f), new Vector3(0.18f, 0.12f, 0.12f), new Color(0.3f, 0.3f, 0.32f));
            }
            n.rig.SetArmorColor(c);
            var col = go.AddComponent<CapsuleCollider>();
            col.isTrigger = true; col.radius = 0.6f; col.height = 2f; col.center = new Vector3(0, 1f, 0);
            go.layer = 2;
            // pevná překážka, aby hráč neprocházel skrz NPC
            var block = new GameObject("block");
            block.transform.SetParent(go.transform, false);
            var bc = block.AddComponent<CapsuleCollider>();
            bc.radius = 0.35f; bc.height = 2f; bc.center = new Vector3(0, 1f, 0);
            return n;
        }

        /// <summary>
        /// v0.20.0 (Q8): nástěnka s denním úkolem – „NPC“ bez postavy (rig = null): dva kůly, stříška, deska s připíchnutými vzkazy.
        /// </summary>
        public static Npc CreateBoard(Transform parent, Vector3 pos, float rotY)
        {
            var go = new GameObject("NPC " + Loc.T("Nástěnka"));
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0, rotY, 0);
            var n = go.AddComponent<Npc>();
            n.kind = NpcKind.NoticeBoard; n.npcName = Loc.T("Nástěnka");
            var t = go.transform;
            Color wood = new Color(0.42f, 0.28f, 0.15f), dark = new Color(0.3f, 0.2f, 0.11f), roof = new Color(0.5f, 0.22f, 0.15f);
            foreach (float x in new[] { -0.95f, 0.95f })
            {
                Res.Prim(PrimitiveType.Cube, t, new Vector3(x, 1.2f, 0), new Vector3(0.14f, 2.4f, 0.14f), dark);
                Res.Prim(PrimitiveType.Cube, t, new Vector3(x, 0.06f, 0), new Vector3(0.3f, 0.12f, 0.3f), new Color(0.45f, 0.45f, 0.43f));   // kámen pod kůlem
            }
            Res.Prim(PrimitiveType.Cube, t, new Vector3(0, 1.45f, 0), new Vector3(1.8f, 1.15f, 0.07f), wood);   // deska
            Res.Prim(PrimitiveType.Cube, t, new Vector3(0, 2.07f, 0), new Vector3(1.95f, 0.09f, 0.12f), dark);
            Res.Prim(PrimitiveType.Cube, t, new Vector3(0, 0.84f, 0), new Vector3(1.95f, 0.09f, 0.12f), dark);
            var r1 = Res.Prim(PrimitiveType.Cube, t, new Vector3(0, 2.5f, 0.2f), new Vector3(2.3f, 0.06f, 0.62f), roof);
            r1.transform.localRotation = Quaternion.Euler(-32f, 0, 0);
            var r2 = Res.Prim(PrimitiveType.Cube, t, new Vector3(0, 2.5f, -0.2f), new Vector3(2.3f, 0.06f, 0.62f), roof);
            r2.transform.localRotation = Quaternion.Euler(32f, 0, 0);
            // vzkazy: papíry různé velikosti, jeden (denní úkol) svítí, ať je vidět z dálky
            var papers = new (float x, float y, float w, float h, float rot)[] { (-0.55f, 1.62f, 0.42f, 0.5f, -4f), (0.05f, 1.55f, 0.36f, 0.44f, 3f), (0.55f, 1.7f, 0.34f, 0.3f, -2f), (0.45f, 1.22f, 0.4f, 0.32f, 5f), (-0.4f, 1.15f, 0.3f, 0.26f, 2f) };
            for (int i = 0; i < papers.Length; i++)
            {
                var p = papers[i];
                var mat = i == 1 ? Res.Emissive(new Color(1f, 0.88f, 0.55f), 0.6f) : Res.Lit(new Color(0.88f, 0.84f, 0.72f));
                var pg = Res.Prim(PrimitiveType.Cube, t, new Vector3(p.x, p.y, 0.045f), new Vector3(p.w, p.h, 0.01f), mat);
                pg.transform.localRotation = Quaternion.Euler(0, 0, p.rot);
                Res.Prim(PrimitiveType.Sphere, t, new Vector3(p.x, p.y + p.h * 0.4f, 0.055f), Vector3.one * 0.04f, new Color(0.7f, 0.15f, 0.12f));   // připínáček
            }
            var col = go.AddComponent<BoxCollider>();
            col.isTrigger = true; col.center = new Vector3(0, 1.3f, 0); col.size = new Vector3(2.1f, 2.6f, 1f);
            go.layer = 2;
            var block = new GameObject("block");
            block.transform.SetParent(go.transform, false);
            var bc = block.AddComponent<BoxCollider>();
            bc.center = new Vector3(0, 1.2f, 0); bc.size = new Vector3(2.1f, 2.4f, 0.3f);
            return n;
        }

        void LateUpdate()
        {
            if (staff == null || rig == null || rig.weaponHolder == null) return;
            staff.position = rig.weaponHolder.position + transform.forward * 0.02f;
            staff.rotation = transform.rotation * Quaternion.Euler(4f, 0, -3f);   // skoro svisle, mírně dopředu a od těla
        }

        // ---------- v0.21.0 (G2): jemné animace – dýchání, rozhlížení, otočení k hráči, gesta ----------
        /// <summary>Kovář: vršek kovadliny (jiskry při úderu kladivem).</summary>
        public Vector3? anvilTop;
        float baseYaw = float.NaN, lookT, lookYaw, lookPitch, gestT, gestDur;
        float hammerT = -1f;
        public static int TestSparks, TestAnvil;

        void Update()
        {
            float dt = Time.deltaTime;
            idleT += dt;
            if (rig == null) return;   // nástěnka
            if (float.IsNaN(baseYaw))
            {
                baseYaw = transform.eulerAngles.y;
                rig.npcIdle = true;
                rig.npcSeed = (npcName.GetHashCode() & 1023) * 0.37f;
                // v0.27.1: šaty jsou součást trupu – při předklonu 14° se lem posunul o 21 cm dozadu a vpředu vylezly boty
                rig.npcLean = kind == NpcKind.OldWoman ? 6f : 0f;
                lookT = Random.Range(0.5f, 3f); gestT = Random.Range(4f, 9f);
            }
            var pl = World.I != null ? World.I.local : null;
            bool talking = GameUI.I != null && GameUI.I.TalkingTo == this;
            Vector3 to = pl != null ? pl.transform.position - transform.position : Vector3.zero; to.y = 0f;
            float dist = to.magnitude;
            float fromBase = dist > 0.01f ? Mathf.DeltaAngle(baseYaw, Quaternion.LookRotation(to).eulerAngles.y) : 0f;

            // kovář buší do kovadliny (při rozhovoru přestane); při dopadu kladiva odletí jiskry
            if (kind == NpcKind.Blacksmith)
            {
                if (!talking && !rig.Attacking && idleT > 1.4f) { idleT = 0f; rig.PlayAttack(10, 0.75f); hammerT = 0f; }
                if (hammerT >= 0f)
                {
                    float before = hammerT; hammerT += dt;
                    if (before < 0.49f && hammerT >= 0.49f && anvilTop.HasValue && pl != null && dist < 40f)   // v hlavním menu hráč není → ticho
                    {
                        Sfx.Play(SfxId.Anvil, 0.5f, anvilTop.Value);   // v0.27.1: zvuk přesně při dopadu kladiva
                        TestAnvil++;
                    }
                    if (before < 0.49f && hammerT >= 0.49f && anvilTop.HasValue && Atmosphere.I != null && dist < 40f)
                    {
                        Atmosphere.I.SparkBurst(anvilTop.Value, Random.Range(5, 10));
                        TestSparks++;
                    }
                    if (hammerT > 0.8f) hammerT = -1f;
                }
            }

            // tělo: při rozhovoru se natočí k hráči (nejvýš o 35°, ať nevrazí do pultu), pak se vrátí
            float bodyTarget = talking ? baseYaw + Mathf.Clamp(fromBase, -35f, 35f) : baseYaw;
            float yawNow = transform.eulerAngles.y;
            if (Mathf.Abs(Mathf.DeltaAngle(yawNow, bodyTarget)) > 0.2f)
                transform.rotation = Quaternion.Euler(0, Mathf.MoveTowardsAngle(yawNow, bodyTarget, 80f * dt), 0);

            // hlava: blízký hráč (nebo ten, kdo mluví) dostane pohled, jinak se NPC občas rozhlédne
            lookT -= dt;
            if (lookT <= 0f)
            {
                bool guard = kind == NpcKind.Guard || kind == NpcKind.DungeonGuard;
                lookT = Random.Range(2.5f, 6.5f);
                lookYaw = Random.value < 0.35f ? 0f : Random.Range(guard ? -38f : -26f, guard ? 38f : 26f);
                lookPitch = Random.Range(-3f, 5f);
            }
            float hy = lookYaw, hp = lookPitch;
            if (kind == NpcKind.Blacksmith && !talking) { hy = 0f; hp = 22f; }   // kovář kouká na kovadlinu
            if (pl != null && (talking || (dist < 7f && dist > 0.5f)))
            {
                float rel = Mathf.DeltaAngle(transform.eulerAngles.y, Quaternion.LookRotation(to).eulerAngles.y);
                if (talking || Mathf.Abs(rel) < 100f) { hy = Mathf.Clamp(rel, -55f, 55f); hp = dist < 2.5f ? 6f : 2f; }
            }
            rig.npcHeadYaw = hy; rig.npcHeadPitch = hp;

            // gesta: obchodník občas nabídne zboží, Skladník a Mistr dovedností nahlédnou do knihy / svitku
            int gk = kind == NpcKind.WeaponShop || kind == NpcKind.ArmorShop || kind == NpcKind.GeneralStore ? 1
                   : kind == NpcKind.Storekeeper || kind == NpcKind.SkillTeacher ? 2 : 0;
            if (gk != 0)
            {
                rig.npcGestureKind = gk;
                gestT -= dt;
                bool want = gestT < 0f && gestT > -gestDur;
                if (gestT <= -gestDur) { gestT = Random.Range(7f, 14f); gestDur = gk == 1 ? Random.Range(1.4f, 2.2f) : Random.Range(2.5f, 4f); }
                if (gk == 1 && !(talking || dist < 12f)) want = false;   // nabízí jen, když je někdo poblíž
                rig.npcGesture = Mathf.MoveTowards(rig.npcGesture, want ? 1f : 0f, dt * 2.2f);
                if (gk == 2 && rig.npcGesture > 0.5f && !talking) { rig.npcHeadPitch = 16f; rig.npcHeadYaw = -8f; }
            }
        }

        public string Greeting
        {
            get
            {
                switch (kind)
                {
                    case NpcKind.Blacksmith: return Loc.T("Chceš vylepšit svou zbraň nebo zbroj? Dej mi ji, ale pamatuj: ne každé vylepšení se podaří. Když se nepovede, předmět se rozpadne… pokud nemáš Svitek ochrany.");
                    case NpcKind.WeaponShop: return Loc.T("Vítej, bojovníku! Mám ty nejlepší meče v celé vesnici.");
                    case NpcKind.ArmorShop: return Loc.T("Bez dobré zbroje daleko nedojdeš. Podívej se, co mám.");
                    case NpcKind.GeneralStore: return Loc.T("Lektvary, svitky a šperky! Za rozumné ceny, samozřejmě.");
                    case NpcKind.Guard:
                        if (WorldMap.At(transform.position).IsKaleth) return Loc.T("Vítej v Kalethu, poutníku. Ve městě se nebojuje – kdo chce měřit síly, ať jde do arény na severozápadě. A k Pohřebišti kolosů na severu choď jen se silnou družinou.");
                        if (WorldMap.At(transform.position).IsForest) return Loc.T("Ticho. Slyšíš to? Les si šeptá. Drž se cest a nevěř stromu, který stojí moc blízko – některé jen spí. Uprostřed roste Strom duší a ten se bouří nejvíc.");
                        if (WorldMap.At(transform.position).index == 1) return Loc.T("Vítej v Sodenu, bojovníku. Za hradbami řádí Rudé tesáky, bojovníci Popelavé mlhy a Kostěný klan. Jejich náčelník se skrývá v severovýchodních výšinách.");
                        return Loc.T("Zdravím, cizinče. Okolí vesnice je plné divé zvěře a kolem se objevují podivné kameny Fuanoh…");
                    case NpcKind.SkillTeacher: return Loc.T("Jsem Mistr dovedností. Každý bojovník si na levelu 5 musí zvolit svou cestu – jednu ze dvou škol svého povolání. Volba je trvalá, tak vybírej moudře.");
                    case NpcKind.OldWoman: return Loc.T("Ach, mladý bojovníku… Leccos jsem za ta léta viděla. Jestli lituješ cesty, kterou sis vybral, umím tě ji nechat zapomenout. Ale zadarmo to není.");
                    case NpcKind.Storekeeper: return Loc.T("Vítej u skladu! Co tu uložíš, to na tebe počká – a dostanou se k tomu i tvé ostatní postavy. Mám pro tebe pět přihrádek.");
                    case NpcKind.Teleporter:
                        if (WorldMap.At(transform.position).IsKaleth) return Loc.T("Vítej v Přístavu Kaleth! Mohu tě přenést zpátky do vesnic nebo do Údolí Puertono. Kam si přeješ cestovat?");
                        if (WorldMap.At(transform.position).IsForest) return Loc.T("Vítej v Lese šepotů. Dál už tě přenést nemůžu, kameny tu mezi kořeny neudržíš. Mohu tě vrátit do vesnic, do Údolí Puertono nebo do Přístavu Kaleth.");
                        if (WorldMap.At(transform.position).IsValley) return Loc.T("Vítej na okraji Údolí Puertono. Tady jsou orkové nejslabší, směrem k chrámu uprostřed sílí. Mohu tě přenést do vesnic nebo k dalším tábořištím v údolí.");
                        return Loc.T("Mohu tě přenést do jiné vesnice říše, do Údolí Puertono (od levelu 30), do Přístavu Kaleth (od levelu 40) nebo do Lesa šepotů (od levelu 60). Do podzemí tě pustí strážci u vchodů. Kam si přeješ cestovat?");
                    case NpcKind.DungeonGuard: return DungeonGate.Description(gateDungeon);
                    case NpcKind.NoticeBoard: return Loc.T("Na nástěnce visí vzkazy od vesničanů. Jeden je čerstvý – rada vesnice za něj slibuje odměnu. Každý den visí nový.");
                    case NpcKind.Fisherman: return Loc.T("Moře živí celý Kaleth. Kup si prut a návnadu, postav se na kraj mola nebo na pláž čelem k vodě a použij prut. Až se splávek potopí, hned zasekni a pak drž rybu v zeleném poli. Čím víc chytíš, tím lepší rybář budeš.");
                    case NpcKind.Miner: return Loc.T("Tenhle lom je plný rudy – měď, stříbro, zlato a kdo umí, najde i Černou rudu. Kup si krumpáč a klikni na žílu. Vzácnější žíly ti povolí až zkušenost.");
                    case NpcKind.ArenaMaster: return Loc.T("Vítej v aréně! Uvnitř stačí kliknout na jiného bojovníka a souboj začne hned, bez vyzývání. Kdo padne, neztrácí nic než čest. Mimo arénu se ve městě nebojuje.");
                    case NpcKind.Cook: return Loc.T("Ryba z moře, kus masa z lovu a trocha koření – a hned se líp bojuje! Přines mi suroviny a uvařím ti. Sníst ale zvládneš jen jedno jídlo najednou.");
                    case NpcKind.Stablemaster: return Loc.T("Pěšky je to po říši daleko, viď? Mám tu koně pro ty, kdo se osvědčí.");
                }
                return Loc.T("Krásný den, že?");
            }
        }
    }

    /// <summary>Staví vesnici Jongan (asijské domy, palisáda, NPC, lucerny) a stromy v okolí.</summary>
    public static class VillageBuilder
    {
        static readonly Color plaster = new Color(0.88f, 0.84f, 0.75f);
        static readonly Color wood = new Color(0.42f, 0.27f, 0.16f);
        static readonly Color darkWood = new Color(0.28f, 0.18f, 0.11f);
        static readonly Color roofBlue = new Color(0.25f, 0.3f, 0.38f);
        static readonly Color roofRed = new Color(0.55f, 0.18f, 0.14f);
        static readonly Color stone = new Color(0.55f, 0.53f, 0.5f);

        /// <summary>Bedny a sudy za Skladníkem (pos = místo NPC, rotY = kam NPC kouká).</summary>
        public static void StoreCrates(Transform statics, WorldMap map, Vector3 pos, float rotY)
        {
            var rot = Quaternion.Euler(0, rotY, 0);
            Vector3 P(float x, float z) => map.Ground(map.origin + pos + rot * new Vector3(x, 0, z));
            // v0.11: sudy, bedny a pytle z Blenderu za Skladníkem
            if (Props.Has("crate"))
            {
                Vector3 Y(float x, float z, float up) => P(x, z) + Vector3.up * up;
                Props.Place("crate", statics, Y(-0.95f, -1.35f, 0), rotY + 8f, 1f, Color.white, 0.4f, 0.8f);
                Props.Place("crate", statics, Y(-0.9f, -1.3f, 0.7f), rotY - 14f, 0.75f, Color.white);
                Props.Place("crate", statics, Y(-0.1f, -1.75f, 0), rotY + 30f, 0.85f, Color.white, 0.35f, 0.7f);
                Props.Place("barrel", statics, Y(0.8f, -1.35f, 0), rotY, 1f, Color.white, 0.32f, 1f);
                Props.Place("barrel", statics, Y(1.45f, -1.0f, 0), rotY + 40f, 0.9f, Color.white, 0.3f, 1f);
                Props.Place("sack", statics, Y(0.15f, -1.05f, 0), rotY + 70f, 1f, Color.white);
                Props.Place("sack", statics, Y(-1.6f, -0.85f, 0), rotY - 20f, 0.9f, Color.white);
                return;
            }
            var crate = new Color(0.55f, 0.4f, 0.24f);
            var c1 = Res.Prim(PrimitiveType.Cube, statics, P(-0.9f, -1.3f) + Vector3.up * 0.35f, Vector3.one * 0.7f, crate, true);
            c1.transform.rotation = rot * Quaternion.Euler(0, 10f, 0);
            var c2 = Res.Prim(PrimitiveType.Cube, statics, P(-0.85f, -1.25f) + Vector3.up * 0.95f, Vector3.one * 0.5f, crate * 0.9f, true);
            c2.transform.rotation = rot * Quaternion.Euler(0, -15f, 0);
            var c3 = Res.Prim(PrimitiveType.Cube, statics, P(0.1f, -1.5f) + Vector3.up * 0.3f, new Vector3(0.8f, 0.6f, 0.6f), crate * 0.8f, true);
            c3.transform.rotation = rot;
            Res.Prim(PrimitiveType.Cylinder, statics, P(1.1f, -1.2f) + Vector3.up * 0.45f, new Vector3(0.55f, 0.45f, 0.55f), new Color(0.45f, 0.3f, 0.18f), true);
            Res.Prim(PrimitiveType.Cylinder, statics, P(1.1f, -1.2f) + Vector3.up * 0.45f, new Vector3(0.58f, 0.04f, 0.58f), new Color(0.3f, 0.3f, 0.32f));
        }

        public static System.Collections.IEnumerator Build(Transform parent, World w)
        {
            var root = new GameObject("Village").transform;
            root.SetParent(parent, false);
            var statics = new GameObject("Static").transform;
            statics.SetParent(root, false);
            yield return null;
            var map = w.map;

            // domy dokola náměstí, mimo cesty
            float[] angles = { 22, 48, 68, 112, 135, 158, 202, 228, 248, 292, 315, 338 };
            yield return null;
            for (int i = 0; i < angles.Length; i++)
            {
                float a = angles[i] * Mathf.Deg2Rad;
                float r = (i % 2 == 0) ? 26f : 21f;
                Vector3 p = new Vector3(Mathf.Sin(a) * r, 0, Mathf.Cos(a) * r);
                float rot = angles[i] + 180f;
                House(statics, map.Ground(p), rot, i % 3 == 0 ? roofRed : roofBlue, 5f + (i % 3), 4f + (i % 2));
            }
            // náměstí: studna, vlajky
            // v0.29.1: studna stojí stranou – střed náměstí, kde se postavy objevují, zůstává volný
            Vector3 well = map.Ground(WellPos);
            yield return null;
            Res.Prim(PrimitiveType.Cylinder, statics, well + new Vector3(0, 0.4f, 0), new Vector3(2.4f, 0.4f, 2.4f), stone, true);
            yield return null;
            Res.Prim(PrimitiveType.Cylinder, statics, well + new Vector3(0, 0.82f, 0), new Vector3(1.9f, 0.02f, 1.9f), new Color(0.2f, 0.35f, 0.5f));
            yield return null;
            for (int i = 0; i < 2; i++)
            {
                float x = i == 0 ? -1.1f : 1.1f;
                Res.Prim(PrimitiveType.Cube, statics, well + new Vector3(x, 1.5f, 0), new Vector3(0.15f, 2.2f, 0.15f), wood);
            }
            yield return null;
            Res.MeshObj("wellRoof", Res.Roof(), statics, well + new Vector3(0, 2.5f, 0), new Vector3(3f, 1f, 2f), Res.Lit(roofRed));
            yield return null;
            foreach (var fp in new[] { new Vector3(-6, 0, 6), new Vector3(6, 0, 6), new Vector3(-6, 0, -6), new Vector3(6, 0, -6) })
            {
                Res.Prim(PrimitiveType.Cylinder, statics, fp + new Vector3(0, 3.5f, 0), new Vector3(0.12f, 3.5f, 0.12f), darkWood, true);
                Res.Prim(PrimitiveType.Cube, statics, fp + new Vector3(0.55f, 5.6f, 0), new Vector3(1f, 1.4f, 0.03f), new Color(0.75f, 0.1f, 0.08f));
            }
            // palisáda se 4 branami
            yield return null;
            Palisade(statics, map);
            // lucerny
            yield return null;
            for (int i = 0; i < 8; i++)
            {
                float a = (i * 45f + 22.5f) * Mathf.Deg2Rad;
                Vector3 p = map.Ground(new Vector3(Mathf.Sin(a) * 12f, 0, Mathf.Cos(a) * 12f));
                Lantern(statics, root, p, i % 2 == 0);
            }
            // kovárna
            Vector3 forge = new Vector3(-14f, 0, 8f);
            yield return null;
            Forge(statics, map.Ground(forge), 137f, stone);   // v0.21.0 (G2): výheň z Blenderu, předkem ke kováři
            // kovadlina (model z Blenderu) přímo před kovářem; výheň zůstává
            if (Props.Place("anvil", statics, map.Ground(forge + new Vector3(1.95f, 0, -2.45f)), 240f, 1.1f, Color.white, 0.35f, 1f) == null)
                Res.Prim(PrimitiveType.Cube, statics, forge + new Vector3(2.2f, 0.45f, 0.8f), new Vector3(0.9f, 0.9f, 0.5f), new Color(0.2f, 0.2f, 0.22f), true);
            yield return null;
            Props.Place("barrel", statics, map.Ground(forge + new Vector3(2.3f, 0, 0.8f)), 0f, 1f, Color.white, 0.32f, 1f);
            AddLight(root, forge + Vector3.up * 1.6f, new Color(1f, 0.5f, 0.2f), 9f, 2.5f);
            // stánky
            yield return null;
            Stall(statics, new Vector3(12f, 0, 9f), 60f, new Color(0.7f, 0.2f, 0.15f));
            yield return null;
            Stall(statics, new Vector3(14f, 0, -6f), 110f, new Color(0.2f, 0.4f, 0.6f));
            yield return null;
            Stall(statics, new Vector3(-12f, 0, -9f), 240f, new Color(0.6f, 0.5f, 0.15f));

            // NPC
            yield return null;
            var smith = Npc.Create(root, NpcKind.Blacksmith, Loc.T("Kovář"), map.Ground(forge + new Vector3(1.5f, 0, -1.6f)), 150f, new Color(0.45f, 0.3f, 0.2f), null, "npc_blacksmith");
            smith.anvilTop = map.Ground(forge + new Vector3(1.95f, 0, -2.45f)) + Vector3.up * 0.9f;   // v0.21.0 (G2): jiskry z kovadliny
            yield return null;
            w.npcs.Add(smith);
            yield return null;
            w.npcs.Add(Npc.Create(root, NpcKind.WeaponShop, Loc.T("Obchodník se zbraněmi"), map.Ground(new Vector3(11f, 0, 7.5f)), 235f, new Color(0.6f, 0.2f, 0.18f),
                new[] { "sword", "long_sword", "crescent_sword", "bamboo_sword", "broad_sword", "battle_shield", "round_shield", "fan", "copper_bell", "crane_fan", "silver_bell", "peacock_fan", "dagger", "amija", "cobra_dagger", "nine_blade", "short_knife", "short_bow", "long_bow", "composite_bow", "battle_bow" }, "npc_weapon_merchant"));
            yield return null;
            w.npcs.Add(Npc.Create(root, NpcKind.ArmorShop, Loc.T("Zbrojíř"), map.Ground(new Vector3(12.5f, 0, -5f)), 290f, new Color(0.25f, 0.35f, 0.55f),
                new[] { "monk_plate", "iron_plate", "battle_plate", "trad_helmet", "iron_helmet", "leather_shoes", "iron_shoes" }, "npc_armor_merchant"));
            yield return null;
            w.npcs.Add(Npc.Create(root, NpcKind.GeneralStore, Loc.T("Obchodnice"), map.Ground(new Vector3(-11f, 0, -7.5f)), 60f, new Color(0.65f, 0.5f, 0.6f),
                new[] { "red_potion_s", "red_potion_m", "blue_potion_s", "blue_potion_m", "green_potion_s", "purple_potion_s", "town_scroll", "blessing_scroll", "wood_bracelet", "wood_necklace", "wood_earrings", "copper_bracelet", "copper_necklace", "copper_earrings" }, "npc_general_store"));
            yield return null;
            w.npcs.Add(Npc.Create(root, NpcKind.Guard, Loc.T("Strážce brány"), map.Ground(new Vector3(4f, 0, 34f)), 180f, new Color(0.5f, 0.15f, 0.12f), null, "npc_guard"));
            yield return null;
            w.npcs.Add(Npc.Create(root, NpcKind.Guard, Loc.T("Strážce brány"), map.Ground(new Vector3(-4f, 0, -34f)), 0f, new Color(0.5f, 0.15f, 0.12f), null, "npc_guard"));
            yield return null;
            w.npcs.Add(Npc.Create(root, NpcKind.Teleporter, Loc.T("Teleportér"), map.Ground(new Vector3(-6f, 0, -15f)), 22f, new Color(0.25f, 0.3f, 0.6f), null, "npc_teleporter"));
            yield return null;
            w.npcs.Add(Npc.Create(root, NpcKind.SkillTeacher, Loc.T("Mistr dovedností"), map.Ground(new Vector3(6f, 0, 14f)), 200f, new Color(0.55f, 0.45f, 0.2f), null, "npc_skill_master"));
            yield return null;
            w.npcs.Add(Npc.Create(root, NpcKind.OldWoman, Loc.T("Stařenka"), map.Ground(new Vector3(-7f, 0, 12f)), 150f, new Color(0.35f, 0.3f, 0.4f), null, "npc_old_woman"));
            // Skladník se zásobami (bedny a sudy za ním)
            // v0.11: posunut ven z domu (dřív stál ve zdi domu na jihovýchodě)
            Vector3 store = new Vector3(10f, 0, -11.5f);
            yield return null;
            StoreCrates(statics, map, store, 320f);
            yield return null;
            w.npcs.Add(Npc.Create(root, NpcKind.Storekeeper, Loc.T("Skladník"), map.Ground(store), 320f, new Color(0.4f, 0.32f, 0.22f), null, "npc_storekeeper"));
            yield return null;
            w.npcs.Add(Npc.Create(root, NpcKind.Villager, Loc.T("Vesničan"), map.Ground(new Vector3(3f, 0, 4f)), 200f, new Color(0.5f, 0.55f, 0.4f), null, "npc_villager"));
            // Stájník u ohrady u západní brány
            yield return null;
            Paddock(statics, root, map);
            yield return null;
            BrokenSeal(statics, map);
            yield return null;
            w.npcs.Add(Npc.Create(root, NpcKind.Stablemaster, Loc.T("Stájník"), map.Ground(StablemasterPos), 160f, new Color(0.45f, 0.4f, 0.3f), null, "npc_stablemaster"));
            yield return null;
            w.npcs.Add(Npc.CreateBoard(root, map.Ground(BoardPos), 335f));   // v0.20.0 (Q8)

            // stromy, kameny, voda
            yield return null;
            yield return Nature(statics, map);
            yield return null;
            var water = Res.Prim(PrimitiveType.Plane, root, new Vector3(0, World.WaterLevel, 0), new Vector3(50f, 1f, 50f), Water.Material(new Color(0.3f, 0.55f, 0.55f, 0.32f), new Color(0.07f, 0.24f, 0.32f, 0.88f), new Color(0.62f, 0.76f, 0.9f)));
            water.name = Loc.T("Water");
            WaterReflection.Register(water);   // v0.17.0 (G2)

            yield return MeshMerge.Steps(statics);   // v0.15.0 (O1)
            StaticBatchingUtility.Combine(statics.gameObject);
        }

        public static readonly Vector3 WellPos = new Vector3(-9f, 0, 4.5f);
        public static readonly Vector3 StablemasterPos = new Vector3(-27f, 0, 3.6f);
        public static readonly Vector3 BoardPos = new Vector3(6.2f, 0, -13.6f);   // v0.21.0: vedle Skladníka, mimo cestu k jižní bráně

        /// <summary>Ohrada s koněm, žlabem a seníkem vedle Stájníka.</summary>
        /// <summary>Zlomená pečeť v Tygřích horách (cíl úkolu „Hlídka v horách“): kamenný kruh, rozbitý oltář a prasklá zářící deska.</summary>
        static void BrokenSeal(Transform statics, WorldMap map)
        {
            Vector3 c = map.Ground(Quests.SealPos);
            // v0.12.4: model z Blenderu (plošina, runový kruh, sloupy, roztržený oltář, úlomky krystalu)
            if (Props.Place("broken_seal", statics, c - Vector3.up * 0.05f, 15f, 0.75f, Color.white) != null)
            {
                for (int i = 0; i < 8; i++)
                {
                    float a = i * Mathf.PI * 2f / 8f;
                    var pc = new GameObject("SealPillarCol").AddComponent<CapsuleCollider>();
                    pc.transform.SetParent(statics, false);
                    pc.transform.position = c + Quaternion.Euler(0, 15f, 0) * new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 3.45f + Vector3.up * 1.2f;
                    pc.radius = 0.3f; pc.height = 2.4f;
                }
                var ac = new GameObject("SealAltarCol").AddComponent<BoxCollider>();
                ac.transform.SetParent(statics, false);
                ac.transform.position = c + Vector3.up * 0.7f; ac.transform.rotation = Quaternion.Euler(0, 15f, 0);
                ac.size = new Vector3(1.9f, 1.2f, 1.1f);
                var lg2 = new GameObject("SealLight").AddComponent<Light>();
                lg2.transform.SetParent(statics, false);
                lg2.transform.position = c + Vector3.up * 1.8f;
                lg2.type = LightType.Point; lg2.color = new Color(0.6f, 0.3f, 1f); lg2.range = 10f; lg2.intensity = 2.4f;
                return;
            }
            var stone = new Color(0.42f, 0.4f, 0.44f);
            var dark = new Color(0.25f, 0.24f, 0.27f);
            Res.Prim(PrimitiveType.Cylinder, statics, c + Vector3.up * 0.1f, new Vector3(7f, 0.2f, 7f), dark, true);
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI * 2f / 8f;
                Vector3 p = c + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 4.2f;
                float h = i % 3 == 1 ? 0.9f : 2.4f;          // některé sloupy jsou ulomené
                var col = Res.Prim(PrimitiveType.Cube, statics, p + Vector3.up * h / 2f, new Vector3(0.6f, h, 0.6f), stone, true);
                col.transform.rotation = Quaternion.Euler(i % 3 == 1 ? 8f : 0f, -a * Mathf.Rad2Deg, 0);
            }
            // oltář roztržený na dvě půlky
            var l = Res.Prim(PrimitiveType.Cube, statics, c + new Vector3(-0.7f, 0.6f, 0), new Vector3(1.1f, 1.2f, 1.6f), stone, true);
            l.transform.rotation = Quaternion.Euler(0, 0, 12f);
            var r = Res.Prim(PrimitiveType.Cube, statics, c + new Vector3(0.8f, 0.5f, 0.1f), new Vector3(1.1f, 1f, 1.6f), stone, true);
            r.transform.rotation = Quaternion.Euler(0, 10f, -16f);
            // prasklá pečeť mezi nimi
            var seal = Res.Prim(PrimitiveType.Cylinder, statics, c + Vector3.up * 0.25f, new Vector3(1.4f, 0.05f, 1.4f), Res.Emissive(new Color(0.55f, 0.25f, 0.9f), 1.4f));
            seal.transform.rotation = Quaternion.Euler(6f, 0, -4f);
            for (int i = 0; i < 5; i++)
            {
                var sh = Res.Prim(PrimitiveType.Cube, statics, c + new Vector3(Random.Range(-2.5f, 2.5f), 0.12f, Random.Range(-2.5f, 2.5f)), new Vector3(0.35f, 0.2f, 0.25f), dark);
                sh.transform.rotation = Quaternion.Euler(Random.Range(0, 40f), Random.Range(0, 360f), 0);
            }
            var lg = new GameObject("SealLight").AddComponent<Light>();
            lg.transform.SetParent(statics, false);
            lg.transform.position = c + Vector3.up * 1.5f;
            lg.type = LightType.Point; lg.color = new Color(0.6f, 0.3f, 1f); lg.range = 9f; lg.intensity = 2f;
        }

        static void Paddock(Transform statics, Transform root, WorldMap map)
        {
            float x0 = -34f, x1 = -24.5f, z0 = 5.5f, z1 = 12f;
            void Rail(Vector3 a, Vector3 b)
            {
                Vector3 m = (a + b) / 2f, d = b - a;
                if (Props.Has("fence_rail"))
                {
                    // v0.12.3: dílce ohrady z Blenderu (2,2 m, natažené na skutečnou délku), každý kopíruje terén
                    int ns = Mathf.CeilToInt(d.magnitude / 2.2f);
                    float len = d.magnitude / ns, yaw = Quaternion.LookRotation(d).eulerAngles.y;
                    for (int i = 0; i < ns; i++)
                    {
                        var fr = Props.Place("fence_rail", statics, map.Ground(a + d * (i / (float)ns)), yaw, new Vector3(1f, 1f, len / 2.2f), Color.white);
                        Props.Box(fr, new Vector3(0, 0.7f, 1.1f), new Vector3(0.25f, 1.4f, 2.2f));
                    }
                    return;
                }
                for (int k = 0; k < 2; k++)
                {
                    var r = Res.Prim(PrimitiveType.Cube, statics, map.Ground(m) + Vector3.up * (0.55f + k * 0.45f), new Vector3(0.1f, 0.1f, d.magnitude), wood);
                    r.transform.rotation = Quaternion.LookRotation(d);
                }
                int n = Mathf.CeilToInt(d.magnitude / 2.2f);
                for (int i = 0; i <= n; i++)
                    Res.Prim(PrimitiveType.Cube, statics, map.Ground(a + d * (i / (float)n)) + Vector3.up * 0.6f, new Vector3(0.18f, 1.2f, 0.18f), darkWood, true);
            }
            Rail(new Vector3(x0, 0, z0), new Vector3(x0, 0, z1));
            Rail(new Vector3(x0, 0, z1), new Vector3(x1, 0, z1));
            Rail(new Vector3(x1, 0, z1), new Vector3(x1, 0, z0));
            Rail(new Vector3(x0, 0, z0), new Vector3(x1 - 3.2f, 0, z0));   // vrátka u Stájníka zůstanou otevřená
            // žlab a seník
            {
                // koryto: dno a čtyři stěny, voda je uvnitř níž než okraj (dřív ležela ve stejné výšce jako vršek a blikala)
                Vector3 tb = map.Ground(new Vector3(-25.5f, 0, 10.6f));
                var tw = darkWood;
                Res.Prim(PrimitiveType.Cube, statics, tb + Vector3.up * 0.1f, new Vector3(0.74f, 0.2f, 2.04f), tw, true);
                Res.Prim(PrimitiveType.Cube, statics, tb + new Vector3(-0.32f, 0.33f, 0), new Vector3(0.1f, 0.46f, 2.04f), wood);
                Res.Prim(PrimitiveType.Cube, statics, tb + new Vector3(0.32f, 0.33f, 0), new Vector3(0.1f, 0.46f, 2.04f), wood);
                Res.Prim(PrimitiveType.Cube, statics, tb + new Vector3(0, 0.33f, -0.97f), new Vector3(0.54f, 0.46f, 0.1f), wood);
                Res.Prim(PrimitiveType.Cube, statics, tb + new Vector3(0, 0.33f, 0.97f), new Vector3(0.54f, 0.46f, 0.1f), wood);
                Res.Prim(PrimitiveType.Cube, statics, tb + Vector3.up * 0.42f, new Vector3(0.52f, 0.02f, 1.82f), Res.Lit(new Color(0.22f, 0.42f, 0.6f), 0.85f));
                // nožky
                foreach (float lz in new[] { -0.8f, 0.8f })
                    Res.Prim(PrimitiveType.Cube, statics, tb + new Vector3(0, -0.05f, lz), new Vector3(0.84f, 0.22f, 0.14f), tw);
            }
            // seník: hranaté balíky sena (model z Blenderu), dva vedle sebe a jeden navrch
            Vector3 hay = map.Ground(new Vector3(-32.4f, 0, 7.2f));
            if (Props.Place("hay_bale", statics, hay + new Vector3(-0.1f, 0, -0.35f), 85f, 1.1f, Color.white, 0.5f, 1f) != null)
            {
                Props.Place("hay_bale", statics, hay + new Vector3(0.55f, 0, 0.35f), 95f, 1.1f, Color.white, 0.5f, 1f);
                Props.Place("hay_bale", statics, hay + new Vector3(0.2f, 0.55f, 0f), 80f, 1.05f, Color.white);
            }
            else Res.Prim(PrimitiveType.Cylinder, statics, hay + Vector3.up * 0.5f, new Vector3(1.3f, 0.5f, 1.3f), new Color(0.8f, 0.68f, 0.35f), true);
            // v0.27.0: ve výběhu stojí všech 5 koní – po úkolu si hráč u Stájníka jednoho vybere (jména nad nimi kreslí GameUI)
            for (int i = 0; i < HumanoidRig.HorseLooks; i++)
            {
                var (hx, hz, yaw) = PaddockSpots[i];
                var h = new GameObject("PaddockHorse" + i).transform;
                h.SetParent(root, false);
                h.position = map.Ground(new Vector3(hx, 0, hz));
                h.rotation = Quaternion.Euler(0, yaw, 0);
                QuadrupedRig.Build(h, ModelKind.Horse, HumanoidRig.HorseColor, 1f, HumanoidRig.HorseModel(i));
                PaddockHorses.RemoveAll(t => t.t == null);
                PaddockHorses.Add((h, i));
            }
        }

        /// <summary>v0.27.0: místa koní ve výběhu (x, z, natočení) – tři řady, aby se nepřekrývali, seník a žlab volné.</summary>
        static readonly (float, float, float)[] PaddockSpots = { (-32.0f, 11.0f, 95f), (-27.5f, 11.2f, 85f), (-29.4f, 8.9f, 100f), (-29.8f, 6.6f, 80f), (-26.3f, 7.4f, 276f) };
        public static readonly System.Collections.Generic.List<(Transform t, int look)> PaddockHorses = new System.Collections.Generic.List<(Transform t, int look)>();

        /// <summary>v0.21.0 (G2): výheň – model z Blenderu (zděné ohniště, digestoř, komín, měch); žhnoucí uhlíky stejné jako dřív.
        /// Bez modelu původní kvádr. yaw = kam míří předek (ke kováři).</summary>
        internal static void Forge(Transform statics, Vector3 pos, float yaw, Color stoneC)
        {
            var rot = Quaternion.Euler(0, yaw, 0);
            var fm = Props.Place("forge", statics, pos, yaw, 1f, Color.white);
            if (fm != null)
            {
                Props.Box(fm, new Vector3(0, 1f, 0), new Vector3(2.1f, 2f, 1.5f));
                Props.Box(fm, new Vector3(-1.32f, 0.4f, 0), new Vector3(0.7f, 0.8f, 0.6f));   // měch
            }
            else Res.Prim(PrimitiveType.Cube, statics, pos + new Vector3(0, 0.5f, 0), new Vector3(2f, 1f, 1.4f), stoneC, true).transform.rotation = rot;
            var coals = Res.Prim(PrimitiveType.Cube, statics, pos + new Vector3(0, 1.05f, 0), new Vector3(1.4f, 0.1f, 0.9f), Res.Emissive(new Color(1f, 0.4f, 0.1f), 3f));
            coals.transform.rotation = rot;
            Atmosphere.AddFire(pos + Vector3.up * 1.15f, new Color(1f, 0.45f, 0.15f), WorldMap.At(pos) != null ? WorldMap.At(pos).index : 0, 1.6f, true);
        }

        internal static void House(Transform parent, Vector3 pos, float rotY, Color roof, float w, float d)
        {
            // v0.12.3: model z Blenderu (zdi 6 × 5 m, natáhne se na šířku a hloubku domu); střecha dostane barvu roof
            string mid = (Mathf.RoundToInt(pos.x * 7f + pos.z * 3f) & 1) == 0 ? "house_a" : "house_b";
            var hm = Props.Place(mid, parent, pos, rotY, new Vector3(w / 6f, 1f, d / 5f), roof);
            if (hm != null)
            {
                Props.Box(hm, new Vector3(0, 1.8f, 0), new Vector3(6f, 2.8f, 5f));
                // v0.25.0 (X7): kouř z komínu (komín na hřebeni, 0,6 m dozadu; výška podle modelu)
                Wildlife.AddChimney(hm.transform.TransformPoint(new Vector3(0, mid == "house_a" ? 6.45f : 6.85f, -0.6f)), WorldMap.At(pos) != null ? WorldMap.At(pos).index : 0);
                return;
            }
            var h = new GameObject("House").transform;
            h.SetParent(parent, false);
            h.position = pos;
            h.rotation = Quaternion.Euler(0, rotY, 0);
            float wallH = 2.8f;
            Res.Prim(PrimitiveType.Cube, h, new Vector3(0, 0.15f, 0), new Vector3(w + 0.6f, 0.5f, d + 0.6f), stone);
            Res.Prim(PrimitiveType.Cube, h, new Vector3(0, 0.4f + wallH / 2f, 0), new Vector3(w, wallH, d), plaster, true);
            // dřevěné sloupy a trámy
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    Res.Prim(PrimitiveType.Cube, h, new Vector3(sx * w / 2f, 0.4f + wallH / 2f, sz * d / 2f), new Vector3(0.25f, wallH, 0.25f), wood);
            Res.Prim(PrimitiveType.Cube, h, new Vector3(0, 0.4f + wallH, 0), new Vector3(w + 0.2f, 0.25f, d + 0.2f), wood);
            Res.Prim(PrimitiveType.Cube, h, new Vector3(0, 1.4f, 0), new Vector3(w + 0.05f, 0.15f, d + 0.05f), wood);
            // dveře (do středu vesnice = lokální +z)
            Res.Prim(PrimitiveType.Cube, h, new Vector3(0, 1.4f, d / 2f + 0.01f), new Vector3(1.1f, 2f, 0.05f), darkWood);
            // okna
            Res.Prim(PrimitiveType.Cube, h, new Vector3(-w / 3f, 2.1f, d / 2f + 0.01f), new Vector3(0.7f, 0.6f, 0.05f), new Color(0.15f, 0.12f, 0.1f));
            Res.Prim(PrimitiveType.Cube, h, new Vector3(w / 3f, 2.1f, d / 2f + 0.01f), new Vector3(0.7f, 0.6f, 0.05f), new Color(0.15f, 0.12f, 0.1f));
            // střecha s přesahem
            Res.MeshObj("roof", Res.Roof(), h, new Vector3(0, 0.5f + wallH, 0), new Vector3(w + 2.2f, 2.2f, d + 2.2f), Res.Lit(roof, 0.3f));
            Res.Prim(PrimitiveType.Cube, h, new Vector3(0, 2.7f + wallH, 0), new Vector3(w * 0.25f, 0.18f, 0.22f), roof * 0.7f);
        }

        static void Palisade(Transform parent, WorldMap map)
        {
            float R = WorldMap.VillageRadius;
            FenceMeshes(parent, map, R);
            // neviditelné kolize po segmentech
            int segs = 72;
            for (int i = 0; i < segs; i++)
            {
                float d0 = i * 360f / segs, d1 = (i + 1) * 360f / segs;
                if (InGate((d0 + d1) / 2f)) continue;
                Vector3 a = new Vector3(Mathf.Sin(d0 * Mathf.Deg2Rad) * R, 0, Mathf.Cos(d0 * Mathf.Deg2Rad) * R);
                Vector3 b = new Vector3(Mathf.Sin(d1 * Mathf.Deg2Rad) * R, 0, Mathf.Cos(d1 * Mathf.Deg2Rad) * R);
                var g = new GameObject("wallCol");
                g.transform.SetParent(parent.parent, false);
                Vector3 mid = (a + b) / 2f;
                g.transform.position = map.Ground(mid) + Vector3.up * 1.5f;
                g.transform.rotation = Quaternion.LookRotation(b - a);
                var bc = g.AddComponent<BoxCollider>();
                bc.size = new Vector3(0.6f, 4f, (b - a).magnitude + 0.2f);
            }
            // brány
            foreach (float gd in new[] { 0f, 90f, 180f, 270f })
            {
                float a = gd * Mathf.Deg2Rad;
                Vector3 c = map.Ground(new Vector3(Mathf.Sin(a) * R, 0, Mathf.Cos(a) * R));
                var gm = Props.Place("village_gate", parent, c, gd + 180f, 1f, roofBlue);
                if (gm != null)
                {
                    Props.Box(gm, new Vector3(-4.2f, 2.5f, 0), new Vector3(0.7f, 5f, 0.7f));
                    Props.Box(gm, new Vector3(4.2f, 2.5f, 0), new Vector3(0.7f, 5f, 0.7f));
                    continue;
                }
                var gate = new GameObject("Gate").transform;
                gate.SetParent(parent, false);
                gate.position = c;
                gate.rotation = Quaternion.Euler(0, gd, 0);
                Res.Prim(PrimitiveType.Cube, gate, new Vector3(-4.2f, 2.5f, 0), new Vector3(0.6f, 5f, 0.6f), new Color(0.55f, 0.15f, 0.1f), true);
                Res.Prim(PrimitiveType.Cube, gate, new Vector3(4.2f, 2.5f, 0), new Vector3(0.6f, 5f, 0.6f), new Color(0.55f, 0.15f, 0.1f), true);
                Res.Prim(PrimitiveType.Cube, gate, new Vector3(0, 5f, 0), new Vector3(10f, 0.5f, 0.8f), new Color(0.55f, 0.15f, 0.1f));
                Res.Prim(PrimitiveType.Cube, gate, new Vector3(0, 4.3f, 0), new Vector3(9f, 0.3f, 0.5f), darkWood);
                Res.MeshObj("gateRoof", Res.Roof(), gate, new Vector3(0, 5.2f, 0), new Vector3(11.5f, 1.4f, 2.2f), Res.Lit(roofBlue, 0.3f));
                Res.Prim(PrimitiveType.Cube, gate, new Vector3(0, 4.7f, -0.42f), new Vector3(2.4f, 0.7f, 0.05f), new Color(0.15f, 0.1f, 0.06f));
            }
        }

        /// <summary>Palisáda jako jeden model: hustě u sebe stojící zašpičatělé kůly (bez mezer) a dvě příčné latě zevnitř.</summary>
        static void FenceMeshes(Transform parent, WorldMap map, float R)
        {
            var sv = new List<Vector3>(); var st = new List<int>(); var sc = new List<Color>();
            var rv = new List<Vector3>(); var rt = new List<int>();
            const int sides = 6;
            float stakeR = 0.22f;
            int stakes = Mathf.RoundToInt(2f * Mathf.PI * R / 0.4f);   // rozteč 0,4 m < průměr kůlu → kůly se dotýkají
            var rng = new System.Random(31);
            for (int i = 0; i < stakes; i++)
            {
                float deg = i * 360f / stakes;
                if (InGate(deg)) continue;
                float a = deg * Mathf.Deg2Rad;
                Vector3 b = map.Ground(new Vector3(Mathf.Sin(a) * R, 0, Mathf.Cos(a) * R)) + Vector3.down * 0.4f;
                float h = 3.0f + (float)rng.NextDouble() * 0.35f, tip = 0.45f;
                float shade = 0.85f + (float)rng.NextDouble() * 0.25f;
                Color col = new Color(shade, shade, shade, 1f);
                float rot = (float)rng.NextDouble() * 60f;
                // plášť kůlu
                for (int k = 0; k < sides; k++)
                {
                    float a0 = (rot + k * 360f / sides) * Mathf.Deg2Rad, a1 = (rot + (k + 1) * 360f / sides) * Mathf.Deg2Rad;
                    Vector3 o0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)) * stakeR, o1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1)) * stakeR;
                    int n = sv.Count;
                    sv.Add(b + o0); sv.Add(b + o1); sv.Add(b + o1 + Vector3.up * h); sv.Add(b + o0 + Vector3.up * h);
                    st.Add(n); st.Add(n + 2); st.Add(n + 1); st.Add(n); st.Add(n + 3); st.Add(n + 2);
                    // špička
                    int m = sv.Count;
                    sv.Add(b + o0 + Vector3.up * h); sv.Add(b + o1 + Vector3.up * h); sv.Add(b + Vector3.up * (h + tip));
                    st.Add(m); st.Add(m + 2); st.Add(m + 1);
                    for (int q = 0; q < 7; q++) sc.Add(col);
                }
            }
            // latě po segmentech (zevnitř, ve dvou výškách)
            int segs = 90;
            for (int i = 0; i < segs; i++)
            {
                float d0 = i * 360f / segs, d1 = (i + 1) * 360f / segs;
                if (InGate(d0) || InGate(d1)) continue;
                float ri = R - stakeR - 0.08f;
                Vector3 p0 = new Vector3(Mathf.Sin(d0 * Mathf.Deg2Rad) * ri, 0, Mathf.Cos(d0 * Mathf.Deg2Rad) * ri);
                Vector3 p1 = new Vector3(Mathf.Sin(d1 * Mathf.Deg2Rad) * ri, 0, Mathf.Cos(d1 * Mathf.Deg2Rad) * ri);
                p0 = map.Ground(p0); p1 = map.Ground(p1);
                foreach (float y in new[] { 0.7f, 2.1f })
                    Box(rv, rt, p0 + Vector3.up * y, p1 + Vector3.up * y, 0.12f, 0.18f);
            }
            var sm = new Mesh { name = "PalisadeStakes", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            sm.SetVertices(sv); sm.SetTriangles(st, 0); sm.SetColors(sc); sm.RecalculateNormals(); sm.RecalculateBounds();
            Res.MeshObj("Palisade", sm, parent, Vector3.zero, Vector3.one, Res.Lit(wood, 0.15f));
            var rm = new Mesh { name = "PalisadeRails", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            rm.SetVertices(rv); rm.SetTriangles(rt, 0); rm.RecalculateNormals(); rm.RecalculateBounds();
            Res.MeshObj("PalisadeRails", rm, parent, Vector3.zero, Vector3.one, Res.Lit(darkWood, 0.1f));
        }

        /// <summary>Kvádr mezi body a a b (šířka w, výška hh) s vlastními vrcholy pro každou stěnu.</summary>
        static void Box(List<Vector3> v, List<int> t, Vector3 a, Vector3 b, float w, float hh)
        {
            Vector3 f = (b - a); f.y = 0; f.Normalize();
            Vector3 side = Vector3.Cross(Vector3.up, f) * (w / 2f), up = Vector3.up * (hh / 2f);
            Vector3[] c =
            {
                a - side - up, a + side - up, a + side + up, a - side + up,
                b - side - up, b + side - up, b + side + up, b - side + up,
            };
            int[][] faces = { new[] { 0, 1, 2, 3 }, new[] { 5, 4, 7, 6 }, new[] { 4, 0, 3, 7 }, new[] { 1, 5, 6, 2 }, new[] { 3, 2, 6, 7 }, new[] { 4, 5, 1, 0 } };
            foreach (var fc in faces)
            {
                int n = v.Count;
                foreach (int k in fc) v.Add(c[k]);
                t.Add(n); t.Add(n + 2); t.Add(n + 1); t.Add(n); t.Add(n + 3); t.Add(n + 2);
            }
        }

        static bool InGate(float deg)
        {
            foreach (float g in new[] { 0f, 90f, 180f, 270f, 360f })
                if (Mathf.Abs(Mathf.DeltaAngle(deg, g)) < 6.2f) return true;
            return false;
        }

        internal static void Lantern(Transform statics, Transform root, Vector3 p, bool light)
        {
            Res.Prim(PrimitiveType.Cylinder, statics, p + new Vector3(0, 1.2f, 0), new Vector3(0.1f, 1.2f, 0.1f), darkWood);
            Res.Prim(PrimitiveType.Cube, statics, p + new Vector3(0, 2.55f, 0), new Vector3(0.45f, 0.55f, 0.45f), Res.Emissive(new Color(1f, 0.55f, 0.25f), 1.5f));
            Res.MeshObj("lroof", Res.Roof(), statics, p + new Vector3(0, 2.82f, 0), new Vector3(0.8f, 0.35f, 0.8f), Res.Lit(darkWood));
            if (light) AddLight(root, p + new Vector3(0, 2.5f, 0), new Color(1f, 0.65f, 0.35f), 8f, 1.6f);
        }

        internal static void AddLight(Transform root, Vector3 p, Color c, float range, float intensity)
        {
            var g = new GameObject("Light");
            g.transform.SetParent(root, false);
            g.transform.position = p;
            var l = g.AddComponent<Light>();
            l.type = LightType.Point; l.color = c; l.range = range; l.intensity = intensity; l.shadows = LightShadows.None;
        }

        static void Stall(Transform parent, Vector3 pos, float rot, Color cloth)
        {
            if (MarketStall(parent, WorldMap.I.Ground(pos), rot, cloth)) return;   // v0.24.0: model z Blenderu
            var s = new GameObject("Stall").transform;
            s.SetParent(parent, false);
            s.position = WorldMap.I.Ground(pos);
            s.rotation = Quaternion.Euler(0, rot, 0);
            Res.Prim(PrimitiveType.Cube, s, new Vector3(0, 0.5f, 0), new Vector3(2.6f, 1f, 1.1f), wood, true);
            for (int i = 0; i < 4; i++)
                Res.Prim(PrimitiveType.Cube, s, new Vector3(i < 2 ? -1.3f : 1.3f, 1.4f, i % 2 == 0 ? -0.6f : 0.6f), new Vector3(0.1f, 2.8f, 0.1f), darkWood);
            var c = Res.Prim(PrimitiveType.Cube, s, new Vector3(0, 2.85f, 0), new Vector3(3f, 0.06f, 1.6f), cloth);
            c.transform.localRotation = Quaternion.Euler(8f, 0, 0);
            for (int i = 0; i < 5; i++)
                Res.Prim(PrimitiveType.Cube, s, new Vector3(-1f + i * 0.5f, 1.12f, 0), new Vector3(0.3f, 0.25f, 0.3f), Color.HSVToRGB(i * 0.17f, 0.5f, 0.8f));
        }

        /// <summary>v0.24.0: stánek z Blenderu (fuanoh_kaleth.py) – dřevěný pult se zbožím a pruhovaná plachta v barvě obchodu. Předek (pult) míří po +Z.</summary>
        internal static bool MarketStall(Transform parent, Vector3 pos, float yaw, Color cloth)
        {
            var go = Props.Place("market_stall", parent, pos, yaw, 1f, cloth);
            if (go == null) return false;
            var col = new GameObject("col");
            col.transform.SetParent(parent, false);
            col.transform.position = pos + Vector3.up * 0.55f;
            col.transform.rotation = Quaternion.Euler(0, yaw, 0);
            col.AddComponent<BoxCollider>().size = new Vector3(4.2f, 1.1f, 1.6f);
            return true;
        }

        static bool NearSeal(float x, float z, float r) => new Vector2(x - Quests.SealPos.x, z - Quests.SealPos.z).sqrMagnitude < r * r;

        static System.Collections.IEnumerator Nature(Transform parent, WorldMap map)
        {
            var rng = new System.Random(777);
            int placed = 0;
            for (int i = 0; i < 6000 && placed < 1100; i++)
            {
                if ((i & 31) == 31) yield return null;
                float x = (float)(rng.NextDouble() * 2 - 1) * (WorldMap.Half - 10f);
                float z = (float)(rng.NextDouble() * 2 - 1) * (WorldMap.Half - 10f);
                float r = Mathf.Sqrt(x * x + z * z);
                if (r < WorldMap.VillageRadius + 4f) continue;
                if (map.PathDistance(x, z) < 5f) continue;
                if (new Vector2(x - map.portalPos.x, z - map.portalPos.z).magnitude < 12f) continue;
                float h = map.Height(x, z);
                if (h < World.WaterLevel + 0.4f) continue;
                if (WorldMap.NearAnyLair(new Vector3(x, 0, z), 14f)) continue;
                float forest = Mathf.PerlinNoise(x * 0.02f + 50f, z * 0.02f + 50f);
                if (rng.NextDouble() > forest * forest * 1.4f + 0.04f) continue;
                Vector3 p = new Vector3(x, h, z);
                float s = 0.8f + (float)rng.NextDouble() * 0.7f;
                bool conifer = r > 140f ? rng.NextDouble() < 0.7 : rng.NextDouble() < 0.35;
                if (NearSeal(x, z, 13f)) continue;   // u Zlomené pečeti volné místo (rozložení ostatních stromů se nemění)
                Tree(parent, p, s, conifer, rng);
                placed++;
            }
            // kameny
            for (int i = 0; i < 250; i++)
            {
                if ((i & 31) == 31) yield return null;
                float x = (float)(rng.NextDouble() * 2 - 1) * (WorldMap.Half - 15f);
                float z = (float)(rng.NextDouble() * 2 - 1) * (WorldMap.Half - 15f);
                if (Mathf.Sqrt(x * x + z * z) < WorldMap.VillageRadius + 4f || map.PathDistance(x, z) < 4f) continue;
                float s = 0.4f + (float)rng.NextDouble() * 1.4f;
                if (NearSeal(x, z, 11f)) { rng.NextDouble(); continue; }
                Color rcol = new Color(0.5f, 0.49f, 0.46f) * (0.8f + (float)rng.NextDouble() * 0.3f);
                if (Props.Place(rng.Next(2) == 0 ? "rock_a" : "rock_b", parent, new Vector3(x, map.Height(x, z) - 0.08f, z), (float)rng.NextDouble() * 360f, s, rcol, s > 1f ? 0.55f * s : 0f, s) != null) continue;
                var rock = Res.Prim(PrimitiveType.Sphere, parent, new Vector3(x, map.Height(x, z) + s * 0.2f, z), new Vector3(s * 1.3f, s * 0.8f, s), Res.Lit(new Color(0.5f, 0.49f, 0.46f) * (0.8f + (float)rng.NextDouble() * 0.3f)), s > 1f);
                rock.transform.rotation = Quaternion.Euler(0, (float)rng.NextDouble() * 360f, 0);
            }
            // doupata bossů (v0.12.4): menhiry se stopami drápů, totemy s lebkou, kosti a ohniště – ne souvislá ohrada
            if (Props.Has("lair_menhir"))
            {
                foreach (var lair in map.bossLairs) LairDecor(parent, map, lair, 13f, new Color(0.45f, 0.43f, 0.41f), 0);
                yield break;
            }
            foreach (var lair in map.bossLairs)
                for (int i = 0; i < 10; i++)
                {
                    float a = i * 36f * Mathf.Deg2Rad;
                    Vector3 p = map.Ground(lair + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 13f);
                    Res.Prim(PrimitiveType.Cube, parent, p + Vector3.up * 1.5f, new Vector3(1.2f, 3f + (i % 3), 1.2f), new Color(0.35f, 0.33f, 0.32f)).transform.rotation = Quaternion.Euler(5f, i * 36f, 8f);
                }
        }

        /// <summary>
        /// Ohraničení doupěte bosse: v kruhu se střídají menhiry a totemy s mezerami, uvnitř kosti, u okraje ohniště.
        /// kind 0 = kamenné (hory), 1 = dřevěné totemy převažují (tábor).
        /// </summary>
        internal static void LairDecor(Transform parent, WorldMap map, Vector3 lair, float radius, Color stone, int kind)
        {
            var rng = new System.Random(Mathf.RoundToInt(lair.x * 7f + lair.z * 13f));
            int n = 12;
            for (int i = 0; i < n; i++)
            {
                float a = (i + (float)rng.NextDouble() * 0.3f) * Mathf.PI * 2f / n;
                Vector3 p = map.Ground(lair + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (radius + (float)rng.NextDouble() * 1.2f));
                float yaw = -a * Mathf.Rad2Deg - 90f + (float)rng.NextDouble() * 30f - 15f;   // přední strana (drápy) dovnitř
                bool totem = kind == 1 ? i % 3 != 0 : i % 4 == 2;
                if (totem) Props.Place("lair_totem", parent, p - Vector3.up * 0.1f, yaw, 1f + (float)rng.NextDouble() * 0.2f, Color.white, 0.2f, 3.2f);
                else if (i % 4 == 0 && kind == 0) continue;   // mezery – nejde o plot
                else Props.Place("lair_menhir", parent, p - Vector3.up * 0.2f, yaw, 0.9f + (float)rng.NextDouble() * 0.5f, stone * (0.85f + (float)rng.NextDouble() * 0.3f), 0.55f, 3f);
            }
            for (int i = 0; i < 4; i++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f, d = 4f + (float)rng.NextDouble() * (radius - 6f);
                Props.Place("lair_bones", parent, map.Ground(lair + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * d), (float)rng.NextDouble() * 360f, 0.9f + (float)rng.NextDouble() * 0.4f, Color.white);
            }
            if (kind == 0)
            {
                Vector3 f = map.Ground(lair + new Vector3(radius - 4f, 0, -2f));
                Props.Place("lair_firepit", parent, f, 0f, 1f, Color.white, 0.9f, 0.5f);
                AddLight(parent.parent != null ? parent.parent : parent, f + Vector3.up * 1.2f, new Color(1f, 0.5f, 0.2f), 9f, 2f);
            }
        }

        internal static void Tree(Transform parent, Vector3 p, float s, bool conifer, System.Random rng)
        {
            // v0.11: 2 modely z Blenderu na každý druh, náhodně, s náhodným odstínem listí
            float sh = 0.8f + (float)rng.NextDouble() * 0.3f;
            int v = rng.Next(2);
            float yaw = (float)rng.NextDouble() * 360f;
            string id = conifer ? (v == 0 ? "tree_conifer_a" : "tree_conifer_b") : (v == 0 ? "tree_broad_a" : "tree_broad_b");
            Color leaf = conifer ? new Color(0.2f, 0.4f, 0.22f) * sh : new Color(0.3f, 0.52f, 0.22f) * sh;
            if (Props.Place(id, parent, p, yaw, s * (conifer ? 1.05f : 1f), leaf, 0.35f * s, 3f * s) != null) return;
            Res.Prim(PrimitiveType.Cylinder, parent, p + new Vector3(0, 1.5f * s, 0), new Vector3(0.35f * s, 1.5f * s, 0.35f * s), new Color(0.35f, 0.24f, 0.15f), true);
            float shade = 0.8f + (float)rng.NextDouble() * 0.3f;
            if (conifer)
            {
                Color c = new Color(0.16f, 0.32f, 0.18f) * shade;
                var m = Res.Lit(c);
                for (int k = 0; k < 3; k++)
                    Res.MeshObj("cone", Res.Cone(), parent, p + new Vector3(0, (1.6f + k * 1.3f) * s, 0), new Vector3((3.2f - k * 0.8f) * s, 2.4f * s, (3.2f - k * 0.8f) * s), m);
            }
            else
            {
                Color c = new Color(0.25f, 0.45f, 0.2f) * shade;
                var m = Res.Lit(c);
                Res.Prim(PrimitiveType.Sphere, parent, p + new Vector3(0, 3.6f * s, 0), new Vector3(3.4f, 2.8f, 3.4f) * s, m);
                Res.Prim(PrimitiveType.Sphere, parent, p + new Vector3(0.8f * s, 3.1f * s, 0.4f * s), new Vector3(2.2f, 1.8f, 2.2f) * s, m);
                Res.Prim(PrimitiveType.Sphere, parent, p + new Vector3(-0.7f * s, 3.3f * s, -0.5f * s), new Vector3(2.2f, 1.8f, 2.2f) * s, m);
            }
        }
    }
}
