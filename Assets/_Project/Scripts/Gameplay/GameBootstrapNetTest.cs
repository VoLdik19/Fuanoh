using System.Collections;
using System.IO;
using UnityEngine;

namespace M2
{
    /// <summary>
    /// Test hry přes internet (v0.13.0): -nettest host|client &lt;dir&gt; [relay url]. Potřebuje běžící relay (Tools/relay/relay.py).
    /// Hostitel založí místnost a kód zapíše do souboru, klient se kódem připojí. Pak: výpadek klienta a návrat jako stejná postava,
    /// teleport (hostitel ho vrátí), zásah za 9 999 999 (strop poškození) a zahlcení zprávami (vyhození bez návratu).
    /// </summary>
    public partial class GameBootstrap
    {
        IEnumerator NetTest(string role, string dir, string url)
        {
            Directory.CreateDirectory(dir);
            var log = new System.Text.StringBuilder();
            bool host = role == "host";
            string roomFile = Path.Combine(dir, "room.txt"), mobFile = Path.Combine(dir, "mob.txt");
            var data = PlayerData.CreateNew(host ? "Hostitel" : "Klient", 0);
            data.playTimeSeconds = 100;
            data.level = 8;
            data.equipment[0] = new ItemInstance("crescent_sword", 1, 2);
            yield return null;   // MenuUI.Start načte PlayerPrefs až po startu testu – nastavit menu potom
            menu.relay = true;
            menu.relayUrl = url;
            menu.publicRoom = host;   // M5: hostitel je veřejný, klient ho najde v seznamu
            float t;
            if (host)
            {
                if (File.Exists(roomFile)) File.Delete(roomFile);
                if (File.Exists(mobFile)) File.Delete(mobFile);
                StartGame(-1, data, GameMode.Host, null, 0);
                string code = Net.I != null ? Net.I.roomCode : null;
                log.AppendLine("HOST room=" + code + (string.IsNullOrEmpty(code) ? " FAIL" : " OK"));
                if (!string.IsNullOrEmpty(code)) File.WriteAllText(roomFile, code);
                RemotePlayer rp = null;
                t = 0; while (t < 40f && rp == null) { t += 0.5f; yield return new WaitForSeconds(0.5f); foreach (var av in world.avatars) if (av is RemotePlayer r0) rp = r0; }
                int cid = rp != null ? rp.playerId : -1;
                log.AppendLine("HOST client id=" + cid + (rp != null ? " OK" : " FAIL"));
                // výpadek: postava čeká jako duch, po návratu je to stejný hráč
                t = 0; while (t < 30f && Net.I.lostCount == 0) { t += Time.deltaTime; yield return null; }
                // rychlý návrat může hostitel poznat až při převzetí postavy (GhostCount je pak 0) – proto počítadlo
                log.AppendLine("HOST connection lost=" + Net.I.lostCount + " ghosts=" + Net.I.GhostCount + (Net.I.lostCount == 1 ? " OK" : " FAIL"));
                t = 0; while (t < 40f && Net.I.GhostCount > 0) { t += Time.deltaTime; yield return null; }
                yield return new WaitForSeconds(1f);
                bool same = rp != null && rp.playerId == cid && !rp.hidden && Net.I.PlayerCount == 2;
                log.AppendLine("HOST resumed same player=" + same + (same ? " OK" : " FAIL"));
                // O12: komprese – úspora za poslední sekundu (stav ~700 monster)
                yield return new WaitForSeconds(1.2f);
                log.AppendLine("HOST net out=" + Net.I.NetOutKBs.ToString("0.0") + " kB/s saving=" + Net.I.NetSaving.ToString("0") + " %" + (Net.I.NetSaving > 25f || Net.I.NetOutKBs < 8f ? " OK" : " FAIL"));
                // v0.15.0 (O9): úplný stav monster jen v dosahu klienta
                log.AppendLine("HOST interest full sent=" + Net.I.LastFullSent + " of " + Net.I.LastFullTotal + (Net.I.LastFullSent > 0 && Net.I.LastFullSent < Net.I.LastFullTotal ? " OK" : " FAIL"));
                // teleport klienta: avatar u hostitele se nesmí přesunout daleko
                float maxJump = 0f; Vector3 basePos = rp != null ? rp.Pos : Vector3.zero;
                t = 0; while (t < 15f && !Net.I.cheatLog.Contains("pohyb")) { t += Time.deltaTime; if (rp != null) maxJump = Mathf.Max(maxJump, Vector3.Distance(rp.Pos, basePos)); yield return null; }
                bool tpOk = Net.I.cheatLog.Contains("pohyb") && maxJump < 40f;
                log.AppendLine("HOST teleport rejected=" + Net.I.cheatLog.Contains("pohyb") + " maxJump=" + maxJump.ToString("0.0") + (tpOk ? " OK" : " FAIL"));
                // metin vedle klienta – klient na něj pošle podvržený zásah
                Monster metin = rp != null ? world.SpawnMonster("metin_sorrow", WorldMap.GroundAt(rp.Pos + new Vector3(3f, 0, 0)), null) : null;
                if (metin != null) File.WriteAllText(mobFile, metin.id.ToString());
                t = 0; while (t < 20f && !Net.I.cheatLog.Contains("nad strop")) { t += Time.deltaTime; yield return null; }
                bool capOk = Net.I.cheatLog.Contains("nad strop");
                log.AppendLine("HOST damage capped=" + capOk + (capOk ? " OK" : " FAIL"));
                // M6: soukromá zpráva od klienta
                t = 0; while (t < 20f && Social.lastWhisper != "Klient") { t += Time.deltaTime; yield return null; }
                log.AppendLine("HOST whisper from=" + Social.lastWhisper + (Social.lastWhisper == "Klient" ? " OK" : " FAIL"));
                // zahlcení: vyhozen hned, bez čekání na návrat
                t = 0; while (t < 20f && Net.I.PlayerCount > 1) { t += Time.deltaTime; yield return null; }
                bool kicked = Net.I.PlayerCount == 1 && Net.I.GhostCount == 0;
                log.AppendLine("HOST flooder kicked=" + kicked + (kicked ? " OK" : " FAIL"));
                log.AppendLine("HOST cheats=" + Net.I.cheatCount + " (" + Net.I.cheatLog + ")");
                File.WriteAllText(Path.Combine(dir, "net_host_log.txt"), log.ToString());
                yield return new WaitForSeconds(1f);
                Application.Quit();
            }
            else
            {
                t = 0; while (t < 40f && !File.Exists(roomFile)) { t += 0.5f; yield return new WaitForSeconds(0.5f); }
                string code = File.Exists(roomFile) ? File.ReadAllText(roomFile).Trim() : "";
                // M5: místnost musí být v seznamu veřejných her
                menu.RefreshPublic();
                yield return null;
                t = 0; while (t < 8f && menu.PublicLoading) { t += Time.deltaTime; yield return null; }
                var found = System.Array.Find(menu.PublicRoomsList, pr => pr.code == code);
                menu.roomCode = code;   // menu si při startu načítá poslední kód z PlayerPrefs – nastavit až těsně před připojením
                log.AppendLine("CLIENT public list=" + menu.PublicRoomsList.Length + " found=" + (found != null ? found.name + " Lv" + found.level + " " + found.players + "/" + found.max : "-") + (found != null && found.name == "Hostitel" && found.level == 8 ? " OK" : " FAIL"));
                StartGame(-1, data, GameMode.Client, null, 0);
                t = 0; while (t < 15f && (player == null || player.playerId == 0)) { t += Time.deltaTime; yield return null; }
                int myId = player != null ? player.playerId : 0;
                log.AppendLine("CLIENT joined code=" + menu.roomCode + " id=" + myId + (myId > 1 ? " OK" : " FAIL") + " | " + (Net.I != null ? Net.I.status : ""));
                yield return new WaitForSeconds(3f);
                // 1) výpadek spojení a automatický návrat
                Net.I.TestDropConnection();
                t = 0; while (t < 3f && !Net.I.reconnecting) { t += Time.deltaTime; yield return null; }
                bool wasReconnecting = Net.I.reconnecting;
                t = 0; while (t < 30f && Net.I.resumedCount == 0) { t += Time.deltaTime; yield return null; }
                bool back = Net.I.role == NetRole.Client && player != null && player.playerId == myId && Net.I.resumedCount == 1;
                log.AppendLine("CLIENT reconnecting=" + wasReconnecting + " resumed id=" + (player != null ? player.playerId : 0) + (back && wasReconnecting ? " OK" : " FAIL"));
                yield return new WaitForSeconds(2f);
                // 2) teleport 250 m – hostitel ho nepřijme a vrátí nás zpět
                if (player != null)
                {
                    Vector3 start = player.Pos;
                    Vector3 target = start + new Vector3(0, 0, 250f);
                    if (HostGuard.NearSafePoint(target)) target = start + new Vector3(250f, 0, 0);
                    player.TeleportTo(WorldMap.GroundAt(target), 0f);
                    t = 0; while (t < 6f && Net.I.fixCount == 0) { t += Time.deltaTime; yield return null; }
                    yield return new WaitForSeconds(0.3f);
                    float d = Vector3.Distance(player.Pos, start);
                    log.AppendLine("CLIENT teleport fixes=" + Net.I.fixCount + " back dist=" + d.ToString("0.0") + (Net.I.fixCount > 0 && d < 20f ? " OK" : " FAIL"));
                }
                // 3) podvržený zásah
                t = 0; while (t < 25f && !File.Exists(mobFile)) { t += 0.5f; yield return new WaitForSeconds(0.5f); }
                int mobId = 0;
                if (File.Exists(mobFile)) int.TryParse(File.ReadAllText(mobFile).Trim(), out mobId);
                Net.I.TestSendRaw("hit", new HitMsg { mob = mobId, dmg = 9999999, knock = 0 });
                log.AppendLine("CLIENT cheat hit sent mob=" + mobId + (mobId > 0 ? " OK" : " FAIL"));
                yield return new WaitForSeconds(3f);
                // žádný další (nechtěný) výpadek kromě toho vynuceného
                log.AppendLine("CLIENT resumes total=" + Net.I.resumedCount + " monsters=" + world.monsters.Count + (Net.I.resumedCount == 1 ? " OK" : " FAIL"));
                // M6: přítel online a soukromá zpráva přes hostitele
                gameUI.AddFriend("Hostitel");
                Social.Whisper("Hostitel", "ahoj z klienta");
                t = 0; while (t < 6f && Social.lastWhisper != "Hostitel") { t += Time.deltaTime; yield return null; }
                yield return new WaitForSeconds(1.2f);
                bool wOk = Social.lastWhisper == "Hostitel" && gameUI.IsFriend("hostitel") && gameUI.IsOnline("Hostitel");
                log.AppendLine("CLIENT whisper echo=" + Social.lastWhisper + " friendOnline=" + gameUI.IsOnline("Hostitel") + (wOk ? " OK" : " FAIL"));
                // 4) zahlcení zprávami → vyhození bez pokusu o návrat
                for (int i = 0; i < 900; i++) Net.I.TestSendRaw("zzz", null);
                t = 0; while (t < 10f && Net.I.role == NetRole.Client) { t += Time.deltaTime; yield return null; }
                yield return new WaitForSeconds(0.5f);
                bool kicked = Net.I.role == NetRole.None && !Net.I.reconnecting;
                log.AppendLine("CLIENT kicked=" + kicked + " status=" + Net.I.status + (kicked ? " OK" : " FAIL"));
                File.WriteAllText(Path.Combine(dir, "net_client_log.txt"), log.ToString());
                yield return new WaitForSeconds(1f);
                Application.Quit();
            }
        }
    }
}
