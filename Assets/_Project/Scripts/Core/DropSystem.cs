using System.Collections.Generic;
using UnityEngine;

namespace M2
{
    public static class DropSystem
    {
        /// <summary>Nejvíc bonusů, které může mít předmět z dropu (podle toho se škáluje světelný sloup, <see cref="LootBeam"/>).</summary>
        public const int MaxDropBonuses = 2;

        /// <summary>Vrátí seznam dropnutých předmětů a yang. Když je hráč o 16+ levelů výš (wiki), padají jen materiály (vlčí dráp, kančí kel, medvědí žluč…) – nic jiného ani yang.</summary>
        public static List<ItemInstance> Roll(MobDef mob, int playerLevel, int yangBonus, out int yang)
        {
            var rng = Character.Rng;
            var list = new List<ItemInstance>();
            yang = 0;
            bool tooLow = playerLevel - mob.level >= 16 && !mob.isBoss;

            if (!tooLow && rng.NextDouble() < (mob.isMetin || mob.isBoss ? 1.0 : 0.6 + yangBonus / 100.0))
                yang = rng.Next(mob.yangMin, mob.yangMax + 1) * (DB.IsDungeonMob(mob.id) ? 2 : 1);

            int equipDrops = 0;
            foreach (var d in mob.drops)
            {
                if (rng.NextDouble() >= d.chance) continue;
                var def = DB.Item(d.itemId);
                if (def == null) continue;
                if (tooLow && def.type != ItemType.Material) continue;
                if (def.IsEquip)
                {
                    if (equipDrops >= (mob.isBoss ? 3 : mob.isMetin ? 2 : 1)) continue;
                    equipDrops++;
                    var it = new ItemInstance(def.id, 1, RollPlus(rng, mob));
                    int bonusCount = rng.NextDouble() < 0.35 ? (rng.NextDouble() < 0.35 ? 2 : 1) : 0;
                    if (mob.isBoss) bonusCount = Mathf.Max(bonusCount, 2);
                    bonusCount = Mathf.Min(bonusCount, MaxDropBonuses);
                    it.RollBonuses(rng, bonusCount);
                    list.Add(it);
                }
                else
                {
                    list.Add(new ItemInstance(def.id, rng.Next(d.min, d.max + 1)));
                }
            }
            return list;
        }

        static int RollPlus(System.Random rng, MobDef mob)
        {
            double r = rng.NextDouble();
            int p = r < 0.6 ? 0 : r < 0.88 ? 1 : 2;
            if (mob.isBoss) p += 1;
            return p;
        }
    }
}
