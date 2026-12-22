using System.Collections;
using System.IO;
using System.Text;
using UnityEngine;

namespace M2
{
    /// <summary>
    /// Test balancu (-balancetest složka): škálování buffů (starý → nový, i Lv 75 s P5), DPS těžkých zbraní proti původním číslům,
    /// šance kováře a EXP křivka Lv 50–75.
    /// Jen výpočty bez hraní, trvá pár sekund. Výsledek v log.txt.
    /// </summary>
    public partial class GameBootstrap
    {
        IEnumerator BalanceTest(string dir)
        {
            yield return null;
            Directory.CreateDirectory(dir);
            var log = new StringBuilder();
            bool ok = true;
            DB.Init();

            // 1) cíl z feedbacku: válečník Lv50, Záře čepele G5, zbraň s min. útokem ~200 → buff ≈ +200
            var pd = PlayerData.CreateNew("Test", DB.JobWarrior);
            pd.level = 50;
            pd.equipment[(int)EquipSlot.Weapon] = new ItemInstance("dragon_sword", 1, 7);
            var ch = new Character(pd);
            float power = DB.SkillPower(DB.SkillGMax);
            int wmin = ch.EquipStat(ScaleStat.Weapon);
            int aura = ch.SkillScaled(SkillId.SwordAura, 10 + power * 4);
            bool auraOk = Mathf.Abs(aura - wmin) <= wmin * 0.1f;
            ok &= auraOk;
            log.AppendLine("Aura target: weaponMin=" + wmin + " aura=" + aura + " (old " + (10 + power * 4) + ")" + (auraOk ? " OK" : " FAIL"));

            // 2) přehled buffů na Lv 10 / 30 / 50 s odpovídající zbraní a zbrojí
            var tiers = new[] { (10, "crescent_sword", "iron_plate", 3, 10), (30, "full_moon_sword", "tiger_plate", 5, 22), (50, "dragon_sword", "dragon_plate", 7, 26), (75, "seal_sword", "seal_plate", 9, 29) };
            foreach (var (lvl, w, a, plus, skl) in tiers)
            {
                pd.level = lvl;
                pd.equipment[(int)EquipSlot.Weapon] = new ItemInstance(w, 1, plus);
                pd.equipment[(int)EquipSlot.Armor] = new ItemInstance(a, 1, plus);
                ch.Recompute();
                float p = DB.SkillPower(skl);
                var sb = new StringBuilder("Lv" + lvl + " skill " + DB.SkillTierLabel(skl) + " weaponMin=" + ch.EquipStat(ScaleStat.Weapon) + " def=" + ch.EquipStat(ScaleStat.Defense) + ":");
                void Row(SkillId s, float baseV) { sb.Append(" " + s + " " + baseV + "->" + ch.SkillScaled(s, baseV)); }
                Row(SkillId.SwordAura, 10 + p * 4); Row(SkillId.EnchantedBlade, 8 + p * 3); Row(SkillId.AttackUp, 8 + p * 3);
                Row(SkillId.StrongBody, 15 + p * 3); Row(SkillId.Blessing, 10 + p * 3); Row(SkillId.EnchantedArmor, 12 + p * 3);
                Row(SkillId.Cure, 300 + p * 60); Row(SkillId.Fear, Mathf.Min(40, 10 + p));
                log.AppendLine(sb.ToString());
                // v0.10: buffy nesmí přerůst ani na Lv 75 s P5 (Záře čepele nejvýš ~1,25× min. útoku zbraně)
                if (lvl == 75)
                {
                    int wm = ch.EquipStat(ScaleStat.Weapon), au = ch.SkillScaled(SkillId.SwordAura, 10 + p * 4);
                    bool capOk = au <= wm * 1.25f && p == 35;
                    ok &= capOk;
                    log.AppendLine("Lv75 P5: power=" + p + " aura=" + au + " weaponMin=" + wm + " ratio=" + (au / (float)wm).ToString("0.00") + (capOk ? " OK" : " FAIL"));
                }
            }
            ok &= ch.SkillScaled(SkillId.Fear, 25) == 25 && ch.SkillScaled(SkillId.Berserk, 25) == 25;

            // 3) těžké zbraně: DPS postavy proti původní verzi (rychlost podle druhu, o 20 % menší útok zbraně)
            foreach (var (wid, job) in new[] { ("broad_sword", DB.JobWarrior), ("battle_sword", DB.JobWarrior), ("justice_sword", DB.JobSura), ("horn_bow", DB.JobNinja), ("storm_bow", DB.JobNinja) })
            {
                var d = DB.Item(wid);
                var wd = PlayerData.CreateNew("W", job); wd.level = Mathf.Max(1, d.level);
                wd.equipment[(int)EquipSlot.Weapon] = new ItemInstance(wid);
                var wc = new Character(wd);
                float dpsNew = (wc.stats.atkMin + wc.stats.atkMax) * 0.5f * wc.stats.attackSpeed;
                int sMin = d.atkMin, sMax = d.atkMax, sSpd = d.atkSpeed, sPer = d.atkPerPlus;
                d.atkMin = Mathf.RoundToInt(sMin / 1.2f); d.atkMax = Mathf.RoundToInt(sMax / 1.2f); d.atkSpeed = 0;
                wc.Recompute();
                float dpsOld = (wc.stats.atkMin + wc.stats.atkMax) * 0.5f * wc.stats.attackSpeed;
                d.atkMin = sMin; d.atkMax = sMax; d.atkSpeed = sSpd; d.atkPerPlus = sPer;
                float ratio = dpsNew / dpsOld;
                bool rOk = ratio > 0.93f && ratio < 1.04f;   // nemá být lepší, jen hrát jinak
                ok &= rOk;
                log.AppendLine("Heavy " + wid + " speed=" + d.AttackSpeed + "% dps new/old=" + ratio.ToString("0.000") + (rOk ? " OK" : " FAIL"));
            }

            // 4) kovář (v0.10): tabulka šancí a pravděpodobnost celé cesty +0 → +9 bez neúspěchu
            {
                var sb = new StringBuilder("Refine chances:");
                for (int i = 0; i < DB.RefineChance.Length; i++) sb.Append(" +" + i + "->" + (i + 1) + "=" + DB.RefineChance[i] + "%");
                double path = DB.RefinePathChance();
                bool rOk = DB.RefineChance.Length == DB.MaxPlus && path > 0.007 && path < 0.01;
                ok &= rOk;
                log.AppendLine(sb.ToString());
                log.AppendLine("Refine path +0->+9 without fail: " + (path * 100).ToString("0.00") + "% (old 0.12%)" + (rOk ? " OK" : " FAIL"));
            }

            // 5) EXP křivka: kolik zabití monstra odpovídajícího levelu na jeden level (v0.10.1: Lv 50–75 mezi 60 a 200 zabitími)
            long total = 0;
            foreach (var (lv, mob) in new[] { (30, "orc_scout"), (40, "orc_hunter"), (45, "orc_veteran"), (50, "orc_ash_guard"), (55, "rune_warden"), (59, "temple_reaper"), (60, "wood_sprout"), (65, "wood_sporeling"), (70, "wood_bear"), (74, "wood_elder") })
            {
                var m = DB.Mob(mob);
                long perKill = (long)(m.exp * DB.MobExpRate(m.level) * Character.ExpLevelFactor(lv, m.level));
                long need = DB.ExpToNext(lv);
                long kills = need / System.Math.Max(1L, perKill);
                bool kOk = lv < 50 || (kills >= 60 && kills <= 200);
                ok &= kOk;
                log.AppendLine("Exp Lv" + lv + ": need=" + need.ToString("N0") + " per " + mob + "=" + perKill.ToString("N0") + " kills=" + kills + (lv >= 50 ? (kOk ? " OK" : " FAIL") : ""));
            }
            // v0.20.0 (Q1): Lv 10–49, monstrum zhruba na levelu hráče – s bonusem ×2 od Lv 20 má být na level 30–220 zabití (dřív až 420)
            foreach (var (lv, mob) in new[] { (10, "red_boar"), (15, "grizzly"), (20, "oath_soldier"), (25, "savage_minion"), (30, "savage_general"), (35, "orc_scout"), (40, "orc_hunter"), (45, "orc_brute"), (49, "orc_raider") })
            {
                var m = DB.Mob(mob);
                if (m == null) { log.AppendLine("Exp Lv" + lv + ": mob " + mob + " missing FAIL"); ok = false; continue; }
                long perKill = (long)(m.exp * DB.MobExpRate(m.level) * Character.ExpLevelFactor(lv, m.level));
                long kills = DB.ExpToNext(lv) / System.Math.Max(1L, perKill);
                bool kOk = kills >= 30 && kills <= 220;
                ok &= kOk;
                log.AppendLine("Exp mid Lv" + lv + " (" + mob + " Lv" + m.level + ", bonus x" + DB.MidMobExpBonus(m.level).ToString("0.00") + "): kills=" + kills + (kOk ? " OK" : " FAIL"));
            }
            // v0.20.0 (Q1): úkoly – odměna v podílech levelu (příběh 0,2–2, vedlejší 0,45, denní 0,35)
            {
                var sb = new StringBuilder("Quest rewards (levels): ");
                bool qOk = true;
                foreach (var q in Quests.List)
                {
                    double f = q.rewardExp / (double)DB.ExpToNext(q.minLevel);
                    if (f < 0.15 || f > 2.05) qOk = false;
                    sb.Append(q.minLevel).Append(':').Append(f.ToString("0.0#")).Append(' ');
                }
                ok &= qOk;
                log.AppendLine(sb + (qOk ? " OK" : " FAIL"));
            }
            for (int lv = 50; lv < 75; lv++) total += DB.ExpToNext(lv);
            log.AppendLine("Exp total Lv50->75=" + total.ToString("N0"));

            log.AppendLine(ok ? "ALL BALANCE CHECKS PASSED" : "BALANCE CHECKS FAILED");
            File.WriteAllText(Path.Combine(dir, "log.txt"), log.ToString());
            Application.Quit();
        }
    }
}
