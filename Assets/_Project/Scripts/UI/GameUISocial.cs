using UnityEngine;

namespace M2
{
    /// <summary>Část herního UI: menu hráče (pravé tlačítko), pozvánky, panel party, souboj, Stájník a tlačítko sesednutí.</summary>
    public partial class GameUI
    {
        RemotePlayer menuTarget;
        Vector2 menuPos;
        float menuOpenedAt;

        /// <summary>Pravé tlačítko na jiného hráče: menu s partou a soubojem.</summary>
        public void OpenPlayerMenu(RemotePlayer rp)
        {
            if (rp == null) return;
            menuTarget = rp;
            var mp = In.MousePos;
            float sc = UIStyle.Scale;
            menuPos = new Vector2(mp.x / sc, (Screen.height - mp.y) / sc);
            menuOpenedAt = Time.unscaledTime;
        }

        public RemotePlayer TestMenuTarget => menuTarget;

        void DrawPlayerMenu()
        {
            if (menuTarget == null) return;
            if (Vector3.Distance(menuTarget.Pos, player.Pos) > 60f) { menuTarget = null; return; }
            int id = menuTarget.playerId;
            bool sameParty = Social.InPartyWith(id);
            bool inDuel = Social.duelWith != 0;
            int rows = 6;
            var r = new Rect(Mathf.Min(menuPos.x, W - 190), Mathf.Min(menuPos.y, H - 40 - rows * 30), 180, 30 + rows * 30);
            UIStyle.DropShadow(r);
            GUI.Box(r, GUIContent.none, UIStyle.panel);
            Mark(r);
            GUI.Label(new Rect(r.x, r.y + 4, r.width, 20), "Lv." + menuTarget.level + " " + menuTarget.playerName, UIStyle.title);
            float y = r.y + 28;
            Rect B() { var b = new Rect(r.x + 10, y, r.width - 20, 26); y += 30; return b; }
            // v0.27.1: tlačítka reagují na stisk (UIStyle.PressButton), menu se nikdy nemusí klikat dvakrát
            if (sameParty) { if (UIStyle.PressButton(B(), Loc.T("Opustit partu"))) { Social.LeaveParty(); menuTarget = null; return; } }
            else if (UIStyle.PressButton(B(), Loc.T("Pozvat do party"))) { Social.InviteParty(menuTarget); menuTarget = null; return; }
            bool following = player.followTarget == menuTarget;
            if (UIStyle.PressButton(B(), following ? Loc.T("Přestat následovat") : Loc.T("Následovat")))
            { if (following) player.StopFollow(true); else player.Follow(menuTarget); menuTarget = null; return; }
            GUI.enabled = !inDuel;
            if (UIStyle.PressButton(B(), Loc.T("Vyzvat na souboj"))) { Social.ChallengeDuel(menuTarget); menuTarget = null; GUI.enabled = true; return; }
            GUI.enabled = !inDuel && !Trade.Active;
            if (UIStyle.PressButton(B(), Loc.T("Obchodovat"))) { Trade.Invite(menuTarget); menuTarget = null; GUI.enabled = true; return; }
            GUI.enabled = true;
            bool fr = IsFriend(menuTarget.playerName);
            if (UIStyle.PressButton(B(), fr ? Loc.T("Napsat zprávu") : Loc.T("Přidat do přátel")))
            { if (fr) StartWhisper(menuTarget.playerName); else AddFriend(menuTarget.playerName); menuTarget = null; return; }
            if (UIStyle.PressButton(B(), Loc.T("Zavřít"))) { menuTarget = null; return; }
            // klik mimo menu ho zavře (ne hned ve chvíli otevření – událost stisku může do IMGUI dorazit o snímek později)
            var e = Event.current;
            if (Time.unscaledTime - menuOpenedAt > 0.2f && e.type == EventType.MouseDown && !r.Contains(e.mousePosition)) menuTarget = null;
        }

        void DrawInvitePrompt()
        {
            var p = Social.pending;
            if (p == null) return;
            var r = new Rect(W / 2 - 170, 70, 340, 92);
            UIStyle.DropShadow(r);
            GUI.Box(r, GUIContent.none, UIStyle.panel);
            Mark(r);
            string txt = p.kind == "party" ? p.name + Loc.T(" tě zve do party.") : p.kind == "trade" ? p.name + Loc.T(" s tebou chce obchodovat.") : p.name + Loc.T(" tě vyzývá na souboj!");
            GUI.Label(new Rect(r.x + 12, r.y + 8, r.width - 24, 22), "<b>" + txt + "</b>", UIStyle.labelCenter);
            GUI.Label(new Rect(r.x + 12, r.y + 28, r.width - 24, 18), "<color=#aaaaaa>" + Mathf.CeilToInt(p.until - Time.time) + " s</color>", UIStyle.labelCenter);
            if (UIStyle.PressButton(new Rect(r.x + 30, r.y + 52, 130, 28), Loc.T("Přijmout"))) Social.Answer(true);
            else if (UIStyle.PressButton(new Rect(r.xMax - 160, r.y + 52, 130, 28), Loc.T("Odmítnout"))) Social.Answer(false);
        }

        void DrawPartyPanel()
        {
            if (!Social.InParty) return;
            float x = 10, y = Mathf.Max(96f, trackerBottom + 16f);
            int myMap = WorldMap.At(player.Pos).index;
            // člen na jiné mapě: jen jméno, bez lišty HP
            float h = 26;
            for (int i = 0; i < Social.partyIds.Count; i++)
            {
                if (Social.partyIds[i] == player.playerId) continue;
                var a0 = World.I.FindAvatar(Social.partyIds[i]);
                h += a0 != null && WorldMap.At(a0.Pos).index == myMap ? 34 : 20;
            }
            var r = new Rect(x, y, 170, h);
            UIStyle.DropShadow(r);
            GUI.Box(r, GUIContent.none, UIStyle.panel);
            Mark(r);
            GUI.Label(new Rect(r.x + 8, r.y + 3, 100, 20), "<b><color=#8fd0ff>" + Loc.T("Parta") + "</color></b>", UIStyle.label);
            if (GUI.Button(new Rect(r.xMax - 70, r.y + 4, 62, 18), Loc.T("Opustit"), UIStyle.buttonSmall)) { Social.LeaveParty(); return; }
            float yy = r.y + 26;
            for (int i = 0; i < Social.partyIds.Count; i++)
            {
                int id = Social.partyIds[i];
                if (id == player.playerId) continue;
                var a = World.I.FindAvatar(id);
                string nm = i < Social.partyNames.Count ? Social.partyNames[i] : "?";
                bool sameMap = a != null && WorldMap.At(a.Pos).index == myMap;
                if (!sameMap)
                {
                    GUI.Label(new Rect(r.x + 8, yy, r.width - 16, 16), nm + "  <color=#999>" + Loc.T("(jiná mapa)") + "</color>", UIStyle.labelSmall);
                    yy += 20;
                    continue;
                }
                bool far = Vector3.Distance(a.Pos, player.Pos) > Social.ShareRange;
                GUI.Label(new Rect(r.x + 8, yy, r.width - 16, 16), "Lv." + a.level + " " + nm + (far ? "  <color=#999>" + Loc.T("(daleko)") + "</color>" : ""), UIStyle.labelSmall);
                UIStyle.Bar(new Rect(r.x + 8, yy + 17, r.width - 16, 8), a.HP01, UIStyle.hpTex, null);
                yy += 34;
            }
        }

        void DrawDuelBanner()
        {
            if (Social.duelWith == 0) return;
            float left = Social.duelStartsAt - Time.time;
            string txt = left > 0f ? Loc.T("Souboj s hráčem ") + Social.duelName + ": " + Mathf.CeilToInt(left)
                                   : Loc.T("Souboj s hráčem ") + Social.duelName + Loc.T(" – klikni na něj a útoč!");
            var r = new Rect(W / 2 - 200, 60, 400, 24);
            UIStyle.Shadow(r, "<b>" + txt + "</b>", UIStyle.labelCenter, new Color(1f, 0.5f, 0.35f));
        }

        void DrawMountButton()
        {
            if (!player.Mounted || player.IsDead) return;
            var r = new Rect(W / 2 - 75, H - 104, 150, 24);
            Mark(r);
            if (GUI.Button(r, Loc.T("Sesednout") + " (" + Keybinds.Name(Act.Mount) + ")", UIStyle.buttonSmall)) player.Dismount();
        }

        /// <summary>v0.27.0: cena výměny koně u Stájníka (první výběr po úkolu je zdarma).</summary>
        public const int HorseLookPrice = 10000;
        bool horseChange;

        public void TestPickHorse(int look) => PickHorse(look);
        public bool TestHorseChange { set => horseChange = value; }

        void PickHorse(int look)
        {
            var ch = player.ch; var d = ch.data;
            bool free = !d.horsePicked;
            if (!free)
            {
                if (d.yang < HorseLookPrice) { ch.Msg(Loc.T("Nemáš dost Lun.")); return; }
                d.yang -= HorseLookPrice;
                Sfx.Play(SfxId.Coin);
            }
            player.SetHorseLook(look);
            horseChange = false;
            ch.Msg(Loc.T("Tvůj kůň: ") + Loc.T(HumanoidRig.HorseLookNames[look]) + (free ? "" : Loc.T(" (zaplaceno ") + HorseLookPrice.ToString("N0") + Loc.T(" Lun)")), new Color(0.85f, 0.95f, 1f));
        }

        /// <summary>Stájník: úkol „Kanci na pastvině“ (od Lv 10), odměnou Stříbrná medaile; výběr koně a Jezdecký výcvik.</summary>
        void DrawStablemaster(float x, float y, float w, float by)
        {
            var ch = player.ch; var d = ch.data;
            int need = LocalPlayer.HorseQuestCount;
            string title = "<b><color=#f2cc73>" + Loc.T("Kanci na pastvině") + "</color></b>";
            GUI.Label(new Rect(x, y, w, 20), title, UIStyle.label);
            string body;
            if (d.horseQuest == 2 && (!d.horsePicked || horseChange))
            {
                // v0.27.0: výběr koně z výběhu (poprvé zdarma, potom za HorseLookPrice)
                GUI.Label(new Rect(x, y + 22, w, 60), !d.horsePicked
                    ? Loc.T("Vyber si koně z výběhu – jména vidíš nad nimi. Poprvé si vybíráš zdarma, později ti ho vyměním za ") + HorseLookPrice.ToString("N0") + Loc.T(" Lun.")
                    : Loc.T("Kterého koně chceš místo svého? Výměna stojí ") + HorseLookPrice.ToString("N0") + Loc.T(" Lun."), UIStyle.label);
                for (int i = 0; i < HumanoidRig.HorseLooks; i++)
                {
                    var r = new Rect(x + (i % 2) * (w / 2 + 2), y + 84 + (i / 2) * 32, w / 2 - 4, 28);
                    bool cur = d.horsePicked && d.horseLook == i;
                    GUI.enabled = !cur;
                    if (GUI.Button(r, Loc.T(HumanoidRig.HorseLookNames[i]) + (cur ? Loc.T(" (tvůj)") : ""), UIStyle.button)) PickHorse(i);
                    GUI.enabled = true;
                }
                if (d.horsePicked && GUI.Button(new Rect(x, by, 110, 28), Loc.T("Zpět"), UIStyle.button)) horseChange = false;
                if (GUI.Button(new Rect(dialogRect.xMax - 124, by, 110, 28), Loc.T("Sbohem"), UIStyle.button)) { dialogNpc = null; horseChange = false; }
                return;
            }
            if (d.horseQuest == 2)
            {
                bool hasMedal = player.Mounted || ch.FindItem("horse_medal") != null;
                body = Loc.T("Jak se ti jezdí? Medaili v inventáři použij pravým tlačítkem nebo stiskni Ctrl+G a kůň přiběhne.")
                     + "\n" + Loc.T("Tvůj kůň: ") + "<color=#f2cc73>" + Loc.T(HumanoidRig.HorseLookNames[Mathf.Clamp(d.horseLook, 0, HumanoidRig.HorseLooks - 1)]) + "</color>";
                if (GUI.Button(new Rect(hasMedal ? x : x + 176, by, 190, 28), Loc.T("Jiný kůň (") + HorseLookPrice.ToString("N0") + ")", UIStyle.button)) horseChange = true;
                // v0.27.0 (H8): Jezdecký výcvik – od Lv 30 odemkne obyčejný útok ze sedla
                int rk = LocalPlayer.RideQuestKills, rm = LocalPlayer.RideQuestMeters;
                if (d.rideQuest == 2) body += "\n\n<color=#88dd88>" + Loc.T("Jezdecký výcvik máš za sebou – ze sedla už útočíš jako zkušený jezdec.") + "</color>";
                else if (d.level < LocalPlayer.RideQuestLevel) body += "\n\n<color=#aaaaaa>" + Loc.T("Až budeš mít level ") + LocalPlayer.RideQuestLevel + Loc.T(", naučím tě bojovat ze sedla.") + "</color>";
                else
                {
                    body += "\n\n<b><color=#f2cc73>" + Loc.T("Jezdecký výcvik") + "</color></b>\n" + Loc.T("Kůň se nesmí bát boje. Ujeď s ním ") + rm.ToString("N0") + Loc.T(" m a porazte spolu ") + rk + Loc.T(" Rudých tesáků v Údolí Puertono. Pak tě naučím útočit přímo ze sedla.")
                          + "\n<color=#aaccff>" + Loc.T("Odměna: útok ze sedla (obyčejný útok), 150 000 EXP") + "</color>";
                    var br = new Rect(x, by - 34, 170, 28);
                    if (d.rideQuest == 0)
                    {
                        if (GUI.Button(br, Loc.T("Přijmout výcvik"), UIStyle.button))
                        {
                            d.rideQuest = 1; d.rideQuestKills = 0; d.rideQuestMeters = 0f;
                            ch.Msg(Loc.T("Přijat úkol: ") + Loc.T("Jezdecký výcvik"), new Color(0.6f, 1f, 0.6f));
                        }
                    }
                    else if (player.RideQuestDone)
                    {
                        if (GUI.Button(br, Loc.T("Odevzdat úkol"), UIStyle.button))
                        {
                            d.rideQuest = 2; d.mountedCombat = true;
                            ch.Msg(Loc.T("Úkol „") + Loc.T("Jezdecký výcvik") + Loc.T("“ splněn!"), new Color(0.6f, 1f, 0.6f));
                            ch.Msg(Loc.T("Teď můžeš útočit i ze sedla (dovednosti dál jen pěšky)."), new Color(0.85f, 0.95f, 1f));
                            GameUI.I?.QuestBanner(Loc.T("Útok ze sedla"), Loc.T("Obyčejný útok už tě nesesadí z koně."));
                            ch.AddExp(150000);
                            Sfx.Play(SfxId.QuestNew);
                            ch.Changed();
                        }
                    }
                    else GUI.Label(new Rect(x, by - 30, w, 20), Loc.T("Postup: ") + d.rideQuestKills + " / " + rk + ", " + Mathf.FloorToInt(d.rideQuestMeters) + " / " + rm + " m", UIStyle.label);
                }
                if (!hasMedal)
                {
                    body += "\n\n" + Loc.T("Ty jsi medaili ztratil? Za 50 000 Lun ti dám novou.");
                    if (GUI.Button(new Rect(x, by, 170, 28), Loc.T("Nová medaile (50 000)"), UIStyle.button))
                    {
                        var it = new ItemInstance("horse_medal");
                        if (d.yang < 50000) ch.Msg(Loc.T("Nemáš dost Lun."));
                        else if (!ch.inv.HasSpaceFor(it)) ch.Msg(Loc.T("Uvolni místo v inventáři."));
                        else { d.yang -= 50000; ch.inv.Add(it); ch.Msg(Loc.T("Získal jsi: ") + it.DisplayName, new Color(0.85f, 0.95f, 1f)); ch.Changed(); }
                    }
                }
            }
            else
            {
                body = Loc.T("Kančí rypáci z Vlčích plání mi plaší koně u ohrady. Zabij jich ") + need + Loc.T(" a jednoho koně ti svěřím. Dostaneš Stříbrnou medaili – s ní si koně kdykoliv přivoláš.")
                     + "\n\n<color=#aaccff>" + Loc.T("Odměna: Stříbrná medaile (kůň), 20 000 EXP") + "</color>";
                if (d.horseQuest == 0)
                {
                    if (d.level < LocalPlayer.HorseQuestLevel) GUI.Label(new Rect(x, by - 22, w, 20), Loc.T("<color=#ff8866>Potřebuješ level ") + LocalPlayer.HorseQuestLevel + ".</color>", UIStyle.label);
                    else if (GUI.Button(new Rect(x, by, 110, 28), Loc.T("Přijmout"), UIStyle.button))
                    {
                        d.horseQuest = 1; d.horseQuestProgress = 0;
                        ch.Msg(Loc.T("Přijat úkol: ") + Loc.T("Kanci na pastvině"), new Color(0.6f, 1f, 0.6f));
                    }
                }
                else if (d.horseQuestProgress >= need)
                {
                    if (GUI.Button(new Rect(x, by, 140, 28), Loc.T("Odevzdat úkol"), UIStyle.button))
                    {
                        var it = new ItemInstance("horse_medal");
                        if (!ch.inv.HasSpaceFor(it)) { ch.Msg(Loc.T("Uvolni místo v inventáři.")); return; }
                        ch.inv.Add(it);
                        d.horseQuest = 2;
                        ch.Msg(Loc.T("Úkol „") + Loc.T("Kanci na pastvině") + Loc.T("“ splněn!"), new Color(0.6f, 1f, 0.6f));
                        ch.Msg(Loc.T("Získal jsi: ") + it.DisplayName + Loc.T(" – pravým tlačítkem nebo Ctrl+G nasedneš na koně."), new Color(0.85f, 0.95f, 1f));
                        ch.Msg(Loc.T("Teď si vyber koně z výběhu."), new Color(0.95f, 0.85f, 0.5f));
                        ch.AddExp(20000);
                        ch.Changed();
                    }
                }
                else GUI.Label(new Rect(x, by - 22, w, 20), Loc.T("Postup: ") + d.horseQuestProgress + " / " + need, UIStyle.label);
            }
            GUI.Label(new Rect(x, y + 22, w, by - y - 60), body, UIStyle.label);
            if (GUI.Button(new Rect(dialogRect.xMax - 124, by, 110, 28), Loc.T("Sbohem"), UIStyle.button)) dialogNpc = null;
        }
    }
}
