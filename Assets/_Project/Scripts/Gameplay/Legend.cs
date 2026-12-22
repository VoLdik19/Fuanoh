using UnityEngine;

namespace M2
{
    /// <summary>
    /// v0.28.0 (H3): legendární zbraň od kováře. Každé povolání má jednu (ninja dýky nebo luk) a zbraň roste s hráčem:
    /// 3 stupně (Lv 40 / 52 / 63) podle poražených bossů a kamenů Fuanoh. Při povýšení se změní id předmětu na místě,
    /// takže vylepšení, bonusy i drahokamy zůstanou.
    /// Útok má jako běžné zbraně stejného levelu; navíc občas uvolní vlastní efekt (<see cref="Strike"/>, zhruba +5 % poškození).
    /// Je vázaná k postavě (nejde prodat, vyhodit, vyměnit ani uložit do skladu) a nepovedené vylepšení ji nezničí, jen ubere 1 stupeň.
    /// </summary>
    public static class Legend
    {
        public const string Key = "legend";
        public const int MaxTier = 3, SwapCost = 50000, ReforgeCost = 100000;

        public struct Step { public int level, bosses, metins, hard, minMob, ore, yang; public string extra; public int extraN; }
        public static readonly Step[] Steps =
        {
            new Step { level = 40, bosses = 3, metins = 10, minMob = 25, ore = 15, yang = 150000, extra = "precious_gem", extraN = 1 },
            new Step { level = 52, bosses = 6, metins = 18, minMob = 40, ore = 25, yang = 400000, extra = "precious_gem", extraN = 3 },
            new Step { level = 63, bosses = 10, metins = 25, hard = 1, minMob = 45, ore = 40, yang = 900000, extra = "reinforce_item", extraN = 5 },
        };

        public static bool Is(string id) => id != null && id.StartsWith("legend_");
        public static bool Bound(ItemInstance it) => it != null && Is(it.id);
        public static int TierOf(string id) => Is(id) ? id[id.Length - 1] - '0' : 0;
        static string Kind(string id) => id.Substring(0, id.Length - 1);   // legend_sword_

        /// <summary>Druh zbraně pro povolání; ninja lučištník (2. cesta) dostane luk.</summary>
        public static string DefaultKind(PlayerData d)
            => d.job == DB.JobWarrior ? "legend_sword_" : d.job == DB.JobShaman ? "legend_fan_" : d.job == DB.JobSura ? "legend_blade_" : d.skillGroup == 2 ? "legend_bow_" : "legend_dagger_";

        /// <summary>Další stupeň, na kterém hráč pracuje (0–2), nebo -1 = hotovo.</summary>
        public static int Next(PlayerData d) => d.legendTier < MaxTier ? d.legendTier : -1;

        public static bool KillsDone(PlayerData d)
        {
            int n = Next(d);
            if (n < 0) return false;
            var s = Steps[n];
            return d.legendBoss >= s.bosses && d.legendMetin >= s.metins && d.legendHard >= s.hard;
        }

        /// <summary>Zbraň, kterou má hráč na sobě nebo v inventáři.</summary>
        public static ItemInstance Find(PlayerData d)
        {
            foreach (var e in d.equipment) if (Bound(e)) return e;
            foreach (var e in d.inventory) if (Bound(e.item)) return e.item;
            return null;
        }

        public static bool Accept(LocalPlayer p)
        {
            var d = p.ch.data; int n = Next(d);
            if (n < 0 || d.legendActive || d.level < Steps[n].level) return false;
            d.legendActive = true; d.legendBoss = d.legendMetin = d.legendHard = 0;
            p.ch.Msg(n == 0 ? Loc.T("Úkol přijat: Legendární zbraň.") : Loc.T("Úkol přijat: Legendární zbraň sílí."), new Color(1f, 0.85f, 0.4f));
            Sfx.Play(SfxId.Equip, 0.7f);
            p.ch.Changed();
            return true;
        }

        public static void OnKill(LocalPlayer p, MobDef m)
        {
            var d = p.ch.data;
            if (!d.legendActive || Next(d) < 0) return;
            var s = Steps[Next(d)];
            if (m.level < s.minMob) return;
            bool was = KillsDone(d);
            if (m.isBoss && d.legendBoss < s.bosses) { d.legendBoss++; Say(p, Loc.T("bossové"), d.legendBoss, s.bosses); }
            else if (m.isMetin && d.legendMetin < s.metins) { d.legendMetin++; Say(p, Loc.T("kameny Fuanoh"), d.legendMetin, s.metins); }
            if (!was && KillsDone(d)) Ready(p);
        }

        public static void OnHardChest(LocalPlayer p)
        {
            var d = p.ch.data;
            if (!d.legendActive || Next(d) < 0) return;
            var s = Steps[Next(d)];
            if (d.legendHard >= s.hard) return;
            bool was = KillsDone(d);
            d.legendHard++; Say(p, Loc.T("truhly z těžkých dungeonů"), d.legendHard, s.hard);
            if (!was && KillsDone(d)) Ready(p);
        }

        static void Say(LocalPlayer p, string what, int n, int of) => p.ch.Msg(Loc.T("Legendární zbraň – ") + what + ": " + n + "/" + of, new Color(1f, 0.85f, 0.4f));
        static void Ready(LocalPlayer p) => p.ch.Msg(Loc.T("Zbraň může být ukována! Přines kováři materiál."), new Color(1f, 0.85f, 0.4f));

        /// <summary>Ukuje první stupeň nebo povýší zbraň. Vrací false a důvod.</summary>
        public static bool Forge(LocalPlayer p, out string why)
        {
            why = null;
            var ch = p.ch; var d = ch.data; int n = Next(d);
            if (n < 0 || !d.legendActive || !KillsDone(d)) { why = Loc.T("Úkol ještě není splněný."); return false; }
            var s = Steps[n];
            if (d.yang < s.yang) { why = Loc.T("Nemáš dost lun."); return false; }
            if (ch.inv.Count("mat_black_ore") < s.ore || ch.inv.Count(s.extra) < s.extraN) { why = Loc.T("Chybí materiál."); return false; }
            var have = Find(d);
            ItemInstance made = null;
            if (n > 0 && have == null) { why = Loc.T("Nemáš u sebe svou legendární zbraň."); return false; }
            if (n == 0)
            {
                made = new ItemInstance(DefaultKind(d) + "1");
                if (!ch.inv.HasSpaceFor(made)) { why = Loc.T("Inventář je plný."); return false; }
            }
            d.yang -= s.yang;
            ch.inv.Remove("mat_black_ore", s.ore);
            ch.inv.Remove(s.extra, s.extraN);
            if (n == 0) ch.inv.Add(made);
            else { have.id = Kind(have.id) + (n + 1); made = have; }
            d.legendTier = n + 1; d.legendActive = false; d.legendBoss = d.legendMetin = d.legendHard = 0;
            Celebrate(p, made);
            return true;
        }

        /// <summary>Ninja: překování nasazených dýk na luk a zpět (velikost se liší, proto jen nasazená zbraň).</summary>
        public static bool Swap(LocalPlayer p, out string why)
        {
            why = null;
            var d = p.ch.data; var it = d.equipment[(int)EquipSlot.Weapon];
            if (d.job != DB.JobNinja || !Bound(it)) { why = Loc.T("Nejdřív si legendární zbraň nasaď."); return false; }
            if (d.yang < SwapCost) { why = Loc.T("Nemáš dost lun."); return false; }
            d.yang -= SwapCost;
            it.id = (Kind(it.id) == "legend_bow_" ? "legend_dagger_" : "legend_bow_") + TierOf(it.id);
            Celebrate(p, it);
            return true;
        }

        /// <summary>Pojistka: zbraň, o kterou hráč přišel, vykove kovář znovu (+0, bez bonusů).</summary>
        public static bool Reforge(LocalPlayer p, out string why)
        {
            why = null;
            var d = p.ch.data;
            if (d.legendTier < 1 || Find(d) != null) { why = Loc.T("Zbraň máš u sebe."); return false; }
            if (d.yang < ReforgeCost) { why = Loc.T("Nemáš dost lun."); return false; }
            var it = new ItemInstance(DefaultKind(d) + d.legendTier);
            if (!p.ch.inv.HasSpaceFor(it)) { why = Loc.T("Inventář je plný."); return false; }
            d.yang -= ReforgeCost;
            p.ch.inv.Add(it);
            Celebrate(p, it);
            return true;
        }

        static void Celebrate(LocalPlayer p, ItemInstance it)
        {
            p.ch.Msg(Loc.T("Kovář ukoval: ") + it.DisplayName, UIStyle.goldC);
            Sfx.Play(SfxId.Refine);
            SkillFX.Pillar(p.transform.position, Color(it.id), 1.4f, 7f, 1.2f);
            SkillFX.Sparks(p.transform.position + Vector3.up * 1.4f, Color(it.id), 40, 6f, 0.9f);
            p.ch.Recompute();
            p.ch.Changed();
        }

        // ------------------------------------------------------------------ efekt úderu
        public static int KindIndex(string id) => id.StartsWith("legend_sword") ? 0 : id.StartsWith("legend_blade") ? 1 : id.StartsWith("legend_dagger") ? 2 : id.StartsWith("legend_bow") ? 3 : 4;
        static readonly Color[] colors = { new Color(1f, 0.8f, 0.35f), new Color(0.72f, 0.4f, 1f), new Color(0.4f, 1f, 0.88f), new Color(0.45f, 1f, 0.6f), new Color(0.55f, 0.82f, 1f) };
        static Color Color(string id) => colors[KindIndex(id)];

        /// <summary>Každý kolikátý zásah a jak silný (podíl zásahu) podle stupně.</summary>
        public static int EveryHits(int tier) => 9 - tier;
        public static float Power(int tier) => 0.3f + 0.05f * tier;
        public const int FxBase = 120;

        static int hits; static float nextAt;
        public static int TestStrikes;

        /// <summary>Lokální hráč zasáhl monstrum: počítá údery a občas přidá efekt zbraně.</summary>
        public static void OnHit(LocalPlayer p, Monster m, int dmg)
        {
            var w = p.ch.data.equipment[(int)EquipSlot.Weapon];
            if (!Bound(w)) return;
            int tier = Mathf.Max(1, TierOf(w.id));
            if (++hits < EveryHits(tier) || Time.time < nextAt) return;
            hits = 0; nextAt = Time.time + 1f;
            TestStrikes++;
            int kind = KindIndex(w.id);
            Strike(kind, p.transform, m.transform.position);
            Net.I?.SendFx(p, FxBase + kind);
            World.I.HitMonster(m, Mathf.Max(1, Mathf.RoundToInt(dmg * Power(tier))), false, p, 0f);
        }

        /// <summary>Obraz efektu na místě zásahu (i u ostatních hráčů).</summary>
        public static void Strike(int kind, Transform owner, Vector3 at)
        {
            kind = Mathf.Clamp(kind, 0, colors.Length - 1);
            var c = colors[kind];
            Vector3 mid = at + Vector3.up;
            switch (kind)
            {
                case 0: SkillFX.Pillar(at, c, 0.7f, 5f, 0.6f); SkillFX.Sparks(mid, c, 18, 5f, 0.5f); break;                    // paprsek úsvitu
                case 1: SkillFX.Ground(at, c, 0.4f, 2.6f, 0.6f); SkillFX.Motes(mid, c, 16, 0.9f, 2.2f, 0.8f); break;            // fialový žár
                case 2: SkillFX.Zap(at + new Vector3(-0.9f, 1.8f, 0.3f), at + new Vector3(0.9f, 0.3f, -0.3f), c, 0.16f, 0.3f, 2);
                        SkillFX.Zap(at + new Vector3(0.9f, 1.8f, 0.3f), at + new Vector3(-0.9f, 0.3f, -0.3f), c, 0.16f, 0.35f, 2);
                        SkillFX.Sparks(mid, c, 12, 4f, 0.4f); break;                                                              // křížový řez
                case 3: SkillFX.Beam(owner.position + Vector3.up * 1.4f, mid, c, 0.14f, 0.3f); SkillFX.Flash(mid, c, 1.6f, 0.3f); SkillFX.Sparks(mid, c, 14, 5f, 0.5f); break;   // světelný šíp
                default: FX.Lightning(at, c); break;                                                                                // blesk z vějíře
            }
        }
    }
}
