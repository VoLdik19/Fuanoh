using UnityEngine;

namespace M2
{
    /// <summary>
    /// v0.27.0 (E6): vaření. Kuchařka Leila v Kalethu (u rybáře) uvaří z ryb a materiálů jídla. Snědené jídlo dává
    /// dočasné bonusy (EXP, regenerace HP a SP, odolnost proti zranění). Najednou působí jen jedno jídlo – nové staré nahradí.
    /// Stav (PlayerData.food, foodTime) se ukládá s postavou.
    /// </summary>
    public static class Cooking
    {
        public class Meal
        {
            public string id, name, desc;
            public (string id, int count)[] need;
            public int yang, exp, regen, resist;   // exp a resist v %, regen = % navíc k regeneraci HP a SP
            public float minutes;
            public Color color;
        }

        public static readonly Meal[] Meals =
        {
            new Meal { id = "meal_sardine", name = "Sardinková polévka", need = new[] { ("fish_sardine", 5) }, yang = 1000, exp = 10, minutes = 20, color = new Color(0.85f, 0.75f, 0.5f) },
            new Meal { id = "meal_mackerel", name = "Pečená makrela", need = new[] { ("fish_mackerel", 3) }, yang = 2000, regen = 60, minutes = 20, color = new Color(0.75f, 0.5f, 0.3f) },
            new Meal { id = "meal_bass", name = "Okoun s kančím sádlem", need = new[] { ("fish_bass", 2), ("mat_boar_tusk", 1) }, yang = 4000, resist = 6, minutes = 20, color = new Color(0.7f, 0.65f, 0.4f) },
            new Meal { id = "meal_eel", name = "Úhoří guláš", need = new[] { ("fish_eel", 2), ("mat_wolf_claw", 2) }, yang = 6000, exp = 15, regen = 30, minutes = 25, color = new Color(0.55f, 0.35f, 0.2f) },
            new Meal { id = "meal_tuna", name = "Tuňákový steak", need = new[] { ("fish_tuna", 1), ("mat_bear_gall", 1) }, yang = 10000, regen = 50, resist = 10, minutes = 25, color = new Color(0.8f, 0.4f, 0.35f) },
            new Meal { id = "meal_gold", name = "Zlatá hostina", need = new[] { ("fish_gold", 1), ("fish_tuna", 1), ("fish_eel", 1) }, yang = 30000, exp = 25, regen = 60, resist = 10, minutes = 30, color = new Color(1f, 0.8f, 0.3f) },
        };

        public static Meal Get(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (var m in Meals) if (m.id == id) return m;
            return null;
        }

        /// <summary>Text bonusů jídla („EXP +10 %, regenerace +60 %, 20 min“).</summary>
        public static string Effects(Meal m, bool withTime = true)
        {
            var sb = new System.Text.StringBuilder();
            if (m.exp > 0) sb.Append(Loc.T("EXP")).Append(" +").Append(m.exp).Append(" %");
            if (m.regen > 0) { if (sb.Length > 0) sb.Append(", "); sb.Append(Loc.T("regenerace HP a SP")).Append(" +").Append(m.regen).Append(" %"); }
            if (m.resist > 0) { if (sb.Length > 0) sb.Append(", "); sb.Append(Loc.T("menší přijaté zranění")).Append(" ").Append(m.resist).Append(" %"); }
            if (withTime) sb.Append(" (").Append(Mathf.RoundToInt(m.minutes)).Append(" min)");
            return sb.ToString();
        }

        /// <summary>Předměty jídel (ItemType.Etc, použitím se snědí – Character.Use).</summary>
        public static void AddItems()
        {
            foreach (var m in Meals)
                DB.AddItem(new ItemDef { id = m.id, name = Loc.T(m.name), type = ItemType.Etc, price = m.yang, maxStack = 20, color = m.color, icon = IconShape.Potion,
                    desc = Loc.T("Jídlo od kuchařky z Kalethu. Pravým tlačítkem sníš: ") + Effects(m) + Loc.T(". Působí jen jedno jídlo najednou.") });
        }

        public static bool CanCook(Character ch, Meal m)
        {
            if (ch.data.yang < m.yang) return false;
            foreach (var (id, c) in m.need) if (ch.inv.Count(id) < c) return false;
            return true;
        }

        /// <summary>Uvaří jídlo: vezme suroviny a luny, dá předmět. Vrací chybu nebo null.</summary>
        public static string Cook(LocalPlayer p, Meal m)
        {
            var ch = p.ch;
            if (!CanCook(ch, m)) return Loc.T("Chybí ti suroviny nebo luny.");
            var it = new ItemInstance(m.id, 1);
            if (!ch.inv.HasSpaceFor(it)) return Loc.T("Nemáš místo v inventáři.");
            foreach (var (id, c) in m.need) ch.inv.Remove(id, c);
            ch.data.yang -= m.yang;
            p.GiveItem(it, 0);
            Sfx.Play(SfxId.Pickup);
            return null;
        }
    }
}
