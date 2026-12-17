using System.Collections;
using UnityEngine;

namespace M2
{
    /// <summary>
    /// v0.24.0: test úkolů řemesel v Kalethu (-featuretest -kalethquests): řady rybáře a horníka (navazují na sebe), postup z úlovků a těžby,
    /// odměna EXP řemesla, navigace; voda po kolena a zákaz rybaření ve vodě.
    /// </summary>
    public partial class GameBootstrap
    {
        IEnumerator KalethQuestTest(string dir, System.Text.StringBuilder log)
        {
            var ch = player.ch; var d = ch.data;
            var km = WorldMap.All[Kaleth.MapIndex];
            void Check(bool ok, string what) => log.AppendLine((ok ? "ok   " : "FAIL ") + what);
            Vector3 W(float x, float z) => km.Ground(km.origin + new Vector3(x, 0, z));
            Npc Find(NpcKind k) { foreach (var n in world.npcs) if (n != null && n.kind == k && WorldMap.At(n.transform.position).IsKaleth) return n; return null; }

            d.level = 39; d.questStage = Quests.List.Length; d.sideQuests?.Clear();
            d.fishLvl = 1; d.fishExp = 0; d.mineLvl = 1; d.mineExp = 0;
            ch.Changed();
            player.TeleportTo(km.townSpawn, 0f);
            yield return new WaitForSeconds(2f);
            var fisher = Find(NpcKind.Fisherman); var miner = Find(NpcKind.Miner);
            Check(fisher != null && miner != null, "fisherman and miner exist");
            if (fisher == null || miner == null) { log.AppendLine("Kaleth quest test done"); yield break; }

            Check(Quests.MarkFor(fisher, ch) == Quests.Mark.None, "Lv 39: no quest at fisherman");
            d.level = 40; ch.Changed();
            Check(Quests.MarkFor(fisher, ch) == Quests.Mark.Available, "Lv 40: fisherman has !");
            Check(Quests.MarkFor(miner, ch) == Quests.Mark.Available, "Lv 40: miner has !");
            var offer = Quests.AtNpc(fisher, ch);
            Check(offer.Count == 1 && offer[0].id == "k_fish1", "only first fishing quest offered (" + offer.Count + ")");

            // dialog s nabídkou
            player.TeleportTo(fisher.transform.position + fisher.transform.forward * 3f, fisher.transform.eulerAngles.y + 180f);
            camRig.yaw = fisher.transform.eulerAngles.y + 180f; camRig.pitch = 16f; camRig.distance = 6f;
            gameUI.OpenNpc(fisher);
            yield return Shot(dir, "q01_fisher_offer", 1.2f);
            gameUI.OpenNpc(null);

            // obě řady celé
            foreach (var line in new[] { new[] { "k_fish1", "k_fish2", "k_fish3" }, new[] { "k_mine1", "k_mine2", "k_mine3" } })
            {
                for (int i = 0; i < line.Length; i++)
                {
                    var q = Quests.Side(line[i]);
                    Check(q != null, line[i] + " exists");
                    if (q == null) continue;
                    var giver = q.type == QuestType.Fish ? fisher : miner;
                    if (i + 1 < line.Length) Check(!Quests.AtNpc(giver, ch).Contains(Quests.Side(line[i + 1])), line[i + 1] + " hidden before " + line[i]);
                    Check(Quests.MarkOf(q, giver, ch) == Quests.Mark.Available, q.id + " available");
                    player.AcceptQuest(q);
                    Check(Quests.Accepted(d, q), q.id + " accepted");
                    // nepočítá se: jiná ryba / ruda, jiný typ
                    string wrong = q.type == QuestType.Fish ? "fish_sardine" : "ore_copper";
                    if (q.target != "any") { Quests.OnLifeSkill(ch, q.type, wrong, 1, false); Check(Quests.Progress(q, ch) == 0, q.id + " ignores " + wrong); }
                    Quests.OnLifeSkill(ch, q.type == QuestType.Fish ? QuestType.Mine : QuestType.Fish, q.target, 1, true);
                    Check(Quests.Progress(q, ch) == 0, q.id + " ignores other craft");
                    // navigace ukazuje cíl
                    if (q.type == QuestType.Mine)
                    {
                        int ml = LifeSkills.MineLvl(d);
                        OreNode ok = null;
                        foreach (var v in Kaleth.Veins) if (v.Available && v.kind.minLvl <= ml && (q.target == "any" || (q.target == "ravine" ? v.index >= 100 : v.kind.ore == q.target))) { ok = v; break; }
                        Check(ok != null, q.id + " has a vein to mine (mineLvl " + ml + ")");
                    }
                    string what = q.target == "ravine" ? "ore_copper" : q.target == "any" ? (q.type == QuestType.Fish ? "fish_sardine" : "ore_copper") : q.target;
                    for (int k = 0; k < q.count - 1; k++) Quests.OnLifeSkill(ch, q.type, what, 1, q.target == "ravine");
                    Check(!Quests.Done(q, ch), q.id + " not done before last");
                    if (q.target == "ravine") Quests.OnLifeSkill(ch, q.type, what, 1, false);
                    Check(!Quests.Done(q, ch) || q.target != "ravine", q.id + " ore outside ravine not counted");
                    Quests.OnLifeSkill(ch, q.type, what, 1, q.target == "ravine");
                    Check(Quests.Done(q, ch) && Quests.MarkOf(q, giver, ch) == Quests.Mark.Ready, q.id + " done, ? at giver");
                    if (i == 0)
                    {
                        player.TeleportTo(giver.transform.position + giver.transform.forward * 3f, giver.transform.eulerAngles.y + 180f);
                        camRig.yaw = giver.transform.eulerAngles.y + 180f;
                        gameUI.OpenNpc(giver);
                        yield return Shot(dir, "q02_" + q.id + "_turnin", 1f);
                        gameUI.OpenNpc(null);
                    }
                    int lvlBefore = q.type == QuestType.Fish ? LifeSkills.FishLvl(d) : LifeSkills.MineLvl(d);
                    long yang = d.yang;
                    Check(player.TurnInQuest(q), q.id + " turned in");
                    int lvlAfter = q.type == QuestType.Fish ? LifeSkills.FishLvl(d) : LifeSkills.MineLvl(d);
                    log.AppendLine(q.id + ": skill lvl " + lvlBefore + " -> " + lvlAfter + " yang +" + (d.yang - yang) + " reward: " + Quests.RewardText(q, d.job));
                    Check(lvlAfter > lvlBefore, q.id + " skill exp reward raises level");
                    yield return null;
                }
                Check(Quests.MarkFor(line[0].StartsWith("k_fish") ? fisher : miner, ch) == Quests.Mark.None, line[0] + " line finished, no mark");
            }
            Check(LifeSkills.FishLvl(d) >= 6, "fishing lvl after line >= 6 (eel) : " + LifeSkills.FishLvl(d));

            // skutečná těžba posune úkol (nový řetěz pro kontrolu: vynulovat první úkol horníka)
            Quests.SideState(d, "k_mine1", true).state = 1; Quests.SideState(d, "k_mine1").progress = 0;
            ch.inv.Add(new ItemInstance("pickaxe")); ch.Changed();
            OreNode vein = null;
            foreach (var v in Kaleth.Veins) if (v.Available && v.kind.id == "copper") { vein = v; break; }
            if (vein != null)
            {
                Vector3 to = vein.transform.position + (km.origin - vein.transform.position).normalized * 1.8f;
                player.TeleportTo(km.Ground(to), 0f);
                yield return new WaitForSeconds(0.5f);
                LifeSkills.StartMining(player, vein);
                float t0 = Time.time;
                while (LifeSkills.Active && Time.time - t0 < 8f) yield return null;
                Check(Quests.Progress(Quests.Side("k_mine1"), ch) >= 1, "real mining counts for quest");
            }
            Quests.SideState(d, "k_mine1").state = 2;

            // voda po kolena: dojít z pláže do moře
            ch.inv.Add(new ItemInstance("fishing_rod")); ch.inv.Add(new ItemInstance("bait", 10)); ch.Changed();
            float bx = -150f, c = Kaleth.Coast(bx);
            player.TeleportTo(W(bx, c + 8f), 180f);
            camRig.yaw = 200f; camRig.pitch = 14f; camRig.distance = 7f;
            yield return new WaitForSeconds(0.6f);
            player.WalkTo(km.origin + new Vector3(bx, 0, c - 25f));
            yield return new WaitForSeconds(5f);
            Vector3 pp = player.transform.position;
            float depth = km.waterLevel - km.Height(pp.x, pp.z);
            log.AppendLine("Walked into sea: depth=" + depth.ToString("0.00") + " feetBelowWater=" + (km.waterLevel - pp.y).ToString("0.00") + " z-coast=" + (pp.z - km.origin.z - c).ToString("0.0"));
            Check(depth <= Kaleth.KneeDepth + 0.1f, "player stops at knee depth");
            yield return Shot(dir, "q10_knee_deep", 0.4f);
            player.transform.rotation = Quaternion.Euler(0, 180f, 0);
            LifeSkills.StartFishing(player);
            Check(!LifeSkills.Active, "no fishing while standing in water");
            yield return Shot(dir, "q11_no_fishing_in_water", 0.6f);
            // na suchém břehu to jde
            player.TeleportTo(W(bx, c + 6f), 180f);
            yield return new WaitForSeconds(0.5f);
            log.AppendLine("Dry beach: inWater=" + LifeSkills.InWater(player.transform.position) + " y=" + (player.transform.position.y - km.waterLevel).ToString("0.00"));
            LifeSkills.StartFishing(player);
            Check(LifeSkills.Active, "fishing from dry beach works");
            yield return Shot(dir, "q12_fishing_from_beach", 1.5f);
            if (LifeSkills.Active) LifeSkills.Stop(player);
            // molo dál funguje
            float px = Kaleth.PierX[Kaleth.BigPier];
            player.TeleportTo(km.origin + new Vector3(px - 4f, 0, Kaleth.PierEndZ(Kaleth.BigPier) + 1.5f), 180f);
            yield return new WaitForSeconds(0.5f);
            Check(!LifeSkills.InWater(player.transform.position), "pier is not water (y=" + (player.transform.position.y - km.waterLevel).ToString("0.00") + ")");
            LifeSkills.StartFishing(player);
            Check(LifeSkills.Active, "fishing from pier works");
            if (LifeSkills.Active) LifeSkills.Stop(player);
            log.AppendLine("Kaleth quest test done");
        }
    }
}
