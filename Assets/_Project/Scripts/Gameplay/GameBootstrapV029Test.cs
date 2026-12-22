using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace M2
{
    /// <summary>
    /// v0.29.0: -featuretest -v029test -part forest|wake|tree|boss (Les šepotů, spící stromy, Strom duší, Eldrun)
    /// a ve dvou: -mpforesttest host|client složka.
    /// </summary>
    public partial class GameBootstrap
    {
        void ForestHero(PlayerData d)
        {
            d.level = 72; d.questStage = Quests.List.Length;
            d.equipment[0] = new ItemInstance(DB.ForJob("whisper_sword", d.job), 1, 7);
            d.equipment[1] = new ItemInstance("whisper_plate", 1, 7);
        }

        IEnumerator V029Test(string dir, System.Text.StringBuilder log)
        {
            var args = System.Environment.GetCommandLineArgs();
            int pi = System.Array.IndexOf(args, "-part");
            string part = pi >= 0 && pi + 1 < args.Length ? args[pi + 1] : "all";
            void Check(bool ok, string what) => log.AppendLine((ok ? "ok   " : "FAIL ") + what);
            var ch = player.ch; var d = ch.data;
            ForestHero(d); player.level = 72; ch.Recompute(); ch.hp = ch.stats.maxHP; ch.Changed();
            if (part == "all" || part == "forest") yield return V029Forest(dir, log, Check);
            if (part == "all" || part == "wake") yield return V029Wake(dir, log, Check);
            if (part == "all" || part == "tree") yield return V029Tree(dir, log, Check);
            if (part == "all" || part == "boss") yield return V029Boss(dir, log, Check);
            log.AppendLine("v029 test done");
        }

        void FreezeMap(int map) { foreach (var m in world.monsters.Values) if (m != null && m.Map.index == map) m.frozen = true; }

        IEnumerator V029Forest(string dir, System.Text.StringBuilder log, System.Action<bool, string> Check)
        {
            var ch = player.ch;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            world.EnsureMap(Forest.MapIndex);
            log.AppendLine("forest build " + sw.ElapsedMilliseconds + " ms; " + World.LazyTimes);
            var map = world.maps[Forest.MapIndex];
            FreezeMap(Forest.MapIndex);
            // skupiny stojí ve svých pásmech, na suchu a ne v tábořišti
            int mobs = 0, dry = 0, dorm = 0, elite = 0, stones = 0; var perZone = new Dictionary<string, int>();
            foreach (var m in world.monsters.Values)
            {
                if (m == null || m.Map != map) continue;
                if (m.def.isMetin) stones++; else mobs++;
                if (m.def.elite) elite++;
                if (m.asleep) dorm++;
                if (m.transform.position.y >= map.waterLevel - 0.5f && !WorldMap.InVillage(m.transform.position)) dry++; else log.AppendLine("  mokro/tábor: " + m.def.id + " " + (m.transform.position - map.origin));
                string z = map.ZoneAt(m.transform.position)?.name ?? "-"; perZone.TryGetValue(z, out int n); perZone[z] = n + 1;
            }
            foreach (var kv in perZone) log.AppendLine("  zone " + kv.Key + ": " + kv.Value);
            Check(mobs > 120 && stones == 9 && elite == 1, "monstra v lese " + mobs + ", kameny " + stones + ", elita " + elite);
            Check(dry == mobs + stones, "všechna monstra na suchu a mimo tábořiště " + dry);
            Check(dorm >= 12, "spících stromů " + dorm);
            Check(WorldMap.InVillage(map.townSpawn) && !WorldMap.InVillage(map.origin + new Vector3(0, 0, -170f)), "tábořiště je bezpečné");
            Check(Quests.FindNpc(NpcKind.Guard, 7) != null && Quests.FindNpc(NpcKind.GeneralStore, 7) != null && Quests.FindNpc(NpcKind.Teleporter, 7) != null, "NPC v tábořišti");
            // cesta z tábořiště ke stromu není strmá a je suchá
            float steep = 0f; bool wet = false;
            for (float z = -262f; z < 6f; z += 2f)
            {
                float best = 0f, bd = 99f; for (float x = -24f; x <= 24f; x += 1f) { float pd = map.PathDistance(x, z); if (pd < bd) { bd = pd; best = x; } }
                float h = map.Height(map.origin.x + best, z), h2 = map.Height(map.origin.x + best, z + 2f);
                steep = Mathf.Max(steep, Mathf.Abs(h2 - h) / 2f); if (h < map.waterLevel + 0.2f) wet = true;
            }
            Check(steep < 0.75f && !wet, "hlavní cesta schůdná (sklon " + steep.ToString("0.00") + ")");
            var shots = new (string n, Vector2 p, float yaw, float pitch, float dist)[]
            {
                ("f01_camp", new Vector2(-1f, -281f), 190f, 14f, 13f), ("f02_camp_out", new Vector2(0f, -270f), 0f, 12f, 12f),
                ("f03_edge", new Vector2(-2f, -180f), 20f, 12f, 12f), ("f04_grove", new Vector2(-168f, -26f), 280f, 13f, 14f),
                ("f05_grove2", new Vector2(-205f, -12f), 40f, 10f, 11f), ("f06_marsh", new Vector2(168f, 6f), 80f, 14f, 14f),
                ("f07_roots", new Vector2(4f, 185f), 10f, 12f, 13f), ("f08_tree_far", new Vector2(0f, -62f), 0f, 3f, 9f),
                ("f09_tree_gate", new Vector2(0f, 2f), 0f, 6f, 13f), ("f10_ring", new Vector2(-62f, 14f), 80f, 6f, 12f),
            };
            foreach (var s in shots)
            {
                player.TeleportTo(map.origin + new Vector3(s.p.x, 0, s.p.y), s.yaw);
                camRig.yaw = s.yaw; camRig.pitch = s.pitch; camRig.distance = s.dist; ch.hp = ch.stats.maxHP;
                yield return Shot(dir, s.n, s.n == "f01_camp" ? 3f : 1.2f);
                log.AppendLine("  " + s.n + " fps " + (1f / Time.smoothDeltaTime).ToString("0") + " area " + WorldMap.AreaName(player.transform.position));
            }
            // sběr šepotek
            var set = Gather.Find("glowcaps");
            var pts = Gather.Points(set.Value);
            Check(pts.Count == 14, "šepotky na palouku " + pts.Count);
            ch.data.questStage = System.Array.FindIndex(Quests.List, q => q.target == "glowcaps"); ch.data.questAccepted = true; ch.data.questProgress = 0; ch.Changed();
            player.TeleportTo(pts[0] + new Vector3(0, 0, -2.5f), 0f); camRig.yaw = 0f; camRig.pitch = 18f; camRig.distance = 7f;
            yield return Shot(dir, "f11_glowcap", 1.6f);
            Check(Gather.Nearest(player.transform.position) != null, "šepotka stojí v lese");
            // dialogy a mapa říše
            var tele = Quests.FindNpc(NpcKind.Teleporter, 0);
            player.TeleportTo(tele.transform.position + new Vector3(0, 0, -2f), 0f);
            yield return new WaitForSeconds(0.5f);
            gameUI.OpenNpc(tele); yield return Shot(dir, "f12_teleporter", 0.6f); gameUI.CloseAllForTest();
            gameUI.TestRealm = true; gameUI.TestRealmHover = 7; yield return Shot(dir, "f13_realm", 0.8f); gameUI.TestRealmHover = -1; gameUI.TestRealm = false; gameUI.CloseAllForTest();
        }

        IEnumerator V029Wake(string dir, System.Text.StringBuilder log, System.Action<bool, string> Check)
        {
            var ch = player.ch;
            world.EnsureMap(Forest.MapIndex);
            foreach (var m in world.monsters.Values) if (m != null) m.frozen = false;
            foreach (string id in new[] { "wood_sprout", "wood_treant", "wood_elder" })
            {
                Monster t = null;
                foreach (var m in world.monsters.Values) if (m != null && !m.dead && m.def.id == id && m.asleep) { t = m; break; }
                Check(t != null, id + " spí");
                if (t == null) continue;
                Vector3 p = t.transform.position;
                foreach (var m in world.monsters.Values) if (m != null && m != t && m.Map.index == Forest.MapIndex && (m.transform.position - p).sqrMagnitude < 40f * 40f) m.frozen = true;
                Vector3 dir2 = Vector3.back;
                player.TeleportTo(p + dir2 * (t.def.aggroRange + 5f), 0f); ch.hp = ch.stats.maxHP;
                camRig.yaw = 0f; camRig.pitch = 12f; camRig.distance = 8f;
                yield return Shot(dir, "w_" + id + "_0", 1f);
                Check(t.asleep && world.NearestMonster(p, 2f) != t, id + " na dálku spí a nejde zaměřit");
                player.TeleportTo(p + dir2 * (t.def.aggroRange - 1.5f), 0f);
                float t0 = Time.time; while (t.asleep && Time.time - t0 < 2f) yield return null;
                Check(!t.asleep && t.target == player, id + " se probudil (" + (Time.time - t0).ToString("0.00") + " s)");
                yield return Shot(dir, "w_" + id + "_1", 0.35f);
                yield return Shot(dir, "w_" + id + "_2", 1.2f);
                // hráč uteče → strom se vrátí a znovu usne
                player.TeleportTo(p + new Vector3(0, 0, -80f), 0f);
                t0 = Time.time; while (!t.asleep && Time.time - t0 < 14f) { ch.hp = ch.stats.maxHP; yield return null; }
                Check(t.asleep, id + " zase usnul po " + (Time.time - t0).ToString("0.0") + " s");
                // zásah ho vzbudí
                t.ApplyDamage(100, player, 0f);
                Check(!t.asleep && t.hp < t.MaxHp, id + " zásah ho vzbudí");
                t.ApplyDamage(9999999, player, 0f);
                yield return new WaitForSeconds(0.3f);
                Check(t == null || t.dead, id + " jde zabít");
            }
            // ostatní tvorové zblízka
            var spot = world.maps[Forest.MapIndex].origin + new Vector3(0, 0, -52f);
            player.TeleportTo(spot, 0f); camRig.yaw = 0f; camRig.pitch = 10f; camRig.distance = 7.5f;
            string[] line = { "wood_ghost", "wood_sporeling", "wood_wisp", "wood_drowned", "wood_banshee", "elite_morwen", "soul_keeper", "soul_archer", "soul_treant" };
            for (int k = 0; k < 3; k++)
            {
                var made = new List<Monster>();
                for (int i = 0; i < 3; i++)
                {
                    var g = new MonsterGroup { center = spot, mobIds = new[] { line[k * 3 + i] }, temporary = true };
                    var m = world.SpawnMonster(line[k * 3 + i], WorldMap.GroundAt(spot + new Vector3((i - 1) * 3.6f, 0, 3.5f)), g);
                    m.frozen = true; m.transform.rotation = Quaternion.Euler(0, 180f, 0); made.Add(m);
                }
                yield return Shot(dir, "w_line" + k, 1f);
                foreach (var m in made) m.rig.PlayAttack(1, 0.8f);
                yield return Shot(dir, "w_line" + k + "_atk", 0.35f);
                foreach (var m in made) world.DespawnMonster(m);
            }
        }

        IEnumerator V029Tree(string dir, System.Text.StringBuilder log, System.Action<bool, string> Check)
        {
            var ch = player.ch; var d = ch.data;
            world.EnsureMap(Forest.MapIndex);
            d.level = 69; Check(!DungeonGate.TryEnter(player, SoulTree.MapIndex, out string why), "pod Lv 70 ne: " + why);
            d.level = 72;
            player.TeleportTo(DungeonGate.Arrive(SoulTree.MapIndex), 0f);
            yield return new WaitForSeconds(0.4f);
            var guard = world.npcs.Find(n => n.kind == NpcKind.DungeonGuard && n.gateDungeon == SoulTree.MapIndex);
            Check(guard != null && WorldMap.InVillage(guard.transform.position), "strážkyně u stromu");
            gameUI.OpenNpc(guard); yield return Shot(dir, "s00_guard", 0.6f); gameUI.CloseAllForTest();
            var sw = System.Diagnostics.Stopwatch.StartNew();
            Check(DungeonGate.TryEnter(player, SoulTree.MapIndex, out why) && SoulTree.In(player.transform.position), "vstup do stromu");
            log.AppendLine("tree build " + sw.ElapsedMilliseconds + " ms");
            FreezeMap(SoulTree.MapIndex);
            // síně a větve navazují: výška se mezi sousedními body nemění skokem
            float jump = 0f; Vector2 at = Vector2.zero;
            foreach (var a in SoulTree.Areas)
                for (float x = a.x + 0.5f; x < a.z - 0.5f; x += 1f)
                    for (float z = a.y + 0.5f; z < a.w - 0.5f; z += 1f)
                    {
                        float h = WorldMap.HeightAt(SoulTree.Origin.x + x, z);
                        foreach (var o in new[] { new Vector2(1f, 0), new Vector2(0, 1f) })
                        {
                            var q = new Vector3(SoulTree.Origin.x + x + o.x, 0, z + o.y);
                            if (!SoulTree.Walkable(q, 0.4f)) continue;
                            float dh = Mathf.Abs(WorldMap.HeightAt(q.x, q.z) - h); if (dh > jump) { jump = dh; at = new Vector2(x, z); }
                        }
                    }
            Check(jump < 0.7f, "podlaha bez schodů, největší skok " + jump.ToString("0.00") + " u " + at);
            int bad = 0; foreach (var m in world.monsters.Values) if (m != null && m.Map.index == SoulTree.MapIndex && !SoulTree.Walkable(m.transform.position, 0.3f)) { bad++; log.AppendLine("  mimo větev: " + m.def.id + " " + (m.transform.position - SoulTree.Origin)); }
            Check(bad == 0, "monstra stojí na větvích");
            // pád z větve
            player.TeleportTo(WorldMap.GroundAt(SoulTree.W(40f, -44f)), 0f); yield return new WaitForSeconds(0.3f);
            player.TeleportTo(SoulTree.W(40f, -20f), 0f); yield return new WaitForSeconds(0.4f);
            Check(SoulTree.Walkable(player.transform.position, 0.2f), "mimo větev se nespadne: " + (player.transform.position - SoulTree.Origin));
            var shots = new (string n, Vector2 p, float yaw, float pitch, float dist)[]
            {
                ("s01_entrance", new Vector2(0f, -110f), 0f, 12f, 11f), ("s02_climb", new Vector2(0f, -78f), 0f, 10f, 10f), ("s03_hollow", new Vector2(0f, -52f), 30f, 16f, 14f),
                ("s04_east", new Vector2(30f, -44f), 90f, 14f, 13f), ("s05_mush", new Vector2(70f, -44f), 80f, 18f, 15f), ("s06_up", new Vector2(78f, -10f), 0f, 12f, 12f),
                ("s07_nest", new Vector2(78f, 30f), 300f, 18f, 15f), ("s08_heart", new Vector2(6f, 36f), 220f, 14f, 15f), ("s09_west", new Vector2(-34f, 36f), 270f, 12f, 13f),
                ("s10_echo", new Vector2(-80f, 30f), 0f, 16f, 15f), ("s11_last", new Vector2(-80f, 62f), 0f, 8f, 12f), ("s12_arena", new Vector2(-80f, 90f), 0f, 18f, 18f), ("s13_arena_back", new Vector2(-80f, 124f), 150f, 12f, 16f),
            };
            foreach (var s in shots)
            {
                player.TeleportTo(WorldMap.GroundAt(SoulTree.W(s.p.x, s.p.y)), s.yaw);
                camRig.yaw = s.yaw; camRig.pitch = s.pitch; camRig.distance = s.dist; ch.hp = ch.stats.maxHP;
                yield return Shot(dir, s.n, s.n == "s01_entrance" ? 3f : 0.9f);
                log.AppendLine("  " + s.n + " fps " + (1f / Time.smoothDeltaTime).ToString("0") + " area " + WorldMap.AreaName(player.transform.position));
            }
            gameUI.TestBigMap = true; yield return Shot(dir, "s14_map", 0.8f); gameUI.TestBigMap = false;
        }

        IEnumerator V029Boss(string dir, System.Text.StringBuilder log, System.Action<bool, string> Check)
        {
            var ch = player.ch; var d = ch.data;
            world.EnsureMap(SoulTree.MapIndex);
            foreach (var m in world.monsters.Values) if (m != null) m.frozen = false;
            player.TeleportTo(WorldMap.GroundAt(SoulTree.W(SoulTree.BossLocal.x, SoulTree.BossLocal.z - 14f)), 0f);
            camRig.yaw = 0f; camRig.pitch = 20f; camRig.distance = 17f;
            Monster boss = null;
            foreach (var m in world.monsters.Values) if (m != null && m.def.id == SoulTree.BossId) boss = m;
            Check(boss != null, "Eldrun čeká na vrcholu"); if (boss == null) yield break;
            IEnumerator Fight(float sec) { float t = 0f; while (t < sec) { t += Time.deltaTime; if (!player.IsDead) ch.hp = ch.stats.maxHP; yield return null; } }
            boss.SetTarget(player, false);
            int traps = LocalPlayer.TrapHits, hz = Temple.HazardCount;
            yield return Fight(4.2f);
            Check(SoulTree.TestPhase == 1 && Temple.HazardCount > hz, "1. fáze: kořeny pod hráčem");
            yield return Shot(dir, "b1_roots", 0.1f);
            yield return Fight(2f);
            Check(LocalPlayer.TrapHits > traps, "kdo stojí, dostane zásah");
            boss.ApplyDamage(Mathf.RoundToInt(boss.MaxHp * 0.4f), player, 0f);
            yield return Fight(1f);
            int help = 0; foreach (var m in world.monsters.Values) if (m != null && !m.dead && m.def.id == "soul_keeper" && m.group != null && m.group.temporary) help++;
            Check(SoulTree.TestPhase == 2 && help == 3, "2. fáze: přivolal strážce " + help);
            yield return Fight(4.2f); yield return Shot(dir, "b2_ring", 0.1f);
            boss.ApplyDamage(Mathf.RoundToInt(boss.MaxHp * 0.33f), player, 0f);
            yield return Fight(2f);
            Check(SoulTree.TestPhase == 3 && boss.speedMul > 1.2f && Temple.CountHazards(Temple.HazardKind.Soul) > 0, "3. fáze: padající plody");
            yield return Shot(dir, "b3_rain", 0.1f);
            d.inventory.Clear(); int kills = d.stTree; long yang = d.yang; long lvl = d.level * 1000000000L + d.exp;
            boss.ApplyDamage(99999999, player, 0f);
            yield return Fight(1.2f);
            Check(d.stTree == kills + 1 && Temple.HazardCount == 0, "Eldrun padl, zóny zmizely");
            var c = DungeonChest.CurrentTree;
            Check(c != null && c.Lootable, "truhla na vrcholu");
            if (c != null)
            {
                player.TeleportTo(c.transform.position + new Vector3(0, 0, -2.5f), 0f); camRig.distance = 7f;
                yield return Shot(dir, "b4_chest", 0.8f);
                d.inventory.Clear(); int coins = ch.inv.Count(CoinShop.CoinId);
                c.Open(player);
                Check(d.yang > yang && ch.inv.Count(CoinShop.CoinId) == coins + CoinShop.TreeCoins && d.inventory.Exists(e => e.item.id.StartsWith("whisper_")), "odměna: luny, mince a kus řady Šepot");
                long xp = d.exp; c.Open(player); Check(d.exp == xp, "podruhé nic");
            }
            // odchod → strom se obnoví
            player.TeleportTo(DungeonGate.Arrive(SoulTree.MapIndex), 0f);
            yield return Fight(6f);
            bool alive = false; foreach (var m in world.monsters.Values) if (m != null && !m.dead && m.def.id == SoulTree.BossId && m.hp == m.MaxHp) alive = true;
            Check(alive && DungeonChest.CurrentTree == null, "po odchodu se strom obnoví");
            Check(Forest.On(World.TownSpawnFor(SoulTree.W(0, 0))), "oživení u kořenů stromu");
            // výbava Šepot na postavě
            foreach (int job in new[] { 0, 1, 2, 3 })
                Check(DB.ForJob("whisper_sword", job).StartsWith("whisper_"), "zbraň povolání " + job + ": " + DB.ForJob("whisper_sword", job));
            d.equipment[2] = null;
            foreach (var id in new[] { "whisper_helmet", "whisper_shield", "whisper_shoes", "amber_bracelet", "amber_necklace", "amber_earrings", "whisper_sword", "whisper_fan", "whisper_dagger", "whisper_bow", "whisper_plate" }) player.GiveItem(new ItemInstance(id, 1, 5), 0);
            var pm = world.maps[Forest.MapIndex].townSpawn; player.TeleportTo(pm, 180f); camRig.yaw = 0f; camRig.pitch = 8f; camRig.distance = 4.5f;
            gameUI.TestOpenInvOnly(); yield return Shot(dir, "b5_gear", 1.4f); gameUI.CloseAllForTest();
        }

        /// <summary>Les a Strom duší pro 2 hráče: klient vidí spící strom, probuzení, Eldruna i truhlu.</summary>
        IEnumerator ForestMpTest(string role, string dir)
        {
            Directory.CreateDirectory(dir);
            var log = new System.Text.StringBuilder();
            void Check(bool ok, string what) => log.AppendLine((ok ? "ok   " : "FAIL ") + role + " " + what);
            bool host = role == "host";
            var data = PlayerData.CreateNew(host ? "Hostitel" : "Klient", host ? 0 : 1);
            data.playTimeSeconds = 100; ForestHero(data);
            if (host) StartGame(-1, data, GameMode.Host, null, 7794);
            else { yield return new WaitForSeconds(6f); StartGame(-1, data, GameMode.Client, "127.0.0.1", 7794); }
            yield return new WaitForSeconds(3f);
            if (player == null) { log.AppendLine("FAIL no player"); File.WriteAllText(Path.Combine(dir, "log_" + role + ".txt"), log.ToString()); Application.Quit(); yield break; }
            gameUI.TestClose();
            var o = world.maps[Forest.MapIndex].origin;
            player.TeleportTo(world.maps[Forest.MapIndex].townSpawn + new Vector3(host ? 0 : 2f, 0, 0), 0f);
            float t = 0f; while (t < 25f && world.avatars.Count < 2) { t += Time.deltaTime; yield return null; }
            yield return Heal(3f);
            Check(world.avatars.Count >= 2 && Forest.On(player.transform.position), "oba v lese");
            // hostitel vybere spící strom a napíše ho do souboru; klient dojde k němu (vzdálená monstra klient nezná)
            Monster s = null; string pick = Path.Combine(dir, "tree.txt"); int sid = -1; Vector3 sp = Vector3.zero;
            if (host)
            {
                foreach (var m in world.monsters.Values) if (m != null && m.asleep && m.def.id == "wood_treant" && (s == null || m.id < s.id)) s = m;
                if (s != null) File.WriteAllText(pick, s.id + ";" + Mathf.RoundToInt(s.transform.position.x) + ";" + Mathf.RoundToInt(s.transform.position.z));
            }
            t = 0f; while (t < 10f && !File.Exists(pick)) { t += Time.deltaTime; yield return null; }
            yield return Heal(0.3f);
            if (File.Exists(pick)) { var q = File.ReadAllText(pick).Split(';'); sid = int.Parse(q[0]); sp = new Vector3(int.Parse(q[1]), 0, int.Parse(q[2])); }
            player.TeleportTo(WorldMap.GroundAt(sp + (host ? new Vector3(0, 0, -20f) : new Vector3(6f, 0, -16f))), 0f);
            t = 0f; while (t < 6f && s == null) { t += Time.deltaTime; if (!player.IsDead) player.ch.hp = player.ch.stats.maxHP; world.monsters.TryGetValue(sid, out s); yield return null; }
            Check(s != null && s.asleep, "vidí spící strom " + (s != null ? s.id.ToString() : "-"));
            if (s == null) { File.WriteAllText(Path.Combine(dir, "log_" + role + ".txt"), log.ToString()); Application.Quit(); yield break; }
            Vector3 p = s.transform.position;
            player.TeleportTo(p + (host ? new Vector3(0, 0, -20f) : new Vector3(6f, 0, -16f)), 0f);
            camRig.yaw = 0f; camRig.pitch = 14f; camRig.distance = 9f;
            yield return Heal(4f);
            Check(s.asleep, "z dálky pořád spí");
            // hostitel vyrazí, až klient spící strom zkontroloval
            string seenFile = Path.Combine(dir, "far.txt");
            if (!host) File.WriteAllText(seenFile, "1");
            else { t = 0f; while (t < 20f && !File.Exists(seenFile)) { t += Time.deltaTime; if (!player.IsDead) player.ch.hp = player.ch.stats.maxHP; yield return null; } yield return Heal(0.5f); player.TeleportTo(p + new Vector3(0, 0, -5f), 0f); }
            t = 0f; while (t < 25f && s != null && s.asleep) { t += Time.deltaTime; if (!player.IsDead) player.ch.hp = player.ch.stats.maxHP; yield return null; }
            Check(s != null && !s.asleep, "strom se probudil");
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, "mp_" + role + "_wake.png"));
            yield return Heal(3f);
            // vrchol koruny
            player.TeleportTo(WorldMap.GroundAt(SoulTree.W(SoulTree.BossLocal.x + (host ? -4f : 4f), SoulTree.BossLocal.z - 16f)), 0f);
            camRig.pitch = 24f; camRig.distance = 18f;
            t = 0f; int inTree = 0; while (t < 25f && inTree < 2) { t += Time.deltaTime; inTree = 0; foreach (var a in world.avatars) if (a != null && SoulTree.In(a.Pos)) inTree++; if (!player.IsDead) player.ch.hp = player.ch.stats.maxHP; yield return null; }
            Check(inTree == 2, "oba na vrcholu koruny");
            yield return Heal(2.5f);
            Monster boss = null; foreach (var m in world.monsters.Values) if (m != null && !m.dead && m.def.id == SoulTree.BossId) boss = m;
            Check(boss != null, "vidí Eldruna");
            if (host && boss != null) { Check(SoulTree.BossDamageTakenMul() < 0.8f, "odolnost podle počtu hráčů"); boss.SetTarget(player, false); }
            int seen = 0; t = 0f; while (t < 6f) { t += Time.deltaTime; seen = Mathf.Max(seen, Temple.HazardCount); if (!player.IsDead) player.ch.hp = player.ch.stats.maxHP; yield return null; }
            Check(seen > 0, "vidí kořeny na zemi " + seen);
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, "mp_" + role + "_boss.png"));
            yield return Heal(0.5f);
            if (host && boss != null) boss.ApplyDamage(99999999, player, 0f);
            t = 0f; while (t < 20f && DungeonChest.CurrentTree == null) { t += Time.deltaTime; if (!player.IsDead) player.ch.hp = player.ch.stats.maxHP; yield return null; }
            Check(DungeonChest.CurrentTree != null && DungeonChest.CurrentTree.Lootable, "truhla pro oba");
            if (DungeonChest.CurrentTree != null) { long y0 = data.yang; DungeonChest.CurrentTree.Open(player); Check(data.yang > y0, "vlastní odměna"); }
            log.AppendLine(role + " done");
            File.WriteAllText(Path.Combine(dir, "log_" + role + ".txt"), log.ToString());
            yield return new WaitForSeconds(host ? 8f : 1f);
            Application.Quit();
        }
    }
}
