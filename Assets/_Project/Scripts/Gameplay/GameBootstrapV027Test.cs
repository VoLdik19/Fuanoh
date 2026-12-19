using System.Collections;
using UnityEngine;

namespace M2
{
    /// <summary>v0.27.0 (-featuretest -v027test): rozložení HUD (K9), cache oken (O4), dungeonové mince (E5), vaření (E6),
    /// pooling efektů (O2), síť podle vzdálenosti (O5), předpočítaná mřížka cest (O6), páky v chrámu.</summary>
    public partial class GameBootstrap
    {
        Npc FindNpc(NpcKind k) => FindNpc(k, 0);

        IEnumerator V027Test(string dir, System.Text.StringBuilder log)
        {
            var ch = player.ch; var d = ch.data;
            void Check(bool ok, string what) => log.AppendLine((ok ? "ok   " : "FAIL ") + what);
            d.level = 45; ch.Changed();
            world.EnsureAll();
            yield return new WaitForSeconds(0.5f);

            // ---- K9: nastavení a posunutý HUD
            GameUI.HudReset();
            SettingsUI.TestTab(0); gameUI.TestSettings(true);
            yield return Shot(dir, "y01_settings_hud", 0.5f);
            gameUI.TestSettings(false);
            gameUI.TestHudMove(GameUI.HudMinimap, new Vector2(-600f, 260f));
            gameUI.TestHudMove(GameUI.HudChat, new Vector2(500f, -300f));
            gameUI.TestHudMove(GameUI.HudBar, new Vector2(0f, -5000f));   // ořízne se – lišta nahoru, ale celá na obrazovce
            for (int i = 0; i < 30; i++) gameUI.AddChat("Zpráva " + i, Color.white);
            Check(!GameUI.HudIsDefault, "hud moved");
            Check(gameUI.HudOffset(GameUI.HudBar).y < -100f && gameUI.HudOffset(GameUI.HudBar).x == 0f, "bar moved up, clamped on screen");
            yield return Shot(dir, "y02_hud_moved", 0.5f);
            GameUI.HudEdit = true;
            yield return Shot(dir, "y03_hud_edit", 0.4f);
            GameUI.HudEdit = false;
            GameUI.HudReset();
            Check(GameUI.HudIsDefault && gameUI.HudOffset(GameUI.HudMinimap) == Vector2.zero, "hud reset");

            // ---- O4: cache oken (myš mimo okno)
            {
                GameUI.CacheHits = GameUI.CacheDraws = 0;
                gameUI.TestShowInv(true);
                yield return new WaitForSeconds(1.5f);
                int h0 = GameUI.CacheHits, d0 = GameUI.CacheDraws;
                log.AppendLine("WindowCache: hits=" + h0 + " draws=" + d0 + " mouse=" + Input.mousePosition);
                Check(h0 > d0 || d0 == 0, "inventory mostly drawn from cache (or mouse over it)");
                ch.inv.Add(new ItemInstance("red_potion_s", 3));
                yield return null; yield return null;
                Check(GameUI.CacheDraws > d0 || GameUI.CacheHits == h0, "content change redraws cache");
                yield return Shot(dir, "y10_inventory_cached", 0.3f);
                gameUI.TestShowInv(false);
            }

            // ---- O2: pooling efektů a cache čísel
            {
                var p = player.transform.position + Vector3.up;
                FX.Burst(p, Color.white, 30, 3f);
                yield return new WaitForSeconds(1.2f);
                int c0 = FX.Created, r0 = FX.Reused;
                FX.Burst(p, Color.white, 30, 3f);
                FX.Ring(p, 3f, Color.yellow);
                log.AppendLine("FX pool: created " + c0 + "->" + FX.Created + " reused " + r0 + "->" + FX.Reused);
                Check(FX.Reused - r0 >= 30 && FX.Created - c0 <= 1, "burst reuses pooled particles");
                Check(ReferenceEquals(FX.Num(123), FX.Num(123)), "damage number text cached");
            }

            // ---- O5: síť podle vzdálenosti
            Check(Net.PlayerEvery(20f) == 1 && Net.PlayerEvery(100f) == 3 && Net.PlayerEvery(400f) == 10, "player state rate by distance");

            // ---- O6: předpočítaná mřížka cest
            {
                log.AppendLine("PathGrid: " + PathFind.LastPrepare);
                Check(PathFind.HasGrid(0) && PathFind.HasGrid(1) && PathFind.HasGrid(Kaleth.MapIndex) && !PathFind.HasGrid(Temple.MapIndex), "grids for outdoor maps only");
                var m0 = WorldMap.All[0];
                var from = WorldMap.GroundAt(m0.townSpawn + new Vector3(-25f, 0, -20f));
                var to = WorldMap.GroundAt(m0.townSpawn + new Vector3(30f, 0, 25f));
                PathFind.UseGrid = false;
                var sw = System.Diagnostics.Stopwatch.StartNew();
                var p1 = PathFind.Find(from, to, 0.4f);
                float msOld = (float)sw.Elapsed.TotalMilliseconds;
                PathFind.UseGrid = true;
                PathFind.GridHits = PathFind.GridMisses = 0;
                sw.Restart();
                var p2 = PathFind.Find(from, to, 0.4f);
                float msNew = (float)sw.Elapsed.TotalMilliseconds;
                log.AppendLine("Path: old " + msOld.ToString("0.0") + " ms (" + (p1?.Count ?? -1) + " pts), grid " + msNew.ToString("0.0") + " ms (" + (p2?.Count ?? -1) + " pts), hits " + PathFind.GridHits + " misses " + PathFind.GridMisses);
                Check(p2 != null && (p1 == null) == (p2 == null), "grid path found like before");
                Check(PathFind.GridHits > 0, "grid answers free cells (town route is mostly near buildings)");
            }

            // ---- E5: dungeonové mince
            {
                int c0 = ch.inv.Count(CoinShop.CoinId);
                CoinShop.Give(player, 12);
                Check(ch.inv.Count(CoinShop.CoinId) == c0 + 12, "coins given");
                var offers = CoinShop.Offers(d);
                var rune = offers.Find(o => o.id == "focus_rune");
                int r0 = ch.inv.Count("focus_rune");
                Check(CoinShop.Buy(player, rune) == null && ch.inv.Count("focus_rune") == r0 + 1 && ch.inv.Count(CoinShop.CoinId) == c0 + 12 - rune.cost, "buy rune for coins");
                var anc = offers.Find(o => o.id == "ancient_rune");
                Check(CoinShop.Buy(player, anc) != null, "not enough coins refused");
                string w = CoinShop.BestWeapon(d);
                log.AppendLine("Coins: weapon offer " + w + " mine gold/bronze " + CoinShop.MineCoins(0) + "/" + CoinShop.MineCoins(2));
                Check(w != null && DB.Item(w).AllowsJob(d.job) && DB.Item(w).level <= d.level, "weapon offer fits job and level");
                Npc guard = null;
                foreach (var n in world.npcs) if (n != null && n.kind == NpcKind.DungeonGuard) { guard = n; break; }
                Check(guard != null, "dungeon guard exists");
                if (guard != null)
                {
                    player.TeleportTo(guard.transform.position + guard.transform.forward * 2.5f, 0f);
                    yield return new WaitForSeconds(0.8f);
                    gameUI.OpenNpc(guard);
                    gameUI.TestCoinShop(true);
                    yield return Shot(dir, "y20_coin_shop", 0.5f);
                    gameUI.OpenNpc(null);
                }
            }

            // ---- E6: vaření
            {
                ch.inv.Add(new ItemInstance("fish_sardine", 5));
                ch.inv.Add(new ItemInstance("fish_tuna", 1));
                ch.inv.Add(new ItemInstance("mat_bear_gall", 1));
                d.yang += 50000;
                var soup = Cooking.Get("meal_sardine");
                var steak = Cooking.Get("meal_tuna");
                int exp0 = ch.stats.expBonus;
                Check(Cooking.Cook(player, soup) == null && ch.inv.Count("meal_sardine") == 1 && ch.inv.Count("fish_sardine") == 0, "cook soup from 5 sardines");
                Check(Cooking.Cook(player, soup) != null, "missing ingredients refused");
                Check(Cooking.Cook(player, steak) == null, "cook steak");
                ch.Use(ch.FindItem("meal_sardine"), out _);
                Check(ch.Food == soup && ch.stats.expBonus == exp0 + soup.exp, "soup gives EXP bonus");
                ch.Use(ch.FindItem("meal_tuna"), out _);
                Check(ch.Food == steak && ch.stats.expBonus == exp0, "only one meal at a time (steak replaced soup)");
                var back = JsonUtility.FromJson<PlayerData>(JsonUtility.ToJson(d));
                Check(back.food == "meal_tuna" && back.foodTime > 0, "meal saved");
                int dmgWith = ch.TakeHitPreview(500);
                d.foodTime = 0.01f; ch.Tick(0.02f, false);
                Check(ch.Food == null, "meal expires");
                log.AppendLine("Food: hit with steak " + dmgWith + " without " + ch.TakeHitPreview(500));
                Check(dmgWith < ch.TakeHitPreview(500), "steak reduces damage");
                ch.hp = ch.stats.maxHP;
                Npc cook = null;
                foreach (var n in world.npcs) if (n != null && n.kind == NpcKind.Cook) { cook = n; break; }
                Check(cook != null, "cook in Kaleth");
                if (cook != null)
                {
                    ch.inv.Add(new ItemInstance("fish_sardine", 7));
                    player.TeleportTo(cook.transform.position + cook.transform.forward * 3f, 0f);
                    yield return new WaitForSeconds(1.5f);
                    camRig.enabled = false;
                    Camera.main.transform.position = cook.transform.position + cook.transform.forward * 6f + Vector3.up * 3f + cook.transform.right * 2f;
                    Camera.main.transform.LookAt(cook.transform.position + Vector3.up * 1f);
                    yield return Shot(dir, "y30_cook", 0.4f);
                    camRig.enabled = true;
                    gameUI.OpenNpc(cook);
                    yield return Shot(dir, "y31_cook_dialog", 0.5f);
                    gameUI.OpenNpc(null);
                }
            }

            // ---- páky v chrámu
            {
                var lever = Temple.levers[0];
                Check(lever != null, "temple lever built");
                if (lever != null)
                {
                    player.TeleportTo(Temple.W(Temple.LeverLocal[0]) + new Vector3(0, 0, 3f), 180f);
                    yield return new WaitForSeconds(1.5f);
                    camRig.enabled = false;
                    var lp = lever.transform.position;
                    Camera.main.transform.position = lp + new Vector3(3.5f, 3f, 4.5f);
                    Camera.main.transform.LookAt(lp + Vector3.up * 1.4f);
                    yield return Shot(dir, "y40_lever_off", 0.4f);
                    Temple.levers[0].Pull(player);
                    yield return Shot(dir, "y41_lever_on", 1.2f);
                    camRig.enabled = true;
                }
            }
            // ---- koně: výběh s 5 koni, výběr zdarma, výměna za 10 000 Lun, jízda
            {
                if (player.Mounted) player.Dismount(true);
                d.horseQuest = 2; d.horsePicked = false; d.horseLook = 0;
                if (ch.FindItem("horse_medal") == null) ch.inv.Add(new ItemInstance("horse_medal"));
                Check(VillageBuilder.PaddockHorses.Count >= 5, "5 horses in paddock");
                Npc stable = null;
                foreach (var n in world.npcs) if (n != null && n.kind == NpcKind.Stablemaster) { stable = n; break; }
                var m0 = WorldMap.All[0];
                player.TeleportTo(m0.Ground(m0.origin + new Vector3(-29f, 0, 1.5f)), 0f);
                yield return new WaitForSeconds(1.5f);
                camRig.enabled = false;
                Camera.main.transform.position = m0.origin + new Vector3(-29f, 0, 0f) + Vector3.up * (WorldMap.HeightAt(m0.origin.x - 29f, m0.origin.z) + 5.5f);
                Camera.main.transform.LookAt(m0.Ground(m0.origin + new Vector3(-29f, 0, 9f)) + Vector3.up * 0.8f);
                yield return Shot(dir, "y50_paddock", 0.5f);
                camRig.enabled = true;
                if (stable != null)
                {
                    gameUI.OpenNpc(stable);
                    yield return Shot(dir, "y51_pick_horse", 0.4f);
                    long y0 = d.yang;
                    gameUI.TestPickHorse(2);
                    Check(d.horsePicked && d.horseLook == 2 && d.yang == y0, "first pick is free");
                    yield return Shot(dir, "y52_stable_after_pick", 0.4f);
                    gameUI.TestHorseChange = true;
                    gameUI.TestPickHorse(4);
                    Check(d.horseLook == 4 && d.yang == y0 - GameUI.HorseLookPrice, "change costs 10 000");
                    d.yang = 5;
                    gameUI.TestPickHorse(1);
                    Check(d.horseLook == 4, "change refused without money");
                    d.yang = y0;
                    gameUI.OpenNpc(null);
                }
                for (int look = 0; look < HumanoidRig.HorseLooks; look++)
                {
                    player.SetHorseLook(look);
                    if (!player.Mounted) player.Mount();
                    yield return new WaitForSeconds(0.6f);
                    Check(player.Mounted && player.rig.horse != null && player.rig.horseLook == look && player.rig.horse.isHorse, "mounted look " + look);
                    Check(LocalPlayer.LookKey(d.equipment, d.job, d.gender, true, look).EndsWith("|h1|v" + look), "look key carries horse " + look);
                    camRig.enabled = false;
                    var pp = player.transform.position;
                    Camera.main.transform.position = pp + player.transform.right * 4.5f + player.transform.forward * 2f + Vector3.up * 2.2f;
                    Camera.main.transform.LookAt(pp + Vector3.up * 1.2f);
                    yield return Shot(dir, "y6" + look + "_ride", 0.4f);
                    camRig.enabled = true;
                }
                player.Dismount(true);
            }

            // ---- H8: Jezdecký výcvik a útok ze sedla
            {
                d.level = 32; ch.Changed();
                d.rideQuest = 0; d.mountedCombat = false;
                Check(Quests.MarkFor(FindNpc(NpcKind.Stablemaster), ch) == Quests.Mark.Available, "ride quest offered at Lv 30+");
                d.rideQuest = 1; d.rideQuestKills = 0; d.rideQuestMeters = 0f;
                for (int i = 0; i < 25; i++) player.OnKillReward(DB.Mob(i % 2 == 0 ? "savage_infantry" : "savage_archer"));
                Check(d.rideQuestKills == LocalPlayer.RideQuestKills && !player.RideQuestDone, "kills counted, ride still missing");
                // ujeté metry: jízda po vesnici
                if (ch.FindItem("horse_medal") == null && !player.Mounted) ch.inv.Add(new ItemInstance("horse_medal"));
                if (!player.Mounted) player.Mount();
                var start = player.transform.position;
                float m0 = d.rideQuestMeters;
                for (int k = 0; k < 6; k++)
                {
                    player.TeleportTo(start + new Vector3(k % 2 == 0 ? 12f : 0f, 0, 0), 0f);
                    yield return new WaitForSeconds(0.6f);
                }
                log.AppendLine("Ride meters: " + m0 + " -> " + d.rideQuestMeters);
                Check(d.rideQuestMeters > m0 + 30f, "ride meters counted while mounted");
                d.rideQuestMeters = LocalPlayer.RideQuestMeters;
                Check(player.RideQuestDone && Quests.MarkFor(FindNpc(NpcKind.Stablemaster), ch) == Quests.Mark.Ready, "ride quest ready to turn in");
                var stable = FindNpc(NpcKind.Stablemaster);
                if (stable != null) { gameUI.OpenNpc(stable); yield return Shot(dir, "y70_ride_quest", 0.4f); gameUI.OpenNpc(null); }

                // bez výcviku útok sesadí
                var pos = WorldMap.GroundAt(player.transform.position + player.transform.forward * 2.4f);
                var mg = new MonsterGroup { center = pos, mobIds = new[] { "wild_boar" }, temporary = true };
                var mon = world.SpawnMonster("wild_boar", pos, mg);
                mon.frozen = true;
                player.attackTarget = mon;
                yield return new WaitForSeconds(0.8f);
                Check(!player.Mounted, "attack without training dismounts");
                player.attackTarget = null;
                yield return new WaitForSeconds(0.6f);
                // po výcviku zůstane v sedle
                d.rideQuest = 2; d.mountedCombat = true;
                player.Mount();
                yield return new WaitForSeconds(1.6f);   // vzepětí po nasednutí doběhne
                mon.hp = mon.def.hp * 50;
                int hp0 = mon.hp;
                player.attackTarget = mon;
                camRig.enabled = false;
                for (int f = 0; f < 6; f++)
                {
                    var pp = player.transform.position;
                    Camera.main.transform.position = pp + player.transform.right * 3.8f + player.transform.forward * 1.6f + Vector3.up * 2.4f;
                    Camera.main.transform.LookAt(pp + player.transform.forward * 0.8f + Vector3.up * 1.7f);
                    yield return Shot(dir, "y8" + f + "_mounted_attack", 0.09f);
                }
                yield return new WaitForSeconds(1.2f);
                camRig.enabled = true;
                log.AppendLine("Mounted attack: hp " + hp0 + " -> " + mon.hp + " mounted=" + player.Mounted);
                Check(player.Mounted && mon.hp < hp0, "mounted attack hits and stays in saddle");
                player.attackTarget = null;
                world.DespawnMonster(mon);
                player.Dismount(true);
            }
            log.AppendLine("v027 test done");
        }
    }
}
