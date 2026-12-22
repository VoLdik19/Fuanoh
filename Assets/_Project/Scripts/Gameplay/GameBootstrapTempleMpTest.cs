using System.Collections;
using System.IO;
using UnityEngine;

namespace M2
{
    /// <summary>
    /// Test chrámu pro 2 hráče (v0.10): -mptempletest host|client &lt;složka&gt;. Oba vstoupí do chrámu a jdou do Síně pák.
    /// 1. kolo: hostitel přepne páku sám → dveře zůstanou zavřené (v partě musí obě páky naráz).
    /// 2. kolo: hostitel přepne páku 0, klient hned po zprávě od hostitele páku 1 → dveře se otevřou u obou.
    /// Pak oba sestoupí do svatyně, hostitel zabije Kharzula a oba si otevřou truhlu. Chyby = řádky „FAIL“.
    /// </summary>
    public partial class GameBootstrap
    {
        IEnumerator TempleMpTest(string role, string dir)
        {
            Directory.CreateDirectory(dir);
            var log = new System.Text.StringBuilder();
            void Check(bool ok, string what) => log.AppendLine((ok ? "ok   " : "FAIL ") + what);
            bool host = role == "host";
            var data = PlayerData.CreateNew(host ? "Hostitel" : "Klient", host ? 0 : 1);
            data.playTimeSeconds = 100; data.level = 70; data.templeUnlocked = true;
            data.equipment[0] = new ItemInstance(DB.ForJob("seal_sword", data.job), 1, 7);
            data.equipment[1] = new ItemInstance("seal_plate", 1, 7);
            if (host) StartGame(-1, data, GameMode.Host, null, 7792);
            else
            {
                yield return new WaitForSeconds(6f);
                StartGame(-1, data, GameMode.Client, "127.0.0.1", 7792);
            }
            yield return new WaitForSeconds(3f);
            if (player == null) { log.AppendLine("FAIL no player"); File.WriteAllText(Path.Combine(dir, "temple_" + role + "_log.txt"), log.ToString()); Application.Quit(); yield break; }
            gameUI.TestClose();

            // vstup pečetí
            player.TeleportTo(OrcValleyBuilder.TempleStairs, 0f);
            yield return Heal(2f);
            Check(WorldMap.At(player.transform.position).IsTemple, role + " entered temple through seal");
            // do Síně pák: hostitel k páce 0, klient k páce 1
            var lever = Temple.W(Temple.LeverLocal[host ? 0 : 1]) + new Vector3(0, 0, 2.5f);
            player.TeleportTo(lever, 180f);
            camRig.yaw = 0f; camRig.pitch = 24f; camRig.distance = 18f;
            float t = 0f;
            while (t < 30f && Temple.PlayersOnFloor(2) < 2) { t += Time.deltaTime; yield return null; }
            log.AppendLine(role + " both players on floor 2 after " + t.ToString("0.0") + "s window=" + Temple.LeverWindow);
            Check(Temple.PlayersOnFloor(2) >= 2 && Mathf.Approximately(Temple.LeverWindow, Temple.LeverWindowParty), role + " party lever window");
            yield return Heal(host ? 4f : 1.5f);   // klient musí páku sledovat dřív, než za ni hostitel zatáhne

            if (host)
            {
                // 1. kolo: sám → zavřeno
                Temple.levers[0].Pull(player);
                yield return Heal(4f);
                Check(!Temple.DoorOpen, "host: one lever alone keeps door closed");
                yield return Heal(2f);
                // 2. kolo: klient odpoví na druhé přepnutí
                Temple.levers[0].Pull(player);
                t = 0f; while (t < 6f && !Temple.DoorOpen) { t += Time.deltaTime; if (!player.IsDead) player.ch.hp = player.ch.stats.maxHP; yield return null; }
                Check(Temple.DoorOpen, "host: both levers together open door (" + t.ToString("0.0") + "s)");
            }
            else
            {
                int ups = 0; bool was = Temple.LeverOn(0);
                t = 0f;
                while (t < 25f && ups < 2)
                {
                    t += Time.deltaTime;
                    bool on = Temple.LeverOn(0);
                    if (on && !was) ups++;
                    was = on;
                    if (!player.IsDead) player.ch.hp = player.ch.stats.maxHP;
                    yield return null;
                }
                log.AppendLine("client saw host lever pulls=" + ups);
                Check(ups == 2 && !Temple.DoorOpen, "client: door closed after host's solo pull");
                Temple.levers[1].Pull(player);
                t = 0f; while (t < 5f && !Temple.DoorOpen) { t += Time.deltaTime; if (!player.IsDead) player.ch.hp = player.ch.stats.maxHP; yield return null; }
                Check(Temple.DoorOpen, "client: door open (synced from host)");
            }
            yield return Heal(1.5f);
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, "temple_" + role + "_door.png"));
            yield return Heal(0.5f);

            // svatyně a Kharzul
            player.TeleportTo(Temple.W(Temple.BossLocal) + new Vector3(host ? -4f : 4f, 0, -16f), 0f);
            camRig.yaw = 0f; camRig.pitch = 26f; camRig.distance = 20f;
            t = 0f;
            while (t < 20f && Temple.PlayersOnFloor(3) < 2) { t += Time.deltaTime; yield return null; }
            Check(Temple.PlayersOnFloor(3) >= 2, role + " both players in sanctum");
            yield return Heal(3f);
            Monster boss = null;
            foreach (var m in world.monsters.Values) if (m != null && !m.dead && m.def.id == Temple.BossId) boss = m;
            Check(boss != null, role + " sees boss");
            if (host && boss != null)
            {
                float mul = Temple.BossDamageTakenMul();
                log.AppendLine("host: boss damage taken mul with 2 players=" + mul.ToString("0.00"));
                Check(mul < 0.8f, "host: boss resistance scales with players");
                boss.SetTarget(player, false);
                yield return Heal(4f);
                boss.ApplyDamage(boss.hp + 1000000, player, 0f);
            }
            t = 0f;
            while (t < 20f && DungeonChest.CurrentTemple == null) { t += Time.deltaTime; if (!player.IsDead) player.ch.hp = player.ch.stats.maxHP; yield return null; }
            Check(DungeonChest.CurrentTemple != null && DungeonChest.CurrentTemple.Lootable, role + " chest spawned and lootable");
            Check(data.templeBossReadyAt <= Temple.Now, role + " no sanctum cooldown (v0.20.0)");
            if (DungeonChest.CurrentTemple != null)
            {
                long y0 = data.yang; int inv0 = data.inventory.Count;
                player.TeleportTo(DungeonChest.CurrentTemple.transform.position + new Vector3(host ? -2f : 2f, 0, -3f), 0f);
                yield return Heal(1f);
                DungeonChest.CurrentTemple.Open(player);
                yield return Heal(1f);
                log.AppendLine(role + " chest: yang +" + (data.yang - y0) + " items " + inv0 + "->" + data.inventory.Count);
                Check(data.yang > y0 && data.inventory.Count > inv0, role + " got chest loot");
                ScreenCapture.CaptureScreenshot(Path.Combine(dir, "temple_" + role + "_chest.png"));
                yield return Heal(0.5f);
            }
            log.AppendLine(role + " done");
            File.WriteAllText(Path.Combine(dir, "temple_" + role + "_log.txt"), log.ToString());
            // hostitel počká na klienta, ať se mu neodpojí uprostřed
            yield return new WaitForSeconds(host ? 8f : 1f);
            Application.Quit();
        }
    }
}
