using System.Collections.Generic;
using System.IO;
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

    /// <summary>Ukládání postav do JSON (4 sloty jako výběr postavy v originále).</summary>
    public static class SaveSystem
    {
        public const int Slots = 4;

        public static string Dir
        {
            get
            {
                string d = Path.Combine(Application.persistentDataPath, "saves");
                if (!Directory.Exists(d))
                {
                    Directory.CreateDirectory(d);
                    // převod uložených postav ze starého názvu hry (před přejmenováním na Fuanoh)
                    try
                    {
                        string old = Path.Combine(Path.GetDirectoryName(Application.persistentDataPath), "Metin2 Remake", "saves");
                        if (Directory.Exists(old))
                            foreach (var f in Directory.GetFiles(old, "*.json")) File.Copy(f, Path.Combine(d, Path.GetFileName(f)), false);
                    }
                    catch (System.Exception e) { Debug.LogWarning("Převod savů selhal: " + e.Message); }
                }
                return d;
            }
        }

        static string PathFor(int slot) => Path.Combine(Dir, "slot" + slot + ".json");

        public static PlayerData Load(int slot)
        {
            string p = PathFor(slot);
            if (!File.Exists(p)) return null;
            try
            {
                var d = JsonUtility.FromJson<PlayerData>(File.ReadAllText(p));
                d?.Sanitize();
                return d;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("Nelze načíst save " + p + ": " + e.Message);
                return null;
            }
        }

        public static void Save(int slot, PlayerData d)
        {
            if (slot < 0 || d == null) return;
            string p = PathFor(slot);
            string tmp = p + ".tmp";
            File.WriteAllText(tmp, JsonUtility.ToJson(d, true));
            if (File.Exists(p)) File.Delete(p);
            File.Move(tmp, p);
        }

        // ---------- Sklad (Skladník ve vesnici) – sdílený všemi postavami na účtu (v tomto počítači) ----------
        static StorageData storage;
        static string StoragePath => Path.Combine(Dir, "storage.json");

        public static StorageData Storage
        {
            get
            {
                if (storage != null) return storage;
                try { if (File.Exists(StoragePath)) storage = JsonUtility.FromJson<StorageData>(File.ReadAllText(StoragePath)); }
                catch (System.Exception e) { Debug.LogWarning("Nelze načíst sklad: " + e.Message); }
                if (storage == null) storage = new StorageData();
                if (storage.items == null) storage.items = new System.Collections.Generic.List<InvEntry>();
                storage.items.RemoveAll(e => e == null || e.item == null || e.item.Def == null);
                return storage;
            }
        }

        public static void SaveStorage()
        {
            if (storage == null) return;
            string tmp = StoragePath + ".tmp";
            File.WriteAllText(tmp, JsonUtility.ToJson(storage, true));
            if (File.Exists(StoragePath)) File.Delete(StoragePath);
            File.Move(tmp, StoragePath);
        }

        public static void Delete(int slot)
        {
            string p = PathFor(slot);
            if (File.Exists(p)) File.Delete(p);
        }
    }

    /// <summary>Obsah skladu (5 stránek 5×9). Ukládá se zvlášť do saves/storage.json, takže ho vidí všechny postavy.</summary>
    [System.Serializable]
    public class StorageData
    {
        public System.Collections.Generic.List<InvEntry> items = new System.Collections.Generic.List<InvEntry>();
    }
}
