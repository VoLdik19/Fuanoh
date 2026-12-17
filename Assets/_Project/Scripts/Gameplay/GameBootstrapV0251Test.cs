using System.Collections;
using UnityEngine;

namespace M2
{
    /// <summary>v0.25.1 (-featuretest -v0251test): záložka Přístupnost, velikost jmenovek a čísel, jmenovky monster jen u cíle (D3), ukazatele zvuků (D4).</summary>
    public partial class GameBootstrap
    {
        IEnumerator V0251Test(string dir, System.Text.StringBuilder log)
        {
            void Check(bool ok, string what) => log.AppendLine((ok ? "ok   " : "FAIL ") + what);
            // původní nastavení (test je po sobě vrátí)
            int ns0 = SettingsUI.NameTagScaleIndex, nu0 = SettingsUI.NumberScaleIndex; bool mt0 = SettingsUI.MobNamesTargetOnly, sc0 = SettingsUI.SoundCuesOn;

            // v0.25.1: navigace k monstrům jde vypnout
            {
                bool nm0 = SettingsUI.QuestNavMobs;
                var center0 = WorldMap.GroundAt(new Vector3(-30f, 0, 40f));
                var g0 = new MonsterGroup { center = center0, mobIds = new[] { "wolf" }, temporary = true };
                var w0 = world.SpawnMonster("wolf", center0, g0);
                bool acc0 = player.ch.data.questAccepted;
                player.ch.data.questAccepted = true;   // přijatý úkol „zabij“ – navigace míří na monstra
                SettingsUI.QuestNavMobs = true; gameUI.TestNavRefresh();
                var navOn = gameUI.TestNav;
                SettingsUI.QuestNavMobs = false; gameUI.TestNavRefresh();
                var navOff = gameUI.TestNav;
                log.AppendLine("Nav mobs on: valid=" + navOn.valid + " npc=" + navOn.npc + " label=" + navOn.label + " | off: valid=" + navOff.valid + " npc=" + navOff.npc + " label=" + navOff.label);
                Check(navOn.valid && !navOn.npc, "nav to monsters on: monster target");
                Check(!navOff.valid || navOff.npc, "nav to monsters off: no monster target");
                player.ch.data.questAccepted = acc0;
                SettingsUI.QuestNavMobs = nm0; gameUI.TestNavRefresh();
                if (w0 != null) w0.ForceKill(player.playerId);
            }
            SettingsUI.TestTab(3); gameUI.TestSettings(true);
            yield return Shot(dir, "w01_settings_access", 0.6f);
            gameUI.TestSettings(false); SettingsUI.TestTab(0);

            // D3: zraněná monstra kolem, větší jmenovky a čísla
            var center = WorldMap.GroundAt(new Vector3(-30f, 0, 40f));
            player.TeleportTo(center + new Vector3(0, 0, -7f), 0f);
            camRig.yaw = 0f; camRig.pitch = 22f; camRig.distance = 9f;
            var g = new MonsterGroup { center = center, mobIds = new[] { "wolf" }, temporary = true };
            var mobs = new System.Collections.Generic.List<Monster>();
            for (int i = 0; i < 3; i++)
            {
                var m = world.SpawnMonster("wolf", center + new Vector3(-3f + i * 3f, 0, 0), g);
                if (m != null) { m.ApplyDamage(40, player, 0f); mobs.Add(m); }
            }
            yield return new WaitForSeconds(0.3f);
            SettingsUI.NameTagScaleIndex = 1; SettingsUI.NumberScaleIndex = 1; SettingsUI.MobNamesTargetOnly = false;
            foreach (var m in mobs) FX.Number(m.transform.position + Vector3.up * 1.6f, "123", Color.white, 1f);
            yield return Shot(dir, "w02_tags_100", 0.15f);
            SettingsUI.NameTagScaleIndex = 3; SettingsUI.NumberScaleIndex = 4;
            foreach (var m in mobs) FX.Number(m.transform.position + Vector3.up * 1.6f, "123", Color.white, 1f);
            yield return Shot(dir, "w03_tags_150_numbers_175", 0.15f);
            Check(Mathf.Approximately(SettingsUI.NameTagScale, 1.5f) && Mathf.Approximately(SettingsUI.NumberScale, 1.75f), "scales applied");
            SettingsUI.MobNamesTargetOnly = true;
            player.selected = mobs.Count > 0 ? mobs[1] : null;
            yield return Shot(dir, "w04_mob_names_target_only", 0.4f);
            player.selected = null;
            SettingsUI.NameTagScaleIndex = ns0; SettingsUI.NumberScaleIndex = nu0; SettingsUI.MobNamesTargetOnly = mt0;

            // D4: ukazatele zvuků
            SettingsUI.SoundCuesOn = false;
            int a0 = SoundCues.TestAdded;
            FX.Telegraph(player.transform.position + player.transform.forward * 6f, 4f, 1f);
            Check(SoundCues.TestAdded == a0, "cues off: nothing shown");
            SettingsUI.SoundCuesOn = true;
            camRig.yaw = 0f;
            yield return new WaitForSeconds(0.2f);
            a0 = SoundCues.TestAdded;
            var camF = camRig.transform.forward; camF.y = 0; camF.Normalize();
            var camR = new Vector3(camF.z, 0, -camF.x);
            FX.Telegraph(player.transform.position + camF * 8f + camR * 6f, 4f, 1f);   // boss vpředu vpravo
            var behind = world.SpawnMonster("wolf", WorldMap.GroundAt(player.transform.position - camF * 13f), g);
            if (behind != null) behind.SetTarget(player, false);                          // monstrum za zády
            SoundCues.Add(SoundCues.Kind.Trap, player.transform.position - camR * 7f, "testtrap");   // past vlevo
            log.AppendLine("Cues added: " + (SoundCues.TestAdded - a0));
            Check(SoundCues.TestAdded - a0 >= 3, "boss, monster behind and trap cues");
            yield return Shot(dir, "w05_sound_cues", 0.35f);
            log.AppendLine("Cues shown: " + SoundCues.TestShown);
            Check(SoundCues.TestShown >= 3, "cues drawn at screen edge");
            if (behind != null && !behind.dead) behind.ForceKill(player.playerId);
            foreach (var m in mobs) if (m != null && !m.dead) m.ForceKill(player.playerId);
            yield return new WaitForSeconds(2.2f);
            Check(SoundCues.TestShown == 0, "cues fade out");
            SettingsUI.SoundCuesOn = sc0;
            foreach (var m in mobs) if (m != null && !m.dead) m.ForceKill(player.playerId);
            if (behind != null && !behind.dead) behind.ForceKill(player.playerId);
            log.AppendLine("v0251 test done");
        }
    }
}
