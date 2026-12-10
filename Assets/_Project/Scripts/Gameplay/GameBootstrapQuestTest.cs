using System.Collections;
using System.IO;
using UnityEngine;

namespace M2
{
    /// <summary>Test příběhové linky: -questtest &lt;složka&gt; [-lang en]. Projde všech 23 úkolů (nabídka, přijetí, cíl, odevzdání, odměny),
    /// uloží screenshot každého dialogu, sledování a přehledu úkolů, zkontroluje délku textů, zámek Nevrethu, převod starých savů,
    /// plný inventář, porovnání předmětů a načtení zvuků. Chyby píše do log.txt jako řádky „FAIL“.</summary>
    public partial class GameBootstrap
    {
        Npc FindNpc(NpcKind k, int map)
        {
            foreach (var n in world.npcs) if (n != null && n.kind == k && WorldMap.At(n.transform.position).index == map) return n;
            return null;
        }

        IEnumerator FaceNpc(Npc n)
        {
            Vector3 f = n.transform.forward;
            if (n.kind == NpcKind.Stablemaster)   // Stájník stojí u ohrady – kamera ze strany vesnice
            {
                var c = WorldMap.At(n.transform.position).origin - n.transform.position; c.y = 0;
                f = c.normalized;
            }
            float yaw = Quaternion.LookRotation(-f).eulerAngles.y;
            player.TeleportTo(n.transform.position + f * 3.2f, yaw);
            camRig.yaw = yaw; camRig.pitch = 20f; camRig.distance = 7f;
            yield return new WaitForSeconds(0.6f);
        }

        IEnumerator QuestTest(string dir)
        {
            Directory.CreateDirectory(dir);
            var log = new System.Text.StringBuilder();
            int fails = 0;
            void Check(bool ok, string what) { if (!ok) { fails++; log.AppendLine("FAIL " + what); } }

            // --- převod starého savu
            {
                var old = PlayerData.CreateNew("Old", 0); old.questVersion = 0; old.questStage = 5; old.questAccepted = true; old.questProgress = 2;
                Quests.Migrate(old);
                log.AppendLine("Migrate old stage 5 (Ničitel Fuanohů) -> " + old.questStage + " " + Quests.List[old.questStage].title + " accepted=" + old.questAccepted + " progress=" + old.questProgress);
                Check(Quests.List[old.questStage].target == "metin" && old.questStage == 5 && old.questAccepted, "migrate stage 5");
                var old2 = PlayerData.CreateNew("Old2", 0); old2.questVersion = 0; old2.questStage = 10;
                Quests.Migrate(old2);
                log.AppendLine("Migrate old stage 10 (Cesta do Sodenu) -> " + old2.questStage + " " + Quests.List[old2.questStage].title + " nevreth=" + old2.nevrethUnlocked);
                Check(!old2.nevrethUnlocked && old2.questStage == 12 && Quests.List[12].unlocksNevreth, "migrate stage 10");   // nový úkol 2.7 dostane i starý hráč
                var old3 = PlayerData.CreateNew("Old3", 0); old3.questVersion = 0; old3.questStage = 15;
                Quests.Migrate(old3);
                log.AppendLine("Migrate old stage 15 (vše) -> " + old3.questStage + " " + (old3.questStage < Quests.List.Length ? Quests.List[old3.questStage].title : "-"));
                Check(old3.questStage == 13 && Quests.List[13].target == "dungeon", "migrate all done -> Nevreth");
                var fresh = PlayerData.CreateNew("New", 0);
                Quests.Migrate(fresh);
                Check(fresh.questStage == 0 && fresh.questVersion == Quests.Version, "fresh character");
                // v0.10.3: save z v2 (po kapitolách) – stage 25 = Zvědové na okraji -> stejný úkol, rozpracovaný zůstane
                var v2 = PlayerData.CreateNew("V2", 0); v2.questVersion = 2; v2.questStage = 24; v2.questAccepted = true; v2.questProgress = 7;
                Quests.Migrate(v2);
                log.AppendLine("Migrate v2 stage 24 (Zvědové) -> " + v2.questStage + " " + Quests.List[v2.questStage].title + " progress=" + v2.questProgress);
                Check(Quests.List[v2.questStage].target == "orc_scout" && v2.questAccepted && v2.questProgress == 7, "migrate v2 -> v3 same quest");
                // linka seřazená podle levelu
                var sb = new System.Text.StringBuilder();
                bool sorted = true;
                for (int i = 0; i < Quests.List.Length; i++)
                {
                    sb.Append(Quests.List[i].minLevel).Append(i + 1 < Quests.List.Length ? " " : "");
                    if (i > 0 && Quests.List[i].minLevel < Quests.List[i - 1].minLevel) sorted = false;
                }
                log.AppendLine("Quest levels: " + sb);
                Check(sorted, "quests sorted by level");
            }

            var data = PlayerData.CreateNew("Tester", 0);
            data.playTimeSeconds = 100; data.level = 1;
            StartGame(-1, data, GameMode.Single, null, 0);
            yield return new WaitForSeconds(2.5f);
            var ch = player.ch;
            gameUI.TestClose();

            // --- zvuky ze souborů
            {
                int have = 0, total = 0;
                var missing = new System.Collections.Generic.List<string>();
                foreach (SfxId id in System.Enum.GetValues(typeof(SfxId)))
                {
                    if (id <= SfxId.Skill) continue;
                    total++;
                    if (Sfx.HasFile(id)) have++; else missing.Add(id.ToString());
                }
                log.AppendLine("Sound files loaded: " + have + "/" + total + (missing.Count > 0 ? " missing=" + string.Join(",", missing) : ""));
                Check(have == total, "sound files");
                log.AppendLine("Surfaces: village=" + LocalPlayer.SurfaceStep(Vector3.zero) + " field=" + LocalPlayer.SurfaceStep(new Vector3(60, 0, 90)) + " mountains=" + LocalPlayer.SurfaceStep(Quests.SealPos)
                    + " soden=" + LocalPlayer.SurfaceStep(WorldMap.All[1].townSpawn) + " dungeon=" + LocalPlayer.SurfaceStep(Dungeon.W(0, -60)));
                var sb = new System.Text.StringBuilder();
                foreach (SkillId s in System.Enum.GetValues(typeof(SkillId))) if (s != SkillId.Count) sb.Append(s + "=" + Sfx.ForSkill(s).ToString().Replace("Skill", "") + " ");
                log.AppendLine("Skill sounds: " + sb);
            }

            // --- úvodní stav: ! nad Strážcem, sledování a oznámení
            yield return new WaitForSeconds(1.2f);
            var guard = FindNpc(NpcKind.Guard, 0);
            yield return FaceNpc(guard);
            Check(Quests.MarkFor(guard, ch) == Quests.Mark.Available, "guard mark ! at start");
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, "q00_start_marker.png"));
            yield return new WaitForSeconds(0.4f);

            int qn = Quests.List.Length;
            for (int i = 0; i < qn; i++)
            {
                var q = Quests.List[i];
                data.questStage = i; data.questAccepted = false; data.questProgress = 0;
                if (data.level < q.minLevel) { data.level = q.minLevel; player.level = data.level; }
                data.yang = 1000;
                ch.Changed(); ch.hp = ch.stats.maxHP;
                string tag = "q" + (i + 1).ToString("00");
                var giver = FindNpc(q.giver, q.giverMap);
                var turnIn = FindNpc(q.turnIn, q.turnInMap);
                Check(giver != null && turnIn != null, tag + " NPC exists");
                if (giver == null || turnIn == null) continue;

                // text se vejde (oba jazyky se testují zvlášť během -lang en)
                var hs = gameUI.TestQuestTextHeights(q);
                if (hs.offer > hs.avail || hs.done > hs.avail) log.AppendLine("FAIL " + tag + " text too long offer=" + hs.offer.ToString("0") + " done=" + hs.done.ToString("0") + " avail=" + hs.avail);
                if (hs.offer > hs.avail || hs.done > hs.avail) fails++;

                // ostatní NPC nesmí mít značku
                foreach (var n in world.npcs) if (n != null && n != giver && n.kind != NpcKind.Stablemaster && !(n.kind == q.giver && WorldMap.At(n.transform.position).index == q.giverMap) && Quests.MarkFor(n, ch) != Quests.Mark.None) { Check(false, tag + " stray mark on " + n.npcName); break; }

                // nabídka
                yield return FaceNpc(giver);
                Check(Quests.MarkFor(giver, ch) == Quests.Mark.Available, tag + " giver mark !");
                gameUI.OpenNpc(giver);
                yield return new WaitForSeconds(0.35f);
                Check(gameUI.TestShowQuest, tag + " quest page auto-open at giver");
                ScreenCapture.CaptureScreenshot(Path.Combine(dir, tag + "a_offer.png"));
                yield return new WaitForSeconds(0.3f);
                player.AcceptQuest();
                Check(data.questAccepted, tag + " accepted");
                gameUI.OpenNpc(null);

                // splnění cíle
                switch (q.type)
                {
                    case QuestType.Kill:
                        {
                            MobDef m = q.target == "metin" ? DB.Mobs["metin_sorrow"] : DB.Mobs[q.target];
                                        for (int k = 0; k < q.count - 1; k++) player.OnKillReward(m);
                            Check(!Quests.Done(q, ch), tag + " not done before last kill");
                            yield return new WaitForSeconds(0.2f);
                            ScreenCapture.CaptureScreenshot(Path.Combine(dir, tag + "b_progress.png"));
                            yield return new WaitForSeconds(0.25f);
                            player.OnKillReward(m);
                            break;
                        }
                    case QuestType.Collect:
                        ch.inv.Add(new ItemInstance(q.target, q.count - 1));
                        Check(!Quests.Done(q, ch), tag + " not done with count-1");
                        ch.inv.Add(new ItemInstance(q.target, 1));
                        yield return new WaitForSeconds(0.6f);
                        break;
                    case QuestType.Goto:
                        {
                            Vector3 to = q.target == "seal" ? Quests.SealPos + new Vector3(0, 0, -4f) : q.target == "soden" ? WorldMap.All[1].townSpawn
                                : q.target == "valley" ? WorldMap.All[WorldMap.ValleyIndex].townSpawn : q.target == "temple" ? OrcValleyBuilder.TempleStairs + new Vector3(0, 0, -3f)
                                : Dungeon.W(Dungeon.EntranceLocal.x, Dungeon.EntranceLocal.z);
                            if (q.target == "seal")
                            {
                                // minimapa ukazuje cíl; nejdřív snímek z blízka
                                player.TeleportTo(Quests.SealPos + new Vector3(0, 0, -16f), 0f);
                                camRig.yaw = 0f; camRig.pitch = 24f; camRig.distance = 9f;
                                yield return new WaitForSeconds(1f);
                                ScreenCapture.CaptureScreenshot(Path.Combine(dir, tag + "b_seal_place.png"));
                                yield return new WaitForSeconds(0.3f);
                                Check(data.questProgress == 0, tag + " not reached from 16 m");
                            }
                            player.TeleportTo(to, 0f);
                            yield return new WaitForSeconds(1.2f);
                            break;
                        }
                    case QuestType.Talk:
                        break;
                }
                if (q.type != QuestType.Talk) Check(Quests.Done(q, ch), tag + " done after objective");
                // sledování (HUD) po splnění
                if (q.type != QuestType.Talk)
                {
                    yield return new WaitForSeconds(0.3f);
                    if (i == 0 || q.type != QuestType.Kill) ScreenCapture.CaptureScreenshot(Path.Combine(dir, tag + "c_tracker_done.png"));
                    yield return new WaitForSeconds(0.25f);
                }

                // odevzdání
                yield return FaceNpc(turnIn);
                Check(Quests.MarkFor(turnIn, ch) == Quests.Mark.Ready, tag + " turn-in mark ?");
                if (q.unlocksNevreth)
                {
                    bool before = gameUI.TryEnterDungeon();
                    Check(!before && !Dungeon.In(player.transform.position), "nevreth locked before 2.7");
                    log.AppendLine("Nevreth before quest 2.7: entered=" + before);
                    yield return FaceNpc(turnIn);
                }
                gameUI.OpenNpc(turnIn);
                yield return new WaitForSeconds(0.35f);
                Check(gameUI.TestShowQuest, tag + " quest page auto-open at turn-in");
                Check(Quests.Done(q, ch), tag + " done at turn-in");
                ScreenCapture.CaptureScreenshot(Path.Combine(dir, tag + "d_done.png"));
                yield return new WaitForSeconds(0.3f);
                long exp0 = data.exp; int lvl0 = data.level; long yang0 = data.yang;
                var counts = new System.Collections.Generic.Dictionary<string, int>();
                if (q.items != null) foreach (var r in q.items) { string id = DB.ForJob(r.id, data.job); counts[id] = ch.inv.Count(id); }
                int collect0 = q.type == QuestType.Collect ? ch.inv.Count(q.target) : 0;
                bool ok = player.TurnInQuest();
                Check(ok, tag + " turn-in ok");
                Check(data.questStage == i + 1 && !data.questAccepted, tag + " stage advanced");
                Check(data.yang == yang0 + q.rewardYang, tag + " yang reward");
                Check(data.level > lvl0 || data.exp > exp0, tag + " exp reward");
                if (q.items != null)
                    foreach (var r in q.items)
                    {
                        string id = DB.ForJob(r.id, data.job);
                        int got = ch.inv.Count(id) - counts[id];
                        Check(got == r.count, tag + " item " + id + " x" + r.count + " (got " + got + ")");
                        if (r.plus > 0) { bool plusOk = false; foreach (var e in data.inventory) if (e.item.id == id && e.item.plus == r.plus) plusOk = true; Check(plusOk, tag + " item " + id + " +" + r.plus); }
                    }
                if (q.type == QuestType.Collect) Check(ch.inv.Count(q.target) == collect0 - q.count, tag + " collected items removed");
                log.AppendLine(tag + " " + q.title + " [" + q.type + "] giver=" + giver.npcName + " turnIn=" + turnIn.npcName + " lvl" + q.minLevel + " reward: " + Quests.RewardText(q, data.job) + " -> ok=" + ok);
                yield return new WaitForSeconds(0.2f);
                if (i == 3 || i == 12 || i == 19)
                {
                    gameUI.OpenNpc(null);
                    gameUI.showQuestLog = true;
                    yield return new WaitForSeconds(0.4f);
                    ScreenCapture.CaptureScreenshot(Path.Combine(dir, tag + "e_questlog.png"));
                    yield return new WaitForSeconds(0.3f);
                    gameUI.showQuestLog = false;
                }
                if (q.unlocksNevreth)
                {
                    bool after = gameUI.TryEnterDungeon();
                    Check(after && Dungeon.In(player.transform.position), "nevreth open after 2.7");
                    log.AppendLine("Nevreth after quest 2.7: entered=" + after);
                    player.TeleportTo(World.TownSpawnFor(player.transform.position), 0f);
                    yield return new WaitForSeconds(0.3f);
                }
                // vyčistit inventář, ať se vejdou další odměny
                data.inventory.Clear();
                gameUI.OpenNpc(null);
            }
            Check(data.heroTitle && Quests.Current(data) == null, "story finished + hero title");
            log.AppendLine("Story finished: heroTitle=" + data.heroTitle + " level=" + data.level);
            gameUI.showQuestLog = true;
            yield return new WaitForSeconds(0.4f);
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, "q99_questlog_end.png"));
            yield return new WaitForSeconds(0.3f);
            gameUI.showQuestLog = false;

            // --- plný inventář: odevzdání se nesmí povést a inventář zůstane stejný
            {
                data.questStage = 10; data.questAccepted = true; data.questProgress = Quests.List[10].count;
                data.inventory.Clear();
                while (ch.inv.Add(new ItemInstance("long_sword"))) { }
                int before = data.inventory.Count; long y0 = data.yang;
                bool ok = player.TurnInQuest();
                Check(!ok && data.inventory.Count == before && data.yang == y0 && data.questStage == 10, "full inventory blocks turn-in");
                log.AppendLine("Full inventory turn-in: ok=" + ok + " entries " + before + "->" + data.inventory.Count);
                data.inventory.Clear();
            }

            // --- úkol od Stájníka v přehledu a značka
            {
                var st = FindNpc(NpcKind.Stablemaster, 0);
                data.horseQuest = 0; data.level = 12;
                Check(Quests.MarkFor(st, ch) == Quests.Mark.Available, "stablemaster mark !");
                data.horseQuest = 1; data.horseQuestProgress = 15;
                Check(Quests.MarkFor(st, ch) == Quests.Mark.Ready, "stablemaster mark ?");
                yield return FaceNpc(st);
                yield return new WaitForSeconds(0.3f);
                ScreenCapture.CaptureScreenshot(Path.Combine(dir, "q98_stablemaster_ready.png"));
                yield return new WaitForSeconds(0.3f);
                data.horseQuest = 2;
            }

            // --- porovnání předmětů v popisku
            {
                data.level = 40;
                data.equipment[0] = new ItemInstance("crescent_sword", 1, 3);
                data.equipment[1] = new ItemInstance("battle_plate", 1, 2);
                ch.Changed();
                int comparePref = PlayerPrefs.GetInt("compare_items", 0);   // nastavení hráče po testu vrátit
                var newSword = new ItemInstance("silver_sword", 1, 5);
                var weakArmor = new ItemInstance("iron_plate", 1, 0);
                SettingsUI.CompareItems = false;
                gameUI.testTipItem = newSword;
                yield return new WaitForSeconds(0.4f);
                ScreenCapture.CaptureScreenshot(Path.Combine(dir, "c1_tooltip_compare_off.png"));
                yield return new WaitForSeconds(0.3f);
                SettingsUI.CompareItems = true;
                yield return new WaitForSeconds(0.3f);
                ScreenCapture.CaptureScreenshot(Path.Combine(dir, "c2_tooltip_compare_sword.png"));
                yield return new WaitForSeconds(0.3f);
                gameUI.testTipItem = weakArmor;
                yield return new WaitForSeconds(0.3f);
                ScreenCapture.CaptureScreenshot(Path.Combine(dir, "c3_tooltip_compare_armor.png"));
                yield return new WaitForSeconds(0.3f);
                gameUI.testTipItem = new ItemInstance("lion_shield");
                yield return new WaitForSeconds(0.3f);
                ScreenCapture.CaptureScreenshot(Path.Combine(dir, "c4_tooltip_compare_empty_slot.png"));
                yield return new WaitForSeconds(0.3f);
                gameUI.testTipItem = null;
                SettingsUI.CompareItems = false;
                gameUI.TestSettings(true);
                yield return new WaitForSeconds(0.4f);
                ScreenCapture.CaptureScreenshot(Path.Combine(dir, "c5_settings.png"));
                yield return new WaitForSeconds(0.3f);
                gameUI.TestSettings(false);
                log.AppendLine("Compare default (bez uloženého nastavení) = " + (PlayerPrefs.HasKey("compare_items") ? "uloženo " + comparePref : "vypnuto"));
                PlayerPrefs.SetInt("compare_items", comparePref); PlayerPrefs.Save();
            }

            log.AppendLine(fails == 0 ? "ALL QUEST CHECKS PASSED" : "FAILS: " + fails);
            File.WriteAllText(Path.Combine(dir, "log.txt"), log.ToString());
            yield return new WaitForSeconds(0.5f);
            Application.Quit();
        }
    }
}
