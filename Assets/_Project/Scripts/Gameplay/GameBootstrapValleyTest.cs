using System.Collections;
using System.IO;
using UnityEngine;

namespace M2
{
    /// <summary>
    /// Test Údolí orků (spouští se z -featuretest s přepínačem -valleytest): teleportér (zamčeno / odemčeno), chrám, nádvoří,
    /// tábor, doupě vojevůdce, orkové zblízka, velká mapa; do logu počty monster a kamenů po pásmech.
    /// </summary>
    public partial class GameBootstrap
    {
        IEnumerator ValleyTest(string dir, System.Text.StringBuilder log)
        {
            var ch = player.ch;
            var vm = WorldMap.All[WorldMap.ValleyIndex];
            log.AppendLine("Valley: name=" + vm.mapName + " size=" + vm.MapSize + " origin=" + vm.origin + " maps=" + WorldMap.All.Count);

            // teleportér v Reece: na Lv 22 zamčeno, na Lv 40 odemčeno
            Npc tele = null;
            foreach (var n in world.npcs) if (n != null && n.kind == NpcKind.Teleporter && WorldMap.At(n.transform.position).index == 0) tele = n;
            if (tele != null)
            {
                player.TeleportTo(tele.transform.position + tele.transform.forward * 3f, tele.transform.eulerAngles.y + 180f);
                gameUI.OpenNpc(tele);
                yield return Shot(dir, "v00_teleporter_reeka_lv22", 0.8f);
                ch.data.level = 40; ch.Changed();
                yield return Shot(dir, "v01_teleporter_reeka_lv40", 0.6f);
                gameUI.OpenNpc(null);
            }
            ch.data.level = 60; ch.Changed();

            // příchod do údolí
            player.TeleportTo(vm.townSpawn, 0f);
            yield return new WaitForSeconds(1.5f);
            log.AppendLine("Arrival area=" + WorldMap.AreaName(player.transform.position) + " inVillage=" + WorldMap.InVillage(player.transform.position)
                + " y=" + player.transform.position.y.ToString("0.0") + " step=" + LocalPlayer.SurfaceStep(player.transform.position));
            camRig.yaw = 0f; camRig.pitch = 12f; camRig.distance = 14f;
            yield return Shot(dir, "v02_temple_front", 1.5f);
            camRig.yaw = 200f; camRig.pitch = 22f; camRig.distance = 10f;
            yield return Shot(dir, "v03_plaza_teleporter", 1f);
            camRig.yaw = 35f; camRig.pitch = 30f; camRig.distance = 28f;
            yield return Shot(dir, "v04_temple_overview", 1f);

            // čtyři Teleportéři ve vnějším pásmu (tábořiště u cest), bezpečný kruh bez monster
            int tcount = 0;
            foreach (var n in world.npcs) if (n != null && n.kind == NpcKind.Teleporter && WorldMap.At(n.transform.position).IsValley) tcount++;
            log.AppendLine("Valley teleporters=" + tcount + " npcsInValley=" + CountValleyNpcs() + " arrival camp=" + WorldMap.AreaName(vm.townSpawn));
            if (tcount != OrcValleyBuilder.TeleporterLocal.Length || tcount != 4) log.AppendLine("FAIL valley teleporters != 4");
            for (int i = 0; i < OrcValleyBuilder.TeleporterLocal.Length; i++)
            {
                var tw = OrcValleyBuilder.TeleporterWorld(i);
                float r = new Vector2(OrcValleyBuilder.TeleporterLocal[i].x, OrcValleyBuilder.TeleporterLocal[i].z).magnitude;
                var zone = vm.ZoneAt(tw);
                int near = 0;
                foreach (var m in world.monsters.Values) if (m != null && !m.dead && (m.transform.position - tw).magnitude < 25f) near++;
                bool safe = WorldMap.InVillage(tw);
                log.AppendLine("Camp " + i + " " + WorldMap.AreaName(tw) + " r=" + r.ToString("0") + " zone=" + (zone != null ? zone.name : "-") + " safe=" + safe + " monstersWithin25m=" + near + " respawn->" + WorldMap.AreaName(World.TownSpawnFor(tw + new Vector3(30f, 0, 30f))));
                if (!safe || near > 0 || zone == null || zone.rMin < 280f) log.AppendLine("FAIL camp " + i);
                Npc tn = null;
                foreach (var n in world.npcs) if (n != null && n.kind == NpcKind.Teleporter && (n.transform.position - tw).magnitude < 5f) tn = n;
                if (tn == null) { log.AppendLine("FAIL camp " + i + " has no teleporter"); continue; }
                player.TeleportTo(tn.transform.position + tn.transform.forward * 3f, tn.transform.eulerAngles.y + 180f);
                camRig.yaw = tn.transform.eulerAngles.y + 180f; camRig.pitch = 18f; camRig.distance = 9f;
                if (i == 0) { gameUI.OpenNpc(tn); yield return Shot(dir, "v05_teleporter_valley_menu", 1.2f); gameUI.OpenNpc(null); }
                yield return Shot(dir, "v05_camp" + i, 1.2f);
            }
            // Soden: brána do Reeky na jihu mapy
            {
                var sm = WorldMap.All[1];
                log.AppendLine("Soden portal local=" + (sm.portalPos - sm.origin) + " area=" + WorldMap.AreaName(sm.portalPos));
                player.TeleportTo(sm.portalPos + new Vector3(0, 0, 10f), 180f);
                camRig.yaw = 180f; camRig.pitch = 14f; camRig.distance = 12f;
                yield return Shot(dir, "v05_soden_portal", 1.5f);
                player.TeleportTo(vm.townSpawn, 0f);
                yield return new WaitForSeconds(0.5f);
            }

            // pečeť chrámu (hláška u schodů)
            player.TeleportTo(OrcValleyBuilder.TempleStairs + new Vector3(0, 0, -2f), 0f);
            camRig.yaw = 0f; camRig.pitch = 8f; camRig.distance = 9f;
            yield return Shot(dir, "v06_temple_gate", 1.5f);
            // v0.15.0: sochy orčích válečníků před chrámem (model ze Sculpty)
            {
                Vector3 st = WorldMap.GroundAt(WorldMap.All[WorldMap.ValleyIndex].origin + new Vector3(11f, 0, -27f));
                player.TeleportTo(st, 0f);
                camRig.yaw = -20f; camRig.pitch = 10f; camRig.distance = 7f;
                yield return Shot(dir, "v06b_statue", 1.5f);
            }
            // v0.15.0: kameny usazené na svahu – nejvíc nakloněný kámen v údolí zblízka
            {
                Transform best = null; float bestA = 0f; 
                foreach (var t in FindObjectsByType<Transform>(FindObjectsSortMode.None))
                    if ((t.name == "rock_a" || t.name == "rock_b") && WorldMap.At(t.position) == vm && !OrcValleyBuilder.NearCamp(t.position - vm.origin, 30f))
                    {
                        float ang = Vector3.Angle(Vector3.up, t.up);
                        if (ang > bestA && t.lossyScale.y > 0.8f) { bestA = ang; best = t; }
                    }
                log.AppendLine("Props settled=" + Props.Settled + " steepest rock tilt=" + bestA.ToString("0.0"));
                if (best != null)
                {
                    player.TeleportTo(WorldMap.GroundAt(best.position + new Vector3(3f, 0, -3f)), 0f);
                    camRig.yaw = -45f; camRig.pitch = 38f; camRig.distance = 9f;
                    yield return Shot(dir, "v06c_rock_slope", 1.2f);
                }
            }

            gameUI.TestBigMap = true;
            yield return Shot(dir, "v07_big_map", 1f);
            gameUI.TestBigMap = false;

            // monstra po pásmech
            foreach (var z in vm.zones)
            {
                int mobs = 0, metins = 0;
                foreach (var m in world.monsters.Values)
                {
                    if (m == null || m.Map != vm) continue;
                    if (vm.ZoneAt(m.spawnPos) != z) continue;
                    if (m.def.isMetin) metins++; else mobs++;
                }
                log.AppendLine("Zone " + z.name + " r=" + z.rMin + "-" + z.rMax + ": mobs=" + mobs + " metins=" + metins);
            }
            int boss = 0; foreach (var m in world.monsters.Values) if (m != null && m.def.id == "boss_orc_warlord") boss++;
            log.AppendLine("Warlord spawned=" + boss);

            // tábor ve vnějším pásmu
            for (int ci = 0; ci < OrcValleyBuilder.Camps.Count; ci += 7)
            {
                Vector3 c = vm.origin + OrcValleyBuilder.Camps[ci];
                Vector3 toCenter = (vm.origin - c); toCenter.y = 0; toCenter.Normalize();
                player.TeleportTo(c + toCenter * 15f, Quaternion.LookRotation(-toCenter).eulerAngles.y);
                ch.hp = ch.stats.maxHP;
                camRig.yaw = Quaternion.LookRotation(-toCenter).eulerAngles.y; camRig.pitch = 25f; camRig.distance = 12f;
                yield return Shot(dir, "v08_camp_" + ci, 1.2f);
            }
            // doupě vojevůdce
            player.TeleportTo(WorldMap.BossWarlordLair + new Vector3(-20f, 0, -20f), 45f);
            ch.hp = ch.stats.maxHP;
            camRig.yaw = 45f; camRig.pitch = 25f; camRig.distance = 14f;
            yield return Shot(dir, "v09_warlord_camp", 1.2f);

            // orkové zblízka (každý druh jednou)
            int oi = 0;
            foreach (var id in new[] { "orc_scout", "orc_slinger", "orc_warrior", "orc_shaman", "orc_brute", "orc_templar", "orc_blood_priest", "orc_doombringer", "metin_war", "metin_curse" })
            {
                Monster mm = null;
                foreach (var m in world.monsters.Values) if (m != null && !m.dead && m.def.id == id) { mm = m; break; }
                if (mm == null) { log.AppendLine("Orc " + id + " not found"); continue; }
                player.TeleportTo(mm.transform.position + new Vector3(0, 0, -5f), 0f);
                ch.hp = ch.stats.maxHP;
                player.selected = mm;
                camRig.yaw = 20f; camRig.pitch = 14f; camRig.distance = 7f;
                yield return Shot(dir, "v10_mob_" + (oi++) + "_" + id, 0.7f);
            }
            player.selected = null;

            // okraj údolí, pohled ven k horám
            player.TeleportTo(vm.origin + new Vector3(0, 0, -305f), 180f);
            ch.hp = ch.stats.maxHP;
            camRig.yaw = 180f; camRig.pitch = 15f; camRig.distance = 12f;
            yield return Shot(dir, "v11_outer_rim", 1.2f);
            camRig.yaw = 0f; camRig.pitch = 12f; camRig.distance = 12f;
            yield return Shot(dir, "v12_rim_toward_temple", 1f);
            foreach (var p in new[] { new Vector3(0, 0, -90f), new Vector3(170f, 0, 0), new Vector3(-250f, 0, 0), new Vector3(0, 0, 330f) })
                log.AppendLine("Area at " + p + ": " + WorldMap.AreaName(vm.origin + p) + " h=" + vm.Height(vm.origin.x + p.x, vm.origin.z + p.z).ToString("0.0"));
            log.AppendLine("Valley quests: " + CountValleyQuests());
        }

        int CountValleyNpcs()
        {
            int n = 0;
            foreach (var np in world.npcs) if (np != null && WorldMap.At(np.transform.position).IsValley) n++;
            return n;
        }

        static int CountValleyQuests()
        {
            int n = 0;
            foreach (var q in Quests.List) if (q.chapter == 4) n++;
            return n;
        }
    }
}
