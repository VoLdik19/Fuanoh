using System.Collections;
using UnityEngine;

namespace M2
{
    /// <summary>v0.26.0 (-featuretest -v026test): obloha podle mapy (G1), smrt podle druhu (G3), sledované úkoly (K1),
    /// šipka u lepších předmětů (K2), drahokamy (E4), hlavní menu a jazyk v nastavení.</summary>
    public partial class GameBootstrap
    {
        IEnumerator V026Test(string dir, System.Text.StringBuilder log)
        {
            var ch = player.ch; var d = ch.data;
            void Check(bool ok, string what) => log.AppendLine((ok ? "ok   " : "FAIL ") + what);
            d.level = 45; ch.Changed();

            // ---- menu: přihlášení, nastavení s jazykem, Esc menu bez jazyka
            gameUI.enabled = false;
            menu.Show(MenuUI.Screen2.Login);
            yield return Shot(dir, "x01_login", 0.6f);
            menu.Show(MenuUI.Screen2.Hidden);
            gameUI.enabled = true;
            SettingsUI.TestTab(0); gameUI.TestSettings(true);
            yield return Shot(dir, "x02_settings_general", 0.5f);
            gameUI.TestSettings(false);
            gameUI.TestEsc(true);
            yield return Shot(dir, "x03_esc_menu", 0.4f);
            gameUI.TestEsc(false);

            // ---- G1: obloha
            Check(Sky.I != null, "Sky component active");
            int[] maps = { 0, 1, WorldMap.ValleyIndex, Kaleth.MapIndex };
            string[] want = { "reeka", "soden", "valley", "port" };
            for (int i = 0; i < maps.Length; i++)
            {
                var m = WorldMap.All[maps[i]];
                player.TeleportTo(m.townSpawn, 0f);
                yield return new WaitForSeconds(3f);
                camRig.enabled = false;
                Camera.main.transform.SetPositionAndRotation(player.transform.position + Vector3.up * 2.5f, Quaternion.Euler(-14f, 30f, 0f));
                log.AppendLine("Sky " + m.mapName + ": " + (Sky.I != null ? Sky.I.TestProfile : "-") + " sun=" + (RenderSettings.sun != null ? RenderSettings.sun.color.ToString() : "-"));
                Check(Sky.I != null && Sky.I.TestProfile == want[i], "sky profile " + want[i]);
                yield return Shot(dir, "x1" + i + "_sky_" + want[i], 0.3f);
                camRig.enabled = true;
            }

            // ---- G3: smrt golema a vojáka
            player.TeleportTo(WorldMap.All[0].townSpawn + new Vector3(0, 0, 30f), 0f);
            yield return new WaitForSeconds(0.5f);
            foreach (var id in new[] { "ore_golem", "oath_soldier" })
            {
                var pos = WorldMap.GroundAt(player.transform.position + new Vector3(0, 0, 6f));
                var mg = new MonsterGroup { center = pos, mobIds = new[] { id }, temporary = true };
                var mon = world.SpawnMonster(id, pos, mg);
                Check(mon != null, id + " spawned");
                if (mon == null) continue;
                mon.frozen = true;
                yield return new WaitForSeconds(0.6f);
                camRig.enabled = false;
                Camera.main.transform.position = pos + new Vector3(-5f, 3.5f, -5f);
                Camera.main.transform.LookAt(pos + Vector3.up * 0.8f);
                mon.frozen = false; mon.ForceKill(player.playerId);
                yield return new WaitForSeconds(1.2f);
                var fx = mon != null ? mon.GetComponent<DeathFX>() : null;
                Check(fx != null, id + " has death fx");
                if (fx != null) log.AppendLine("Death " + id + ": crumbled=" + fx.Crumbled + " pieces=" + fx.PieceCount);
                if (id == "ore_golem") Check(fx != null && fx.Crumbled && fx.PieceCount >= 6, "golem crumbles to boulders");
                else Check(fx != null && fx.PieceCount >= 1, "soldier drops weapon");
                yield return Shot(dir, "x2_death_" + id, 0.1f);
                yield return new WaitForSeconds(2.1f);
                yield return Shot(dir, "x2_dust_" + id, 0.1f);
                yield return new WaitForSeconds(2.5f);
                Check(mon == null, id + " removed after dust");
                camRig.enabled = true;
            }

            // ---- K1: sledované úkoly a šipka
            {
                gameUI.TestNavRefresh();
                var before = gameUI.TestNav;
                Quests.SetTracked(d, "main", false);
                gameUI.TestNavRefresh();
                var hidden = gameUI.TestNav;
                log.AppendLine("Nav: tracked=" + before.valid + " '" + before.label + "' untracked=" + hidden.valid + " '" + hidden.label + "'");
                Check(!Quests.Tracked(d, "main"), "main quest untracked");
                Check(!hidden.valid || hidden.label != before.label || !before.valid, "untracked quest not navigated");
                Quests.ToggleNav(d, "main");
                Check(Quests.Tracked(d, "main") && d.navQuest == "main", "nav pick re-tracks quest");
                gameUI.TestQuestLog(true);
                yield return Shot(dir, "x30_quest_log", 0.5f);
                gameUI.TestQuestLog(false);
                Quests.ToggleNav(d, "main");
                Check(d.navQuest == "", "nav back to auto");
            }

            // ---- E4: drahokamy
            {
                var wpn = new ItemInstance(DB.ForJob("battle_sword", d.job), 1, 0);
                d.equipment[(int)EquipSlot.Weapon] = wpn; ch.Changed();
                Check(wpn.Def.Sockets >= 1, "weapon has sockets (" + wpn.Def.Sockets + ")");
                ch.inv.Add(new ItemInstance(DB.GemId("ruby", 1), 3));
                var e = ch.FindItem(DB.GemId("ruby", 1));
                Check(e != null && ch.Use(e, out _), "merge 3 rubies");
                Check(ch.inv.Count(DB.GemId("ruby", 1)) == 0 && ch.inv.Count(DB.GemId("ruby", 2)) == 1, "ruby II created");
                int atk0 = ch.stats.atkMin;
                Check(ch.ApplyScrollTo(ch.FindItem(DB.GemId("ruby", 2)), wpn), "ruby II socketed");
                log.AppendLine("Gem: atk " + atk0 + " -> " + ch.stats.atkMin + " gems=" + wpn.gems.Count);
                Check(ch.stats.atkMin > atk0, "gem raises attack");
                for (int i = wpn.gems.Count; i < wpn.Def.Sockets; i++) ch.inv.Add(new ItemInstance(DB.GemId("topaz", 1)));
                for (int i = wpn.gems.Count; i < wpn.Def.Sockets; i++) ch.ApplyScrollTo(ch.FindItem(DB.GemId("topaz", 1)), wpn);
                ch.inv.Add(new ItemInstance(DB.GemId("emerald", 1)));
                Check(!ch.ApplyScrollTo(ch.FindItem(DB.GemId("emerald", 1)), wpn), "full sockets refused");
                var clone = wpn.Clone();
                Check(clone.gems.Count == wpn.gems.Count, "clone keeps gems");
                var json = JsonUtility.ToJson(d);
                var back = JsonUtility.FromJson<PlayerData>(json);
                Check(back.equipment[(int)EquipSlot.Weapon].gems.Count == wpn.gems.Count, "gems saved");
            }

            // ---- K2: šipka u lepšího předmětu (inventář a obchod)
            {
                d.equipment[(int)EquipSlot.Armor] = null; ch.Changed();
                string armor = null;
                foreach (var it in DB.Items.Values) if (it.type == ItemType.Armor && it.AllowsJob(d.job) && it.level <= d.level && it.level >= 10) { armor = it.id; break; }
                int n0 = gameUI.TestBetterCount(false);
                if (armor != null) ch.inv.Add(new ItemInstance(armor));
                int n1 = gameUI.TestBetterCount(false);
                log.AppendLine("Better: before=" + n0 + " after=" + n1 + " armor=" + armor);
                Check(armor != null && n1 > n0, "better armor detected");
                d.equipment[(int)EquipSlot.Armor] = new ItemInstance(armor, 1, 9); ch.Changed();
                Check(gameUI.TestBetterCount(false) < n1, "weaker than equipped is not better");
                d.equipment[(int)EquipSlot.Armor] = null; ch.Changed();
                SettingsUI.BetterArrow = true;
                gameUI.TestShowInv(true);
                yield return Shot(dir, "x40_inventory_arrow", 0.5f);
                gameUI.TestShowInv(false);
            }
            log.AppendLine("v026 test done");
        }
    }
}
