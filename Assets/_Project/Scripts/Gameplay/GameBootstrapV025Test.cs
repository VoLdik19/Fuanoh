using System.Collections;
using UnityEngine;

namespace M2
{
    /// <summary>
    /// v0.25.0 (-featuretest -v025test): záře zbraní +7 / +9 (G2), probuzení kamene při 50 % (H10), Runa zaostření a Prastará runa (E5),
    /// mapa celé říše (M), drobný život (X7).
    /// </summary>
    public partial class GameBootstrap
    {
        IEnumerator V025Test(string dir, System.Text.StringBuilder log)
        {
            var ch = player.ch; var d = ch.data;
            void Check(bool ok, string what) => log.AppendLine((ok ? "ok   " : "FAIL ") + what);
            d.level = 60; ch.Changed();

            // ---- G2: zbraň +7 a +9
            foreach (int plus in new[] { 7, 9 })
            {
                d.equipment[(int)EquipSlot.Weapon] = new ItemInstance(DB.ForJob("battle_sword", d.job), 1, plus);
                ch.Changed(); player.RefreshLook();
                player.TeleportTo(WorldMap.GroundAt(new Vector3(6f, 0, -6f)), 200f);
                camRig.yaw = 20f; camRig.pitch = 8f; camRig.distance = 2.6f;
                yield return new WaitForSeconds(1.2f);
                int auras = 0, motes = 0;
                foreach (var sp in player.GetComponentsInChildren<ItemSparkle>()) { if (sp.HasAura) auras++; motes += sp.ActiveMotes; }
                log.AppendLine("Weapon +" + plus + ": aura=" + auras + " motes=" + motes + " job=" + player.rig.auraJob);
                Check(auras > 0, "+" + plus + " weapon has blade glow");
                if (plus == 9) Check(motes > 0, "+9 weapon emits sparks");
                else Check(motes == 0, "+7 weapon has no sparks");
                yield return Shot(dir, "v01_weapon_plus" + plus, 0.3f);
            }

            // ---- H10: kámen při 50 % HP probudí strážce
            {
                var mpos = WorldMap.GroundAt(new Vector3(30f, 0, 30f));
                var mg = new MonsterGroup { center = mpos, mobIds = new[] { "metin_sorrow" }, temporary = true };
                var metin = world.SpawnMonster("metin_sorrow", mpos, mg);
                Check(metin != null, "metin spawned");
                if (metin != null)
                {
                    player.TeleportTo(mpos + new Vector3(0, 0, -6f), 0f);
                    camRig.yaw = 0f; camRig.pitch = 30f; camRig.distance = 14f;
                    yield return new WaitForSeconds(0.5f);
                    int before = world.monsters.Count;
                    metin.ApplyDamage(Mathf.RoundToInt(metin.def.hp * 0.45f), player, 0f);
                    int after45 = world.monsters.Count;
                    metin.ApplyDamage(Mathf.RoundToInt(metin.def.hp * 0.08f), player, 0f);
                    int after53 = world.monsters.Count;
                    log.AppendLine("Metin monsters: before=" + before + " after45%=" + after45 + " after53%=" + after53);
                    Check(after53 - after45 >= 6, "50 % HP: 6 guardians awakened");
                    yield return Shot(dir, "v02_metin_awaken", 0.5f);
                    metin.ForceKill(player.playerId);
                    yield return new WaitForSeconds(0.5f);
                }
            }

            // ---- E5: runy
            {
                var armor = new ItemInstance("monk_plate");
                var rng = new System.Random(3);
                armor.RollBonuses(rng, 5);
                ch.inv.Add(armor);
                ch.inv.Add(new ItemInstance("focus_rune", 2)); ch.inv.Add(new ItemInstance("ancient_rune", 1));
                ch.Changed();
                InvEntry Entry(string id) { foreach (var e in d.inventory) if (e.item.id == id) return e; return null; }
                var target = Entry("monk_plate").item;
                var keep = new System.Collections.Generic.List<string>();
                foreach (var b in target.bonuses) keep.Add(b.type + ":" + b.value);
                Check(ch.ApplyScrollTo(Entry("focus_rune"), target) && ch.focusTarget == target, "focus rune opens chooser");
                gameUI.TestShowInv(true);
                yield return Shot(dir, "v03_focus_chooser", 0.6f);
                string old2 = target.bonuses[2].type + ":" + target.bonuses[2].value;
                Check(ch.FocusReroll(2), "focus reroll ok");
                int same = 0; for (int i = 0; i < 5; i++) if (i != 2 && keep[i] == target.bonuses[i].type + ":" + target.bonuses[i].value) same++;
                log.AppendLine("Focus: bonus 2 " + old2 + " -> " + target.bonuses[2].type + ":" + target.bonuses[2].value + ", unchanged others=" + same + "/4, runes left=" + ch.inv.Count("focus_rune"));
                Check(same == 4 && ch.inv.Count("focus_rune") == 1, "only chosen bonus changed, 1 rune used");
                var weak = new ItemInstance("monk_plate"); weak.RollBonuses(rng, 3); ch.inv.Add(weak);
                Check(!ch.ApplyScrollTo(Entry("ancient_rune"), weak), "ancient rune refused under 5 bonuses");
                Check(ch.ApplyScrollTo(Entry("ancient_rune"), target) && target.bonuses.Count == 6, "ancient rune adds 6th bonus");
                Check(!ch.ApplyScrollTo(Entry("reinforce_item") ?? new InvEntry { item = new ItemInstance("reinforce_item") }, target), "Runa síly cannot add 7th");
                target.RollBonuses(rng, 6);
                Check(target.bonuses.Count == 6, "Runa změny keeps 6 bonuses");
                gameUI.TestShowInv(false);
                // drop tabulky
                int got = 0;
                for (int i = 0; i < 400; i++) foreach (var it in Dungeon.RollLoot(d.job, out _)) if (it.id == "focus_rune" || it.id == "ancient_rune") got++;
                log.AppendLine("Nevreth chest runes in 400 rolls: " + got);
                Check(got > 0, "dungeon chest drops new runes");
                Check(Icons.Item(DB.Item("ancient_rune")) != null, "ancient rune icon");
            }

            // ---- mapa říše
            {
                player.TeleportTo(WorldMap.GroundAt(new Vector3(6f, 0, -6f)), 0f);
                yield return new WaitForSeconds(0.5f);
                gameUI.TestRealm = true;
                yield return Shot(dir, "v04_realm_map", 1.2f);
                gameUI.TestRealmHover = 6;   // Kaleth
                yield return Shot(dir, "v05_realm_hover_kaleth", 0.6f);
                gameUI.TestRealmHover = -1;
                gameUI.TestRealm = false;
                gameUI.TestBigMapView = 1;   // podrobná mapa Sodenu z Reeky
                gameUI.TestBigMap = true;
                yield return Shot(dir, "v06_bigmap_soden_view", 0.8f);
                gameUI.TestBigMapView = -1; gameUI.TestBigMap = false;
            }

            // ---- drobný život
            {
                log.AppendLine("Chimneys registered: " + Wildlife.ChimneyCount);
                Check(Wildlife.ChimneyCount >= 8, "chimneys registered");
                player.TeleportTo(WorldMap.GroundAt(new Vector3(0f, 0, -12f)), 0f);
                camRig.yaw = 0f; camRig.pitch = 14f; camRig.distance = 12f;
                yield return new WaitForSeconds(5f);
                var w = Wildlife.I;
                log.AppendLine("Reeka life: birds=" + w.TestBirds + " butterflies=" + w.TestFlies + " fish=" + w.TestFish + " smoke=" + w.TestSmoke);
                Check(w.TestBirds > 0 && w.TestFlies > 0, "birds and butterflies in Reeka");
                Check(w.TestSmoke > 0, "chimney smoke");
                yield return Shot(dir, "v07_reeka_life", 0.2f);
                camRig.pitch = -12f; camRig.distance = 6f;
                yield return Shot(dir, "v08_reeka_sky", 0.6f);
                camRig.yaw = 90f; camRig.pitch = 10f; camRig.distance = 9f;
                yield return Shot(dir, "v08b_reeka_smoke", 1.5f);
                log.AppendLine("Smoke: " + w.TestSmokeInfo());
                var km = WorldMap.All[Kaleth.MapIndex];
                player.TeleportTo(km.origin + new Vector3(Kaleth.PierX[Kaleth.BigPier] - 4f, 0, Kaleth.PierEndZ(Kaleth.BigPier) + 1.5f), 180f);
                camRig.yaw = 180f; camRig.pitch = 25f; camRig.distance = 9f;
                yield return new WaitForSeconds(5f);
                log.AppendLine("Kaleth life: birds=" + w.TestBirds + " butterflies=" + w.TestFlies + " fish=" + w.TestFish);
                Check(w.TestBirds > 0 && w.TestFish > 0, "gulls and fish in Kaleth");
                yield return Shot(dir, "v09_kaleth_life", 0.2f);
            }
            log.AppendLine("v025 test done");
        }
    }
}
