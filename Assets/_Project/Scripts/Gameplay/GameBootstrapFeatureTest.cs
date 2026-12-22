using System.Collections;
using System.IO;
using UnityEngine;

namespace M2
{
    /// <summary>Rychlý test nových věcí aktuální verze: -featuretest &lt;složka&gt;.</summary>
    public partial class GameBootstrap
    {
        static readonly System.Reflection.FieldInfo MoveDestField = typeof(LocalPlayer).GetField("moveDest", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

        IEnumerator Shot(string dir, string name, float wait = 1.2f)
        {
            yield return new WaitForSeconds(wait);
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, name + ".png"));
            yield return new WaitForSeconds(0.3f);
        }


        /// <summary>Umělá událost myši (poloha v jednotkách UI).</summary>
        (EventType, Vector2) Ev(EventType t, Vector2 p) => (t, p);

        /// <summary>Střed políčka mřížky inventáře (jednotky UI) – stránka I.</summary>
        Vector2 Cell(int cell)
        {
            var r = gameUI.TestInvRect;
            float gx = r.x + 15, gy = r.y + GameUI.TestEquipAreaH + 26;
            return gameUI.InvToUI(new Vector2(gx + (cell % Inventory.Cols) * 32 + 16, gy + (cell / Inventory.Cols) * 32 + 16));
        }

        IEnumerator Events(params (EventType, Vector2)[] evs)
        {
            foreach (var e in evs) gameUI.testEvents.Enqueue(e);
            while (gameUI.testEvents.Count > 0) yield return null;
            yield return null;
        }

        int SlotOf(string id) { foreach (var e in player.ch.data.inventory) if (e.item.id == id) return e.slot; return -1; }

        /// <summary>Test verze 0.9.0: inventář (ikony zbrojí, popisky, bonusy, přetahování), kovář, mapa, Alt, obrysy, pózy a luk, kolize.</summary>
        Vector3 map0Center() => WorldMap.All[0].townSpawn;
        static bool HouseLike(Collider c) { for (var t = c.transform; t != null; t = t.parent) if (t.name.StartsWith("house_")) return true; return false; }

        IEnumerator FeatureTest(string dir)
        {
            Directory.CreateDirectory(dir);
            var log = new System.Text.StringBuilder();
            // nastavení v hlavním menu
            menu.TestMenuSettings(true);
            yield return Shot(dir, "f00_menu_settings", 1.5f);
            menu.TestMenuSettings(false);

            var data = PlayerData.CreateNew("Tester", 0);
            data.playTimeSeconds = 100;
            data.level = 22;
            data.equipment[0] = new ItemInstance("bamboo_sword", 1, 7);
            data.equipment[1] = new ItemInstance("iron_plate", 1, 5);
            data.equipment[4] = new ItemInstance("iron_shoes", 1, 2);
            data.equipment[5] = new ItemInstance("copper_bracelet", 1, 0);
            StartGame(-1, data, GameMode.Single, null, 0);
            yield return new WaitForSeconds(2.5f);
            var ch = player.ch;
            gameUI.OpenNpc(null);
            int promoArg = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-promo");
            if (promoArg >= 0)
            {
                yield return PromoShots(dir, System.Environment.GetCommandLineArgs()[promoArg + 1], log);
                File.WriteAllText(Path.Combine(dir, "log.txt"), log.ToString());
                Application.Quit();
                yield break;
            }
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-looktest") >= 0)
            {
                yield return LookTest(dir, log);
                File.WriteAllText(Path.Combine(dir, "log.txt"), log.ToString());
                Application.Quit();
                yield break;
            }
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-mobtest") >= 0)
            {
                yield return MobTest(dir, log);
                File.WriteAllText(Path.Combine(dir, "log.txt"), log.ToString());
                Application.Quit();
                yield break;
            }
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-shotstest") >= 0)
            {
                yield return ShotsTest(dir, log);
                File.WriteAllText(Path.Combine(dir, "log.txt"), log.ToString());
                Application.Quit();
                yield break;
            }
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-templetest") >= 0)
            {
                yield return TempleTest(dir, log);
                File.WriteAllText(Path.Combine(dir, "log.txt"), log.ToString());
                Application.Quit();
                yield break;
            }
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-animtest") >= 0)
            {
                yield return AnimTest(dir, log);
                File.WriteAllText(Path.Combine(dir, "log.txt"), log.ToString());
                Application.Quit();
                yield break;
            }
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-v0291test") >= 0)
            {
                yield return V0291Test(dir, log);
                File.WriteAllText(Path.Combine(dir, "log.txt"), log.ToString());
                Application.Quit();
                yield break;
            }
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-v029test") >= 0)
            {
                yield return V029Test(dir, log);
                File.WriteAllText(Path.Combine(dir, "log.txt"), log.ToString());
                Application.Quit();
                yield break;
            }
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-v028test") >= 0)
            {
                yield return V028Test(dir, log);
                File.WriteAllText(Path.Combine(dir, "log.txt"), log.ToString());
                Application.Quit();
                yield break;
            }
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-v0271test") >= 0)
            {
                yield return V0271Test(dir, log);
                File.WriteAllText(Path.Combine(dir, "log.txt"), log.ToString());
                Application.Quit();
                yield break;
            }
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-v027test") >= 0)
            {
                yield return V027Test(dir, log);
                File.WriteAllText(Path.Combine(dir, "log.txt"), log.ToString());
                Application.Quit();
                yield break;
            }
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-v026test") >= 0)
            {
                yield return V026Test(dir, log);
                File.WriteAllText(Path.Combine(dir, "log.txt"), log.ToString());
                Application.Quit();
                yield break;
            }
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-v0251test") >= 0)
            {
                yield return V0251Test(dir, log);
                File.WriteAllText(Path.Combine(dir, "log.txt"), log.ToString());
                Application.Quit();
                yield break;
            }
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-v025test") >= 0)
            {
                yield return V025Test(dir, log);
                File.WriteAllText(Path.Combine(dir, "log.txt"), log.ToString());
                Application.Quit();
                yield break;
            }
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-kalethquests") >= 0)
            {
                yield return KalethQuestTest(dir, log);
                File.WriteAllText(Path.Combine(dir, "log.txt"), log.ToString());
                Application.Quit();
                yield break;
            }
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-kalethtest") >= 0)
            {
                yield return KalethTest(dir, log);
                File.WriteAllText(Path.Combine(dir, "log.txt"), log.ToString());
                Application.Quit();
                yield break;
            }
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-valleytest") >= 0)
            {
                yield return ValleyTest(dir, log);
                File.WriteAllText(Path.Combine(dir, "log.txt"), log.ToString());
                Application.Quit();
                yield break;
            }

            // --- S5: zvuky prostředí – smyčky načtené, ve vesnici ruch, u kováře kovárna ---
            {
                yield return new WaitForSeconds(0.7f);
                var am = Ambience.I;
                bool loaded = am != null && am.Loaded(0) && am.Loaded(1) && am.Loaded(2) && am.Loaded(3) && am.Loaded(4);
                float vil = am != null ? am.Target(Ambience.Village) : 0f;
                Npc ambSmith = null; foreach (var n in World.I.npcs) if (n != null && n.kind == NpcKind.Blacksmith) { ambSmith = n; break; }
                var back = player.transform.position;
                float forge = 0f;
                if (ambSmith != null) { player.TeleportTo(ambSmith.transform.position + ambSmith.transform.forward * 3f, 0f); yield return new WaitForSeconds(0.7f); forge = am.Target(Ambience.Forge); player.TeleportTo(back, 0f); yield return null; }
                log.AppendLine("Ambience: loaded=" + loaded + " village=" + vil.ToString("0.00") + " forge=" + forge.ToString("0.00") + (loaded && vil > 0.3f && forge > 0.5f ? " OK" : " FAIL"));
            }

            // --- porovnání předmětů (otázka u první postavy) a připomínka úkolu od Stájníka ---
            gameUI.TestShowComparePrompt();
            yield return Shot(dir, "f01_compare_prompt", 0.8f);
            gameUI.AnswerCompare(true);
            log.AppendLine("Compare: on=" + SettingsUI.CompareItems + " asked=" + SettingsUI.CompareAsked + " prompt=" + gameUI.TestComparePrompt);

            // --- inventář: všechny zbroje (ikony z Blenderu), předmět s bonusy ---
            foreach (var id in new[] { "monk_plate", "battle_plate", "tiger_plate", "lion_plate", "dragon_plate" }) ch.inv.Add(new ItemInstance(id, 1, 3));
            var bonusSword = new ItemInstance("crescent_sword", 1, 4);
            bonusSword.bonuses.Add(new ItemBonus(BonusType.AttackValue, 12));
            bonusSword.bonuses.Add(new ItemBonus(BonusType.CritChance, 5));
            ch.inv.Add(bonusSword);
            var bonusHelm = new ItemInstance("iron_helmet", 1, 2);
            bonusHelm.bonuses.Add(new ItemBonus(BonusType.MaxHP, 300));
            ch.inv.Add(bonusHelm);
            ch.Changed();
            gameUI.TestOpen();
            yield return Shot(dir, "f02_inventory", 1f);
            // v0.17.0: okna se nepřekrývají navzájem ani s minimapou, úkoly, chatem a lištou
            {
                string rep = gameUI.TestLayout(out bool lok);
                log.AppendLine("UI rozložení (inventář ×" + gameUI.TestInvScale.ToString("0.00") + ", postava, dovednosti): " + rep + (lok ? " OK" : " FAIL"));
                gameUI.TestClose(); yield return null; yield return null;
                gameUI.TestOpenInvOnly(); gameUI.showQuestLog = true;
                yield return Shot(dir, "f02b_layout_quests", 0.5f);
                rep = gameUI.TestLayout(out lok);
                log.AppendLine("UI rozložení (inventář, úkoly): " + rep + (lok ? " OK" : " FAIL"));
                gameUI.showQuestLog = false; gameUI.TestClose(); yield return null;
                gameUI.TestOpen(); yield return null;
            }

            // --- přetahování štítu (Linux: dvojitá událost MouseDown) ---
            ch.inv.Add(new ItemInstance("lion_shield"));
            ch.Changed();
            yield return null;
            int s0 = SlotOf("lion_shield");
            int free = -1;
            for (int c = Inventory.PageSize - 1; c >= 0; c--) if (ch.inv.EntryAtCell(c) == null) { free = c; break; }
            log.AppendLine("Shield at slot " + s0 + ", free cell " + free);
            // a) klik, který přijde dvakrát (MouseDown, MouseDown, MouseUp) a pak klik do volného políčka
            yield return Events(Ev(EventType.MouseDown, Cell(s0)), Ev(EventType.MouseDown, Cell(s0)), Ev(EventType.MouseUp, Cell(s0)),
                                Ev(EventType.MouseDown, Cell(free)), Ev(EventType.MouseUp, Cell(free)));
            int s1 = SlotOf("lion_shield");
            log.AppendLine("  drag state after A=" + gameUI.TestDragState + " cellPos=" + Cell(s0) + " invRect=" + gameUI.TestInvRect + " scale=" + UIStyle.Scale);
            log.AppendLine("Drag A (duplicate MouseDown click-click): shield " + s0 + " -> " + s1 + (s1 == free ? " OK" : " FAIL"));
            // b) skutečné přetažení (MouseDown, MouseDrag, MouseUp jinde)
            int target = -1;
            for (int c = 0; c < Inventory.PageSize; c++) if (ch.inv.EntryAtCell(c) == null && c != free) { target = c; break; }
            yield return Events(Ev(EventType.MouseDown, Cell(s1)), Ev(EventType.MouseDrag, (Cell(s1) + Cell(target)) / 2f), Ev(EventType.MouseUp, Cell(target)));
            int s2 = SlotOf("lion_shield");
            log.AppendLine("Drag B (drag and drop): shield " + s1 + " -> " + s2 + (s2 == target ? " OK" : " FAIL"));
            // c) přetažení na slot štítu
            int lvl0 = ch.data.level; ch.data.level = 35;   // Lví štít je od Lv 30
            var ir = gameUI.TestInvRect; var es = GameUI.TestEquipSlot(3);
            Vector2 shieldSlot = gameUI.InvToUI(new Vector2(ir.x + es.center.x, ir.y + es.center.y));
            yield return Events(Ev(EventType.MouseDown, Cell(s2)), Ev(EventType.MouseDrag, Cell(s2) + new Vector2(0, -40)), Ev(EventType.MouseUp, shieldSlot));
            log.AppendLine("Drag C (to shield slot): equipped=" + (ch.data.equipment[3] != null ? ch.data.equipment[3].id : "none") + (ch.data.equipment[3] != null && ch.data.equipment[3].id == "lion_shield" ? " OK" : " FAIL"));
            ch.data.level = lvl0;
            // d) nově padlý předmět: sebrat ze země a hned přesunout
            ch.inv.Add(new ItemInstance("round_shield"));
            ch.Changed(); yield return null;
            int d0 = SlotOf("round_shield");
            int dTarget = -1;
            for (int c = Inventory.PageSize - 1; c >= 0; c--) if (ch.inv.EntryAtCell(c) == null) { dTarget = c; break; }
            yield return Events(Ev(EventType.MouseDown, Cell(d0)), Ev(EventType.MouseUp, Cell(d0)), Ev(EventType.MouseDown, Cell(dTarget)), Ev(EventType.MouseDown, Cell(dTarget)), Ev(EventType.MouseUp, Cell(dTarget)));
            int d1 = SlotOf("round_shield");
            log.AppendLine("Drag D (new item, duplicate MouseDown on drop): " + d0 + " -> " + d1 + (d1 == dTarget ? " OK" : " FAIL"));
            // v0.12.4: slot rychlé lišty přetažený mimo lištu se vyprázdní; přetažení na jiný slot je prohodí
            {
                var hb = ch.data.hotbar;
                hb[5] = new HotbarEntry { kind = 2, itemId = "round_shield" }; hb[6] = null;
                yield return null;
                Vector2 h5 = gameUI.TestHotbarRect(5).center, h6 = gameUI.TestHotbarRect(6).center, mid = gameUI.TestScreenUI / 2f;
                gameUI.TestCancelDrag(); yield return null;
                yield return Events(Ev(EventType.MouseDown, h5), Ev(EventType.MouseDrag, (h5 + h6) / 2f), Ev(EventType.MouseUp, h6));
                bool swapped = hb[5] == null && hb[6] != null;
                log.AppendLine("Hotbar swap: " + (swapped ? "OK" : "FAIL"));
                if (hb[6] == null) hb[6] = new HotbarEntry { kind = 2, itemId = "round_shield" };
                yield return null;
                yield return Events(Ev(EventType.MouseDown, h6), Ev(EventType.MouseDrag, (h6 + mid) / 2f), Ev(EventType.MouseUp, mid));
                log.AppendLine("Hotbar drag-out clears slot: " + (hb[6] == null && gameUI.TestDragState == 0 ? "OK" : "FAIL (slot " + (hb[6] != null ? "kept" : "empty") + ", drag=" + gameUI.TestDragState + ")"));
            }
            // v0.12.4: Enter na prázdný chat ho zavře (a stejný stisk ho z Input Systemu znovu neotevře)
            {
                gameUI.TestOpenChat();
                yield return new WaitForSecondsRealtime(0.4f);
                bool opened = gameUI.ChatFocused;
                gameUI.testKey = KeyCode.Return;
                gameUI.testEvents.Enqueue((EventType.KeyDown, Vector2.zero));
                while (gameUI.testEvents.Count > 0) yield return null;
                bool closed = !gameUI.ChatFocused;
                var kb = UnityEngine.InputSystem.Keyboard.current;
                if (kb != null)
                {
                    UnityEngine.InputSystem.InputSystem.QueueStateEvent(kb, new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.Enter));
                    yield return null; yield return null;
                    UnityEngine.InputSystem.InputSystem.QueueStateEvent(kb, new UnityEngine.InputSystem.LowLevel.KeyboardState());
                }
                for (int i = 0; i < 10; i++) yield return null;
                bool stays = !gameUI.ChatFocused;
                log.AppendLine("Chat Enter on empty: opened=" + opened + " closed=" + closed + " staysClosed=" + stays + " keyboard=" + (kb != null) + (opened && closed && stays ? " OK" : " FAIL"));
                // v0.18.0 (U5): úvodní tip místo velké nápovědy – stará postava ne, nová ano
                gameUI.TestClose();
                var pt = ch.data.playTimeSeconds; var oldTips = ch.data.tips;
                ch.data.playTimeSeconds = 5000; ch.data.tips = null; gameUI.TestTipReset();
                gameUI.TestTipCheck();
                bool oldNo = gameUI.TestTipId != "start" && !gameUI.TestHelpShown;
                ch.data.playTimeSeconds = 0; ch.data.tips = new System.Collections.Generic.List<string>();
                bool tipsOn = SettingsUI.Tips; SettingsUI.Tips = true; gameUI.TestTipReset();
                gameUI.TestTipCheck();
                bool newYes = gameUI.TestTipId == "start" && !gameUI.TestHelpShown;
                ch.data.playTimeSeconds = pt;
                yield return Shot(dir, "f124_help_first_start", 0.5f);
                // tip „padl jsi“ až při smrti, ne dřív; vypnuté tipy se neukážou
                gameUI.TestTipCheck();
                bool deathNot = gameUI.TestTipId != "death";
                SettingsUI.Tips = false; ch.data.tips.Clear(); gameUI.TestTipCheck();
                bool offOk = true;   // zobrazený tip doběhne, nový nepřibude
                int tipsBefore = GameUI.TestTips; gameUI.TestTipCheck(); offOk = GameUI.TestTips == tipsBefore;
                SettingsUI.Tips = tipsOn; ch.data.tips = oldTips;
                log.AppendLine("U5 tips: death tip not early=" + deathNot + " off=" + offOk + (deathNot && offOk ? " OK" : " FAIL"));
                gameUI.TestClose();
                log.AppendLine("Help on first start: old char hidden=" + oldNo + " new char shown=" + newYes + (oldNo && newYes ? " OK" : " FAIL"));
            }
            // v0.12.4: přebindování kláves (logika: výchozí Ctrl+F3, kolize, návrat na výchozí)
            {
                Keybinds.ResetAll();
                var pf = Keybinds.Get(Act.PerfPanel);
                bool defOk = pf.key == KeyCode.F3 && pf.ctrl && !pf.shift && !pf.alt && Keybinds.Get(Act.SlotF3).key == KeyCode.F3 && !Keybinds.Get(Act.SlotF3).ctrl;
                var clash = Keybinds.Set(Act.Inventory, new Keybinds.Bind(KeyCode.F3, c: true));
                bool clashOk = clash == Act.PerfPanel && Keybinds.Get(Act.PerfPanel).None && Keybinds.Get(Act.Inventory).key == KeyCode.F3;
                Keybinds.ResetAll();
                bool resetOk = Keybinds.Get(Act.Inventory).key == KeyCode.I && Keybinds.Get(Act.PerfPanel).key == KeyCode.F3;
                log.AppendLine("Keybinds: default Ctrl+F3 " + (defOk ? "OK" : "FAIL") + ", clash " + (clashOk ? "OK" : "FAIL") + ", reset " + (resetOk ? "OK" : "FAIL"));
            }
            yield return Shot(dir, "f03_inventory_after_drag", 0.6f);
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-dragonly") >= 0)
            {
                File.WriteAllText(Path.Combine(dir, "log.txt"), log.ToString());
                Application.Quit();
                yield break;
            }

            // --- kovář: svitek vypnutý, předmět po zavření nezůstává ---
            Npc smith = null, guard = null;
            foreach (var n in world.npcs) { if (n == null) continue; if (n.kind == NpcKind.Blacksmith && smith == null) smith = n; if (n.kind == NpcKind.Guard && guard == null) guard = n; }
            if (smith != null)
            {
                ch.inv.Add(new ItemInstance("blessing_scroll", 2));
                player.TeleportTo(smith.transform.position + smith.transform.forward * 2.5f, smith.transform.eulerAngles.y + 180f);
                yield return new WaitForSeconds(0.5f);
                gameUI.OpenSmith(smith);
                yield return null;
                int ss = SlotOf("crescent_sword");
                yield return Events(Ev(EventType.MouseDown, Cell(ss)), Ev(EventType.MouseUp, Cell(ss)));   // vzít meč
                yield return Shot(dir, "f04_smith_holding", 0.5f);
                log.AppendLine("Smith opened: item=" + (gameUI.TestSmithItem != null ? gameUI.TestSmithItem.id : "none") + " blessDefault=" + gameUI.TestSmithBless);
                gameUI.TestCloseSmith();
                gameUI.OpenSmith(smith);
                log.AppendLine("Smith reopened: item=" + (gameUI.TestSmithItem != null ? gameUI.TestSmithItem.id : "none") + (gameUI.TestSmithItem == null ? " OK" : " FAIL"));
                gameUI.TestCloseSmith();
            }
            gameUI.OpenNpc(null);
            gameUI.TestClose();

            // --- velká mapa (M) a jména v okolí (Alt) ---
            player.TeleportTo(new Vector3(0, 0, 4f), 0f);
            yield return new WaitForSeconds(0.5f);
            gameUI.TestBigMap = true;
            yield return Shot(dir, "f05_big_map", 1.2f);
            gameUI.TestBigMap = false;
            var mob = world.NearestMonster(new Vector3(0, 0, 60f), 200f);
            if (mob != null)
            {
                player.TeleportTo(mob.transform.position + new Vector3(0, 0, -9f), 0f);
                camRig.yaw = 0f; camRig.pitch = 25f; camRig.distance = 12f;
                gameUI.testAltNames = true;
                yield return Shot(dir, "f06_alt_names", 1.2f);
                gameUI.testAltNames = false;
                // obrysy: najetí (bílý), zamčený cíl (červený)
                player.testHover = mob;
                yield return Shot(dir, "f07_outline_hover", 0.6f);
                player.testHover = null;
                player.selected = mob;
                yield return Shot(dir, "f08_outline_locked", 0.6f);
                player.selected = null;
                yield return new WaitForSeconds(0.3f);
            }
            if (guard != null)
            {
                player.TeleportTo(guard.transform.position + guard.transform.forward * 4f, guard.transform.eulerAngles.y + 180f);
                camRig.yaw = guard.transform.eulerAngles.y + 180f; camRig.pitch = 15f; camRig.distance = 7f;
                player.testHoverNpc = guard;
                yield return Shot(dir, "f09_outline_npc", 1f);
                player.testHoverNpc = null;
                // kolize: hráč nesmí projít skrz NPC
                Vector3 a = player.transform.position;
                MoveDestField.SetValue(player, (Vector3?)(guard.transform.position - guard.transform.forward * 3f));
                float minG = 99f;
                for (float tg = 0f; tg < 2f; tg += Time.deltaTime)
                {
                    var dg = player.transform.position - guard.transform.position; dg.y = 0;
                    minG = Mathf.Min(minG, dg.magnitude);
                    yield return null;
                }
                MoveDestField.SetValue(player, null);
                float before = Vector3.Dot(a - guard.transform.position, guard.transform.forward), after = Vector3.Dot(player.transform.position - guard.transform.position, guard.transform.forward);
                // v0.18.0 (U3): postava NPC obejde – nesmí jím ale projít (min. vzdálenost od středu NPC)
                log.AppendLine("Collision NPC: side before=" + before.ToString("0.0") + " after=" + after.ToString("0.0") + " closest=" + minG.ToString("0.00") + " m" + (minG > 0.45f ? (after > 0.3f ? " OK (blocked)" : " OK (walked around)") : " FAIL (passed through)"));
            }
            if (mob != null && !mob.dead)
            {
                Vector3 m = mob.transform.position;
                player.TeleportTo(m + new Vector3(0, 0, -4f), 0f);
                yield return new WaitForSeconds(0.3f);
                mob.enabled = false;   // monstrum stojí
                MoveDestField.SetValue(player, (Vector3?)(m + new Vector3(0, 0, 4f)));
                float minD = 99f;
                for (float tt = 0f; tt < 1.5f; tt += Time.deltaTime)
                {
                    var dd = player.transform.position - mob.transform.position; dd.y = 0;
                    minD = Mathf.Min(minD, dd.magnitude);
                    yield return null;
                }
                MoveDestField.SetValue(player, null);
                mob.enabled = true;
                log.AppendLine("Collision monster " + mob.def.id + ": closest distance while walking into it = " + minD.ToString("0.00") + " m" + (minD > 0.45f ? " OK (blocked / walked around)" : " FAIL (walked through)"));
            }

            // --- kurzory (vlastní textury) ---
            foreach (GameCursor.Kind k in System.Enum.GetValues(typeof(GameCursor.Kind)))
                File.WriteAllBytes(Path.Combine(dir, "cursor_" + k + ".png"), GameCursor.Tex(k).EncodeToPNG());

            // --- pózy útoků (lokty a kolena) ---
            Vector3 field = new Vector3(20f, 0, 40f);
            var rig = player.rig;
            float[] at = { 0.25f, 0.5f, 0.75f };
            foreach (int kind in new[] { 0, 1, 2, 11, 12, 13, 14, 15, 16, 17 })   // v0.14.0: i nové série úderů
            {
                player.TeleportTo(field, 0f);
                camRig.yaw = -60f; camRig.pitch = 10f; camRig.distance = 5f;
                yield return new WaitForSeconds(0.5f);
                for (int i = 0; i < at.Length; i++)
                {
                    rig.PlayAttack(kind, 2f);
                    yield return new WaitForSeconds(at[i] * 2f);
                    ScreenCapture.CaptureScreenshot(Path.Combine(dir, "f10_attack" + kind + "_" + i + ".png"));
                    yield return new WaitForSeconds(2f - at[i] * 2f + 0.2f);
                }
            }
            // chůze
            MoveDestField.SetValue(player, (Vector3?)(field + new Vector3(0, 0, 40f)));
            camRig.yaw = -90f;
            yield return new WaitForSeconds(0.9f);
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, "f11_walk.png"));
            yield return new WaitForSeconds(0.25f);
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, "f11_walk2.png"));
            MoveDestField.SetValue(player, null);
            yield return new WaitForSeconds(0.5f);

            // --- luk: tětiva k lučištníkovi, natažení k bradě ---
            data.equipment[0] = new ItemInstance("eagle_bow", 1, 0);
            ch.Changed();
            yield return new WaitForSeconds(0.5f);
            player.TeleportTo(field, 0f);
            float[] bt = { 0.1f, 0.4f, 0.5f, 0.6f };
            foreach (float yaw in new[] { -90f, -35f, 200f })
            {
                camRig.yaw = yaw; camRig.pitch = 8f; camRig.distance = 4.5f;
                yield return new WaitForSeconds(0.4f);
                for (int i = 0; i < bt.Length; i++)
                {
                    rig.PlayAttack(6, 4f);
                    yield return new WaitForSeconds(bt[i] * 4f);
                    ScreenCapture.CaptureScreenshot(Path.Combine(dir, "f12_bow_y" + Mathf.RoundToInt(yaw) + "_" + i + ".png"));
                    yield return new WaitForSeconds(4f - bt[i] * 4f + 0.2f);
                }
            }
            // všechny luky v ruce (orientace)
            int bi = 0;
            foreach (var d in DB.Items.Values)
            {
                if (d.type != ItemType.Weapon || d.weaponKind != 4) continue;
                data.equipment[0] = new ItemInstance(d.id, 1, 0);
                ch.Changed();
                rig.PlayAttack(6, 4f);
                camRig.yaw = -90f;
                yield return new WaitForSeconds(1.8f);
                ScreenCapture.CaptureScreenshot(Path.Combine(dir, "f13_bows_" + (bi++) + "_" + d.id + ".png"));
                yield return new WaitForSeconds(2.5f);
            }
            data.equipment[0] = new ItemInstance("bamboo_sword", 1, 7);
            ch.Changed();

            // --- jezdec (kolena v sedle) ---
            ch.inv.Add(new ItemInstance("horse_medal"));
            var medal = ch.FindItem("horse_medal");
            if (medal != null) player.UseItem(medal);
            yield return new WaitForSeconds(0.4f);
            player.ToggleMount();
            yield return new WaitForSeconds(0.2f);
            log.AppendLine("Mount toggle: mounted=" + player.Mounted);
            if (!player.Mounted) { player.ToggleMount(); yield return new WaitForSeconds(0.2f); }
            camRig.yaw = -90f; camRig.distance = 6f;
            yield return Shot(dir, "f14_rider", 0.6f);
            player.ToggleMount();

            // --- v0.18.0: prodej odpadu, zámek, hledání cesty, hitstop, bannery, telegraf, průhledné překážky ---
            {
                foreach (var e in new System.Collections.Generic.List<InvEntry>(ch.data.inventory)) if (GameUI.IsJunk(e.item, ch.data)) ch.inv.RemoveEntry(e);
                var junk = new ItemInstance("sword", 1, 0);            // Lv 0 meč na Lv 22 = odpad
                var plus = new ItemInstance("sword", 1, 1);            // vylepšený = ne
                var locked = new ItemInstance("long_sword", 1, 0); locked.locked = true;   // zamčený = ne
                ch.inv.Add(junk); ch.inv.Add(plus); ch.inv.Add(locked);
                int jc = GameUI.TestJunkCount(ch.data);
                long y0 = ch.data.yang;
                gameUI.TestSellJunk();
                bool lockedKept = false, plusKept = false, junkGone = true;
                foreach (var e in ch.data.inventory)
                {
                    if (e.item.id == "long_sword" && e.item.locked) lockedKept = true;
                    if (e.item.id == "sword" && e.item.plus == 1) plusKept = true;
                    if (e.item.id == "sword" && e.item.plus == 0) junkGone = false;
                }
                bool jok = jc == 1 && junkGone && lockedKept && plusKept && ch.data.yang > y0;
                log.AppendLine("U6 junk: count=" + jc + " sold=" + junkGone + " lockedKept=" + lockedKept + " plusKept=" + plusKept + " yang+" + (ch.data.yang - y0) + (jok ? " OK" : " FAIL"));
                var ep = ch.data.inventory.Find(e => e.item.id == "sword" && e.item.plus == 1); if (ep != null) ch.inv.RemoveEntry(ep);
                var el = ch.data.inventory.Find(e => e.item.id == "long_sword" && e.item.locked); if (el != null) ch.inv.RemoveEntry(el);

                // U3: cesta kolem domu (A* po mřížce) a hráč po ní dojde
                Collider house = null;
                foreach (var c in Physics.OverlapSphere(map0Center(), 60f)) if (c.transform.root != null && HouseLike(c) && !c.isTrigger) { house = c; break; }
                if (house != null)
                {
                    var hb = house.bounds;
                    Vector3 hc = hb.center; float ext = Mathf.Max(hb.extents.x, hb.extents.z) + 3f;
                    Vector3 from = WorldMap.At(hc).Ground(hc + Vector3.forward * -ext), to = WorldMap.At(hc).Ground(hc + Vector3.forward * ext);
                    float t0 = Time.realtimeSinceStartup;
                    var path = PathFind.Find(from, to, 0.4f);
                    float ms = (Time.realtimeSinceStartup - t0) * 1000f;
                    bool direct = PathFind.Clear(from, to, 0.4f);
                    player.TeleportTo(from, 0f);
                    yield return new WaitForSeconds(0.3f);
                    int plans0 = LocalPlayer.TestPathPlans;
                    MoveDestField.SetValue(player, (Vector3?)to);
                    float tt = 0f;
                    while (tt < 12f && MoveDestField.GetValue(player) != null) { tt += Time.deltaTime; yield return null; }
                    MoveDestField.SetValue(player, null);
                    var dd = player.transform.position - to; dd.y = 0;
                    bool pok = !direct && path != null && path.Count >= 3 && dd.magnitude < 1.5f && LocalPlayer.TestPathPlans > plans0;
                    log.AppendLine("U3 path around " + house.name + ": direct=" + direct + " nodes=" + (path != null ? path.Count : 0) + " search=" + ms.ToString("0.0") + " ms, walked to " + dd.magnitude.ToString("0.00") + " m in " + tt.ToString("0.0") + " s, plans=" + (LocalPlayer.TestPathPlans - plans0) + (pok ? " OK" : " FAIL"));
                    // U1: průhledná překážka – kamera za domem, hráč za ním
                    camRig.yaw = 0f; camRig.pitch = 14f; camRig.distance = Mathf.Min(ext * 2f + 4f, 18f);   // kamera na druhé straně domu než hráč
                    yield return Shot(dir, "f18_seethrough_house", 1.2f);
                }
                else log.AppendLine("U3 path: no house found FAIL");

                // U2: těžký zásah → hitstop
                var mob2 = world.NearestMonster(player.transform.position, 400f);
                if (mob2 != null)
                {
                    int h0 = World.TestHitStops;
                    World.HeavyHit = true;
                    world.HitMonster(mob2, 1, false, player, 0f);
                    World.HeavyHit = false;
                    log.AppendLine("U2 hitstop on heavy hit: " + (World.TestHitStops > h0 ? "OK" : "FAIL") + " (rig stop " + (mob2.rig != null ? mob2.rig.hitStop.ToString("0.000") : "-") + ")");
                }
                // U8: velký banner a zatmívačka při teleportu
                int b0 = GameUI.TestBanners, f0 = GameUI.TestFades;
                gameUI.BigBanner(Loc.T("Nový level!"), Loc.T("Dosáhl jsi levelu ") + 23, new Color(1f, 0.85f, 0.35f));
                yield return Shot(dir, "f19_big_banner", 0.5f);
                player.TeleportTo(player.transform.position + new Vector3(40f, 0, 0), 0f);
                log.AppendLine("U8 banner=" + (GameUI.TestBanners - b0) + " fade=" + (GameUI.TestFades - f0) + (GameUI.TestBanners > b0 && GameUI.TestFades > f0 ? " OK" : " FAIL"));
                // U1 (nové): navigace k úkolu – NPC na této mapě, cíl na jiné mapě přes portál / Teleportéra
                {
                    var qd = ch.data; int st = qd.questStage; bool acc = qd.questAccepted; int prog = qd.questProgress;
                    gameUI.TestNavRefresh();
                    var n1 = gameUI.TestNav;
                    int sodenQ = System.Array.FindIndex(Quests.List, q => q.type == QuestType.Goto && q.target == "soden");
                    bool travelOk = false; string tl = "";
                    if (sodenQ >= 0)
                    {
                        qd.questStage = sodenQ; qd.questAccepted = true; qd.questProgress = 0;
                        player.TeleportTo(WorldMap.All[0].townSpawn, 0f);
                        yield return new WaitForSeconds(0.3f);
                        gameUI.TestNavRefresh();
                        var n2 = gameUI.TestNav;
                        travelOk = n2.valid && n2.travel && WorldMap.At(n2.pos).index == 0; tl = n2.label;
                        // šipka: kamera otočená od cíle
                        Vector3 to = n2.pos - player.transform.position;
                        camRig.yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg + 180f; camRig.pitch = 25f; camRig.distance = 9f;
                        yield return Shot(dir, "f21_nav_arrow", 0.8f);
                        gameUI.TestBigMap = true;
                        yield return Shot(dir, "f22_nav_bigmap", 0.6f);
                        gameUI.TestBigMap = false;
                    }
                    qd.questStage = st; qd.questAccepted = acc; qd.questProgress = prog;
                    bool nok = n1.valid && !string.IsNullOrEmpty(n1.label) && travelOk;
                    log.AppendLine("U1 nav: first=" + n1.label + (n1.npc ? " (npc)" : "") + " other map via '" + tl + "'" + (nok ? " OK" : " FAIL"));
                }
                // U9: telegraf úderu bosse
                FX.Telegraph(WorldMap.At(player.transform.position).Ground(player.transform.position + player.transform.forward * 5f), 6f, 1.1f);
                camRig.pitch = 40f; camRig.distance = 12f;
                yield return Shot(dir, "f20_telegraph", 0.6f);
            }

            // --- v0.19.0: oživení, světelné sloupy kořisti, Doly Černé rudy ---
            {
                // oživení: ztráta jen z plněné kuličky, 10–15 % z ní, se šancí 40 %
                long need = ch.ExpNeeded, q = need / 4;
                ch.data.exp = q * 2 + q / 2;
                long l1 = ch.ReviveHerePenalty(0.2f);                 // ztráta 12,5 % kuličky
                long e1 = ch.data.exp;
                long l2 = ch.ReviveHerePenalty(0.5f);                 // bez ztráty (nad 40 %)
                ch.data.exp = q * 2 + q / 50;
                long l3 = ch.ReviveHerePenalty(0.0f);                 // jen 2 % nad začátkem kuličky → víc nevezme
                bool rok = l1 == (long)(q * 0.125f) && e1 >= q * 2 && l2 == 0 && l3 == q / 50 && ch.data.exp == q * 2;
                log.AppendLine("Revive penalty: q=" + q + " l1=" + l1 + " l2=" + l2 + " l3=" + l3 + (rok ? " OK" : " FAIL"));
                // smrt sama nic nebere, vesnice nic nebere, oživení zde: 5 % HP, ochrana, monstra nevidí
                ch.data.exp = q * 3;
                Vector3 here = player.transform.position;
                ch.hp = 1f; player.TakeTrapDamage(1f, "test");
                bool deadNoLoss = player.IsDead && ch.data.exp == q * 3;
                yield return new WaitForSeconds(0.3f);
                yield return Shot(dir, "f25_death_window", 0.4f);
                player.Respawn(true);
                bool townNoLoss = ch.data.exp == q * 3 && !player.IsDead;
                player.TeleportTo(here, 0f);
                ch.hp = 1f; player.TakeTrapDamage(1f, "test");
                player.Respawn(false);
                float hp01 = ch.hp / ch.stats.maxHP;
                bool guarded = player.reviveGuard > 0f && player.Hidden;
                float hpBefore = ch.hp; player.ReceiveMobAttack(null, 99999); player.TakeTrapDamage(0.5f, "test");
                bool immune = Mathf.Approximately(ch.hp, hpBefore) && !player.IsDead;
                yield return new WaitForSeconds(LocalPlayer.ReviveGuardSeconds + 0.5f);
                bool guardEnds = player.reviveGuard <= 0f && !player.Hidden;
                bool dok = deadNoLoss && townNoLoss && Mathf.Abs(hp01 - LocalPlayer.ReviveHereHp) < 0.01f && guarded && immune && guardEnds;
                log.AppendLine("Revive: deathNoLoss=" + deadNoLoss + " townNoLoss=" + townNoLoss + " hp=" + (hp01 * 100f).ToString("0.0") + "% guard=" + guarded + " immune=" + immune + " ends=" + guardEnds + (dok ? " OK" : " FAIL"));
                ch.hp = ch.stats.maxHP;

                // světelné sloupy: 0 bonusů nic, 1 bonus modrý, 2 (max dropu) zlatý a vyšší
                var rng = new System.Random(7);
                var gp = WorldMap.At(player.transform.position).Ground(player.transform.position + player.transform.forward * 3f);
                var drops = new System.Collections.Generic.List<GroundItem>();
                for (int k = 0; k < 3; k++)
                {
                    var it = new ItemInstance("battle_sword", 1, 2); it.RollBonuses(rng, k);
                    drops.Add(world.SpawnDrop(it, 0, gp + player.transform.right * (k - 1) * 1.6f, 0));
                }
                bool bok = drops[0].beam == null && drops[1].beam != null && drops[2].beam != null && drops[2].beam.height > drops[1].beam.height && drops[1].beam.tier == 1 && drops[2].beam.tier == 2;
                log.AppendLine("Loot beam: b0=" + (drops[0].beam != null) + " h1=" + (drops[1].beam != null ? drops[1].beam.height.ToString("0.0") : "-") + " h2=" + (drops[2].beam != null ? drops[2].beam.height.ToString("0.0") : "-") + (bok ? " OK" : " FAIL"));
                camRig.yaw = player.transform.eulerAngles.y + 180f; camRig.pitch = 18f; camRig.distance = 9f;
                yield return Shot(dir, "f26_loot_beams", 0.8f);
                foreach (var d in drops) if (d != null) world.RemoveDrop(d.id, true);

                // vchody do dungeonů se strážcem: krypta Nevrethu v Sodenu, štola dolů v Puertonu
                {
                    int lvG = ch.data.level; bool unl = ch.data.nevrethUnlocked;
                    var gb = new System.Text.StringBuilder(); bool gok = true;
                    foreach (int gd in DungeonGate.Dungeons)
                    {
                        player.TeleportTo(DungeonGate.Arrive(gd), 0f);
                        yield return new WaitForSeconds(0.8f);
                        Npc gGuard = null;
                        foreach (var n in world.npcs) if (n != null && n.kind == NpcKind.DungeonGuard && n.gateDungeon == gd) gGuard = n;
                        bool safe = WorldMap.InVillage(player.transform.position);
                        Vector3 toG = gGuard != null ? gGuard.transform.position - player.transform.position : Vector3.forward;
                        camRig.yaw = Mathf.Atan2(toG.x, toG.z) * Mathf.Rad2Deg + 25f; camRig.pitch = 16f; camRig.distance = 13f;
                        yield return Shot(dir, "f33_gate_" + gd, 1.2f);
                        if (gGuard != null) { gameUI.OpenNpc(gGuard); yield return Shot(dir, "f34_gate_dialog_" + gd, 0.5f); }
                        ch.data.level = gd == SoulTree.MapIndex ? 70 : gd == Mine.MapIndex ? 40 : 25; ch.data.nevrethUnlocked = true;
                        Mine.ResetState();
                        bool entered = DungeonGate.TryEnter(player, gd, out string why) && WorldMap.At(player.transform.position).index == gd;
                        yield return new WaitForSeconds(0.5f);
                        // ven portálem/oživením se vrací ke vchodu
                        Vector3 back = World.TownSpawnFor(player.transform.position);
                        bool backOk = DungeonGate.SafeAt(back) && WorldMap.At(back).index == DungeonGate.MapOf(gd);
                        player.TeleportTo(back, 0f);
                        if (gd == Mine.MapIndex) { Mine.ResetState(); world.ResetMineForTest(); }
                        yield return new WaitForSeconds(0.4f);
                        bool one = gGuard != null && safe && entered && backOk;
                        if (!one) gok = false;
                        gb.Append(" " + gd + ":gGuard=" + (gGuard != null) + " safe=" + safe + " in=" + entered + " back=" + backOk);
                        gameUI.OpenNpc(null);
                    }
                    ch.data.level = lvG; ch.data.nevrethUnlocked = unl; ch.Recompute();
                    log.AppendLine("Dungeon gates:" + gb + (gok ? " OK" : " FAIL"));
                }

                // v0.20.0: nástěnky, elity, sběr, reset dungeonu po odchodu všech
                {
                    var vb = new System.Text.StringBuilder(); bool vok = true;
                    int boards = 0;
                    foreach (var n in world.npcs) if (n != null && n.kind == NpcKind.NoticeBoard)
                    {
                        boards++;
                        int bm = WorldMap.At(n.transform.position).index;
                        Vector3 front = n.transform.position + n.transform.forward * 5f;
                        player.TeleportTo(WorldMap.GroundAt(front), 0f);
                        camRig.yaw = n.transform.eulerAngles.y + 180f + 20f; camRig.pitch = 14f; camRig.distance = 9f;
                        yield return Shot(dir, "f35_board_" + bm, 1.0f);
                        bool inVil = WorldMap.InVillage(n.transform.position);
                        if (!inVil) vok = false;
                        vb.Append(" board" + bm + "=" + inVil);
                    }
                    if (boards != 3) vok = false;
                    // elity: stojí v doupěti v pásmu
                    foreach (var (eid, ezone, _) in World.Elites)
                    {
                        Monster em = null;
                        foreach (var m in world.monsters.Values) if (m != null && !m.dead && m.def.id == eid) em = m;
                        var z = World.FindZone(ezone);
                        var emap = em != null ? WorldMap.At(em.transform.position) : null;
                        bool inZone = em != null && emap.ZoneAt(em.transform.position) == z;
                        if (!inZone) vok = false;
                        vb.Append(" " + eid + "=" + inZone);
                        if (em != null && eid == "elite_vargas")
                        {
                            player.TeleportTo(em.transform.position + new Vector3(0, 0, -9f), 0f);
                            player.reviveGuard = 30f;
                            camRig.yaw = 0f; camRig.pitch = 22f; camRig.distance = 8f;
                            yield return Shot(dir, "f36_elite", 0.6f);
                            player.reviveGuard = 0f;
                        }
                    }
                    // sběr: všechny tři sady mají body v pásmu, model se postaví
                    foreach (var gs in Gather.Sets)
                    {
                        var pts = Gather.Points(gs);
                        var map = WorldMap.All[gs.map];
                        bool inZ = pts.Count > 0;
                        foreach (var pt in pts) if (map.ZoneAt(pt)?.name != Loc.T(gs.zone)) inZ = false;
                        if (!inZ) vok = false;
                        vb.Append(" gather_" + gs.id + "=" + pts.Count + (inZ ? "" : "!"));
                    }
                    {
                        var show = new GameObject("GatherShow").transform;
                        Vector3 c0 = player.transform.position + new Vector3(0, 0, 4f);
                        for (int k = 0; k < Gather.Sets.Length; k++) GatherNode.Create(show, Gather.Sets[k], k, WorldMap.GroundAt(c0 + new Vector3((k - 1) * 2.2f, 0, 0)));
                        camRig.yaw = 0f; camRig.pitch = 20f; camRig.distance = 6f;
                        yield return Shot(dir, "f37_gather_nodes", 0.8f);
                        Destroy(show.gameObject);
                    }
                    // reset Nevrethu: zabij skupinu, vstup a odchod → po DungeonResetDelay zase plno
                    int full = 0; foreach (var m in world.monsters.Values) if (m != null && !m.dead && WorldMap.At(m.transform.position).index == Dungeon.MapIndex) full++;
                    int lvR = ch.data.level; ch.data.level = 30; ch.data.nevrethUnlocked = true;
                    player.TeleportTo(Dungeon.W(Dungeon.EntranceLocal.x, Dungeon.EntranceLocal.z), 0f);
                    player.reviveGuard = 20f;
                    yield return new WaitForSeconds(1.2f);
                    int killed = 0;
                    foreach (var m in new System.Collections.Generic.List<Monster>(world.monsters.Values))
                        if (m != null && !m.dead && !m.def.isBoss && WorldMap.At(m.transform.position).index == Dungeon.MapIndex && killed < 6) { world.HitMonster(m, m.hp + 10, false, player, 0f); killed++; }
                    yield return new WaitForSeconds(0.5f);
                    vb.Append(" killed=" + killed + " at=" + WorldMap.At(player.transform.position).index);
                    int afterKill = 0; foreach (var m in world.monsters.Values) if (m != null && !m.dead && WorldMap.At(m.transform.position).index == Dungeon.MapIndex) afterKill++;
                    player.TeleportTo(World.TownSpawnFor(player.transform.position), 0f);
                    player.reviveGuard = 0f;
                    yield return new WaitForSeconds(World.DungeonResetDelay + 2.5f);
                    int afterReset = 0; foreach (var m in world.monsters.Values) if (m != null && !m.dead && WorldMap.At(m.transform.position).index == Dungeon.MapIndex) afterReset++;
                    bool resetOk = full > 0 && afterKill == full - killed && afterReset == full;
                    if (!resetOk) vok = false;
                    vb.Append(" reset=" + full + "/" + afterKill + "/" + afterReset);
                    ch.data.level = lvR; ch.Recompute();
                    log.AppendLine("v0.20 world:" + vb + (vok ? " OK" : " FAIL"));
                }

                // v0.21.0: K2 chůze z velké mapy, K8 statistiky, K10 odpočet na nástěnce, G1 atmosféra dungeonů, G2 NPC a výheň
                {
                    var wb = new System.Text.StringBuilder(); bool wok = true;
                    var m0 = WorldMap.All[0];
                    // K2: z náměstí Reeky jižní branou ven (cesta kolem domů, po úsecích)
                    player.TeleportTo(m0.Ground(m0.origin + new Vector3(3f, 0, 2f)), 180f);
                    yield return new WaitForSeconds(0.3f);
                    float dist0 = ch.data.stDistance;
                    Vector3 goal = m0.Ground(m0.origin + new Vector3(-4f, 0, -48f));
                    player.WalkTo(goal);
                    gameUI.TestBigMap = true;
                    yield return Shot(dir, "f38_map_walk", 1.2f);
                    gameUI.TestBigMap = false;
                    float tw = 0f;
                    while (player.MapDest.HasValue && tw < 30f) { tw += 0.5f; yield return new WaitForSeconds(0.5f); }
                    float leftW = Vector3.Distance(new Vector3(player.transform.position.x, 0, player.transform.position.z), new Vector3(goal.x, 0, goal.z));
                    float walked = ch.data.stDistance - dist0;
                    bool walkOk = leftW < 2.5f && walked > 40f;
                    if (!walkOk) wok = false;
                    wb.Append(" walk: leftW=" + leftW.ToString("0.0") + " walked=" + walked.ToString("0") + " t=" + tw.ToString("0.0"));
                    // K8: záložka Statistiky
                    gameUI.TestOpen(); gameUI.charTab = 1;
                    yield return Shot(dir, "f39_char_stats", 0.6f);
                    gameUI.TestClose(); gameUI.charTab = 0;
                    // K10: odpočet na nástěnce (Reeka)
                    Npc board0 = null; foreach (var n in world.npcs) if (n != null && n.kind == NpcKind.NoticeBoard && WorldMap.At(n.transform.position).index == 0) board0 = n;
                    var leftT = Quests.DailyLeft;
                    bool cd = board0 != null && leftT.TotalSeconds > 0 && leftT.TotalHours <= 24 && Quests.DailyLeftText().Length > 3;
                    if (!cd) wok = false;
                    wb.Append(" countdown=" + Quests.DailyLeftText());
                    if (board0 != null)
                    {
                        player.TeleportTo(WorldMap.GroundAt(board0.transform.position + board0.transform.forward * 3f), board0.transform.eulerAngles.y + 180f);
                        camRig.yaw = board0.transform.eulerAngles.y + 180f + 25f; camRig.pitch = 16f; camRig.distance = 8f;
                        gameUI.OpenNpc(board0);
                        yield return Shot(dir, "f40_board_countdown", 0.8f);
                        gameUI.OpenNpc(null);
                    }
                    // G1: atmosféra – Nevreth, Doly (kamínky, jiskry z pece), Chrám
                    int lvA = ch.data.level; ch.data.level = 60; ch.data.nevrethUnlocked = true; ch.Recompute();
                    var spots = new (string name, Vector3 pos, float yaw)[]
                    {
                        ("f41_nevreth_atmo", Dungeon.W(Dungeon.EntranceLocal.x, Dungeon.EntranceLocal.z), 0f),
                        ("f42_mine_atmo", Mine.W(84f, 21f), 60f),
                        ("f43_temple_atmo", Temple.W(Temple.EntranceLocal.x, Temple.EntranceLocal.z + 6f), 0f),
                    };
                    foreach (var sp in spots)
                    {
                        player.TeleportTo(sp.pos, sp.yaw);
                        player.reviveGuard = 30f;
                        camRig.yaw = sp.yaw; camRig.pitch = 24f; camRig.distance = 9f;
                        yield return new WaitForSeconds(1.5f);
                        if (sp.name.StartsWith("f42")) { Atmosphere.I.PebbleFall(player.transform.position, 3.5f); yield return new WaitForSeconds(0.55f); }
                        int live = Atmosphere.I != null ? Atmosphere.I.LiveParticles() : 0;
                        int mapIx = WorldMap.At(player.transform.position).index;
                        if (live < 40) wok = false;
                        wb.Append(" " + sp.name.Substring(4) + "=" + live + "@" + mapIx);
                        yield return Shot(dir, sp.name, 0.2f);
                    }
                    bool peb = Atmosphere.TestPebbleFalls > 0 && Atmosphere.TestSparkBursts > 0;
                    if (!peb) wok = false;
                    wb.Append(" pebbles=" + Atmosphere.TestPebbleFalls + " sparkBursts=" + Atmosphere.TestSparkBursts);
                    player.reviveGuard = 0f;
                    ch.data.level = lvA; ch.Recompute();
                    // G2: kovář buší, z kovadliny létají jiskry; výheň z Blenderu (Reeka i Soden); NPC se dívá na hráče
                    var forges = new (string name, Vector3 forge, float yaw)[]
                    {
                        ("f44_forge_reeka", m0.Ground(m0.origin + new Vector3(-14f, 0, 8f)), 137f),
                        ("f45_forge_soden", WorldMap.All[1].Ground(WorldMap.All[1].origin + new Vector3(-14f, 0, -11f)), 43f),
                    };
                    int sp0 = Npc.TestSparks;
                    foreach (var fg in forges)
                    {
                        Vector3 side = Quaternion.Euler(0, fg.yaw + 55f, 0) * Vector3.forward;
                        player.TeleportTo(WorldMap.GroundAt(fg.forge + side * 6.5f), 0f);
                        camRig.yaw = Quaternion.LookRotation(-side).eulerAngles.y; camRig.pitch = 18f; camRig.distance = 7f;
                        yield return Shot(dir, fg.name, 2.6f);
                    }
                    bool forgeModel = Props.Has("forge");
                    Npc smithS = null; foreach (var n in world.npcs) if (n != null && n.kind == NpcKind.Blacksmith && WorldMap.At(n.transform.position).index == 1) smithS = n;
                    bool idleS = smithS != null && smithS.rig != null && smithS.rig.npcIdle;
                    bool sparksOk = Npc.TestSparks > sp0;
                    if (!forgeModel || !idleS || !sparksOk) wok = false;
                    wb.Append(" forgeModel=" + forgeModel + " npcIdle=" + idleS + " anvilSparks=" + (Npc.TestSparks - sp0));
                    // obchodník v Sodenu zblízka (gesto / pohled na hráče)
                    Npc shop = null; foreach (var n in world.npcs) if (n != null && n.kind == NpcKind.WeaponShop && WorldMap.At(n.transform.position).index == 1) shop = n;
                    if (shop != null)
                    {
                        player.TeleportTo(WorldMap.GroundAt(shop.transform.position + shop.transform.forward * 3f + shop.transform.right * 1.2f), 0f);
                        camRig.yaw = shop.transform.eulerAngles.y + 160f; camRig.pitch = 12f; camRig.distance = 5f;
                        yield return Shot(dir, "f46_npc_look", 1.5f);
                        float hy = shop.rig.npcHeadYaw;
                        wb.Append(" shopHeadYaw=" + hy.ToString("0"));
                    }
                    player.TeleportTo(World.TownSpawnFor(player.transform.position), 0f);
                    log.AppendLine("v0.21:" + wb + (wok ? " OK" : " FAIL"));
                }

                // v0.21.1: remaster kamenů Fuanoh – přehlídka všech 13 na náměstí Údolí Puertono
                {
                    WorldMap valley = null;
                    foreach (var vm in WorldMap.All) if (vm.villageMusic == "valley_mix_camp") valley = vm;
                    var sb = new System.Text.StringBuilder(); bool sok = valley != null;
                    if (valley != null)
                    {
                        Vector3 c = valley.origin + new Vector3(0, 0, -26f);
                        var hidden = new System.Collections.Generic.List<Monster>();
                        foreach (var mm in world.monsters.Values) if (mm != null && mm.gameObject.activeSelf && mm.Dist(c) < 40f) { mm.gameObject.SetActive(false); hidden.Add(mm); }
                        var show = new GameObject("StoneShowcase21").transform;
                        var rigsS = new System.Collections.Generic.List<(string id, Transform t)>();
                        int n = 0, fromModel = 0, newMats = 0;
                        foreach (var md in DB.Mobs.Values)
                        {
                            if (!md.isMetin) continue;
                            int row = n < 7 ? 0 : 1, col = n < 7 ? n : n - 7;
                            var holder = new GameObject(md.id).transform;
                            holder.SetParent(show, false);
                            holder.position = WorldMap.GroundAt(c + new Vector3((col - 3f + row * 0.5f) * 4.8f, 0, row == 0 ? 5f : -2f));
                            var srig = MetinRig.Build(holder, md.color, 1f, md.id);
                            var model = srig.transform.Find("stone/model");
                            if (model != null)
                            {
                                fromModel++;
                                model.localRotation = Quaternion.Euler(0, 200f, 0);
                                foreach (var r in model.GetComponentsInChildren<Renderer>())
                                    if (r.sharedMaterials.Length >= 5) newMats++;
                            }
                            rigsS.Add((md.id, holder));
                            n++;
                        }
                        player.TeleportTo(WorldMap.GroundAt(c + new Vector3(0, 0, -12f)), 0f);
                        player.reviveGuard = 30f;
                        camRig.yaw = 0f; camRig.pitch = 24f; camRig.distance = 20f;
                        yield return Shot(dir, "f47_stones_all", 2.0f);
                        Destroy(show.gameObject);
                        foreach (var mm in hidden) if (mm != null) mm.gameObject.SetActive(true);
                        player.reviveGuard = 0f;
                        sok = n == 15 && fromModel == 15 && newMats >= 15;
                        sb.Append(" stones=" + n + " models=" + fromModel + " newMats=" + newMats);
                        player.TeleportTo(World.TownSpawnFor(player.transform.position), 0f);
                    }
                    log.AppendLine("v0.21.1 stones:" + sb + (sok ? " OK" : " FAIL"));
                }

                // Doly Černé rudy: vstup spustí výpravu, boss → truhla podle času, úklid vyhodí do Sodenu, vypršení času
                int lvKeep = ch.data.level; ch.data.level = 40; ch.Recompute();
                Mine.ResetState();
                bool canEnter = Mine.CanEnter(player, out _);
                Mine.Enter(player);
                yield return new WaitForSeconds(0.6f);
                int expected = 0; foreach (var g in Mine.Groups) expected += g.ids.Length;
                int inMine = 0; Monster boss = null;
                foreach (var m in world.monsters.Values) if (m != null && !m.dead && Mine.In(m.transform.position)) { inMine++; if (m.def.id == Mine.BossId) boss = m; }
                bool started = Mine.State == Mine.RunState.Running && inMine == expected && boss != null && Mine.In(player.transform.position);
                camRig.yaw = 0f; camRig.pitch = 26f; camRig.distance = 14f;
                yield return Shot(dir, "f27_mine_entrance", 1.2f);
                player.TeleportTo(Mine.W(75f, -66f), 0f);
                ch.hp = ch.stats.maxHP;
                yield return Shot(dir, "f28_mine_cavern", 1.2f);
                player.TeleportTo(Mine.W(72f, 16f), 0f);
                ch.hp = ch.stats.maxHP;
                yield return Shot(dir, "f29_mine_smelter", 1.2f);
                // boss: dojít do sluje a zabít ho (čas ~0:05 → zlatá truhla)
                player.TeleportTo(Mine.W(-17f, 6f), 0f);
                ch.hp = ch.stats.maxHP;
                yield return new WaitForSeconds(0.5f);
                camRig.yaw = 0f; camRig.pitch = 22f; camRig.distance = 13f;
                yield return Shot(dir, "f30_mine_boss_timer", 0.6f);
                if (boss != null) world.HitMonster(boss, boss.hp + 10, false, player, 0f);
                yield return new WaitForSeconds(0.6f);
                bool done = Mine.State == Mine.RunState.Done && Mine.Tier == 0 && DungeonChest.CurrentMine != null && DungeonChest.CurrentMine.Lootable;
                long exp0 = ch.data.exp; int lv0 = ch.data.level; long yang0 = ch.data.yang;
                if (DungeonChest.CurrentMine != null)
                {
                    player.TeleportTo(DungeonChest.CurrentMine.transform.position + new Vector3(0, 0, -3f), 0f);
                    yield return new WaitForSeconds(0.3f);
                    DungeonChest.CurrentMine.Open(player);
                }
                bool looted = (ch.data.exp > exp0 || ch.data.level > lv0) && ch.data.yang > yang0 && DungeonChest.CurrentMine != null && !DungeonChest.CurrentMine.Lootable;
                camRig.yaw = 180f; camRig.pitch = 24f; camRig.distance = 9f;
                yield return Shot(dir, "f31_mine_chest", 0.8f);
                // po odměně úklid: hráče to vyhodí do Sodenu, doly jsou pak volné
                Mine.TestShift(Mine.DoneSeconds + 1f);
                yield return new WaitForSeconds(1.2f);
                bool kicked = WorldMap.At(player.transform.position).index == WorldMap.ValleyIndex && DungeonGate.SafeAt(player.transform.position);
                yield return new WaitForSeconds(Mine.CloseSeconds + 0.5f);
                bool idle = Mine.State == Mine.RunState.Idle;
                // druhá výprava: vypršení času
                Mine.Enter(player);
                yield return new WaitForSeconds(0.5f);
                bool second = Mine.State == Mine.RunState.Running;
                Mine.TestShift(Mine.TimeLimit + 1f);
                yield return new WaitForSeconds(0.6f);
                int left = 0; foreach (var m in world.monsters.Values) if (m != null && Mine.In(m.transform.position)) left++;
                bool failed = Mine.State == Mine.RunState.Failed && left == 0;
                yield return Shot(dir, "f32_mine_failed", 0.3f);
                yield return new WaitForSeconds(4f);
                bool kicked2 = WorldMap.At(player.transform.position).index == WorldMap.ValleyIndex;
                ch.data.level = lvKeep; ch.Recompute(); ch.hp = ch.stats.maxHP;
                bool mok = canEnter && started && done && looted && kicked && idle && second && failed && kicked2;
                log.AppendLine("H2 mine: canEnter=" + canEnter + " started=" + started + " mobs=" + inMine + "/" + expected + " done=" + done + " tier=" + Mine.TierName(Mine.Tier) + " looted=" + looted + " kicked=" + kicked + " idle=" + idle + " second=" + second + " timeUp=" + failed + " kicked2=" + kicked2 + (mok ? " OK" : " FAIL"));
            }

            // --- NPC a koryto u Stájníka, připomínka úkolu ---
            Npc stable = null;
            foreach (var n in world.npcs) if (n != null && n.kind == NpcKind.Stablemaster) stable = n;
            if (stable != null)
            {
                data.horseQuest = 0;
                player.TeleportTo(stable.transform.position + stable.transform.forward * 4f, stable.transform.eulerAngles.y + 180f);
                camRig.yaw = stable.transform.eulerAngles.y + 160f; camRig.pitch = 25f; camRig.distance = 9f;
                yield return Shot(dir, "f15_stable_trough_tracker", 1.5f);
                log.AppendLine("Stablemaster name: " + stable.npcName);
            }

            File.WriteAllText(Path.Combine(dir, "log.txt"), log.ToString());
            yield return new WaitForSeconds(0.5f);
            Application.Quit();
        }
    }
}
