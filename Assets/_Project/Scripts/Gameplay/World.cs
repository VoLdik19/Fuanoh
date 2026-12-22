using System.Collections.Generic;
using UnityEngine;

namespace M2
{
    /// <summary>
    /// Stav herního světa: monstra, hráči, předměty na zemi, spawny.
    /// authority = true v singleplayeru a na hostu; klient jen zobrazuje stav od hostu.
    /// </summary>
    public class World : MonoBehaviour
    {
        public static World I;
        public bool authority = true;
        public LocalPlayer local;
        public WorldMap map;
        public readonly Dictionary<int, Monster> monsters = new Dictionary<int, Monster>();
        public readonly List<Avatar> avatars = new List<Avatar>();
        public readonly Dictionary<int, GroundItem> drops = new Dictionary<int, GroundItem>();
        public readonly List<Npc> npcs = new List<Npc>();
        readonly List<MonsterGroup> groups = new List<MonsterGroup>();
        int nextMobId = 1, nextDropId = 1;
        bool spawnsCreated;
        Transform mobRoot, dropRoot;
        float spawnCheck;

        public static readonly Vector3 TownSpawn = new Vector3(0, 0, -8f);
        public WorldMap[] maps;

        /// <summary>Místo oživení / návratu do vesnice na mapě, kde je bod p.</summary>
        public static Vector3 TownSpawnFor(Vector3 p)
        {
            var m = WorldMap.At(p);
            if (m.IsTemple) return WorldMap.GroundAt(OrcValleyBuilder.TempleStairs + new Vector3(0, 0, -8f));   // z chrámu ven ke schodům
            if (m.IsSoulTree) return DungeonGate.Arrive(SoulTree.MapIndex);      // v0.29.0: ke kořenům Stromu duší
            if (m.IsMine) return DungeonGate.Arrive(Mine.MapIndex);              // v0.19.0: ke vchodu do dolů (Puertono)
            if (m.IsDungeon) return DungeonGate.Arrive(Dungeon.MapIndex);        // v0.19.0: ke kryptě Nevrethu (Soden)
            if (m.IsValley) return WorldMap.GroundAt(OrcValleyBuilder.TeleporterWorld(OrcValleyBuilder.NearestTeleporter(p)) + new Vector3(0, 0, 3f));   // nejbližší tábořiště
            return WorldMap.GroundAt(m.townSpawn);
        }

        void Awake()
        {
            I = this;
            Atmosphere.ClearFires();   // v0.21.0 (G1): jiskry pochodní se zaregistrují znovu při stavění map
            Atmosphere.Ensure(transform);
            Wildlife.ClearChimneys(); Wildlife.Ensure(transform);   // v0.25.0 (X7)
            mobRoot = new GameObject("Monsters").transform;
            dropRoot = new GameObject("Drops").transform;
        }

        /// <summary>Časy stavby světa (ms) – vypisuje test výkonu.</summary>
        public static string BuildTimes = "";

        public void Build()
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var bt = new System.Text.StringBuilder();
            void Lap(string n) { bt.Append(n).Append('=').Append(sw.ElapsedMilliseconds).Append(" ms  "); sw.Restart(); }
            StopBackgroundBuild();
            MapOverlay.Clear();
            WorldMap.All.Clear();
            Instancer.Clear();
            maps = new WorldMap[9];   // Reeka, Soden, Podzemí Nevreth, Údolí orků – Puertono, Zapečetěný chrám, Doly Černé rudy, Přístav Kaleth, Les šepotů, Strom duší
            mapBuilt = new bool[maps.Length];
            building = new StepRunner[maps.Length]; contentRoot = new Transform[maps.Length];
            for (int i = 0; i < maps.Length; i++)
            {
                var go = new GameObject("Map " + i);
                go.transform.SetParent(transform, false);
                maps[i] = go.AddComponent<WorldMap>();
                maps[i].Prepare(i);
            }
            OrcValleyBuilder.Precompute(maps[WorldMap.ValleyIndex]);   // statické polohy údolí i bez stavby
            Lap("prepare");
            map = maps[0];
            // v0.17.0 (O2): při startu jen Reeka (pozadí menu); ostatní mapy až při vstupu (EnsureMap)
            if (BuildAllAtStart) EnsureAll(); else EnsureMap(0);
            bt.Append(LazyTimes);
            BuildTimes = bt.ToString() + " sinceAppStart=" + (Time.realtimeSinceStartup * 1000f).ToString("0") + " ms";
        }

        /// <summary>v0.17.0 (O2): přepínač -allmaps (srovnání a dedikovaný server) – postaví všechny mapy hned.</summary>
        public static bool BuildAllAtStart;
        public bool[] mapBuilt;
        /// <summary>Časy staveb map (ms) – start i dostavěné za běhu.</summary>
        public static string LazyTimes = "";
        public static int MapsBuilt;

        public void EnsureMapAt(Vector3 p) { var m = WorldMap.At(p); if (m != null) EnsureMap(m.index); }

        public void EnsureAll() { for (int i = 0; i < maps.Length; i++) EnsureMap(i); }

        /// <summary>Postaví mapu i (terén, vesnici / podzemí / údolí / chrám, NPC, portály), pokud ještě není.
        /// Když se zrovna staví na pozadí, dokončí ji hned.</summary>
        public void EnsureMap(int i)
        {
            if (maps == null || i < 0 || i >= maps.Length || mapBuilt[i]) return;
            Builder(i).Finish();
            mapBuilt[i] = true;
        }

        /// <summary>Rozdělaná stavba mapy (v0.29.1: po krocích, viz StepRunner).</summary>
        StepRunner[] building;
        Transform[] contentRoot;
        /// <summary>Objekty postavené mapy (vesnice, stromy…); null = mapa ještě nestojí.</summary>
        public Transform ContentOf(int i) => contentRoot != null && i >= 0 && i < contentRoot.Length && mapBuilt[i] ? contentRoot[i] : null;

        StepRunner Builder(int i) => building[i] ?? (building[i] = new StepRunner("mapa " + i, MapSteps(i)));

        /// <summary>Celá stavba mapy: terén (výpočet a kolize na pracovních vláknech), objekty, slučování a mřížka pro chůzi.</summary>
        System.Collections.IEnumerator MapSteps(int i)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var map = maps[i];
            var compute = System.Threading.Tasks.Task.Run(() => map.ComputeTerrain());
            yield return compute;
            yield return map.TerrainSteps(compute.Result);
            var meshId = map.TerrainMesh.GetEntityId();
            yield return System.Threading.Tasks.Task.Run(() => Physics.BakeMesh(meshId, false));
            map.AddCollider();
            yield return null;
            long terrain = sw.ElapsedMilliseconds;
            yield return ContentSteps(i);
            MapsBuilt++;
            long content = sw.ElapsedMilliseconds - terrain;
            LazyTimes += "build" + i + (bgMap == i ? "bg" : "") + "=" + sw.ElapsedMilliseconds + " ms (terén " + terrain + ", obsah " + content + ")  ";
            if (bgMap != i && content > MaxContentMs) MaxContentMs = content;
            mapBuilt[i] = true;
        }

        /// <summary>Obsah mapy (vesnice / podzemí / údolí / chrám, NPC, portály) – terén už stojí.</summary>
        System.Collections.IEnumerator ContentSteps(int i)
        {
            var root = new GameObject("Built " + i).transform;
            root.SetParent(transform, false);
            contentRoot[i] = root;
            switch (i)
            {
                case 0:
                    yield return VillageBuilder.Build(root, this);
                    Portal.Create(root, maps[0].portalPos, maps[1].portalPos, Loc.T("Brána do Sodenu"));
                    break;
                case 1:
                    yield return BakraBuilder.Build(root, this, maps[1]);
                    Portal.Create(root, maps[1].portalPos, maps[0].portalPos, Loc.T("Brána do Reeky"));
                    yield return DungeonGate.BuildFor(1, root, this);
                    break;
                case 2: yield return Dungeon.Build(root, this); break;
                case WorldMap.ValleyIndex: yield return OrcValleyBuilder.Build(root, this, maps[i]); yield return DungeonGate.BuildFor(i, root, this); break;
                case 4: yield return Temple.Build(root, this); break;
                case Mine.MapIndex: yield return Mine.Build(root, this); break;
                case Forest.MapIndex: yield return Forest.Build(root, this, maps[i]); yield return DungeonGate.BuildFor(i, root, this); break;
                case SoulTree.MapIndex: yield return SoulTree.Build(root, this, maps[i]); break;
                case Kaleth.MapIndex: yield return Kaleth.Build(root, this, maps[i]); break;
            }
            yield return null;
            GfxQuality.TagDecor(root);
            GfxQuality.Apply();
            yield return null;
            MapCulling.Collect(transform);
            yield return null;
            PathFind.Prepare(maps[i]);   // v0.27.0 (O6)
        }

        /// <summary>Nejdelší stavba obsahu najednou (start, vstup na nepostavenou mapu).</summary>
        public static long MaxContentMs;

        // ------------------------------------------------------------------ v0.17.0 (O3): stavba na pozadí
        public static bool Background = true;
        int bgMap = -1;
        Coroutine bgRun;
        /// <summary>Kolik map se dostavělo na pozadí (testy).</summary>
        public static int BackgroundBuilt;

        /// <summary>Po vstupu do hry dostavět ostatní mapy postupně na pozadí, nejdřív mapu za nejbližším portálem.
        /// v0.29.1: každý snímek jen kousek (BackgroundBudgetMs), ať hra po startu neškube; pak se připraví i jejich obrázek pro velkou mapu.</summary>
        public void StartBackgroundBuild(System.Func<Vector3> playerPos)
        {
            if (!Background || BuildAllAtStart || bgRun != null) return;
            bgRun = StartCoroutine(BackgroundRoutine(playerPos));
        }

        public void StopBackgroundBuild()
        {
            if (bgRun != null) StopCoroutine(bgRun);
            bgRun = null; bgMap = -1;
            if (building != null) foreach (var b in building) b?.WaitTask();
        }

        int NextBackgroundMap(Vector3 p)
        {
            var here = WorldMap.At(p);
            int cur = here != null ? here.index : 0;
            // pořadí podle toho, kam se nejspíš půjde: Reeka ↔ Soden portálem, pak údolí, podzemí, chrám
            int[] order = cur == 1 ? new[] { 0, 3, 2, 4 } : cur == WorldMap.ValleyIndex ? new[] { 4, 0, 1, 2 } : cur == 4 ? new[] { 3, 0, 1, 2 } : cur == Forest.MapIndex ? new[] { SoulTree.MapIndex, 0, 1, 3 } : cur == Kaleth.MapIndex ? new[] { 0, 1, 3 } : new[] { 1, 3, 2, 4, 0 };
            foreach (int i in order) if (i >= 0 && i < maps.Length && !mapBuilt[i]) return i;
            for (int i = 0; i < maps.Length; i++) if (!mapBuilt[i]) return i;
            return -1;
        }

        System.Collections.IEnumerator BackgroundRoutine(System.Func<Vector3> playerPos)
        {
            yield return new WaitForSeconds(BackgroundDelay);
            while (true)
            {
                int i = NextBackgroundMap(playerPos());
                if (i < 0) break;
                bgMap = i;
                var b = Builder(i);
                while (!b.Done && !mapBuilt[i]) { b.Run(BackgroundBudgetMs); yield return null; }
                mapBuilt[i] = true;   // i po chybě ve stavbě (je v logu) – nezkoušet dokola
                bgMap = -1;
                BackgroundBuilt++;
                MapOverlay.Request(maps[i]);
                yield return new WaitForSeconds(BackgroundGap);
            }
            bgRun = null;
        }

        /// <summary>Kolik ms ze snímku smí stavba na pozadí zabrat.</summary>
        public static float BackgroundBudgetMs = 3f;
        public static float BackgroundDelay = 2f, BackgroundGap = 0.5f;

        // ---------- Avatary ----------
        public void Register(Avatar a) { if (!avatars.Contains(a)) avatars.Add(a); }
        public void Unregister(Avatar a) { avatars.Remove(a); }

        public Avatar FindAvatar(int pid)
        {
            foreach (var a in avatars) if (a != null && a.playerId == pid) return a;
            return null;
        }

        public bool AnyAvatarNear(Vector3 p, float r)
        {
            float r2 = r * r;
            foreach (var a in avatars)
            {
                if (a == null) continue;
                Vector3 d = a.Pos - p; d.y = 0;
                if (d.sqrMagnitude < r2) return true;
            }
            return false;
        }

        public Avatar NearestAvatar(Vector3 p, float r)
        {
            Avatar best = null; float bd = r * r;
            foreach (var a in avatars)
            {
                if (a == null || a.IsDead || a.Hidden) continue;
                Vector3 d = a.Pos - p; d.y = 0;
                float s = d.sqrMagnitude;
                if (s < bd) { bd = s; best = a; }
            }
            return best;
        }

        // ---------- Monstra ----------
        public Monster SpawnMonster(string defId, Vector3 pos, MonsterGroup g, int forceId = 0)
        {
            var d = DB.Mob(defId);
            if (d == null) return null;
            var go = new GameObject(d.name);
            if (!RigJobs.Enabled) go.transform.SetParent(mobRoot, false);   // v0.17.0 (O2): s joby samostatný kořen → víc vláken
            var m = go.AddComponent<Monster>();
            int id = forceId > 0 ? forceId : nextMobId++;
            m.Init(id, d, pos, g);
            monsters[id] = m;
            if (g != null) g.members.Add(m);
            if (defId == Dungeon.BossId) Dungeon.OnBossSpawned();
            if (defId == Temple.BossId) Temple.OnBossSpawned();
            if (defId == Mine.BossId) Mine.OnBossSpawned();
            if (defId == SoulTree.BossId) SoulTree.OnBossSpawned();
            if (d.isBoss) HardMode.OnBossSpawned(defId);
            if (d.elite) EliteRing(go.transform, d.scale);
            return m;
        }

        /// <summary>v0.20.0 (Q2): rudý kruh pod elitou, ať je mezi ostatními monstry poznat.</summary>
        static void EliteRing(Transform parent, float scale)
        {
            var go = new GameObject("elite_ring");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0, 0.06f, 0);
            go.AddComponent<MeshFilter>().sharedMesh = Temple.Annulus(0.75f * scale, 1.0f * scale);
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = Res.Emissive(new Color(1f, 0.25f, 0.12f), 1.6f);
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        public void RemoveMonster(Monster m)
        {
            if (m == null) return;
            monsters.Remove(m.id);
            if (m.group != null) m.group.members.Remove(m);
            Destroy(m.gameObject);
        }

        public List<Monster> MonstersInArc(Vector3 origin, Vector3 forward, float radius, float halfAngle)
        {
            var list = new List<Monster>();
            forward.y = 0; forward.Normalize();
            foreach (var m in monsters.Values)
            {
                if (m == null || m.dead) continue;
                Vector3 d = m.transform.position - origin; d.y = 0;
                float dist = d.magnitude - m.radius;
                if (dist > radius) continue;
                if (halfAngle < 180f && d.magnitude > 0.5f && Vector3.Angle(forward, d) > halfAngle) continue;
                list.Add(m);
            }
            return list;
        }

        public Monster NearestMonster(Vector3 p, float r)
        {
            Monster best = null; float bd = r;
            foreach (var m in monsters.Values)
            {
                if (m == null || m.dead || m.asleep) continue;
                float d = m.Dist(p) - m.radius;
                if (d < bd) { bd = d; best = m; }
            }
            return best;
        }

        /// <summary>v0.17.0 (G1): jiskry zásahu podle zbraně útočníka (místo kostiček).</summary>
        public static void HitFx(Vector3 pos, Avatar attacker, bool crit)
        {
            int kind = -1; Color wc = Color.white; Vector3 dir = Vector3.forward;
            if (attacker != null)
            {
                dir = pos - attacker.transform.position;
                if (attacker is LocalPlayer lp)
                {
                    var w = lp.ch.data.equipment[0]?.Def;
                    if (w != null) { kind = w.weaponKind; wc = w.color; }
                }
            }
            SkillFX.HitSpark(pos, dir, kind, wc, crit);
        }

        /// <summary>v0.18.0 (U1): právě probíhá poslední úder série (silnější odezva zásahu).</summary>
        public static bool HeavyHit;
        public static int TestHitStops;

        /// <summary>Zvuk zásahu podle cíle: kámen (Metin, golem), kov (vojáci, orkové, bossové chrámu), jinak maso.</summary>
        public static SfxId HitSound(MobDef d)
        {
            if (d.isMetin || d.model == ModelKind.Golem) return SfxId.HitStone;
            if (d.model == ModelKind.Treant || d.model == ModelKind.ForestBoss) return SfxId.StepWood;
            if (d.model == ModelKind.Soldier || d.model == ModelKind.TempleBoss || d.orc) return SfxId.HitMetal;
            return SfxId.HitFlesh;
        }

        /// <summary>Lokální hráč zasáhl monstrum. Na klientovi se zásah posílá hostu.</summary>
        public void HitMonster(Monster m, int dmg, bool crit, Avatar attacker, float knock)
        {
            if (m == null || m.dead) return;
            FX.Number(m.transform.position + Vector3.up * (m.def.isMetin ? 4.5f : 1.8f * m.def.scale), FX.Num(dmg), crit ? new Color(1f, 0.3f, 0.2f) : new Color(1f, 0.95f, 0.8f), crit ? 1.4f : 1f);
            // v0.18.0 (U1): zvuk podle cíle, hit-stop a otřes u kritu a posledního úderu série
            Sfx.PlayVaried(HitSound(m.def), 0.75f, 0.08f);
            if (crit) Sfx.Play(SfxId.Crit, 0.45f);
            if (attacker is LocalPlayer lpa)
            {
                bool heavy = crit || HeavyHit;
                CameraRig.Shake(heavy ? 0.12f : 0.03f);
                if (heavy) { m.rig.HitStop(m.def.isMetin ? 0.05f : 0.085f); lpa.rig.HitStop(0.07f); TestHitStops++; }
            }
            HitFx(m.transform.position + Vector3.up * (m.def.isMetin ? 1.6f : 1f * m.def.scale), attacker, crit);
            if (authority) m.ApplyDamage(dmg, attacker, knock);
            else
            {
                m.rig.Flash();
                Net.I?.ClientSendHit(m.id, dmg, knock);
            }
        }

        public void OnMonsterKilled(Monster m, int killerId)
        {
            var killer = FindAvatar(killerId);
            int lvl = killer != null ? killer.level : m.def.level;
            // odměna EXP: parta poblíž si ji dělí (s bonusem 20 % za každého dalšího člena)
            var share = Social.HostRewardTargets(killerId, m.transform.position);
            float part = share.Count > 1 ? (1f + 0.2f * (share.Count - 1)) / share.Count : 1f;
            if (m.HardNow) part *= HardMode.Exp;
            HardMode.OnMobKilled(m);
            foreach (int pid in share)
            {
                if (local != null && pid == local.playerId) local.OnKillReward(m.def, part, m.transform.position);
                else Net.I?.HostSendReward(pid, m.def.id, part, m.transform.position);
            }
            // drop
            int yangBonus = local != null && killerId == local.playerId ? local.ch.stats.yangBonus : killer is RemotePlayer rk ? rk.yangBonus : 0;
            var items = DropSystem.Roll(m.def, lvl, yangBonus, out int yang);
            Vector3 c = m.transform.position;
            if (yang > 0) SpawnDrop(null, yang, Scatter(c), killerId);
            // v0.28.0 (M3): o dražší kusy se v partě losuje (Chci / Na prodej / Nechci), zbytek padá na zem jako dřív
            foreach (var it in items) if (!LootRoll.HostStart(it, share, c)) SpawnDrop(it, 0, Scatter(c), killerId);
            Net.I?.HostSendMobDeath(m.id);
            if (m.group != null && m.group.AllDead && !m.group.temporary)
                m.group.respawnAt = Time.time + (m.group.respawnDelay > 0f ? m.group.respawnDelay : m.group.isBoss ? 300f : m.group.isMetin ? 90f : 25f);
        }

        Vector3 Scatter(Vector3 c)
        {
            var r = Random.insideUnitCircle * 1.6f;
            return WorldMap.GroundAt(Dungeon.ClampInside(c + new Vector3(r.x, 0, r.y), c));
        }

        // ---------- Předměty na zemi ----------
        public GroundItem SpawnDrop(ItemInstance it, int yang, Vector3 pos, int owner, int forceId = 0)
        {
            var go = new GameObject("Drop");
            go.transform.SetParent(dropRoot, false);
            go.transform.position = pos;
            var g = go.AddComponent<GroundItem>();
            int id = forceId > 0 ? forceId : nextDropId++;
            g.Init(id, it, yang, owner);
            drops[id] = g;
            if (authority) Net.I?.HostSendDropSpawn(g);
            return g;
        }

        public void RemoveDrop(int id, bool broadcast)
        {
            if (!drops.TryGetValue(id, out var g)) return;
            drops.Remove(id);
            if (g != null) Destroy(g.gameObject);
            if (broadcast && authority) Net.I?.HostSendDropRemove(id);
        }

        /// <summary>Žádost o sebrání (autorita). Vrací true, když hráč může předmět dostat.</summary>
        public bool TryTakeDrop(int dropId, int playerId, out ItemInstance item, out int yang)
        {
            item = null; yang = 0;
            if (!drops.TryGetValue(dropId, out var g) || g == null) return false;
            if (!g.CanPick(playerId)) return false;
            item = g.item; yang = g.yang;
            RemoveDrop(dropId, true);
            return true;
        }

        public GroundItem NearestDrop(Vector3 p, float r, int playerId)
        {
            GroundItem best = null; float bd = r;
            foreach (var g in drops.Values)
            {
                if (g == null || !g.CanPick(playerId)) continue;
                Vector3 d = g.transform.position - p; d.y = 0;
                if (d.magnitude < bd) { bd = d.magnitude; best = g; }
            }
            return best;
        }

        // ---------- Spawny ----------
        public void CreateSpawns()
        {
            if (spawnsCreated) return;
            spawnsCreated = true;
            var rng = new System.Random(12345);
            foreach (var wm in WorldMap.All)
            foreach (var z in wm.zones)
            {
                for (int i = 0; i < z.groups; i++)
                {
                    var g = new MonsterGroup { zone = z, center = RandomPointInZone(rng, z) };
                    int n = 2 + rng.Next(3);
                    g.mobIds = new string[n];
                    string main = z.mobs[rng.Next(z.mobs.Length)];
                    for (int k = 0; k < n; k++) g.mobIds[k] = rng.NextDouble() < 0.75 ? main : z.mobs[rng.Next(z.mobs.Length)];
                    groups.Add(g);
                    SpawnGroup(g);
                }
                for (int i = 0; i < z.metins; i++)
                {
                    var g = new MonsterGroup { zone = z, isMetin = true, mobIds = new[] { z.metin }, center = RandomPointInZone(rng, z) };
                    groups.Add(g);
                    SpawnGroup(g);
                }
            }
            var b1 = new MonsterGroup { isBoss = true, mobIds = new[] { "boss_wolf_king", "grey_wolf", "grey_wolf" }, center = WorldMap.BossWolfLair };
            var b2 = new MonsterGroup { isBoss = true, mobIds = new[] { "boss_rock_ape", "oath_general", "oath_soldier", "oath_soldier" }, center = WorldMap.BossApeLair };
            var b3 = new MonsterGroup { isBoss = true, mobIds = new[] { "boss_bestial_captain", "bestial_soldier", "bestial_archer", "bestial_soldier" }, center = WorldMap.BossCaptainLair };
            var b4 = new MonsterGroup { isBoss = true, mobIds = new[] { "boss_orc_warlord", "orc_veteran", "orc_raider", "orc_veteran" }, center = WorldMap.BossWarlordLair };
            groups.Add(b1); groups.Add(b2); groups.Add(b3); groups.Add(b4);
            SpawnGroup(b1); SpawnGroup(b2); SpawnGroup(b3); SpawnGroup(b4);
            // Podzemí Nevreth: skupiny v chodbách se obnovují po 3 minutách, Morvak po 5
            foreach (var (c, ids) in Dungeon.Groups)
            {
                bool boss = ids[0] == Dungeon.BossId;
                var g = new MonsterGroup { isBoss = boss, mobIds = ids, center = Dungeon.Origin + c, respawnDelay = boss ? 300f : 180f };
                groups.Add(g);
                SpawnGroup(g);
            }
            // Zapečetěný chrám: skupiny po 3 minutách, kámen Fuanoh Lv 57 po 5 minutách, Kharzul po 10 minutách
            foreach (var (c, ids) in Temple.Groups)
            {
                bool boss = ids[0] == Temple.BossId;
                var g = new MonsterGroup { isBoss = boss, mobIds = ids, center = Temple.Origin + c, respawnDelay = boss ? 600f : 180f };
                groups.Add(g);
                SpawnGroup(g);
            }
            // v0.29.0 (L2): Strom duší – skupiny po 3 minutách, Eldrun po 10
            foreach (var (c, ids) in SoulTree.Groups)
            {
                bool boss = ids[0] == SoulTree.BossId;
                var g = new MonsterGroup { isBoss = boss, mobIds = ids, center = SoulTree.Origin + c, respawnDelay = boss ? 600f : 180f };
                groups.Add(g);
                SpawnGroup(g);
            }
            // v0.24.0 (L2): světový boss Kalethu – písečný kolos Sahrun, obnova po 15 minutách (bez doprovodu)
            var kb = new MonsterGroup { isBoss = true, mobIds = new[] { Kaleth.BossId }, center = Kaleth.BossWorld, respawnDelay = 900f };
            groups.Add(kb);
            SpawnGroup(kb);
            var tm = new MonsterGroup { isMetin = true, mobIds = new[] { "metin_temple" }, center = Temple.W(Temple.MetinLocal), respawnDelay = 300f };
            groups.Add(tm);
            SpawnGroup(tm);
            // v0.20.0 (Q2): elity pro úkoly – vlastní doupě v pásmu (mimo cesty), s doprovodem, obnova po 2 minutách
            foreach (var (id, zone, escort) in Elites)
            {
                var z = FindZone(zone);
                if (z == null) continue;
                var g = new MonsterGroup { zone = z, mobIds = new[] { id, escort, escort }, center = EliteLair(id), respawnDelay = 120f };
                groups.Add(g);
                SpawnGroup(g);
            }
            // v0.19.0 (H2): Doly Černé rudy – skupiny se rozestaví až při startu výpravy (Mine.HostTick), samy se neobnovují
            Mine.groups.Clear();
            foreach (var (c, ids) in Mine.Groups)
                Mine.groups.Add(new MonsterGroup { isBoss = ids[0] == Mine.BossId, mobIds = ids, center = Mine.Origin + c, respawnDelay = 1e7f });
        }

        /// <summary>v0.20.0 (Q2): elitní nepřátelé – id, pásmo, doprovod.</summary>
        public static readonly (string id, string zone, string escort)[] Elites =
        {
            ("elite_grar", "Vlčí pláně", "blue_wolf"),
            ("elite_vargas", "Kaňon Popelavé mlhy", "blackwind_soldier"),
            ("elite_ugrash", "Tábořiště Krvavých klů", "orc_veteran"),
            ("elite_morwen", "Mlžný mokřad", "wood_ghost"),   // v0.29.0
        };

        public static WorldMap.Zone FindZone(string czName)
        {
            string n = Loc.T(czName);
            foreach (var m in WorldMap.All) foreach (var z in m.zones) if (z.name == n) return z;
            return null;
        }

        /// <summary>Doupě elity: bod v pásmu co nejdál od cest a vesnice (pevné semínko, stejné u hostu i klientů).</summary>
        public static Vector3 EliteLair(string id)
        {
            string zn = null;
            foreach (var e in Elites) if (e.id == id) zn = e.zone;
            var z = zn != null ? FindZone(zn) : null;
            if (z == null) return Vector3.zero;
            int seed = 0x5151; foreach (char c in id) seed = seed * 31 + c;
            var rng = new System.Random(seed & 0x7fffffff);
            Vector3 best = RandomPointInZone(rng, z); float bestScore = -1f;
            var map = WorldMap.At(best);
            for (int i = 0; i < 40; i++)
            {
                var p = RandomPointInZone(rng, z);
                float score = map != null ? Mathf.Min(map.PathDistance(p.x - map.origin.x, p.z - map.origin.z), 40f) : 0f;
                if (score > bestScore) { bestScore = score; best = p; }
            }
            return best;
        }

        // ------------------------------------------------------------------ v0.20.0 (Q5): dungeon se obnoví, když ho všichni opustí
        public static readonly int[] ResettingDungeons = { Dungeon.MapIndex, Temple.MapIndex, SoulTree.MapIndex };
        readonly Dictionary<int, float> emptySince = new Dictionary<int, float>();
        readonly HashSet<int> visited = new HashSet<int>();
        public const float DungeonResetDelay = 3f;

        void DungeonResetTick()
        {
            foreach (int mi in ResettingDungeons)
            {
                int n = 0;
                foreach (var a in avatars) if (a != null && WorldMap.At(a.Pos)?.index == mi) n++;
                if (n > 0) { visited.Add(mi); emptySince.Remove(mi); continue; }
                if (!visited.Contains(mi) || HardMode.Reserved(mi)) continue;
                if (!emptySince.TryGetValue(mi, out float t0)) { emptySince[mi] = Time.time; continue; }
                if (Time.time - t0 < DungeonResetDelay) continue;
                HardMode.HostEmptied(mi);   // v0.28.0 (H1): zpátky na normální verzi
                ResetDungeon(mi);
            }
        }

        /// <summary>Host: všechna monstra v dungeonu znovu, vyvolaná pryč, truhla pryč, pasti a páky do výchozího stavu.</summary>
        public void ResetDungeon(int mapIndex)
        {
            visited.Remove(mapIndex); emptySince.Remove(mapIndex);
            var dead = new List<Monster>();
            foreach (var m in monsters.Values) if (m != null && WorldMap.At(m.transform.position)?.index == mapIndex) dead.Add(m);
            foreach (var m in dead) RemoveMonster(m);
            foreach (var g in groups)
                if (WorldMap.At(g.center)?.index == mapIndex) SpawnGroup(g);
            ApplyDungeonReset(mapIndex);
            Net.I?.HostSendDungeonReset(mapIndex);
            if (local != null) Debug.Log("[M2] Dungeon reset " + mapIndex);
        }

        /// <summary>Host i klient: truhla a stav dungeonu.</summary>
        public static void ApplyDungeonReset(int mapIndex)
        {
            if (mapIndex == Dungeon.MapIndex && DungeonChest.Current != null) Object.Destroy(DungeonChest.Current.gameObject);
            if (mapIndex == SoulTree.MapIndex) { DungeonChest.Clear(DungeonChest.Kind.Tree); Temple.ClearHazards(false); SoulTree.ResetState(); }
            if (mapIndex == Temple.MapIndex)
            {
                if (DungeonChest.CurrentTemple != null) Object.Destroy(DungeonChest.CurrentTemple.gameObject);
                Temple.ClearHazards(false);
                Temple.ResetState();
            }
        }

        /// <summary>Testy: uklidí monstra v dolech (po zkušebním vstupu).</summary>
        public void ResetMineForTest()
        {
            var list = new List<Monster>();
            foreach (var m in monsters.Values) if (m != null && Mine.In(m.transform.position)) list.Add(m);
            foreach (var m in list) DespawnMonster(m);
        }

        /// <summary>v0.19.0: rozestaví skupinu hned (výprava do dolů).</summary>
        public void RespawnGroup(MonsterGroup g) => SpawnGroup(g);

        /// <summary>v0.19.0: odstraní monstrum bez kořisti a bez obnovy skupiny (úklid dolů). Klienti ho smažou s dalším úplným stavem.</summary>
        public void DespawnMonster(Monster m)
        {
            if (m == null) return;
            monsters.Remove(m.id);
            if (m.group != null) m.group.members.Remove(m);
            Destroy(m.gameObject);
        }

        public static Vector3 RandomPointInZone(System.Random rng, WorldMap.Zone z)
        {
            for (int tries = 0; tries < 60; tries++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                Vector3 lp;
                if (z.radius > 0f)
                {
                    float rr = Mathf.Sqrt((float)rng.NextDouble()) * (z.radius - 6f);
                    lp = new Vector3(z.center.x + Mathf.Cos(a) * rr, 0, z.center.y + Mathf.Sin(a) * rr);
                }
                else
                {
                    float r = Mathf.Lerp(z.rMin + 4f, z.rMax - 4f, (float)rng.NextDouble());
                    lp = new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
                    if (z.map.InAnyPocket(lp.x, lp.z)) continue;
                }
                if (Mathf.Max(Mathf.Abs(lp.x), Mathf.Abs(lp.z)) > z.map.half - 50f) continue;
                // v Údolí orků zůstávají cesty volnější – z nádvoří se dá dojít ven i na nižším levelu
                if (z.map.PathDistance(lp.x, lp.z) < (z.map.IsValley ? 14f : 6f)) continue;
                if (z.map.IsValley && OrcValleyBuilder.NearCamp(lp, 9f)) continue;
                var p = lp + z.map.origin;
                if (z.map.Height(p.x, p.z) < z.map.waterLevel + 0.3f) continue;
                if (WorldMap.NearAnyLair(p, 25f)) continue;
                if ((p - z.map.portalPos).magnitude < 20f) continue;
                if (DungeonGate.NearGate(p, 30f)) continue;   // v0.19.0: u vchodů do dungeonů se nespawnuje
                return z.map.Ground(p);
            }
            return z.map.Ground(z.map.origin + (z.radius > 0f ? new Vector3(z.center.x, 0, z.center.y) : new Vector3(z.rMin + 5f, 0, 0)));
        }

        public const float WaterLevel = -3.6f;

        void SpawnGroup(MonsterGroup g)
        {
            g.members.Clear();
            if (g.isMetin)
            {
                var rng = new System.Random(Random.Range(0, 99999));
                if (g.zone != null) g.center = RandomPointInZone(rng, g.zone);
            }
            for (int i = 0; i < g.mobIds.Length; i++)
            {
                Vector3 p = g.center;
                if (i > 0 || !g.isBoss)
                {
                    float a = i * 2.4f;
                    p += new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (g.mobIds.Length > 1 ? 2.5f : 0f);
                }
                // v0.29.0: kdo by stál v tůni, posune se ke středu skupiny (ten je vždy na suchu)
                if (!g.isBoss && WorldMap.HeightAt(p.x, p.z) < WorldMap.At(p).waterLevel + 0.1f) p = Vector3.Lerp(g.center, p, 0.35f);
                SpawnMonster(g.mobIds[i], WorldMap.GroundAt(p), g);
            }
            g.respawnAt = -1f;
        }

        float lodT;
        Camera lodCam;

        /// <summary>LOD monster podle vzdálenosti od kamery (každých 0,25 s): blízko plná animace, dál zjednodušená, daleko / na jiné mapě skryté.</summary>
        /// <summary>Monstra do 70 m od kamery (obnovuje UpdateLod 4× za sekundu) – pro jmenovky v UI, ať se neprochází všech ~650.</summary>
        public readonly List<Monster> nearCam = new List<Monster>();
        public int sleeping;   // počet uspaných monster (pro test výkonu)

        void UpdateLod()
        {
            lodT -= Time.unscaledDeltaTime;
            if (lodT > 0f) return;
            lodT = 0.25f;
            if (lodCam == null) lodCam = Camera.main;
            if (lodCam == null) return;
            Vector3 c = lodCam.transform.position;
            var camMap = local != null ? WorldMap.At(local.transform.position) : WorldMap.At(c);
            MapCulling.Show(MapCulling.MapOf(local != null ? local.transform.position : c));
            float far = camMap != null && camMap.IsDungeon ? 90f : GfxQuality.MonsterFar;
            nearCam.Clear();
            sleeping = 0;
            foreach (var m in monsters.Values)
            {
                if (m == null || m.rig == null) continue;
                Vector3 p = m.transform.position;
                float dx = p.x - c.x, dz = p.z - c.z;
                float d2 = dx * dx + dz * dz;
                int lvl = d2 > far * far || m.Map != camMap ? 2 : d2 > 60f * 60f ? 1 : 0;
                if (m == null || (local != null && local.selected == m)) lvl = 0;
                m.rig.SetLod(lvl);
                if (lvl < 2) m.rig.SetDetail(d2 > Rig.DetailNear * Rig.DetailNear && !(local != null && local.selected == m));   // v0.16.0 (G2)
                // v0.12.1: skryté monstrum, u kterého není žádný hráč (ani vzdálený v MP), úplně uspat – bez Update/LateUpdate.
                // Mrtvá a vybraná monstra se neuspávají; probudí se, jakmile se hráč přiblíží nebo je uvidí kamera.
                bool sleep = lvl >= 2 && !m.dead && !AnyAvatarNear(p, 100f);
                if (m.enabled == sleep) { if (sleep) m.ResetAbandoned(); m.enabled = !sleep; m.rig.enabled = !sleep; }
                if (sleep) sleeping++;
                if (d2 < 70f * 70f && !m.asleep) nearCam.Add(m);
            }
            // v0.16.0 (G2): NPC a ostatní hráči – na dálku bez stínu a s hrubším modelem
            foreach (var n in npcs)
            {
                if (n == null || n.rig == null) continue;
                Vector3 p = n.transform.position; float dx = p.x - c.x, dz = p.z - c.z;
                n.rig.SetDetail(dx * dx + dz * dz > Rig.DetailNear * Rig.DetailNear);
            }
            foreach (var av in avatars)
            {
                var rp = av as RemotePlayer;
                if (rp == null || rp.rig == null) continue;
                Vector3 p = rp.transform.position; float dx = p.x - c.x, dz = p.z - c.z;
                rp.rig.SetDetail(dx * dx + dz * dz > Rig.DetailNear * Rig.DetailNear * 2.2f);   // hráči až dál (lépe vidět výbavu)
            }
        }

        float mineT;

        void Update()
        {
            UpdateLod();
            MapOverlay.Tick();
            Mine.LocalTick(local);
            Temple.UpdateHazards(local != null && !local.IsDead ? local : null, Time.deltaTime);   // v0.28.0: zóny i mimo chrám (těžké dungeony)
            if (authority) { HardMode.HostTick(this, Time.deltaTime); LootRoll.HostTick(); }
            if (authority && spawnsCreated) { mineT -= Time.deltaTime; if (mineT <= 0f) { mineT = 0.25f; Mine.HostTick(this); } }
            if (!authority || !spawnsCreated) return;
            spawnCheck -= Time.deltaTime;
            if (spawnCheck > 0f) return;
            spawnCheck = 1f;
            DungeonResetTick();
            foreach (var g in groups)
            {
                if (g.respawnAt > 0f && Time.time > g.respawnAt)
                {
                    // nespawnovat hráči přímo pod nosem
                    if (AnyAvatarNear(g.center, 12f)) { g.respawnAt = Time.time + 5f; continue; }
                    // odstraň zbytky
                    foreach (var m in g.members.ToArray()) if (m != null && m.dead) RemoveMonster(m);
                    SpawnGroup(g);
                }
            }
        }

        public void ResetAll()
        {
            ClearAllMonsters();
            groups.Clear();
            spawnsCreated = false;
            Mine.ResetState();
            HardMode.Reset(); LootRoll.Reset();
            Temple.ClearHazards(false); Temple.ResetState(); SoulTree.ResetState();
            visited.Clear(); emptySince.Clear();
            nextMobId = 1; nextDropId = 1;
        }

        public void ClearAllMonsters()
        {
            foreach (var m in new List<Monster>(monsters.Values)) if (m != null) Destroy(m.gameObject);
            monsters.Clear();
            foreach (var d in new List<GroundItem>(drops.Values)) if (d != null) Destroy(d.gameObject);
            drops.Clear();
        }
    }
}
