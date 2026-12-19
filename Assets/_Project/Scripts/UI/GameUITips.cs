using System.Collections.Generic;
using UnityEngine;

namespace M2
{
    /// <summary>
    /// v0.18.0 (U5): krátké tipy v pravou chvíli místo jedné velké nápovědy na začátku. Každý tip se ukáže jednou za postavu
    /// (PlayerData.tips), když nastane jeho situace. Dají se vypnout v nastavení nebo tlačítkem přímo v tipu.
    /// </summary>
    public partial class GameUI
    {
        string tipId, hintTitle, hintText;
        float tipStart = -99f, tipCheck;
        const float TipLife = 20f;
        public static int TestTips;
        public string TestTipId => tipStart > 0f && Time.unscaledTime - tipStart < TipLife ? tipId : null;
        public void TestTipCheck() { tipCheck = 0f; UpdateTips(); }
        public void TestTipReset() { tipStart = -99f; tipId = null; }

        bool TipSeen(string id) { var l = player.ch.data.tips; return l != null && l.Contains(id); }

        void ShowTip(string id, string title, string text)
        {
            var d = player.ch.data;
            if (d.tips == null) d.tips = new List<string>();
            d.tips.Add(id);
            tipId = id; hintTitle = title; hintText = text; tipStart = Time.unscaledTime;
            TestTips++;
            Sfx.Play(SfxId.UiClick, 0.5f);
        }

        void UpdateTips()
        {
            if (player == null || player.ch == null || Time.unscaledTime < tipCheck) return;
            tipCheck = Time.unscaledTime + 0.5f;
            if (!SettingsUI.Tips || Time.unscaledTime - tipStart < TipLife) return;   // jeden tip naráz
            var ch = player.ch; var d = ch.data;
            if (d.tips == null)
            {
                d.tips = new List<string>();
                if (d.playTimeSeconds > 600) d.tips.Add("start");   // stará postava: úvodní tip už nepotřebuje
            }
            string K(Act a) => Keybinds.Name(a);
            void T(string id, bool when, string title, string text) { if (tipId == null || Time.unscaledTime - tipStart >= TipLife) if (when && !TipSeen(id)) ShowTip(id, title, text); }

            T("start", d.playTimeSeconds < 600, Loc.T("Vítej ve Fuanoh"),
              Loc.T("Klik na zem = chůze, klik na monstrum = útok. Úkol máš vlevo nahoře a zlatá šipka ukazuje k cíli. Celé ovládání: ") + K(Act.Help) + ".");
            if (Time.unscaledTime - tipStart < TipLife) return;
            if (ch.hp <= 0f)
            {
                T("death", true, Loc.T("Padl jsi"), Loc.T("Oživení ve vesnici nic nestojí. Oživení na místě tě vrátí s 5 % životů a může vzít kousek EXP z kuličky, která se právě plní. Silnější výbavu ti vylepší kovář."));
                return;
            }
            T("smith", showSmith, Loc.T("Kovář"), Loc.T("Přetáhni předmět do okna kováře. Vylepšení stojí luny a může se nepovést – Svitek ochrany zajistí, že se předmět nezničí."));
            T("skillpoint", d.skillPoints > 0 && d.skillGroup != 0, Loc.T("Dovednostní bod"), Loc.T("Máš volný bod. Otevři Dovednosti (") + K(Act.Skills) + Loc.T(") a klikni na + u dovednosti. Dovednost pak přetáhni na spodní lištu."));
            T("dungeon", WorldMap.At(player.transform.position)?.index == Dungeon.MapIndex, Loc.T("Podzemí"), Loc.T("Monstra tu jsou silnější a útočí ve skupinách. Jdi v partě, nebo si vezmi dost lektvarů."));
            // v0.20.0: pásma, sběr, nástěnka, vedlejší úkoly
            bool zoneQ = false, gatherQ = false;
            foreach (var aq in Quests.Active(d)) { if (aq.IsZone || aq.IsMapKill) zoneQ = true; if (aq.type == QuestType.Gather) gatherQ = true; }
            T("zones", zoneQ, Loc.T("Pásma"), Loc.T("Každá mapa je rozdělená na pásma s vlastními monstry – název pásma, kde stojíš, vidíš nad minimapou. Úkol „v pásmu“ počítá každé monstrum, které v něm zabiješ, kámen Fuanoh za ") + Quests.MetinZoneValue + Loc.T(". Mimo pásmo ti tracker napíše (mimo pásmo)."));
            T("gather", gatherQ, Loc.T("Sběr"), Loc.T("Věci k úkolu v pásmu svítí. Klikni na ně, dojdi k nim a chvíli počkej – pohyb nebo útok monstra sběr přeruší."));
            T("board", d.level >= 3 && (WorldMap.At(player.transform.position)?.index ?? 9) <= 1 && WorldMap.InVillage(player.transform.position), Loc.T("Nástěnka"), Loc.T("Na nástěnce v Reece a v Sodenu visí každý den nový úkol podle tvého levelu. Od levelu 15 za něj dostaneš runy, které přidávají a mění bonusy."));
            bool sideAvail = false;
            foreach (var sq in Quests.Sides) if (d.level >= sq.minLevel && Quests.AfterDone(d, sq) && Quests.SideState(d, sq.id) == null) { sideAvail = true; break; }
            T("side", sideAvail, Loc.T("Vedlejší úkoly"), Loc.T("Někteří obyvatelé mají vlastní prosby – poznáš je podle žlutého ! nad hlavou. Vedlejší úkoly můžeš plnit souběžně s příběhem, každý jen jednou."));
            bool bonus = false, potion = false;
            foreach (var e in d.inventory)
            {
                if (e.item.bonuses.Count > 0) bonus = true;
                if (e.item.id.StartsWith("red_potion")) potion = true;
            }
            T("bonus", bonus, Loc.T("Předmět s bonusy"), Loc.T("Bonusy předmětu uvidíš po najetí myší. Ctrl + pravé tlačítko předmět zamkne, aby ses ho omylem nezbavil."));
            T("potion", potion, Loc.T("Lektvary"), Loc.T("Přetáhni lektvar z inventáře na spodní lištu a pij ho klávesou ") + K(Act.Slot1) + "–" + K(Act.Slot4) + ".");
            T("invfull", ch.inv.FindFree(1) < 0, Loc.T("Plný inventář"), Loc.T("Nepotřebnou výbavu prodáš u obchodníka tlačítkem Prodat odpad. Ostatní si můžeš uložit u Skladníka."));
            T("horse", d.horseQuest == 2, Loc.T("Kůň"), Loc.T("Na koně nasedneš a sesedneš klávesou ") + K(Act.Mount) + Loc.T(". Na koni běžíš rychleji, při útoku sesedneš sám (po Jezdeckém výcviku od levelu 30 útočíš i ze sedla)."));
            if (!TipSeen("loot") && World.I != null)
            {
                Vector3 pp = player.transform.position;
                foreach (var g in World.I.drops.Values)
                    if (g != null && (g.transform.position - pp).sqrMagnitude < 100f)
                    {
                        T("loot", true, Loc.T("Kořist"), Loc.T("Klikni na předmět na zemi, nebo stiskni ") + K(Act.Pickup) + Loc.T(" a sebereš nejbližší."));
                        break;
                    }
            }
        }

        void DrawTip()
        {
            float t = Time.unscaledTime - tipStart;
            if (string.IsNullOrEmpty(tipId) || t < 0f || t > TipLife) return;
            float a = Mathf.Clamp01(t / 0.25f) * Mathf.Clamp01((TipLife - t) / 0.6f);
            float w = 430f;
            float th = UIStyle.label.CalcHeight(new GUIContent(hintText), w - 24);
            var r = new Rect(W / 2 - w / 2, H - 92 - (th + 66), w, th + 66);
            var oc = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, a);
            UIStyle.DropShadow(r);
            GUI.Box(r, GUIContent.none, UIStyle.panel);
            GUI.Label(new Rect(r.x + 12, r.y + 8, w - 24, 20), "<b><color=#f2cc73>" + Loc.T("Tip: ") + hintTitle + "</color></b>", UIStyle.label);
            GUI.Label(new Rect(r.x + 12, r.y + 30, w - 24, th), hintText, UIStyle.label);
            if (GUI.Button(new Rect(r.xMax - 100, r.yMax - 32, 88, 24), Loc.T("Rozumím"), UIStyle.buttonSmall)) tipStart = -99f;
            if (GUI.Button(new Rect(r.x + 12, r.yMax - 32, 130, 24), Loc.T("Vypnout tipy"), UIStyle.buttonSmall)) { SettingsUI.Tips = false; tipStart = -99f; }
            GUI.color = oc;
            Mark(r);
        }
    }
}
