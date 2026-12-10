using System.Collections;
using System.IO;
using UnityEngine;

namespace M2
{
    /// <summary>
    /// Test všech dovedností v souboji hráčů: -pvptest host|client &lt;složka&gt; -job N.
    /// Hostitel (povolání N) vyzve klienta na souboj a postupně použije každou dovednost obou skupin.
    /// U útočných dovedností musí soupeře aspoň jednou zasáhnout, u posil (buffů) se jen ověří, že proběhly.
    /// </summary>
    public partial class GameBootstrap
    {
        static readonly SkillId[] BuffSkills =
        {
            SkillId.SwordAura, SkillId.Berserk, SkillId.Blessing, SkillId.Reflect, SkillId.Stealth, SkillId.EnchantedBlade, SkillId.Fear,
            SkillId.EnchantedArmor, SkillId.DragonAid, SkillId.StrongBody, SkillId.Cure, SkillId.Swiftness, SkillId.AttackUp, SkillId.FeatherWalk, SkillId.DarkProtection,
        };

        IEnumerator PvpSkillTest(string role, string dir)
        {
            Directory.CreateDirectory(dir);
            var log = new System.Text.StringBuilder();
            var margs = System.Environment.GetCommandLineArgs();
            int ji = System.Array.IndexOf(margs, "-job"), job = 0;
            if (ji >= 0 && ji + 1 < margs.Length) int.TryParse(margs[ji + 1], out job);
            var data = PlayerData.CreateNew(role == "host" ? "Utocnik" : "Terc", role == "host" ? job : 0);
            data.playTimeSeconds = 100;
            data.level = 40;
            data.equipment[0] = new ItemInstance(DB.ForJob("crescent_sword", data.job), 1, 5);
            if (role == "host")
            {
                StartGame(-1, data, GameMode.Host, null, 7791);
                player.TeleportTo(new Vector3(0, 0, 4f), 0f);
                RemotePlayer rp = null;
                float t = 0f;
                while (t < 40f && rp == null) { t += 0.5f; yield return new WaitForSeconds(0.5f); foreach (var av in world.avatars) if (av is RemotePlayer r0) rp = r0; }
                log.AppendLine("HOST job=" + DB.JobName(job) + " client=" + (rp != null));
                if (rp != null)
                {
                    yield return new WaitForSeconds(2f);
                    player.TeleportTo(rp.Pos + new Vector3(0, 0, -3f), 0f);
                    Social.ChallengeDuel(rp);
                    t = 0; while (t < 10f && !Social.DuelActive) { t += Time.deltaTime; yield return null; }
                    log.AppendLine("HOST duel active=" + Social.DuelActive);
                    int ok = 0, fail = 0;
                    for (int g = 1; g <= 2 && Social.DuelActive; g++)
                    {
                        player.ch.data.skillGroup = g;
                        // ninja: Cesta Šípu potřebuje luk
                        if (job == DB.JobNinja) player.ch.data.equipment[0] = new ItemInstance(g == 2 ? "eagle_bow" : "cobra_dagger", 1, 5);
                        player.ch.Changed();
                        foreach (int si in DB.SkillsOf(job, g))
                        {
                            var s = (SkillId)si;
                            player.ch.data.skillLevels[si] = 20;
                            player.ch.Changed();
                            player.ch.sp = player.ch.stats.maxSP;
                            player.ch.hp = player.ch.stats.maxHP;
                            player.skillCd[si] = 0f;
                            // vždy stejné postavení: 3 m od soupeře, čelem k němu
                            player.TeleportTo(rp.Pos + new Vector3(0, 0, -3f), 0f);
                            // bez vybraného cíle: žádné běžné útoky, počítají se jen zásahy dovednosti
                            player.pvpTarget = null; player.attackTarget = null; player.selected = null;
                            yield return new WaitForSeconds(0.4f);
                            int hits0 = LocalPlayer.TestPvpHits;
                            float sp0 = player.ch.sp;
                            player.UseSkill(s);
                            bool cast = player.ch.sp < sp0;
                            float w = 0f;
                            while (w < 3f) { w += Time.deltaTime; player.ch.hp = player.ch.stats.maxHP; yield return null; }
                            int hits = LocalPlayer.TestPvpHits - hits0;
                            bool buff = System.Array.IndexOf(BuffSkills, s) >= 0;
                            bool good = cast && (buff || hits > 0);
                            if (good) ok++; else fail++;
                            log.AppendLine("  [" + DB.GroupName(job, g) + "] " + DB.Skills[si].name + ": cast=" + cast + " hits=" + hits + (buff ? " (buff)" : "") + (good ? " OK" : " FAIL"));
                            if (s == SkillId.Stealth) { player.ch.stealthTime = 0f; }
                        }
                    }
                    log.AppendLine("HOST pvp skills ok=" + ok + " fail=" + fail + " duelStillActive=" + Social.DuelActive);
                    Social.SendDuelQuit();
                }
                File.WriteAllText(Path.Combine(dir, "pvp_host_log.txt"), log.ToString());
                yield return new WaitForSeconds(1.5f);
                Application.Quit();
            }
            else
            {
                yield return new WaitForSeconds(5f);
                StartGame(-1, data, GameMode.Client, "127.0.0.1", 7791);
                yield return new WaitForSeconds(2f);
                if (player != null) player.TeleportTo(new Vector3(0, 0, 8f), 180f);
                float wait = 0f, taken = 0f; int hitsTaken = 0;
                float last = player != null ? player.ch.hp : 0f;
                while (wait < 160f && player != null && Net.I != null && Net.I.status.StartsWith(Loc.T("Připojeno")))
                {
                    wait += Time.deltaTime;
                    if (Social.pending != null) Social.Answer(true);
                    if (player.ch.hp < last - 0.5f) { hitsTaken++; taken += last - player.ch.hp; }
                    player.ch.hp = player.ch.stats.maxHP;   // terč nesmí prohrát
                    last = player.ch.hp;
                    yield return null;
                }
                log.AppendLine("CLIENT hits taken=" + hitsTaken + " damage=" + taken.ToString("0"));
                File.WriteAllText(Path.Combine(dir, "pvp_client_log.txt"), log.ToString());
                yield return new WaitForSeconds(0.5f);
                Application.Quit();
            }
        }
    }
}
