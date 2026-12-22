using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace M2
{
    /// <summary>v0.28.0: -featuretest -v028test [-part saves|legend|hard] a hlasování s těžkou verzí ve dvou: -mploottest host|client složka.</summary>
    public partial class GameBootstrap
    {
        IEnumerator V028Test(string dir, System.Text.StringBuilder log)
        {
            var args = System.Environment.GetCommandLineArgs();
            int pi = System.Array.IndexOf(args, "-part");
            string part = pi >= 0 && pi + 1 < args.Length ? args[pi + 1] : "all";
            void Check(bool ok, string what) => log.AppendLine((ok ? "ok   " : "FAIL ") + what);
            if (part == "all" || part == "saves") yield return V028Saves(dir, log, Check);
            if (part == "all" || part == "legend") yield return V028Legend(dir, log, Check);
            if (part == "all" || part == "hard") yield return V028Hard(dir, log, Check);
            log.AppendLine("v028 test done");
        }

        IEnumerator V028Saves(string dir, System.Text.StringBuilder log, System.Action<bool, string> Check)
        {
            Check(SaveSystem.TestMode, "test má vlastní složku savů");
            if (!SaveSystem.TestMode) yield break;
            string sd = SaveSystem.Dir, sav = Path.Combine(sd, "slot0.sav");
            log.AppendLine("dir " + sd);
            var a = PlayerData.CreateNew("Testér", 0); a.level = 12; a.yang = 5000;
            a.inventory.Add(new InvEntry { slot = 0, item = new ItemInstance("sword", 1, 3) });
            SaveSystem.Create(0, a); SaveSystem.Flush();
            var b = SaveSystem.Load(0);
            Check(b != null && b.level == 12 && b.yang == 5000 && b.name == "Testér" && b.inventory.Exists(e => e.item.id == "sword" && e.item.plus == 3), "uložení a načtení");
            string raw = System.Text.Encoding.UTF8.GetString(File.ReadAllBytes(sav));
            Check(!raw.Contains("level") && !raw.Contains("yang"), "soubor není čitelný");
            // rychlost: hlavní vlákno
            var sw = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < 20; i++) SaveSystem.Save(0, a);
            double ms = sw.Elapsed.TotalMilliseconds / 20;
            SaveSystem.Flush();
            log.AppendLine("save on main thread " + ms.ToString("0.00") + " ms, total incl. disk " + sw.ElapsedMilliseconds + " ms");
            Check(ms < 5, "uložení nezdrží hru");
            // tři zálohy
            for (int lv = 13; lv <= 17; lv++) { SaveSystem.TestNewSession(); a.level = lv; SaveSystem.Save(0, a); SaveSystem.Flush(); }
            Check(File.Exists(Path.Combine(sd, "slot0.zaloha1")) && File.Exists(Path.Combine(sd, "slot0.zaloha3")) && !File.Exists(Path.Combine(sd, "slot0.zaloha4")), "tři zálohy");
            // úprava jediného bajtu
            var bytes = File.ReadAllBytes(sav); bytes[bytes.Length / 2] ^= 1; File.WriteAllBytes(sav, bytes);
            var c = SaveSystem.Load(0);
            Check(c != null && c.level == 16 && SaveSystem.Recovered.Contains(0), "upravený soubor → poslední záloha (Lv " + (c != null ? c.level : -1) + ")");
            // soubor z jiného slotu
            SaveSystem.Save(0, a); SaveSystem.Flush();
            File.Copy(sav, Path.Combine(sd, "slot1.sav"), true);
            Check(SaveSystem.Load(1) == null && SaveSystem.Broken.Contains(1), "kopie do jiného slotu neplatí");
            File.Delete(Path.Combine(sd, "slot1.sav"));
            // převod starého .json jen jednou
            var old = PlayerData.CreateNew("Starý", 1); old.level = 33;
            File.WriteAllText(Path.Combine(sd, "slot2.json"), JsonUtility.ToJson(old));
            SaveSystem.TestReconvert(true);
            var o = SaveSystem.Load(2);
            Check(o != null && o.level == 33 && !File.Exists(Path.Combine(sd, "slot2.json")) && File.Exists(Path.Combine(sd, "pred_0.28.0", "slot2.json")), "starý save převeden, originál odložen");
            old.level = 99;
            File.WriteAllText(Path.Combine(sd, "slot3.json"), JsonUtility.ToJson(old));
            File.WriteAllText(Path.Combine(sd, "slot2.json"), JsonUtility.ToJson(old));
            SaveSystem.TestReconvert(false);
            Check(SaveSystem.Load(3) == null && SaveSystem.Load(2).level == 33, "podstrčený .json se ignoruje");
            // smazání a obnova
            SaveSystem.Delete(2);
            Check(SaveSystem.Load(2) == null && SaveSystem.Deleted(2) != null, "smazaná postava je pryč a odložená");
            Check(SaveSystem.RestoreDeleted(2) && SaveSystem.Load(2).level == 33 && !SaveSystem.RestoreDeleted(2), "obnova smazané postavy");
            // nesmyslné hodnoty
            old.level = 5000; old.inventory.Add(new InvEntry { slot = 0, item = new ItemInstance("sword", 1, 200) });
            SaveSystem.Save(2, old); SaveSystem.Flush();
            var s = SaveSystem.Load(2);
            Check(s.level <= DB.MaxLevel && s.inventory[s.inventory.Count - 1].item.plus <= DB.MaxPlus, "nesmyslné hodnoty se srovnají");

            // ---- režim fotek
            yield return new WaitForSeconds(0.5f);
            PhotoMode.Toggle();
            yield return new WaitForSeconds(3.3f);
            yield return Shot(dir, "photo_mode", 0.1f);
            Check(PhotoMode.Active && !Cursor.visible, "režim fotek schoval kurzor");
            PhotoMode.Shoot();
            yield return new WaitForSeconds(1.5f);
            Check(PhotoMode.LastFile != null && File.Exists(PhotoMode.LastFile) && new FileInfo(PhotoMode.LastFile).Length > 50000, "snímek uložen: " + PhotoMode.LastFile);
            if (PhotoMode.LastFile != null && File.Exists(PhotoMode.LastFile)) { File.Copy(PhotoMode.LastFile, Path.Combine(dir, "photo_file.png"), true); File.Delete(PhotoMode.LastFile); }
            PhotoMode.Exit();
            Check(!PhotoMode.Active && Cursor.visible, "konec režimu fotek");
        }

        IEnumerator V028Legend(string dir, System.Text.StringBuilder log, System.Action<bool, string> Check)
        {
            var ch = player.ch; var d = ch.data;
            string why;
            player.enabled = true;
            d.inventory.Clear();
            // vyloučení z dropů a odměn
            bool leak = false;
            foreach (var m in DB.Mobs.Values) foreach (var dr in m.drops) if (Legend.Is(dr.itemId)) leak = true;
            Check(!leak, "legendární zbraň nepadá z monster");
            for (int j = 0; j < DB.JobCount; j++) Check(!Legend.Is(DB.ForJob("seal_sword", j)) && !Legend.Is(CoinShop.BestWeapon(new PlayerData { job = j, level = 99 })), "není v odměnách ani v obchodě za mince, povolání " + j);
            foreach (var k in new[] { "sword", "blade", "dagger", "bow", "fan" })
                for (int t = 1; t <= 3; t++)
                {
                    string id = "legend_" + k + "_" + t;
                    if (DB.Item(id) == null || Resources.Load<GameObject>("Models/Weapons/" + id) == null || Resources.Load<Texture2D>("Icons/Weapons/" + id) == null) Check(false, "chybí model nebo ikona " + id);
                }
            d.level = 39; d.job = 0;
            Check(!Legend.Accept(player), "pod Lv 40 úkol nejde");
            var npc = world.npcs.Find(x => x.kind == NpcKind.Blacksmith);
            player.TeleportTo(npc.transform.position + npc.transform.forward * 2.2f, npc.transform.eulerAngles.y + 180f);
            for (int tier = 1; tier <= 3; tier++)
            {
                var st = Legend.Steps[tier - 1];
                d.level = st.level; ch.Recompute();
                Check(Legend.Accept(player), "přijetí úkolu " + tier);
                Check(!Legend.Forge(player, out why), "bez splnění neukuje: " + why);
                var weak = DB.Mob("boss_wolf_king"); player.OnKillReward(weak);
                Check(d.legendBoss == 0, "slabý boss se nepočítá");
                string boss = "boss_orc_warlord", metin = "metin_war";
                if (DB.Mob(metin).level < st.minMob) metin = "metin_ruin";
                for (int i = 0; i < st.bosses; i++) player.OnKillReward(DB.Mob(boss));
                for (int i = 0; i < st.metins; i++) player.OnKillReward(DB.Mob(metin));
                if (st.hard > 0) { Check(!Legend.KillsDone(d), "chybí těžká truhla"); Legend.OnHardChest(player); }
                Check(Legend.KillsDone(d), "počítadla splněna " + d.legendBoss + "/" + d.legendMetin);
                d.level = st.level; d.yang = st.yang; d.inventory.RemoveAll(e => !Legend.Bound(e.item)); ch.Recompute();
                Check(!Legend.Forge(player, out why), "bez materiálu neukuje: " + why);
                ch.inv.Add(new ItemInstance("mat_black_ore", st.ore)); ch.inv.Add(new ItemInstance(st.extra, st.extraN));
                if (tier == 2) { GameUI.I.TestOpenLegend(npc); yield return Shot(dir, "legend_dialog", 0.6f); }
                bool ok = Legend.Forge(player, out why);
                var it = Legend.Find(d);
                Check(ok && it != null && it.id == "legend_sword_" + tier && d.yang == 0 && ch.inv.Count("mat_black_ore") == 0, "ukování stupně " + tier + " " + why);
                if (it == null) yield break;
                if (tier == 1)
                {
                    it.plus = 6; it.bonuses.Add(new ItemBonus(BonusType.MaxHP, 500)); it.gems.Add(DB.GemId(DB.GemKinds[0].key, 1));
                    ch.Use(d.inventory.Find(e => e.item == it), out _);
                    Check(d.equipment[0] == it, "nasazení");
                }
                else Check(it.plus == 6 && it.bonuses.Count == 1 && it.gems.Count == 1 && d.equipment[0] == it, "+6, bonus i drahokam zůstaly");
                yield return new WaitForSeconds(0.3f);
                GameUI.I.CloseAllForTest();
                camRig.yaw = player.transform.eulerAngles.y + 150f;
                yield return Shot(dir, "legend_sword_" + tier, 0.9f);
            }
            // vylepšení ji nezničí
            var w = d.equipment[0];
            int fails = 0;
            for (int i = 0; i < 200 && fails < 5; i++)
            {
                w.plus = 8; d.yang = 10000000; if (ch.inv.Count("mat_black_ore") < 20) ch.inv.Add(new ItemInstance("mat_black_ore", 20));
                if (ch.Refine(w, false) != RefineResult.Success) { fails++; if (d.equipment[0] != w || w.plus != 7) { Check(false, "neúspěch zbraň poškodil"); break; } }
            }
            Check(fails == 5 && d.equipment[0] == w, "neúspěch ubere jen 1 stupeň");
            // vázanost
            ch.Unequip(EquipSlot.Weapon);
            var en = d.inventory.Find(e => e.item == w);
            player.DropItem(en);
            Check(d.inventory.Contains(en) && !GameUI.IsJunk(new ItemInstance("legend_sword_1"), new PlayerData { job = 1, level = 99 }), "nejde vyhodit ani prodat jako odpad");
            ch.Use(en, out _);
            // efekt úderu
            int s0 = Legend.TestStrikes;
            var g = new MonsterGroup { center = player.transform.position + Vector3.forward * 3f, mobIds = new[] { "mine_digger" }, temporary = true };
            var mob = world.SpawnMonster("mine_digger", WorldMap.GroundAt(g.center), g); mob.frozen = true;
            player.transform.LookAt(mob.transform.position);
            for (int i = 0; i < 24; i++) { mob.hp = 999999; player.HitOne(mob, 1f, 0f, Color.white, 0); yield return new WaitForSeconds(0.12f); }
            Check(Legend.TestStrikes - s0 >= 2, "efekt úderu " + (Legend.TestStrikes - s0) + "× z 24 zásahů");
            for (int k = 0; k < 5; k++) { Legend.Strike(k, player.transform, mob.transform.position); yield return Shot(dir, "legend_fx" + k, 0.12f); yield return new WaitForSeconds(0.6f); }
            world.RemoveMonster(mob);
            // ostatní zbraně v ruce
            foreach (var (job, id) in new[] { (DB.JobShaman, "legend_fan_3"), (DB.JobNinja, "legend_dagger_3"), (DB.JobNinja, "legend_bow_3"), (DB.JobSura, "legend_blade_3") })
            {
                d.job = job; d.equipment = new ItemInstance[d.equipment.Length]; d.equipment[0] = new ItemInstance(id, 1, 0); ch.Recompute(); ch.Changed(); player.RefreshLook();
                yield return Shot(dir, id, 0.9f);
                Check(player.rig.weaponHolder != null, "model v ruce " + id);
            }
            d.job = DB.JobNinja; d.equipment[0] = new ItemInstance("legend_dagger_2", 1, 5); d.legendTier = 2; d.yang = Legend.SwapCost;
            Check(Legend.Swap(player, out why) && d.equipment[0].id == "legend_bow_2" && d.equipment[0].plus == 5, "ninja: dýky → luk " + why);
        }

        IEnumerator V028Hard(string dir, System.Text.StringBuilder log, System.Action<bool, string> Check)
        {
            var ch = player.ch; var d = ch.data;
            string why;
            d.level = 70; d.nevrethUnlocked = d.templeUnlocked = true; ch.Recompute(); ch.hp = ch.stats.maxHP;
            var home = player.transform.position;
            Check(!HardMode.Unlocked(player, Dungeon.MapIndex, out why), "zamčeno před dokončením: " + why);
            d.stNevreth = d.stMine = d.stTemple = 1;
            var guard = world.npcs.Find(n => n.kind == NpcKind.DungeonGuard);
            if (guard == null) { world.EnsureMap(1); guard = world.npcs.Find(n => n.kind == NpcKind.DungeonGuard); }
            player.TeleportTo(guard.transform.position + Vector3.forward * 1.5f, 180f);
            yield return new WaitForSeconds(0.3f);
            GameUI.I.OpenNpc(guard);
            yield return Shot(dir, "hard_dialog", 0.6f);
            GameUI.I.CloseAllForTest();

            // ---- Nevreth
            Check(DungeonGate.TryEnter(player, Dungeon.MapIndex, out why, true) && Dungeon.In(player.transform.position) && HardMode.On(Dungeon.MapIndex), "vstup do těžkého Nevrethu " + why);
            yield return new WaitForSeconds(1f);
            Monster boss = null, minion = null;
            foreach (var m in world.monsters.Values) if (m != null && m.Map.index == Dungeon.MapIndex) { if (m.def.id == Dungeon.BossId) boss = m; else if (minion == null) minion = m; m.frozen = true; }
            Check(boss != null && boss.hp == boss.MaxHp && boss.MaxHp > boss.def.hp * 1.5f && Mathf.Approximately(boss.HP01, 1f), "boss má víc HP " + (boss != null ? boss.hp + "/" + boss.def.hp : ""));
            Check(!HardMode.HostTry(Dungeon.MapIndex, false, out why), "za běhu se obtížnost nemění: " + why);
            int hz0 = Temple.HazardCount;
            player.TeleportTo(minion.transform.position + new Vector3(1f, 0, 0), 0f); ch.hp = ch.stats.maxHP;
            int traps = LocalPlayer.TrapHits;
            var spot = minion.transform.position;
            minion.ApplyDamage(999999, player, 0f);
            yield return new WaitForSeconds(1.3f);
            Check(Temple.HazardCount > hz0, "po mrtvém zůstane zóna");
            yield return Shot(dir, "hard_soul", 0.2f);
            yield return new WaitForSeconds(1.5f);
            Check(LocalPlayer.TrapHits > traps, "výbuch duše zraní i mimo chrám");
            player.TeleportTo(boss.transform.position + new Vector3(0, 0, -3f), 0f);
            boss.ApplyDamage(Mathf.RoundToInt(boss.MaxHp * 0.4f), player, 0f);
            Check(HardMode.Shielded, "Morvak přivolal strážce");
            int h1 = boss.hp; boss.ApplyDamage(1000, player, 0f);
            Check(h1 - boss.hp == 100, "štít strážců: " + (h1 - boss.hp) + " z 1000");
            yield return Shot(dir, "hard_morvak", 0.5f);
            foreach (var m in new List<Monster>(world.monsters.Values)) if (m != null && m.group != null && m.group.temporary && m.Map.index == Dungeon.MapIndex) m.ApplyDamage(9999999, player, 0f);
            h1 = boss.hp; boss.ApplyDamage(1000, player, 0f);
            Check(h1 - boss.hp == 1000, "bez strážců plné poškození");
            ch.hp = ch.stats.maxHP;
            boss.ApplyDamage(9999999, player, 0f); if (!boss.dead) { HardMode.TestDropGuards(); boss.ApplyDamage(9999999, player, 0f); }
            yield return new WaitForSeconds(0.6f);
            int coins = ch.inv.Count(CoinShop.CoinId); int hard0 = d.stHard; d.inventory.Clear(); coins = 0;
            Check(DungeonChest.Current != null && DungeonChest.Current.hard, "těžká truhla");
            if (DungeonChest.Current != null)
            {
                player.TeleportTo(DungeonChest.Current.transform.position + new Vector3(0, 0, 2f), 180f);
                yield return Shot(dir, "hard_chest", 0.6f);
                DungeonChest.Current.Open(player);
                Check(d.stHard == hard0 + 1 && ch.inv.Count(CoinShop.CoinId) == HardMode.Coins(CoinShop.NevrethCoins), "mince ×2, počítadlo");
                Check(d.inventory.Exists(e => e.item.Def.IsEquip && e.item.bonuses.Count >= 3 && e.item.plus >= 3), "výbava se 3 bonusy a +3 až +5");
            }
            ch.hp = ch.stats.maxHP;
            player.TeleportTo(home, 0f);
            yield return new WaitForSeconds(0.5f);
            HardMode.TestEndReserve();
            yield return new WaitForSeconds(6f);
            Check(!HardMode.On(Dungeon.MapIndex), "po odchodu zase normální verze");
            foreach (var m in world.monsters.Values) if (m != null && m.def.id == Dungeon.BossId) Check(m.hp == m.def.hp, "boss má normální HP");

            // ---- doly
            var yaws = new[] { 0f, 90f, 180f, 270f };
            Check(DungeonGate.TryEnter(player, Mine.MapIndex, out why, true) && Mine.In(player.transform.position), "vstup do těžkých dolů " + why);
            yield return new WaitForSeconds(1f);
            foreach (var m in world.monsters.Values) if (m != null && Mine.In(m.transform.position)) m.frozen = true;
            Check(Mine.State == Mine.RunState.Running && Mathf.Approximately(Mine.Limit, 720f) && Mine.TierFor(400f) == 1, "limit 12 minut");
            foreach (float yw in yaws) { camRig.yaw = yw; yield return Shot(dir, "mine_yaw" + yw, 0.3f); log.AppendLine("  cam " + camRig.transform.position + " player " + player.transform.position); }
            camRig.yaw = 0f; { var fw = player.transform.position; player.TeleportTo(fw + Vector3.forward * 12f, 0f); yield return Shot(dir, "mine_12m", 0.4f); player.TeleportTo(fw, 0f); }
            bool rock = false; float t0 = Time.time; traps = LocalPlayer.TrapHits;
            while (Time.time - t0 < 12f) { if (!rock && Temple.HazardCount > 0) { rock = true; yield return Shot(dir, "hard_rock", 0.7f); } if (LocalPlayer.TrapHits > traps) break; ch.hp = ch.stats.maxHP; yield return null; }
            Check(rock && LocalPlayer.TrapHits > traps, "strop padá na hráče");
            Monster hr = null;
            foreach (var m in world.monsters.Values) if (m != null && m.def.id == Mine.BossId) hr = m;
            if (hr != null)
            {
                hz0 = Temple.HazardCount;
                hr.ApplyDamage(Mathf.RoundToInt(hr.MaxHp * 0.6f), player, 0f);
                Check(hr.speedMul > 1.2f && Temple.HazardCount > hz0, "Hrudar zavalí sluj");
            }
            else log.AppendLine("  Hrudar se objeví až po dozorcích");
            player.TeleportTo(home, 0f); ch.hp = ch.stats.maxHP;
            HardMode.TestEndReserve();
            t0 = Time.time; while (HardMode.On(Mine.MapIndex) && Time.time - t0 < 30f) yield return null;
            Check(!HardMode.On(Mine.MapIndex), "doly zase normální");

            // ---- chrám
            GameUI.I.AskTemple(player.transform.position);
            yield return Shot(dir, "hard_temple_ask", 0.4f);
            Check(GameUI.I.TempleAsking, "otázka na obtížnost chrámu");
            HardMode.Request(player, Temple.MapIndex, true, () => Temple.Enter(player));
            yield return new WaitForSeconds(1f);
            Check(HardMode.On(Temple.MapIndex) && WorldMap.At(player.transform.position).index == Temple.MapIndex, "vstup do těžkého chrámu");
            Monster kh = null;
            foreach (var m in world.monsters.Values) if (m != null && m.def.id == Temple.BossId) kh = m;
            Check(kh != null && kh.hp > kh.def.hp, "Kharzul má víc HP");
            Check(HardMode.HostTry(Temple.MapIndex, true, out _), "druhý hráč se může přidat");
            if (kh != null)
            {
                // v 2. fázi dva ohnivé kruhy naráz a láva
                player.TeleportTo(Temple.W(Temple.BossLocal) + new Vector3(0, 0, -14f), 0f);
                camRig.yaw = 0f; camRig.pitch = 40f; camRig.distance = 18f;
                yield return new WaitForSeconds(0.5f);
                kh.SetTarget(player, false);
                kh.hp = Mathf.RoundToInt(kh.MaxHp * 0.5f);
                int fires = 0, lava = 0; bool shot = false;
                for (float t = 0; t < 12f; t += Time.deltaTime)
                {
                    ch.hp = ch.stats.maxHP;
                    fires = Mathf.Max(fires, Temple.CountHazards(Temple.HazardKind.Fire)); lava = Mathf.Max(lava, Temple.CountHazards(Temple.HazardKind.Lava));
                    if (!shot && fires >= 2) { shot = true; yield return Shot(dir, "hard_kharzul", 1.6f); }
                    yield return null;
                }
                Check(fires >= 2, "Kharzul: dva ohnivé kruhy naráz (" + fires + ")");
                Check(lava >= 1, "Kharzul: láva už ve 2. fázi (" + lava + ")");
            }
            player.TeleportTo(home, 0f);
        }

        // ------------------------------------------------------------------ MP: hlasování o kořisti a těžká verze
        IEnumerator MpLootTest(string role, string dir)
        {
            Directory.CreateDirectory(dir);
            var log = new System.Text.StringBuilder();
            void Check(bool ok, string what) => log.AppendLine((ok ? "ok   " : "FAIL ") + role + ": " + what);
            bool host = role == "host";
            var data = PlayerData.CreateNew(host ? "Hostitel" : "Klient", host ? DB.JobWarrior : DB.JobShaman);
            data.playTimeSeconds = 100; data.level = 60; data.stMine = 1; data.nevrethUnlocked = true;
            data.equipment[0] = new ItemInstance(host ? "legend_sword_3" : "legend_fan_2", 1, 5);
            const int port = 7793;
            if (host)
            {
                StartGame(-1, data, GameMode.Host, null, port);
                RemotePlayer rp = null; float t = 0;
                while (rp == null && t < 40f) { t += Time.deltaTime; foreach (var a in world.avatars) if (a is RemotePlayer r) rp = r; yield return null; }
                Check(rp != null, "klient připojen");
                if (rp != null)
                {
                    yield return new WaitForSeconds(2f);
                    player.TeleportTo(rp.Pos + new Vector3(2f, 0, 0), 0f);
                    Social.InviteParty(rp);
                    t = 0; while (t < 10f && !Social.InParty) { t += Time.deltaTime; yield return null; }
                    Check(Social.InParty && rp.job == DB.JobShaman, "parta, povolání klienta " + rp.job);
                    var who = new List<int> { player.playerId, rp.playerId };
                    var at = player.transform.position;
                    ItemInstance It(string id, int bonuses) { var it = new ItemInstance(id, 1, 2); it.RollBonuses(Character.Rng, bonuses); return it; }
                    Check(!LootRoll.HostStart(new ItemInstance("red_potion_m"), who, at) && !LootRoll.HostStart(It("seal_sword", 2), new List<int> { 1 }, at), "levné věci a hráč bez party bez hlasování");
                    IEnumerator Round(ItemInstance it, int choice, string what)
                    {
                        Check(LootRoll.HostStart(it, who, at), "nabídka: " + what);
                        yield return new WaitForSeconds(1.2f);
                        if (choice >= 0 && LootRoll.Offers.Count > 0) LootRoll.Answer(LootRoll.Offers[0], choice);
                        float q = 0; while (q < 34f && LootRoll.TestRolls > 0) { q += Time.deltaTime; yield return null; }
                        yield return new WaitForSeconds(0.8f);
                    }
                    // 1) klient chce svůj vějíř, host jen na prodej → klient
                    StartCoroutine(DelayShot(dir, "loot_host", 0.8f));
                    yield return Round(It("rune_fan", 2), LootRoll.Greed, "vějíř");
                    Check(player.ch.inv.Count("rune_fan") == 0, "Chci má přednost před Na prodej");
                    // 2) klient (šaman) zkusí Chci na meč → počítá se jako Na prodej; host Chci → host
                    yield return Round(It("seal_sword", 2), LootRoll.Need, "meč");
                    Check(player.ch.inv.Count("seal_sword") == 1, "meč dostal válečník");
                    // 3) oba Nechci → na zem
                    yield return Round(new ItemInstance("master_book"), LootRoll.Pass, "kniha");
                    bool ground = false; foreach (var g in world.drops.Values) if (g != null && g.item != null && g.item.id == "master_book") ground = g.ownerId == 0;
                    Check(ground, "nikdo nechce → volně na zemi");
                    // 4) klient má plný inventář a vyhraje → na zem jako jeho
                    yield return Round(It("seal_bell", 2), LootRoll.Pass, "zvonek pro plný inventář");
                    yield return new WaitForSeconds(1f);
                    bool his = false; foreach (var g in world.drops.Values) if (g != null && g.item != null && g.item.id == "seal_bell") his = g.ownerId == rp.playerId;
                    Check(his, "plný inventář → na zemi patří výherci");
                    // těžká verze od klienta
                    t = 0; while (t < 15f && !HardMode.On(Mine.MapIndex)) { t += Time.deltaTime; yield return null; }
                    Check(HardMode.On(Mine.MapIndex), "klient zapnul těžké doly");
                    Check(!HardMode.HostTry(Mine.MapIndex, false, out string why), "normální vstup odmítnut: " + why);
                    yield return new WaitForSeconds(9f);
                }
            }
            else
            {
                yield return new WaitForSeconds(4f);
                StartGame(-1, data, GameMode.Client, "127.0.0.1", port);
                yield return new WaitForSeconds(3f);
                Check(player != null && Net.I.role == NetRole.Client, "připojeno " + Net.I.status);
                if (player != null)
                {
                    float t = 0; while (t < 20f && Social.pending == null) { t += Time.deltaTime; yield return null; }
                    Social.Answer(true);
                    IEnumerator Vote(System.Func<LootRoll.Offer, int> f, string id)
                    {
                        float q = 0; while (q < 30f && LootRoll.Offers.Count == 0) { q += Time.deltaTime; yield return null; }
                        if (LootRoll.Offers.Count == 0) { Check(false, "nabídka nedorazila: " + id); yield break; }
                        var o = LootRoll.Offers[0];
                        if (id == "seal_sword") { Check(!o.canNeed, "šaman nemůže chtít meč"); yield return Shot(dir, "loot_client", 0.3f); }
                        Check(o.it.id == id, "nabídka " + o.it.id);
                        LootRoll.Answer(o, f(o));
                    }
                    yield return Vote(_ => LootRoll.Need, "rune_fan");
                    InvEntry got = null;   // výsledek přijde, až odpoví i hostitel – čekat na něj, ne pevný čas
                    t = 0; while (t < 25f && got == null) { t += Time.deltaTime; got = player.ch.data.inventory.Find(e => e.item.id == "rune_fan"); yield return null; }
                    Check(got != null && got.item.bonuses.Count == 2 && got.item.plus == 2, "výhra v inventáři i s bonusy");
                    yield return Vote(_ => LootRoll.Need, "seal_sword");
                    yield return Vote(_ => LootRoll.Pass, "master_book");
                    yield return new WaitForSeconds(0.5f);
                    while (player.ch.inv.Add(new ItemInstance("sword"))) { }
                    while (player.ch.inv.Add(new ItemInstance("dagger"))) { }
                    yield return Vote(_ => LootRoll.Need, "seal_bell");
                    yield return new WaitForSeconds(1.5f);
                    Check(player.ch.inv.Count("seal_bell") == 0, "plný inventář nic nepřidal");
                    yield return Shot(dir, "loot_chat", 0.2f);
                    // těžké doly
                    Check(DungeonGate.TryEnter(player, Mine.MapIndex, out string why, true), "žádost o těžké doly " + why);
                    t = 0; while (t < 5f && !Mine.In(player.transform.position)) { t += Time.deltaTime; yield return null; }
                    Check(Mine.In(player.transform.position) && HardMode.On(Mine.MapIndex), "vpuštěn za " + t.ToString("0.0") + " s");
                    int tr = LocalPlayer.TrapHits; bool seen = false;
                    t = 0; while (t < 9f) { t += Time.deltaTime; seen |= Temple.HazardCount > 0; player.ch.hp = player.ch.stats.maxHP; yield return null; }
                    Check(seen && LocalPlayer.TrapHits > tr, "klienta zraní padající kámen (" + (LocalPlayer.TrapHits - tr) + "×)");
                    yield return Shot(dir, "hard_client", 0.1f);
                }
            }
            File.WriteAllText(Path.Combine(dir, "log_" + role + ".txt"), log.ToString());
            Application.Quit();
        }

        IEnumerator DelayShot(string dir, string name, float t) { yield return new WaitForSeconds(t); yield return Shot(dir, name, 0f); }
    }
}
