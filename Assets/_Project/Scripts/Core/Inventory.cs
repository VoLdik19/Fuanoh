using System.Collections.Generic;
using UnityEngine;

namespace M2
{
    /// <summary>
    /// Mřížka předmětů po stránkách 5×9 (inventář má 2 stránky, sklad 5). Předměty zabírají 1–2 políčka na výšku
    /// a nepřesahují přes okraj stránky. Index políčka = stránka*45 + řádek*5 + sloupec.
    /// Čistá logika nad seznamem InvEntry (PlayerData.inventory nebo sdílený sklad).
    /// </summary>
    public class Inventory
    {
        readonly System.Func<List<InvEntry>> src;
        public readonly int pages;
        public Inventory(PlayerData data) { src = () => data.inventory; pages = DB.InvPages; }
        public Inventory(System.Func<List<InvEntry>> list, int pageCount) { src = list; pages = pageCount; }

        public const int Cols = DB.InvCols;
        public const int Rows = DB.InvRows;
        public const int PageSize = Cols * Rows;
        public int Size => PageSize * pages;

        public List<InvEntry> Entries => src();
        List<InvEntry> list => src();

        public static int PageOf(int slot) => slot / PageSize;
        public static int RowOf(int slot) => slot % PageSize / Cols;
        public static int ColOf(int slot) => slot % Cols;

        public InvEntry EntryAtCell(int cell)
        {
            int pg = PageOf(cell), col = ColOf(cell), row = RowOf(cell);
            foreach (var e in list)
            {
                if (PageOf(e.slot) != pg || ColOf(e.slot) != col) continue;
                int er = RowOf(e.slot);
                int h = e.item.Def.height;
                if (row >= er && row < er + h) return e;
            }
            return null;
        }

        public bool CanPlace(int slot, int height, InvEntry ignore = null)
        {
            if (slot < 0 || slot >= Size) return false;
            int row = RowOf(slot);
            if (row + height > Rows) return false;
            for (int r = 0; r < height; r++)
            {
                var e = EntryAtCell(slot + r * Cols);
                if (e != null && e != ignore) return false;
            }
            return true;
        }

        public int FindFree(int height)
        {
            // stránka po stránce, řádek po řádku zleva doprava (jako v originále)
            for (int s = 0; s < Size; s++) if (CanPlace(s, height)) return s;
            return -1;
        }

        public int Count(string id)
        {
            int c = 0;
            foreach (var e in list) if (e.item.id == id) c += e.item.count;
            return c;
        }

        /// <summary>Přidá předmět, stackuje. Vrací false, když není místo (část stacku může zůstat v item.count).</summary>
        public bool Add(ItemInstance item)
        {
            var d = item.Def;
            if (d == null) return false;
            if (d.Stackable)
            {
                foreach (var e in list)
                {
                    if (e.item.id != item.id) continue;
                    int space = d.maxStack - e.item.count;
                    if (space <= 0) continue;
                    int mv = Mathf.Min(space, item.count);
                    e.item.count += mv;
                    item.count -= mv;
                    if (item.count <= 0) return true;
                }
            }
            while (item.count > 0)
            {
                int slot = FindFree(d.height);
                if (slot < 0) return false;
                var copy = item.Clone();
                copy.count = d.Stackable ? Mathf.Min(item.count, d.maxStack) : 1;
                item.count -= copy.count;
                list.Add(new InvEntry { slot = slot, item = copy });
            }
            return true;
        }

        public bool HasSpaceFor(ItemInstance item)
        {
            var d = item.Def;
            if (d == null) return false;
            if (d.Stackable)
            {
                // zbytek se rozdělí do všech načatých hromádek stejně jako v Add
                int left = item.count;
                foreach (var e in list) if (e.item.id == item.id) left -= Mathf.Max(0, d.maxStack - e.item.count);
                if (left <= 0) return true;
            }
            return FindFree(d.height) >= 0;
        }

        public bool Remove(string id, int count)
        {
            if (Count(id) < count) return false;
            for (int i = list.Count - 1; i >= 0 && count > 0; i--)
            {
                var e = list[i];
                if (e.item.id != id) continue;
                int t = Mathf.Min(count, e.item.count);
                e.item.count -= t;
                count -= t;
                if (e.item.count <= 0) list.RemoveAt(i);
            }
            return true;
        }

        public void RemoveEntry(InvEntry e, int count = -1)
        {
            if (count < 0 || count >= e.item.count) list.Remove(e);
            else e.item.count -= count;
        }

        /// <summary>Přesun v rámci inventáře; při stejném stackovatelném předmětu sloučí, jinak zkusí prohodit.</summary>
        public bool Move(InvEntry e, int targetSlot)
        {
            int h = e.item.Def.height;
            var other = EntryAtCell(targetSlot);
            if (other != null && other != e && other.item.id == e.item.id && e.item.Def.Stackable)
            {
                int space = e.item.Def.maxStack - other.item.count;
                int mv = Mathf.Min(space, e.item.count);
                other.item.count += mv;
                e.item.count -= mv;
                if (e.item.count <= 0) list.Remove(e);
                return true;
            }
            if (CanPlace(targetSlot, h, e)) { e.slot = targetSlot; return true; }
            // prohození dvou stejně vysokých předmětů
            if (other != null && other != e && other.item.Def.height == h && other.slot == targetSlot)
            {
                int tmp = other.slot; other.slot = e.slot; e.slot = tmp;
                return true;
            }
            return false;
        }
        /// <summary>Přesune předmět z této mřížky do jiné na konkrétní políčko (sloučí stejné stackovatelné předměty).</summary>
        public bool TransferTo(Inventory dst, InvEntry e, int targetSlot)
        {
            var d = e.item.Def;
            var other = dst.EntryAtCell(targetSlot);
            if (other != null && other.item.id == e.item.id && d.Stackable)
            {
                int mv = Mathf.Min(d.maxStack - other.item.count, e.item.count);
                if (mv <= 0) return false;
                other.item.count += mv;
                e.item.count -= mv;
                if (e.item.count <= 0) list.Remove(e);
                return true;
            }
            if (!dst.CanPlace(targetSlot, d.height)) return false;
            list.Remove(e);
            e.slot = targetSlot;
            dst.Entries.Add(e);
            return true;
        }

        /// <summary>Přesune předmět do jiné mřížky na první volné místo (stackuje). Vrací false, když se tam nic nevešlo.</summary>
        public bool TransferAuto(Inventory dst, InvEntry e)
        {
            int before = e.item.count;
            bool all = dst.Add(e.item);
            if (all || e.item.count <= 0) { list.Remove(e); return true; }
            return e.item.count < before;
        }
    }
}
