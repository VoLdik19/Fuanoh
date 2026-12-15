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
            if (m.IsDungeon) m = WorldMap.All[0];                 // z podzemí zpět do Reeky
            if (m.IsValley) return WorldMap.GroundAt(OrcValleyBuilder.TeleporterWorld(OrcValleyBuilder.NearestTeleporter(p)) + new Vector3(0, 0, 3f));   // nejbližší tábořiště
            return WorldMap.GroundAt(m.townSpawn);
        }

        void Awake()
        {
            I = this;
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
            WorldMap.All.Clear();
            maps = new WorldMap[5];   // Reeka, Soden, Podzemí Nevreth, Údolí orků – Puertono, Zapečetěný chrám
            for (int i = 0; i < maps.Length; i++)
            {
                var go = new GameObject("Map " + i);
                go.transform.SetParent(transform, false);
                maps[i] = go.AddComponent<WorldMap>();
                maps[i].Build(i);
                Lap("map" + i);
            }
            map = maps[0];
            VillageBuilder.Build(transform, this);
            Lap("reeka");
            BakraBuilder.Build(transform, this, maps[1]);
            Lap("soden");
            Portal.Create(transform, maps[0].portalPos, maps[1].portalPos, Loc.T("Brána do Sodenu"));
            Portal.Create(transform, maps[1].portalPos, maps[0].portalPos, Loc.T("Brána do Reeky"));
            Dungeon.Build(transform, this);
            Lap("dungeon");
            OrcValleyBuilder.Build(transform, this, maps[WorldMap.ValleyIndex]);
            Lap("valley");
            Temple.Build(transform, this);
            Lap("temple");
            GfxQuality.TagDecor(transform);
            GfxQuality.Apply();
            MapCulling.Collect(transform);
            Lap("decor");
            BuildTimes = bt.ToString() + " sinceAppStart=" + (Time.realtimeSinceStartup * 1000f).ToString("0") + " ms";
        }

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
            go.transform.SetParent(mobRoot, false);
            var m = go.AddComponent<Monster>();
            int id = forceId > 0 ? forceId : nextMobId++;
            m.Init(id, d, pos, g);
            monsters[id] = m;
            if (g != null) g.members.Add(m);
            if (defId == Dungeon.BossId) Dungeon.OnBossSpawned();
            if (defId == Temple.BossId) Temple.OnBossSpawned();
            return m;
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
                if (m == null || m.dead) continue;
                float d = m.Dist(p) - m.radius;
                if (d < bd) { bd = d; best = m; }
            }
            return best;
        }

        /// <summary>Lokální hráč zasáhl monstrum. Na klientovi se zásah posílá hostu.</summary>
        public void HitMonster(Monster m, int dmg, bool crit, Avatar attacker, float knock)
        {
            if (m == null || m.dead) return;
            FX.Number(m.transform.position + Vector3.up * (m.def.isMetin ? 4.5f : 1.8f * m.def.scale), dmg.ToString(), crit ? new Color(1f, 0.3f, 0.2f) : new Color(1f, 0.95f, 0.8f), crit ? 1.4f : 1f);
            Sfx.Play(crit ? SfxId.Crit : SfxId.Hit, 0.8f);
            if (attacker is LocalPlayer) CameraRig.Shake(crit ? 0.1f : 0.035f);
            FX.Burst(m.transform.position + Vector3.up * 1f, crit ? new Color(1f, 0.4f, 0.2f) : new Color(1f, 0.9f, 0.6f), crit ? 10 : 5, 4f);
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
            foreach (int pid in share)
            {
                if (local != null && pid == local.playerId) local.OnKillReward(m.def, part);
                else Net.I?.HostSendReward(pid, m.def.id, part);
            }
            // drop
            int yangBonus = local != null && killerId == local.playerId ? local.ch.stats.yangBonus : 0;
            var items = DropSystem.Roll(m.def, lvl, yangBonus, out int yang);
            Vector3 c = m.transform.position;
            if (yang > 0) SpawnDrop(null, yang, Scatter(c), killerId);
            foreach (var it in items) SpawnDrop(it, 0, Scatter(c), killerId);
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
            // Zapečetěný chrám: skupiny po 3 minutách, kámen Fuanoh Lv 65 po 5 minutách, Kharzul po 10 minutách
            foreach (var (c, ids) in Temple.Groups)
            {
                bool boss = ids[0] == Temple.BossId;
                var g = new MonsterGroup { isBoss = boss, mobIds = ids, center = Temple.Origin + c, respawnDelay = boss ? 600f : 180f };
                groups.Add(g);
                SpawnGroup(g);
            }
            var tm = new MonsterGroup { isMetin = true, mobIds = new[] { "metin_temple" }, center = Temple.W(Temple.MetinLocal), respawnDelay = 300f };
            groups.Add(tm);
            SpawnGroup(tm);
        }

        Vector3 RandomPointInZone(System.Random rng, WorldMap.Zone z)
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
                if (m.enabled == sleep) { m.enabled = !sleep; m.rig.enabled = !sleep; }
                if (sleep) sleeping++;
                if (d2 < 70f * 70f) nearCam.Add(m);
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

        void Update()
        {
            UpdateLod();
            if (!authority || !spawnsCreated) return;
            spawnCheck -= Time.deltaTime;
            if (spawnCheck > 0f) return;
            spawnCheck = 1f;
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
