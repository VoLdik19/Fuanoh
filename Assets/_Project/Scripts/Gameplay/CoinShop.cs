using System.Collections.Generic;
using UnityEngine;

namespace M2
{
    /// <summary>
    /// v0.27.0 (E5): dungeonové mince. Za vybranou truhlu po bossovi dungeonu (Nevreth 3, doly 2–4 podle stupně, chrám 6)
    /// dostane hráč mince; strážci dungeonů za ně prodávají runy, drahokamy a zbraň pro povolání hráče (+4, nejlepší do jeho levelu).
    /// </summary>
    public static class CoinShop
    {
        public const string CoinId = "dungeon_coin";
        public const int NevrethCoins = 3, TempleCoins = 6, TreeCoins = 8;
        public static int MineCoins(int tier) => 2 + (2 - Mathf.Clamp(tier, 0, 2));   // zlato 4, stříbro 3, bronz 2

        public struct Offer { public string id; public int count, plus, cost; }

        /// <summary>Nabídka pro hráče (zbraň se počítá podle levelu a povolání).</summary>
        public static List<Offer> Offers(PlayerData d)
        {
            var l = new List<Offer>
            {
                new Offer { id = "blessing_scroll", count = 1, cost = 2 },
                new Offer { id = "skill_book", count = 1, cost = 3 },
                new Offer { id = "reinforce_item", count = 1, cost = 5 },
                new Offer { id = "focus_rune", count = 1, cost = 8 },
                new Offer { id = DB.GemId("ruby", 1), count = 1, cost = 4 },
                new Offer { id = DB.GemId("sapphire", 1), count = 1, cost = 4 },
                new Offer { id = DB.GemId("emerald", 1), count = 1, cost = 4 },
                new Offer { id = DB.GemId("topaz", 1), count = 1, cost = 4 },
                new Offer { id = "ancient_rune", count = 1, cost = 40 },
            };
            string w = BestWeapon(d);
            if (w != null) l.Add(new Offer { id = w, count = 1, plus = 4, cost = 30 });
            return l;
        }

        /// <summary>Nejlepší zbraň pro povolání hráče, kterou unese jeho level (jen předměty z obchodů – mají cenu).</summary>
        public static string BestWeapon(PlayerData d)
        {
            ItemDef best = null;
            foreach (var it in DB.Items.Values)
            {
                if (it.type != ItemType.Weapon || it.price <= 0 || it.level > d.level || !it.AllowsJob(d.job)) continue;
                if (best == null || it.level > best.level || it.level == best.level && it.atkMax > best.atkMax) best = it;
            }
            return best?.id;
        }

        /// <summary>Předá mince za truhlu (lokální hráč) a ukáže zprávu.</summary>
        public static void Give(LocalPlayer p, int n)
        {
            if (n <= 0) return;
            p.GiveItem(new ItemInstance(CoinId, n), 0);
            p.ch.Msg(Loc.T("Získal jsi dungeonové mince: ") + n + Loc.T(". Utratíš je u strážce dungeonu."), new Color(0.95f, 0.75f, 0.4f));
        }

        /// <summary>Nákup: odebere mince a dá předmět. Vrací chybovou zprávu nebo null.</summary>
        public static string Buy(LocalPlayer p, Offer o)
        {
            var inv = p.ch.inv;
            if (inv.Count(CoinId) < o.cost) return Loc.T("Nemáš dost dungeonových mincí.");
            var it = new ItemInstance(o.id, o.count, o.plus);
            if (!inv.HasSpaceFor(it)) return Loc.T("Nemáš místo v inventáři.");
            inv.Remove(CoinId, o.cost);
            p.GiveItem(it, 0);
            Sfx.Play(SfxId.Coin);
            return null;
        }
    }
}
