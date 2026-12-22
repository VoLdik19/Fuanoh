using System;
using System.Collections.Generic;
using UnityEngine;

namespace M2
{
    [Serializable]
    public class ItemBonus
    {
        public BonusType type;
        public int value;
        public ItemBonus() { }
        public ItemBonus(BonusType t, int v) { type = t; value = v; }
    }

    [Serializable]
    public class ItemInstance
    {
        public string id;
        public int count = 1;
        public int plus;
        public List<ItemBonus> bonuses = new List<ItemBonus>();
        /// <summary>v0.26.0 (E4): vsazené drahokamy (id, max. Def.Sockets).</summary>
        public List<string> gems = new List<string>();
        /// <summary>v0.18.0 (U6): zamčený předmět nejde prodat, zahodit ani nabídnout k obchodu (Ctrl + PTM v inventáři).</summary>
        public bool locked;

        public ItemDef Def => DB.Item(id);

        public ItemInstance() { }
        public ItemInstance(string id, int count = 1, int plus = 0) { this.id = id; this.count = count; this.plus = plus; }

        public ItemInstance Clone()
        {
            var c = new ItemInstance(id, count, plus) { locked = locked };
            foreach (var b in bonuses) c.bonuses.Add(new ItemBonus(b.type, b.value));
            if (gems != null) c.gems.AddRange(gems);
            return c;
        }

        /// <summary>v0.28.0: hodnoty, které hra sama nevytvoří (upravený starý save), srovná do povolených mezí.</summary>
        public void Clamp()
        {
            plus = Def != null && Def.IsEquip ? Mathf.Clamp(plus, 0, DB.MaxPlus) : plus;
            count = Mathf.Max(1, count);
            if (bonuses == null) bonuses = new List<ItemBonus>();
            if (bonuses.Count > MaxBonusesAncient) bonuses.RemoveRange(MaxBonusesAncient, bonuses.Count - MaxBonusesAncient);
            if (gems == null) gems = new List<string>();
            int s = Def != null ? Def.Sockets : 0;
            if (gems.Count > s) gems.RemoveRange(s, gems.Count - s);
        }

        public string DisplayName
        {
            get
            {
                var d = Def;
                if (d == null) return id;
                return d.IsEquip ? d.name + "+" + plus : d.name;
            }
        }

        public int AtkMin => Def.atkMin + Def.atkPerPlus * plus;
        public int AtkMax => Def.atkMax + Def.atkPerPlus * plus;
        public int DefValue => Def.def + Def.defPerPlus * plus;
        public int BaseBonusValue => Def.baseBonusValue + Def.baseBonusPerPlus * plus;

        /// <summary>Náhodné bonusy pro dropnuté vybavení.</summary>
        public void RollBonuses(System.Random rng, int count)
        {
            bonuses.Clear();
            for (int i = 0; i < count; i++) AddRandomBonus(rng, Mathf.Max(MaxBonuses, count));
        }

        /// <summary>Běžné maximum bonusů (Runa síly); 6. přidá jen Prastará runa (v0.25.0).</summary>
        public const int MaxBonuses = 5, MaxBonusesAncient = 6;

        public bool AddRandomBonus(System.Random rng, int max = MaxBonuses)
        {
            var d = Def;
            if (d == null || !d.IsEquip || bonuses.Count >= max) return false;
            var pool = DB.BonusPool(d.type, max > MaxBonuses);
            pool.RemoveAll(p => bonuses.Exists(b => (int)b.type == p.x));
            if (pool.Count == 0) return false;
            var pick = pool[rng.Next(pool.Count)];
            int val = pick.y + rng.Next(pick.z - pick.y + 1);
            bonuses.Add(new ItemBonus((BonusType)pick.x, val));
            return true;
        }

        /// <summary>v0.25.0 (E5): přehodí jeden bonus (jiný druh, než jaké už předmět má; může padnout i stejný druh s novou hodnotou).</summary>
        public bool RerollBonus(System.Random rng, int index)
        {
            var d = Def;
            if (d == null || index < 0 || index >= bonuses.Count) return false;
            var pool = DB.BonusPool(d.type, bonuses.Count > MaxBonuses);
            pool.RemoveAll(p => bonuses.Exists(b => (int)b.type == p.x && b != bonuses[index]));
            if (pool.Count == 0) return false;
            var pick = pool[rng.Next(pool.Count)];
            bonuses[index] = new ItemBonus((BonusType)pick.x, pick.y + rng.Next(pick.z - pick.y + 1));
            return true;
        }
    }

    [Serializable]
    public class InvEntry
    {
        public int slot;              // index levého horního políčka (row*5+col)
        public ItemInstance item;
    }

    [Serializable]
    public class HotbarEntry
    {
        public int kind;   // 0 prázdné, 1 skill, 2 předmět (id)
        public int skill;
        public string itemId;
    }

    /// <summary>v0.20.0 (Q7): stav vedlejšího úkolu v uložené hře.</summary>
    [Serializable]
    public class SideQuestState
    {
        public string id;
        public int state, progress;
    }

    [Serializable]
    public class PlayerData
    {
        public string name = "Hrac";
        public int job;               // 0 = válečník, 1 = šaman, 2 = ninja, 3 = sura
        public int gender;            // 0 = muž, 1 = žena (starší uložené postavy = muž)
        public int skillGroup;        // 0 = ještě nevybráno (volí se na Lv5 u Mistra dovedností), 1 nebo 2
        public int level = 1;
        public long exp;
        public int expBallsGiven;     // kolik ze 3 statusových bodů tento level už bylo uděleno
        public int str = 6, vit = 4, dex = 3, intel = 3;
        public int statPoints;
        public int skillPoints;
        public int[] skillLevels = new int[(int)SkillId.Count];
        public long yang = 500;
        public int hp = -1, sp = -1;
        public float x, y, z, rotY;
        public bool hasPosition;
        public int hairColor;
        public long playTimeSeconds;
        public List<InvEntry> inventory = new List<InvEntry>();
        public ItemInstance[] equipment = new ItemInstance[(int)EquipSlot.Count];
        public HotbarEntry[] hotbar = new HotbarEntry[8];
        public int kills;
        public int metinKills;
        // v0.21.0 (K8): statistiky v okně postavy (staré savy začínají od nuly)
        public int stDeaths, stBossKills, stEliteKills, stCrits, stBestHit;
        public int stRefineOk, stRefineFail, stBestPlus, stPotions, stDailyDone;
        public int stNevreth, stMine, stTemple, stDuelWin, stDuelLost;
        public int stHard;   // v0.28.0 (H1): vybrané truhly z těžkých verzí
        public long stYangEarned, stExpTotal;
        public float stDistance;
        // v0.24.0: řemesla (0 = úroveň 1 u starých savů) a statistiky úlovků
        public int fishLvl, fishExp, mineLvl, mineExp;
        public int stFish, stOre;
        public int questStage;
        public int questProgress;
        public bool questAccepted;
        public int skillVersion;      // v0.12: 0 = staré tiery 5/S5/G5/P5, 2 = M10/S10/G6/P3 (převod v Sanitize)
        public int questVersion;      // 0 = starý save (15 úkolů od Strážce), převede Quests.Migrate
        public bool nevrethUnlocked;  // Podzemí Nevreth odemčeno úkolem „Co je pod námi“
        public bool heroTitle;        // titul Hrdina Reeky (konec příběhu)
        public bool templeUnlocked;   // v0.10: pečeť Zapečetěného chrámu otevřena úkolem kapitoly 6
        public bool forestTitle;      // v0.29.0: titul Přítel lesa (konec kapitoly 7)
        public int stTree;            // v0.29.0: kolikrát hráč porazil Eldruna
        public bool sealTitle;        // v0.10: titul Strážce pečeti (konec kapitoly 6)
        public long templeBossReadyAt; // v0.10: unixový čas, od kdy smí do svatyně ke Kharzulovi (30 min po jeho pádu)
        // kůň: úkol u Stájníka (0 = nepřijat, 1 = přijat, 2 = splněn) a jestli hráč právě jede (medaile je pak „u koně“, ne v inventáři)
        public int horseQuest, horseQuestProgress;
        /// <summary>v0.18.0 (U5): tipy, které už postava viděla (starý save = null → doplní se v GameUI.UpdateTips).</summary>
        public List<string> tips;
        public bool mounted;
        /// <summary>v0.27.0: vzhled koně (0–4, HumanoidRig.HorseLookNames); horsePicked = hráč si už ve výběhu vybral (starý save → vybere si zdarma).</summary>
        public int horseLook;
        public bool horsePicked;
        /// <summary>v0.27.0 (H8): úkol „Jezdecký výcvik“ u Stájníka od Lv 30 (0/1/2), postup (zabití, ujeté metry) a odemčený útok ze sedla.</summary>
        public int rideQuest, rideQuestKills;
        public float rideQuestMeters;
        public bool mountedCombat;
        public List<string> friends = new List<string>();   // v0.14.0: jména přátel (M6)
        // v0.20.0 (Q7): vedlejší úkoly (stav 1 = přijatý, 2 = odevzdaný) a (Q8) denní úkol z nástěnky (den, stav 0/1/2, postup, pásmo a level z doby přijetí)
        public List<SideQuestState> sideQuests = new List<SideQuestState>();
        public int dailyDay = -1, dailyState, dailyProgress, dailyLevel;
        public string dailyTarget;
        /// <summary>v0.26.0 (K1): úkoly skryté ze sledování vlevo nahoře ("main", "daily", "horse" nebo id vedlejšího) a úkol, ke kterému vede šipka ("" = automaticky).</summary>
        public List<string> untracked = new List<string>();
        public string navQuest = "";
        /// <summary>v0.27.0 (E6): snědené jídlo (id z Cooking.Meals) a kolik sekund ještě působí.</summary>
        public string food = "";
        /// <summary>v0.28.0 (H3): legendární zbraň – vykovaný stupeň (0–3), přijatý úkol na další stupeň a jeho postup.</summary>
        public int legendTier, legendBoss, legendMetin, legendHard;
        public bool legendActive;
        public float foodTime;

        public static PlayerData CreateNew(string name, int job = 0, int gender = 0)
        {
            var p = new PlayerData { name = name, job = job, gender = gender, questVersion = Quests.Version, skillVersion = 2 };
            if (job == DB.JobShaman) { p.str = 3; p.vit = 4; p.dex = 3; p.intel = 6; }
            if (job == DB.JobNinja) { p.str = 4; p.vit = 3; p.dex = 6; p.intel = 3; }
            if (job == DB.JobSura) { p.str = 5; p.vit = 3; p.dex = 3; p.intel = 5; }
            p.equipment[(int)EquipSlot.Weapon] = new ItemInstance(job == DB.JobShaman ? "fan" : job == DB.JobNinja ? "dagger" : "sword");
            p.equipment[(int)EquipSlot.Armor] = new ItemInstance("monk_plate");
            var inv = new Inventory(p);
            inv.Add(new ItemInstance("red_potion_s", 20));
            inv.Add(new ItemInstance("blue_potion_s", 5));
            inv.Add(new ItemInstance("trad_helmet"));
            inv.Add(new ItemInstance("leather_shoes"));
            p.hotbar[0] = new HotbarEntry { kind = 2, itemId = "red_potion_s" };
            p.hotbar[1] = new HotbarEntry { kind = 2, itemId = "blue_potion_s" };
            return p;
        }

        public void Sanitize()
        {
            if (friends == null) friends = new List<string>();
            if (skillLevels == null || skillLevels.Length != (int)SkillId.Count)
            {
                var n = new int[(int)SkillId.Count];
                if (skillLevels != null) Array.Copy(skillLevels, n, Mathf.Min(n.Length, skillLevels.Length));
                skillLevels = n;
            }
            // v0.12: převod starých tierů (1–5, S1–S5, G1–G5, P1–P5) na nové (1–10, S1–S10, G1–G6, P1–P3) se ZACHOVÁNÍM
            // úrovně, kterou hráč měl: S3 zůstane S3, G5 zůstane G5; P4/P5 zůstanou (nad nové maximum P3 už nejde vylepšit)
            if (skillVersion < 2)
            {
                for (int i = 0; i < skillLevels.Length; i++)
                {
                    int lv = skillLevels[i];
                    skillLevels[i] = lv <= 5 ? lv : lv <= 10 ? lv + 5 : lv <= 15 ? lv + 10 : lv + 11;
                }
                skillVersion = 2;
            }
            for (int i = 0; i < skillLevels.Length; i++) skillLevels[i] = Mathf.Clamp(skillLevels[i], 0, DB.SkillLegacyMax);
            // staré uložené postavy: skupinu odvodit z už naučených dovedností
            if (skillGroup < 0 || skillGroup > 2) skillGroup = 0;
            if (skillGroup == 0)
                for (int g = 1; g <= 2 && skillGroup == 0; g++)
                    foreach (int s in DB.SkillsOf(job, g)) if (skillLevels[s] > 0) { skillGroup = g; break; }
            if (equipment == null || equipment.Length != (int)EquipSlot.Count)
            {
                var n = new ItemInstance[(int)EquipSlot.Count];
                if (equipment != null) Array.Copy(equipment, n, Mathf.Min(n.Length, equipment.Length));
                equipment = n;
            }
            for (int i = 0; i < equipment.Length; i++)
                if (equipment[i] != null && (string.IsNullOrEmpty(equipment[i].id) || equipment[i].Def == null)) equipment[i] = null;
            if (hotbar == null || hotbar.Length != 8) hotbar = new HotbarEntry[8];
            if (inventory == null) inventory = new List<InvEntry>();
            inventory.RemoveAll(e => e == null || e.item == null || e.item.Def == null);
            level = Mathf.Clamp(level, 1, DB.MaxLevel);
            foreach (var it in equipment) it?.Clamp();
            foreach (var e in inventory) e.item.Clamp();
        }
    }
}
