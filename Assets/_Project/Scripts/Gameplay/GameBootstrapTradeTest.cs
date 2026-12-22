using System.Collections;
using System.IO;
using UnityEngine;

namespace M2
{
    /// <summary>
    /// Test obchodu mezi hráči (v0.12.3): -tradetest host|client &lt;dir&gt;.
    /// Hostitel nabídne 5 lektvarů a 300 lun, klient meč; obě strany potvrdí a po odpočtu se zkontrolují inventáře.
    /// Pak druhý obchod, který se zruší, když klient odejde dál než 10 m.
    /// </summary>
    public partial class GameBootstrap
    {
        const int TradePort = 7793;

        static int CountOf(LocalPlayer p, string id) => p.ch.inv.Count(id);
        static InvEntry EntryOf(LocalPlayer p, string id) { foreach (var e in p.ch.data.inventory) if (e.item.id == id) return e; return null; }

        IEnumerator TradeTest(string role, string dir)
        {
            Directory.CreateDirectory(dir);
            var log = new System.Text.StringBuilder();
            bool host = role == "host";
            var data = PlayerData.CreateNew(host ? "Kupec" : "Prodejce", 0);
            data.playTimeSeconds = 100;
            data.level = 20;
            data.yang = host ? 1000 : 500;
            string sword = DB.ForJob("crescent_sword", 0);
            if (host)
            {
                StartGame(-1, data, GameMode.Host, null, TradePort);
                player.ch.inv.Add(new ItemInstance("red_potion_s", 5));
                player.TeleportTo(new Vector3(0, 0, 4f), 0f);
                RemotePlayer rp = null;
                float t = 0f;
                while (t < 40f && rp == null) { t += 0.5f; yield return new WaitForSeconds(0.5f); foreach (var av in world.avatars) if (av is RemotePlayer r0) rp = r0; }
                log.AppendLine("HOST client=" + (rp != null));
                if (rp != null)
                {
                    // klient se postaví na (0, 0, 8); počkat, až tam jeho avatar u hostitele opravdu dojede
                    t = 0; while (t < 15f && rp != null && new Vector2(rp.Pos.x, rp.Pos.z - 8f).magnitude > 0.6f) { t += Time.deltaTime; yield return null; }
                    player.TeleportTo(new Vector3(0, 0, 5f), 0f);
                    yield return new WaitForSeconds(0.8f);
                    log.AppendLine("HOST distance to client=" + Vector3.Distance(player.Pos, rp.Pos).ToString("0.0"));
                    // 1) obchod, který proběhne
                    Trade.Invite(rp);
                    t = 0; while (t < 10f && !Trade.Active) { t += Time.deltaTime; yield return null; }
                    log.AppendLine("HOST trade open=" + Trade.Active);
                    var pe = EntryOf(player, "red_potion_s");
                    int hostBase = CountOf(player, "red_potion_s"), hostOffered = pe.item.count;
                    Trade.AddEntry(pe);
                    Trade.SetYang(300);
                    t = 0; while (t < 10f && Trade.theirs.Length == 0) { t += Time.deltaTime; yield return null; }
                    log.AppendLine("HOST sees offer=" + Trade.theirs.Length + (Trade.theirs.Length > 0 ? " " + Trade.theirs[0].id : ""));
                    yield return new WaitForSeconds(0.6f);
                    ScreenCapture.CaptureScreenshot(Path.Combine(dir, "trade_window.png"));
                    yield return new WaitForSeconds(0.4f);
                    // potvrzení a změna nabídky: změna musí potvrzení zrušit
                    Trade.Confirm();
                    t = 0; while (t < 5f && !Trade.myOk) { t += Time.deltaTime; yield return null; }
                    bool okBefore = Trade.myOk;
                    Trade.SetYang(250); Trade.SetYang(300);
                    t = 0; while (t < 2f && Trade.myOk) { t += Time.deltaTime; yield return null; }
                    log.AppendLine("HOST confirm=" + okBefore + " resetByChange=" + !Trade.myOk + (okBefore && !Trade.myOk ? " OK" : " FAIL"));
                    // v0.29.1: vypití lektvaru z nabídnuté hromádky nabídku znovu pošle a potvrzení zruší
                    yield return new WaitForSeconds(0.5f);
                    Trade.Confirm();
                    t = 0; while (t < 5f && !Trade.myOk) { t += Time.deltaTime; yield return null; }
                    okBefore = Trade.myOk && Trade.Active;
                    pe.item.count--; hostBase--; hostOffered--;
                    t = 0; while (t < 2f && Trade.myOk) { t += Time.deltaTime; yield return null; }
                    log.AppendLine("HOST stack change: confirm=" + okBefore + " reset=" + !Trade.myOk + " offering=" + hostOffered + (okBefore && !Trade.myOk ? " OK" : " FAIL"));
                    yield return new WaitForSeconds(0.5f);
                    Trade.Confirm();
                    t = 0; while (t < 15f && Trade.Active) { t += Time.deltaTime; yield return null; }
                    int pot = CountOf(player, "red_potion_s"), sw = CountOf(player, sword);
                    bool good = !Trade.Active && pot == hostBase - hostOffered && sw == 1 && player.ch.data.yang == 700;
                    log.AppendLine("HOST after trade potions=" + pot + " sword=" + sw + " yang=" + player.ch.data.yang + (good ? " OK" : " FAIL"));
                    // 2) obchod zrušený vzdáleností
                    yield return new WaitForSeconds(1.5f);
                    if (rp == null) { log.AppendLine("HOST FAIL client gone"); }
                    else player.TeleportTo(new Vector3(0, 0, 5f), 0f);
                    yield return new WaitForSeconds(0.5f);
                    if (rp != null) Trade.Invite(rp);
                    t = 0; while (t < 10f && !Trade.Active) { t += Time.deltaTime; yield return null; }
                    bool opened = Trade.Active;
                    t = 0; while (t < 15f && Trade.Active) { t += Time.deltaTime; yield return null; }
                    log.AppendLine("HOST distance cancel opened=" + opened + " closed=" + !Trade.Active + (opened && !Trade.Active ? " OK" : " FAIL"));
                }
                log.AppendLine("HOST done");
                File.WriteAllText(Path.Combine(dir, "trade_host_log.txt"), log.ToString());
                yield return new WaitForSeconds(1.5f);
                Application.Quit();
            }
            else
            {
                yield return new WaitForSeconds(5f);
                StartGame(-1, data, GameMode.Client, "127.0.0.1", TradePort);
                yield return new WaitForSeconds(1f);
                player.ch.inv.Add(new ItemInstance(sword, 1, 3));
                player.TeleportTo(new Vector3(0, 0, 8f), 180f);
                int round = 0, base0 = CountOf(player, "red_potion_s"), offered = 0;
                bool wasActive = false;
                float wait = 0f;
                while (wait < 120f && player != null && round < 2)
                {
                    wait += Time.deltaTime;
                    if (Social.pending != null && Social.pending.kind == "trade") { Social.Answer(true); log.AppendLine("CLIENT accepted trade " + (round + 1)); }
                    if (Trade.Active && round == 0) { wasActive = true; if (Trade.theirs.Length > 0) offered = Trade.theirs[0].count; }
                    if (Trade.Active && round == 0 && Trade.mine.Count == 0) { Trade.AddEntry(EntryOf(player, sword)); }
                    if (Trade.Active && round == 0 && Trade.theirs.Length > 0 && Trade.theirYang == 300 && !Trade.myOk && Trade.mine.Count > 0 && Trade.theirOk) Trade.Confirm();
                    if (round == 0 && !Trade.Active && wasActive)
                    {
                        int pot = CountOf(player, "red_potion_s"), sw = CountOf(player, sword);
                        bool good = pot == base0 + offered && offered > 0 && sw == 0 && player.ch.data.yang == 800;
                        log.AppendLine("CLIENT after trade offered=" + offered + " potions=" + pot + " sword=" + sw + " yang=" + player.ch.data.yang + (good ? " OK" : " FAIL"));
                        round = 1;
                    }
                    if (round == 1 && Trade.Active)
                    {
                        yield return new WaitForSeconds(1.5f);   // hostitel si mezitím ověří otevření
                        // druhý obchod: odejít daleko, hostitel ho musí zrušit
                        yield return new WaitForSeconds(1f);
                        player.TeleportTo(player.Pos + new Vector3(0, 0, 15f), 180f);
                        float w2 = 0f; while (w2 < 10f && Trade.Active) { w2 += Time.deltaTime; yield return null; }
                        log.AppendLine("CLIENT distance cancel closed=" + !Trade.Active + (!Trade.Active ? " OK" : " FAIL"));
                        round = 2;
                    }
                    yield return null;
                }
                if (round < 2) log.AppendLine("CLIENT FAIL round=" + round);
                yield return new WaitForSeconds(4f);   // hostitel dopíše log, než se klient odpojí
                log.AppendLine("CLIENT done");
                File.WriteAllText(Path.Combine(dir, "trade_client_log.txt"), log.ToString());
                yield return new WaitForSeconds(1f);
                Application.Quit();
            }
        }
    }
}
