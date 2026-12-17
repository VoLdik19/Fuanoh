using System.Collections;
using UnityEngine;

namespace M2
{
    /// <summary>
    /// v0.24.0: test Přístavu Kaleth (-featuretest -kalethtest): Teleportér (zámek Lv 40), NPC a žádná monstra kromě kolose,
    /// snímky města, přístavu, arény, lomu a pohřebiště, rybaření (prut, záběr, zdolávání) a těžba žíly, stánky v Reece a Sodenu.
    /// </summary>
    public partial class GameBootstrap
    {
        IEnumerator KalethTest(string dir, System.Text.StringBuilder log)
        {
            var ch = player.ch;
            var km = WorldMap.All[Kaleth.MapIndex];
            log.AppendLine("Kaleth: name=" + km.mapName + " origin=" + km.origin + " maps=" + WorldMap.All.Count);
            void Check(bool ok, string what) => log.AppendLine((ok ? "ok   " : "FAIL ") + what);

            // Teleportér v Reece: Lv 35 zamčeno, Lv 45 otevřeno
            Npc tele = null;
            foreach (var n in world.npcs) if (n != null && n.kind == NpcKind.Teleporter && WorldMap.At(n.transform.position).index == 0) tele = n;
            if (tele != null)
            {
                ch.data.level = 35; ch.Changed();
                player.TeleportTo(tele.transform.position + tele.transform.forward * 3f, tele.transform.eulerAngles.y + 180f);
                gameUI.OpenNpc(tele);
                yield return Shot(dir, "k00_teleporter_lv35", 0.8f);
                ch.data.level = 45; ch.Changed();
                yield return Shot(dir, "k01_teleporter_lv45", 0.6f);
                gameUI.OpenNpc(null);
            }
            // stánky v Reece a Sodenu (remaster)
            camRig.yaw = 240f; camRig.pitch = 16f; camRig.distance = 6f;
            player.TeleportTo(WorldMap.GroundAt(new Vector3(17f, 0, 12f)), 240f);
            yield return Shot(dir, "k02_reeka_stalls", 1.5f);
            var sm = WorldMap.All[1];
            player.TeleportTo(WorldMap.GroundAt(sm.origin + new Vector3(7.2f, 0, -7f)), 120f);
            camRig.yaw = 120f; camRig.pitch = 16f; camRig.distance = 6f;
            yield return Shot(dir, "k03_soden_stalls", 1.5f);

            // příchod do Kalethu
            player.TeleportTo(km.townSpawn, 0f);
            yield return new WaitForSeconds(2f);
            Vector3 pp = player.transform.position;
            log.AppendLine("Arrival area=" + WorldMap.AreaName(pp) + " inVillage=" + WorldMap.InVillage(pp) + " y=" + pp.y.ToString("0.00"));
            Check(WorldMap.InVillage(pp), "spawn is safe");
            var kinds = new System.Collections.Generic.Dictionary<NpcKind, int>();
            foreach (var n in world.npcs)
                if (n != null && WorldMap.At(n.transform.position).IsKaleth) { kinds.TryGetValue(n.kind, out int c); kinds[n.kind] = c + 1; }
            var ks = new System.Text.StringBuilder();
            foreach (var kv in kinds) ks.Append(kv.Key + "=" + kv.Value + " ");
            log.AppendLine("NPCs: " + ks);
            foreach (var need in new[] { NpcKind.WeaponShop, NpcKind.ArmorShop, NpcKind.GeneralStore, NpcKind.Blacksmith, NpcKind.Fisherman, NpcKind.Miner, NpcKind.ArenaMaster, NpcKind.Teleporter, NpcKind.Storekeeper })
                Check(kinds.ContainsKey(need), "npc " + need);
            int mobs = 0; Monster boss = null;
            foreach (var m in world.monsters.Values)
                if (m != null && WorldMap.At(m.transform.position).IsKaleth) { if (m.def.id == Kaleth.BossId) boss = m; else mobs++; }
            Check(mobs == 0, "no monsters except boss (" + mobs + ")");
            Check(boss != null, "world boss spawned");
            if (boss != null) log.AppendLine("Boss " + boss.def.name + " hp=" + boss.hp + " at " + (boss.transform.position - km.origin) + " area=" + WorldMap.AreaName(boss.transform.position));
            foreach (var pt in new[] { new Vector3(0, 0, -30f), new Vector3(-80f, 0, -60f), new Vector3(-120f, 0, 78f), new Vector3(140f, 0, 112f), new Vector3(0, 0, 186f), new Vector3(0, 0, 120f) })
                log.AppendLine("  area " + pt + " = " + WorldMap.AreaName(km.origin + pt) + " h=" + km.Height(km.origin.x + pt.x, km.origin.z + pt.z).ToString("0.0") + " safe=" + WorldMap.InVillage(km.origin + pt));

            // snímky města
            Vector3 W(float x, float z) => km.Ground(km.origin + new Vector3(x, 0, z));
            IEnumerator View(string name, Vector3 at, float yaw, float pitch, float dist, float wait = 1.4f)
            {
                player.TeleportTo(at, yaw);
                camRig.yaw = yaw; camRig.pitch = pitch; camRig.distance = dist;
                yield return Shot(dir, name, wait);
            }
            yield return View("k10_plaza", W(0f, -14f), 180f, 18f, 14f);
            yield return View("k11_promenade_west", W(-80f, Kaleth.Coast(-80f) + 28f), 260f, 16f, 16f);
            yield return View("k12_promenade_east", W(70f, Kaleth.Coast(70f) + 28f), 100f, 16f, 16f);
            yield return View("k13_harbour_overview", W(10f, Kaleth.Coast(10f) + 30f), 180f, 34f, 46f, 2f);
            yield return View("k14_pier", W(Kaleth.PierX[1], Kaleth.Coast(Kaleth.PierX[1]) + 8f), 180f, 14f, 12f);
            yield return View("k14b_big_pier", W(Kaleth.PierX[Kaleth.BigPier] + 14f, Kaleth.Coast(Kaleth.PierX[Kaleth.BigPier]) + 4f), 205f, 20f, 24f, 2f);
            player.TeleportTo(km.origin + new Vector3(Kaleth.LighthouseLocal.x, 0, Kaleth.LighthouseLocal.y + 9f), 180f);
            camRig.yaw = 160f; camRig.pitch = 16f; camRig.distance = 16f;
            yield return Shot(dir, "k14c_lighthouse_on_pier", 1.6f);
            log.AppendLine("Lighthouse platform y=" + player.transform.position.y.ToString("0.00") + " deck=" + Kaleth.DeckH);
            Check(Mathf.Abs(player.transform.position.y - Kaleth.DeckH) < 0.4f, "player on lighthouse platform");
            yield return View("k15_smith", W(-128f, Kaleth.Coast(-128f) + 30f), 0f, 18f, 9f);
            yield return View("k16_fisherman", W(Kaleth.PierX[0] + 5f, Kaleth.Coast(Kaleth.PierX[0]) + 12f), 20f, 16f, 8f);
            yield return View("k17_beach", W(-150f, Kaleth.Coast(-150f) + 10f), 200f, 18f, 20f);
            {
                var ra = Kaleth.RavineA; var rb = Kaleth.RavineB;
                Vector2 rm = Vector2.Lerp(ra, rb, 0.45f);
                float ryaw = Mathf.Atan2(rb.x - ra.x, rb.y - ra.y) * Mathf.Rad2Deg;
                yield return View("k18_ravine", W(rm.x, rm.y), ryaw, 22f, 18f, 2f);
                yield return View("k18b_ravine_entrance", W(ra.x + 2f, ra.y - 14f), ryaw, 18f, 20f, 1.5f);
                log.AppendLine("Ravine floor h=" + km.Height(km.origin.x + rm.x, km.origin.z + rm.y).ToString("0.0") + " water=" + km.waterLevel + " area=" + WorldMap.AreaName(km.origin + new Vector3(rm.x, 0, rm.y)));
                Check(km.Height(km.origin.x + rm.x, km.origin.z + rm.y) > km.waterLevel + 1f, "ravine floor above water");
                Check(km.Height(km.origin.x + Kaleth.QuarryLocal.x, km.origin.z + Kaleth.QuarryLocal.y) > km.waterLevel + 1f, "quarry floor above water");
            }
            yield return View("k19_gate", W(0f, Kaleth.CityNorth - 12f), 0f, 14f, 14f);
            yield return View("k20_city_from_dunes", W(0f, Kaleth.CityNorth + 30f), 180f, 26f, 30f, 2f);
            yield return View("k21_arena", W(Kaleth.ArenaLocal.x, Kaleth.ArenaLocal.y - 28f), 0f, 30f, 26f, 2f);
            Check(Kaleth.InArena(km.origin + new Vector3(Kaleth.ArenaLocal.x, 0, Kaleth.ArenaLocal.y)), "arena center InArena");
            Check(!Kaleth.InArena(km.origin + new Vector3(Kaleth.ArenaLocal.x, 0, Kaleth.ArenaLocal.y - 22f)), "outside arena not InArena");
            yield return View("k22_arena_inside", W(Kaleth.ArenaLocal.x, Kaleth.ArenaLocal.y - 6f), 0f, 20f, 12f);
            yield return View("k23_quarry", W(Kaleth.QuarryLocal.x - Kaleth.QuarryRim - 4f, Kaleth.QuarryLocal.y - 8f), 70f, 30f, 30f, 2f);
            if (boss != null) yield return View("k24_boss", W(Kaleth.BossLocal.x, Kaleth.BossLocal.y - 30f), 0f, 12f, 16f, 2f);
            yield return View("k25_boss_lair", W(Kaleth.BossLocal.x, Kaleth.BossLocal.y - 44f), 0f, 30f, 34f, 2f);

            // molo unese hráče
            {
                float zm = Kaleth.Coast(Kaleth.PierX[1]) - 10f;
                player.TeleportTo(km.origin + new Vector3(Kaleth.PierX[1], 0, zm), 180f);
                yield return new WaitForSeconds(1f);
                float y = player.transform.position.y;
                log.AppendLine("Pier stand y=" + y.ToString("0.00") + " deck=" + Kaleth.DeckH + " ground=" + km.Height(player.transform.position.x, player.transform.position.z).ToString("0.00"));
                Check(Mathf.Abs(y - Kaleth.DeckH) < 0.4f, "player stands on pier deck");
            }

            // rybaření na konci mola
            ch.inv.Add(new ItemInstance("fishing_rod"));
            ch.inv.Add(new ItemInstance("bait", 10));
            ch.Changed();
            {
                int iPier = Kaleth.BigPier;
                float zEnd = Kaleth.PierEndZ(iPier) + 1.5f;
                player.TeleportTo(km.origin + new Vector3(Kaleth.PierX[iPier] - 4f, 0, zEnd), 180f);
                yield return new WaitForSeconds(0.8f);
                Check(LifeSkills.FindCastSpot(player.transform.position, player.transform.forward, out var spot, out float depth), "cast spot at pier end (depth " + depth.ToString("0.0") + ")");
                int fishBefore = ch.data.stFish;
                LifeSkills.StartFishing(player);
                Check(LifeSkills.mode == LifeSkills.Mode.Fishing, "fishing started");
                camRig.yaw = 90f; camRig.pitch = 8f; camRig.distance = 5f;
                yield return Shot(dir, "k29_cast_wind", 0.2f);
                yield return Shot(dir, "k30_fishing_side", 1.4f);
                log.AppendLine("Rod tip=" + (player.transform.position - km.origin) + " player=" + player.transform.position.y.ToString("0.00"));
                camRig.yaw = 200f; camRig.pitch = 14f; camRig.distance = 7f;
                yield return Shot(dir, "k31_fishing_back", 0.6f);
                LifeSkills.TestSkipWait();
                float t0 = Time.time;
                while (LifeSkills.Active && LifeSkills.phase != LifeSkills.Phase.Bite && Time.time - t0 < 5f) yield return null;
                Check(LifeSkills.phase == LifeSkills.Phase.Bite, "bite came");
                yield return Shot(dir, "k32_bite", 0.15f);
                LifeSkills.TestPress = true;
                yield return null; yield return null;
                Check(LifeSkills.phase == LifeSkills.Phase.Reel, "hooked -> reel");
                bool shotReel = false;
                t0 = Time.time;
                while (LifeSkills.Active && Time.time - t0 < 30f)
                {
                    LifeSkills.TestHold = LifeSkills.fishPos > LifeSkills.zonePos + LifeSkills.zoneWidth * 0.5f;
                    if (!shotReel && Time.time - t0 > 1.5f) { shotReel = true; yield return Shot(dir, "k33_reel", 0.05f); }
                    yield return null;
                }
                log.AppendLine("Fish caught=" + (ch.data.stFish - fishBefore) + " fishLvl=" + LifeSkills.FishLvl(ch.data) + " exp=" + ch.data.fishExp + " bait left=" + ch.inv.Count("bait"));
                Check(ch.data.stFish == fishBefore + 1, "fish caught");
                // zaseknutí moc brzy = návnada pryč
                LifeSkills.StartFishing(player);
                yield return new WaitForSeconds(1.2f);
                LifeSkills.TestPress = true;
                yield return null; yield return null;
                Check(!LifeSkills.Active, "early strike ends fishing");
                // pláž
                float bx = -150f, bz = Kaleth.Coast(bx) + 1.5f;
                Vector3 beach = W(bx, bz);
                Check(LifeSkills.FindCastSpot(beach, Vector3.back, out _, out float bd), "cast spot from Zlatá pláž (depth " + bd.ToString("0.0") + ")");
                Check(!LifeSkills.FindCastSpot(W(0f, -30f), Vector3.back, out _, out _), "no cast spot on the plaza");
            }

            // těžba
            ch.inv.Add(new ItemInstance("pickaxe"));
            ch.Changed();
            {
                OreNode copper = null, gold = null;
                foreach (var v in Kaleth.Veins) { if (v.kind.id == "copper" && copper == null) copper = v; if (v.kind.id == "gold" && gold == null) gold = v; }
                int[] cnt = new int[4];
                foreach (var v in Kaleth.Veins) for (int i = 0; i < 4; i++) if (v.kind.id == Kaleth.VeinKinds[i].id) cnt[i]++;
                log.AppendLine("Veins total=" + Kaleth.Veins.Count + " copper/silver/black/gold=" + string.Join("/", cnt));
                Check(copper != null && gold != null, "copper and gold veins exist");
                if (copper != null)
                {
                    Vector3 cp = copper.transform.position;
                    Vector3 dirOut = (new Vector3(Kaleth.QuarryLocal.x, 0, Kaleth.QuarryLocal.y) + km.origin - cp); dirOut.y = 0; dirOut.Normalize();
                    player.TeleportTo(km.Ground(cp + dirOut * 1.8f), Quaternion.LookRotation(-dirOut).eulerAngles.y);
                    yield return new WaitForSeconds(0.5f);
                    int before = ch.inv.Count("ore_copper");
                    LifeSkills.StartMining(player, copper);
                    Check(LifeSkills.mode == LifeSkills.Mode.Mining, "mining started");
                    camRig.yaw = Quaternion.LookRotation(-dirOut).eulerAngles.y + 70f; camRig.pitch = 12f; camRig.distance = 6f;
                    yield return Shot(dir, "k40_mining_raise", 0.38f);
                    yield return Shot(dir, "k41_mining_hit", 0.17f);
                    {
                        // v0.25.2: obě ruce na násadě – vzdálenost levé ruky od násady a průnik paží do těla během švihu
                        var hr = player.rig as HumanoidRig; float worstGap = 0f, worstClip = 0f, gapPh = 0f, clipPh = 0f; string clipWhat = "";
                        var phases = new System.Text.StringBuilder();
                        var tp = player.GetComponent<ToolPose>();
                        float ts = Time.time;
                        while (Time.time - ts < 2.0f && LifeSkills.Active)
                        {
                            yield return new WaitForEndOfFrame();
                            if (hr != null && hr.handL != null && hr.weaponHolder != null && tp != null)
                            {
                                Vector3 a0 = hr.weaponHolder.position, a1 = tp.TipWorld;
                                Vector3 ab = a1 - a0; float k = Vector3.Dot(hr.handL.position - a0, ab) / ab.sqrMagnitude;   // přímka násady (levá ruka je pod úchopem)
                                float gap = Vector3.Distance(hr.handL.position, a0 + ab * k);
                                if (gap > worstGap) { worstGap = gap; gapPh = LifeSkills.SwingPhase; }
                                float cd = hr.ClipDepth(out string w); if (cd > worstClip) { worstClip = cd; clipWhat = w; clipPh = LifeSkills.SwingPhase; }
                                if (phases.Length < 4000) phases.Append(LifeSkills.SwingPhase.ToString("F2") + ":" + (gap * 100f).ToString("F0") + "/" + (cd * 1000f).ToString("F0") + " ");
                            }
                        }
                        log.AppendLine("Mining grip: left hand max " + (worstGap * 100f).ToString("F1") + " cm from handle (phase " + gapPh.ToString("F2") + "), clip " + (worstClip * 1000f).ToString("F0") + " mm " + clipWhat + " (phase " + clipPh.ToString("F2") + ")");
                        log.AppendLine("Mining phases phase:gapCm/clipMm " + phases);
                        float tw = Time.time;
                        while (LifeSkills.Active && !(LifeSkills.SwingPhase > 0.82f && LifeSkills.SwingPhase < 0.86f) && Time.time - tw < 2f) yield return null;
                        yield return Shot(dir, "k42_mining_return", 0f);
                        tw = Time.time;
                        while (LifeSkills.Active && !(LifeSkills.SwingPhase > 0.01f && LifeSkills.SwingPhase < 0.05f) && Time.time - tw < 2f) yield return null;
                        yield return Shot(dir, "k43_mining_rest", 0f);
                        Check(worstGap < 0.15f, "both hands on the pickaxe handle");   // měří se kloub zápěstí (od dlaně na násadě ~8 cm)
                        Check(worstClip < 0.025f, "mining swing without clipping");
                    }
                    float t0 = Time.time;
                    while (LifeSkills.Active && Time.time - t0 < 8f) yield return null;
                    log.AppendLine("Copper ore +" + (ch.inv.Count("ore_copper") - before) + " mineLvl=" + LifeSkills.MineLvl(ch.data) + " exp=" + ch.data.mineExp + " veinAvailable=" + copper.Available);
                    Check(ch.inv.Count("ore_copper") > before, "copper mined");
                    Check(!copper.Available, "vein depleted");
                }
                if (gold != null)
                {
                    LifeSkills.StartMining(player, gold);
                    Check(!LifeSkills.Active, "gold vein locked at mining lvl 1");
                }
            }
            // obchod rybáře
            Npc fisher = null;
            foreach (var n in world.npcs) if (n != null && n.kind == NpcKind.Fisherman) fisher = n;
            if (fisher != null)
            {
                player.TeleportTo(fisher.transform.position + fisher.transform.forward * 3f, fisher.transform.eulerAngles.y + 180f);
                camRig.yaw = fisher.transform.eulerAngles.y + 180f; camRig.pitch = 16f; camRig.distance = 6f;
                gameUI.OpenNpc(fisher);
                yield return Shot(dir, "k50_fisherman_dialog", 1.2f);
                gameUI.OpenNpc(null);
            }
            gameUI.TestShowChar(true); gameUI.charTab = 1;
            yield return Shot(dir, "k51_char_stats", 0.6f);
            gameUI.TestShowChar(false); gameUI.charTab = 0;
            log.AppendLine("Kaleth test done");
        }
    }
}
