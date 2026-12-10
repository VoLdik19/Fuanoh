using System.Collections;
using UnityEngine;

namespace M2
{
    /// <summary>
    /// Test Zapečetěného chrámu (v0.10; spouští se z -featuretest s přepínačem -templetest): zamčená / odemčená pečeť, patra a schodiště,
    /// zavřené dveře a páky, zranění od pastí, Popelavá pláň, fáze Kharzula, truhla a 30min zámek svatyně, tier P dovedností.
    /// Chyby píše do log.txt jako řádky „FAIL“.
    /// </summary>
    public partial class GameBootstrap
    {
        IEnumerator TempleTest(string dir, System.Text.StringBuilder log)
        {
            int fails = 0;
            void Check(bool ok, string what) { log.AppendLine((ok ? "ok   " : "FAIL ") + what); if (!ok) fails++; }
            var ch = player.ch;
            var d = ch.data;
            d.equipment[0] = new ItemInstance(DB.ForJob("seal_sword", d.job), 1, 9);
            d.equipment[1] = new ItemInstance("seal_plate", 1, 9);
            d.equipment[2] = new ItemInstance("rune_helmet", 1, 7);
            d.equipment[4] = new ItemInstance("rune_shoes", 1, 7);
            d.equipment[5] = new ItemInstance("gold_bracelet", 1, 5);
            log.AppendLine("Maps=" + WorldMap.All.Count + " temple=" + WorldMap.All[Temple.MapIndex].mapName + " areas=" + Temple.Areas.Length + " rocks=" + Temple.Rocks.Length + " fires=" + Temple.Fires.Length);
            Check(WorldMap.All.Count == 5 && WorldMap.All[Temple.MapIndex].IsTemple && WorldMap.All[Temple.MapIndex].IsDungeon, "5 maps, temple is underground");

            // --- všechny důležité body leží v chodbách
            foreach (var (name, l) in new[] { ("entrance", Temple.EntranceLocal), ("exit", Temple.ExitLocal), ("f1down", Temple.F1DownLocal), ("f1arrive", Temple.F1ArriveLocal),
                ("f2up", Temple.F2UpLocal), ("f2arrive", Temple.F2ArriveLocal), ("f2down", Temple.F2DownLocal), ("f2back", Temple.F2BackLocal), ("f3up", Temple.F3UpLocal),
                ("f3arrive", Temple.F3ArriveLocal), ("boss", Temple.BossLocal), ("chest", Temple.ChestLocal), ("bossExit", Temple.BossExitLocal), ("metin", Temple.MetinLocal),
                ("lever0", Temple.LeverLocal[0]), ("lever1", Temple.LeverLocal[1]) })
                Check(Temple.Walkable(Temple.W(l), 0.4f), "walkable " + name);
            foreach (var (c, ids) in Temple.Groups) Check(Temple.Walkable(Temple.W(c), 0.5f), "group walkable " + ids[0] + " @" + c);
            foreach (var r in Temple.Rocks) Check(Temple.Walkable(Temple.W(r.p), 0.3f), "rock trap in corridor " + r.p);
            Check(Temple.FloorAt(Temple.W(Temple.EntranceLocal)) == 1 && Temple.FloorAt(Temple.W(Temple.F2ArriveLocal)) == 2 && Temple.FloorAt(Temple.W(Temple.BossLocal)) == 3, "floors 1/2/3");

            // --- Popelavá pláň (přechodové pásmo Lv 50–55)
            {
                var vm = WorldMap.All[WorldMap.ValleyIndex];
                var ash = vm.origin + new Vector3(WorldMap.AshPlainLocal.x, 0, WorldMap.AshPlainLocal.y);
                var z = vm.ZoneAt(ash);
                int mobs = 0, metins = 0;
                foreach (var m in world.monsters.Values)
                    if (m != null && !m.dead && (m.transform.position - ash).magnitude < WorldMap.AshPlainRadius + 4f)
                    { if (m.def.isMetin) { if (m.def.id == "metin_ash") metins++; } else if (m.def.id.StartsWith("orc_ash") || m.def.id == "orc_ravager") mobs++; }
                log.AppendLine("Ash plain zone=" + (z != null ? z.name : "-") + " mobs=" + mobs + " metins=" + metins);
                Check(z != null && z.radius > 0f && mobs >= 10 && metins >= 1, "ash plain zone with mobs and Lv 55 stone");
                player.TeleportTo(ash + new Vector3(0, 0, -20f), 0f);
                camRig.yaw = 0f; camRig.pitch = 26f; camRig.distance = 24f;
                yield return Shot(dir, "t00_ash_plain", 1.6f);
            }

            // --- pečeť: zamčená bez úkolu, pod Lv 50 odhodí, pak vstup
            var seal = OrcValleyBuilder.TempleStairs;
            d.level = 60; d.templeUnlocked = false; ch.Changed();
            player.TeleportTo(seal, 0f);
            yield return new WaitForSeconds(1.3f);
            Check(WorldMap.At(player.transform.position).IsValley, "sealed without chapter 6 quest");
            d.templeUnlocked = true; d.level = 45; ch.Changed();
            player.TeleportTo(seal + new Vector3(0, 0, -8f), 0f);
            yield return new WaitForSeconds(3.6f);
            player.TeleportTo(seal, 0f);
            yield return new WaitForSeconds(1.3f);
            Check(WorldMap.At(player.transform.position).IsValley, "level 45 rejected");
            camRig.yaw = 0f; camRig.pitch = 14f; camRig.distance = 11f;
            player.TeleportTo(seal + new Vector3(0, 0, -6f), 0f);
            yield return Shot(dir, "t01_seal_open", 3.6f);
            d.level = 66; ch.Changed(); ch.hp = ch.stats.maxHP;
            player.TeleportTo(seal, 0f);
            yield return new WaitForSeconds(1.5f);
            Check(WorldMap.At(player.transform.position).IsTemple && Temple.FloorAt(player.transform.position) == 1, "entered temple through seal (Lv 66)");
            log.AppendLine("Entered at " + WorldMap.AreaName(player.transform.position));
            camRig.yaw = 0f; camRig.pitch = 22f; camRig.distance = 12f;
            yield return Shot(dir, "t02_entrance_hall", 1.5f);
            player.TeleportTo(Temple.W(-43f, -60f), 0f);
            camRig.yaw = 0f; camRig.pitch = 30f; camRig.distance = 16f;
            yield return Shot(dir, "t03_great_hall", 1.8f);
            gameUI.TestBigMap = true;
            yield return Shot(dir, "t04_bigmap_temple", 0.8f);
            gameUI.TestBigMap = false;

            // --- schodiště do 2. patra
            var down = FindPortal(Temple.W(Temple.F1DownLocal));
            Check(down != null, "F1 stairs portal exists");
            if (down != null) down.Use(player);
            yield return new WaitForSeconds(1f);
            Check(Temple.FloorAt(player.transform.position) == 2, "stairs to floor 2");

            // --- padající kameny zraňují (stoj na značce, počkej celou periodu)
            ch.hp = ch.stats.maxHP;
            int hits0 = LocalPlayer.TrapHits;
            var rp = Temple.W(Temple.Rocks[2].p);
            player.TeleportTo(rp, 0f);
            camRig.yaw = 0f; camRig.pitch = 30f; camRig.distance = 13f;
            float until = Time.time + 3.6f; bool shotRock = false;
            while (Time.time < until)
            {
                float t = Temple.TrapT(Temple.Rocks[2].period, Temple.Rocks[2].phase);
                if (!shotRock && t > 0.6f && t < Temple.RockWarn) { shotRock = true; ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, "t05_rock_marker.png")); }
                yield return null;
            }
            int rockHits = LocalPlayer.TrapHits - hits0;
            log.AppendLine("Rock hits in one period=" + rockHits + " hp=" + Mathf.RoundToInt(ch.hp) + "/" + ch.stats.maxHP);
            Check(rockHits == 1, "falling rock hits exactly once per period");

            // --- ohnivé trysky
            ch.hp = ch.stats.maxHP;
            hits0 = LocalPlayer.TrapHits;
            var f = Temple.Fires[1];
            player.TeleportTo(Temple.W((f.x0 + f.x1) / 2f, (f.z0 + f.z1) / 2f), 90f);
            camRig.yaw = 90f; camRig.pitch = 24f; camRig.distance = 12f;
            until = Time.time + f.period + 0.2f; bool shotFire = false;
            while (Time.time < until)
            {
                float t = Temple.TrapT(f.period, f.phase);
                if (!shotFire && t > Temple.FireWarn + 0.4f && t < Temple.FireWarn + Temple.FireBurn) { shotFire = true; ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, "t06_fire_jets.png")); }
                yield return null;
            }
            int fireHits = LocalPlayer.TrapHits - hits0;
            log.AppendLine("Fire ticks in one period=" + fireHits + " hp=" + Mathf.RoundToInt(ch.hp));
            Check(fireHits >= 2 && fireHits <= 5, "fire jet burns a few ticks per period");
            // mezi tryskami je bezpečno
            ch.hp = ch.stats.maxHP;
            hits0 = LocalPlayer.TrapHits;
            player.TeleportTo(Temple.W((Temple.Fires[0].x1 + Temple.Fires[1].x0) / 2f, -115f), 90f);
            yield return new WaitForSeconds(4f);
            Check(LocalPlayer.TrapHits == hits0, "safe spot between fire jets");
            ch.hp = ch.stats.maxHP;

            // --- dveře a páky
            var doorC = Temple.W((Temple.DoorRect.x + Temple.DoorRect.z) / 2f, (Temple.DoorRect.y + Temple.DoorRect.w) / 2f);
            Check(!Temple.DoorOpen && !Temple.Walkable(doorC, 0.4f), "door closed blocks the corridor");
            player.TeleportTo(Temple.W(175f, -100f), 0f);
            camRig.yaw = 0f; camRig.pitch = 20f; camRig.distance = 16f;
            yield return Shot(dir, "t07_lever_hall_closed", 1.5f);
            Temple.levers[0].Pull(player);
            yield return new WaitForSeconds(0.5f);
            Check(!Temple.DoorOpen && Temple.LeverOn(0), "one lever is not enough");
            Temple.levers[1].Pull(player);
            yield return new WaitForSeconds(0.3f);
            Check(Temple.DoorOpen && Temple.Walkable(doorC, 0.4f), "both levers open the door");
            yield return Shot(dir, "t08_door_open", 3f);
            // v partě musí obě páky přepnout současně – simulace: druhá páka po 4 s nestačí
            Check(Temple.LeverWindowParty < 4f && Temple.LeverWindowSolo > 4f, "party window shorter than solo");

            // --- kámen Fuanoh Lv 65
            Monster metin = null;
            foreach (var m in world.monsters.Values) if (m != null && !m.dead && m.def.id == "metin_temple") metin = m;
            Check(metin != null && Temple.FloorAt(metin.transform.position) == 2, "Lv 65 stone in floor 2");
            player.TeleportTo(Temple.W(Temple.MetinLocal) + new Vector3(0, 0, -8f), 0f);
            camRig.yaw = 0f; camRig.pitch = 18f; camRig.distance = 12f;
            yield return Shot(dir, "t09_metin_temple", 1.5f);

            // --- zámek svatyně (30 min po zabití bosse)
            var sanct = FindPortal(Temple.W(Temple.F2DownLocal));
            Check(sanct != null && sanct.canUse != null, "sanctum stairs with condition");
            d.templeBossReadyAt = Temple.Now + 600;
            Check(sanct != null && !sanct.canUse(player), "sanctum locked by cooldown");
            d.templeBossReadyAt = 0;
            Check(sanct != null && sanct.canUse(player), "sanctum open without cooldown");
            if (sanct != null) sanct.Use(player);
            yield return new WaitForSeconds(1f);
            Check(Temple.FloorAt(player.transform.position) == 3, "stairs to sanctum");

            // --- Kharzul: fáze podle HP
            Monster boss = null;
            foreach (var m in world.monsters.Values) if (m != null && !m.dead && m.def.id == Temple.BossId) boss = m;
            Check(boss != null, "boss spawned");
            if (boss != null)
            {
                Check(Mathf.Approximately(Temple.BossDamageTakenMul(), 1f), "solo: boss takes full damage");
                player.TeleportTo(Temple.W(Temple.BossLocal) + new Vector3(0, 0, -14f), 0f);
                camRig.yaw = 0f; camRig.pitch = 26f; camRig.distance = 20f;
                ch.hp = ch.stats.maxHP;
                yield return new WaitForSeconds(0.5f);
                boss.SetTarget(player, false);
                yield return Heal(4f);
                int hz1 = Temple.HazardCount;
                log.AppendLine("Phase 1 hazards=" + hz1 + " bossState=" + boss.state);
                yield return Shot(dir, "t10_boss_phase1", 0.2f);
                ch.hp = ch.stats.maxHP;
                int adds0 = CountTemp("stone_guardian");
                boss.hp = Mathf.RoundToInt(boss.def.hp * 0.5f);
                yield return Heal(6.5f);
                int adds1 = CountTemp("stone_guardian");
                log.AppendLine("Phase 2: adds " + adds0 + "->" + adds1 + " hazards=" + Temple.HazardCount);
                Check(adds1 >= adds0 + 2, "phase 2 summons stone guardians");
                yield return Shot(dir, "t11_boss_phase2", 0.2f);
                ch.hp = ch.stats.maxHP;
                boss.hp = Mathf.RoundToInt(boss.def.hp * 0.2f);
                yield return Heal(2.5f);
                Check(boss.speedMul > 1.2f && boss.cdMul < 0.8f, "phase 3 speeds up");
                yield return Heal(7.5f);
                log.AppendLine("Phase 3 hazards=" + Temple.HazardCount + " trapHits total=" + LocalPlayer.TrapHits);
                Check(Temple.HazardCount >= 1, "phase 3 destroys the arena (lava)");
                yield return Shot(dir, "t12_boss_phase3", 0.2f);
                ch.hp = ch.stats.maxHP;
                // zabití → truhla jen pro přítomné, zámek svatyně
                world.HitMonster(boss, boss.hp + 10, false, player, 0f);
                yield return new WaitForSeconds(1.5f);
                Check(boss.dead && DungeonChest.CurrentTemple != null && DungeonChest.CurrentTemple.Lootable, "chest after boss for those present");
                Check(d.templeBossReadyAt > Temple.Now + 1700, "30 min cooldown stored on character");
                Check(Temple.HazardCount == 0, "hazards cleared after boss death");
                if (DungeonChest.CurrentTemple != null)
                {
                    int inv0 = d.inventory.Count; long y0 = d.yang;
                    player.TeleportTo(DungeonChest.CurrentTemple.transform.position + new Vector3(0, 0, -3f), 0f);
                    camRig.yaw = 0f; camRig.pitch = 22f; camRig.distance = 9f;
                    yield return Shot(dir, "t13_chest", 1f);
                    DungeonChest.CurrentTemple.Open(player);
                    log.AppendLine("Chest: items " + inv0 + "->" + d.inventory.Count + " yang +" + (d.yang - y0));
                    Check(d.inventory.Count > inv0 && d.yang > y0, "chest gives loot");
                    Check(!DungeonChest.CurrentTemple.Lootable, "chest only once");
                }
            }

            // --- tier P dovedností
            Check(Mathf.Abs(DB.SkillPower(DB.SkillMax) - 35f) < 0.01f && DB.SkillTierLabel(DB.SkillMax) == "P3" && DB.SkillUpgradeItem(DB.SkillGMax) == "master_book", "tier P (P3 = 35 power, master book)");
            for (int i = 0; i < d.skillLevels.Length; i++) d.skillLevels[i] = i == 0 ? 29 : i == 1 ? 27 : i == 2 ? 23 : 3;
            ch.Changed();
            gameUI.TestOpen();
            yield return Shot(dir, "t14_skills_tier_p", 1f);
            gameUI.TestClose();

            log.AppendLine(fails == 0 ? "ALL TEMPLE CHECKS PASSED" : "FAILS: " + fails);
        }

        /// <summary>Čeká a drží hráče na plném HP (boss Lv 75 by testovací postavu jinak zabil).</summary>
        IEnumerator Heal(float sec)
        {
            float end = Time.time + sec;
            while (Time.time < end) { if (!player.IsDead) player.ch.hp = player.ch.stats.maxHP; yield return null; }
        }

        Portal FindPortal(Vector3 at)
        {
            Portal best = null; float bd = 6f;
            foreach (var p in Portal.All) { if (p == null) continue; float dd = Vector3.Distance(new Vector3(p.transform.position.x, 0, p.transform.position.z), new Vector3(at.x, 0, at.z)); if (dd < bd) { bd = dd; best = p; } }
            return best;
        }

        int CountTemp(string id)
        {
            int n = 0;
            foreach (var m in world.monsters.Values) if (m != null && !m.dead && m.def.id == id && m.group != null && m.group.temporary) n++;
            return n;
        }
    }
}
