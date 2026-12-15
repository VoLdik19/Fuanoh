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
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-looktest") >= 0)
            {
                yield return LookTest(dir, log);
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
