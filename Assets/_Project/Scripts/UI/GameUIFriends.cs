using System.Collections.Generic;
using UnityEngine;

namespace M2
{
    /// <summary>
    /// Přátelé a soukromé zprávy (M6, v0.14.0). Seznam jmen se ukládá s postavou. „Online“ = je ve stejné hře
    /// (hra nemá centrální server, takže se dá poznat jen to). Šeptání jde přes hostitele: /w jméno text, /r text.
    /// </summary>
    public partial class GameUI
    {
        bool showFriends;
        string friendInput = "";
        Vector2 friendScroll;
        readonly HashSet<string> onlineNames = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
        float friendsTickT;
        bool friendsFirstTick = true;

        public bool TestShowFriends { get => showFriends; set => showFriends = value; }
        List<string> Friends => player != null ? player.ch.data.friends : null;

        public bool IsFriend(string name)
        {
            var f = Friends;
            if (f == null || string.IsNullOrEmpty(name)) return false;
            foreach (var n in f) if (string.Equals(n, name, System.StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        public bool IsOnline(string name) => onlineNames.Contains(name);

        public void AddFriend(string name)
        {
            name = (name ?? "").Trim();
            var f = Friends;
            if (f == null || name.Length == 0) return;
            if (string.Equals(name, player.playerName, System.StringComparison.OrdinalIgnoreCase)) { AddChat(Loc.T("Sám sebe do přátel přidat nejde."), new Color(1f, 0.5f, 0.4f)); return; }
            if (IsFriend(name)) { AddChat(name + Loc.T(" už je mezi přáteli."), UIStyle.goldC); return; }
            if (f.Count >= 50) { AddChat(Loc.T("Seznam přátel je plný (50)."), new Color(1f, 0.5f, 0.4f)); return; }
            f.Add(name.Length > 24 ? name.Substring(0, 24) : name);
            player.ch.Changed();
            AddChat(Loc.T("Přidán do přátel: ") + name, Social.WhisperColor);
        }

        public void RemoveFriend(string name)
        {
            var f = Friends;
            if (f == null) return;
            f.RemoveAll(n => string.Equals(n, name, System.StringComparison.OrdinalIgnoreCase));
            player.ch.Changed();
            AddChat(Loc.T("Odebrán z přátel: ") + name, UIStyle.goldC);
        }

        /// <summary>Jednou za sekundu: kdo je ve hře, oznámení o příchodu a odchodu přátel.</summary>
        void FriendsTick()
        {
            if (player == null || Time.unscaledTime < friendsTickT) return;
            friendsTickT = Time.unscaledTime + 1f;
            var now = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
            if (World.I != null)
                foreach (var a in World.I.avatars)
                    if (a is RemotePlayer rp && rp != null && !string.IsNullOrEmpty(rp.playerName)) now.Add(rp.playerName);
            if (!friendsFirstTick)
            {
                foreach (var n in now) if (!onlineNames.Contains(n) && IsFriend(n)) AddChat(Loc.T("Přítel ") + n + Loc.T(" je online."), Social.WhisperColor);
                foreach (var n in onlineNames) if (!now.Contains(n) && IsFriend(n)) AddChat(Loc.T("Přítel ") + n + Loc.T(" odešel ze hry."), new Color(0.75f, 0.6f, 0.8f));
            }
            friendsFirstTick = false;
            onlineNames.Clear();
            foreach (var n in now) onlineNames.Add(n);
        }

        /// <summary>Předvyplní chat „/w jméno “.</summary>
        void StartWhisper(string name)
        {
            chatInput = "/w " + name + " ";
            focusChatNext = true;
        }

        void DrawFriends()
        {
            if (!showFriends || player == null) return;
            var f = Friends;
            var r = new Rect(W / 2 - 200, H / 2 - 210, 400, 420);
            UIStyle.DropShadow(r);
            GUI.Box(r, GUIContent.none, UIStyle.panel);
            Mark(r);
            int online = 0; foreach (var n in f) if (IsOnline(n)) online++;
            GUI.Label(new Rect(r.x, r.y + 8, r.width, 22), Loc.T("Přátelé") + " (" + online + " / " + f.Count + " online)", UIStyle.title);
            if (GUI.Button(new Rect(r.xMax - 30, r.y + 6, 24, 22), "×", UIStyle.buttonSmall)) { showFriends = false; return; }
            float x = r.x + 14, y = r.y + 40, w = r.width - 28;
            // přidat jméno
            GUI.SetNextControlName("friendInput");
            friendInput = GUI.TextField(new Rect(x, y, w - 96, 24), friendInput, 24, UIStyle.textField);
            if (GUI.Button(new Rect(x + w - 90, y, 90, 24), Loc.T("Přidat"), UIStyle.buttonSmall) && friendInput.Trim().Length > 0) { AddFriend(friendInput); friendInput = ""; }
            y += 32;
            var view = new Rect(x, y, w, r.yMax - y - 34);
            const float rowH = 32;
            // online nahoře
            var sorted = new List<string>(f);
            sorted.Sort((a, b) => IsOnline(a) != IsOnline(b) ? (IsOnline(a) ? -1 : 1) : string.Compare(a, b, System.StringComparison.OrdinalIgnoreCase));
            friendScroll = GUI.BeginScrollView(view, friendScroll, new Rect(0, 0, w - 16, Mathf.Max(view.height, sorted.Count * rowH)));
            for (int i = 0; i < sorted.Count; i++)
            {
                string n = sorted[i];
                bool on = IsOnline(n);
                var row = new Rect(0, i * rowH, w - 16, rowH - 4);
                if (i % 2 == 0 && Event.current.type == EventType.Repaint) UIStyle.Fill(row, new Color(1f, 1f, 1f, 0.04f));
                if (Event.current.type == EventType.Repaint) UIStyle.Fill(new Rect(row.x + 8, row.y + 10, 9, 9), on ? new Color(0.35f, 0.95f, 0.4f) : new Color(0.45f, 0.45f, 0.45f));
                GUI.Label(new Rect(row.x + 24, row.y + 4, row.width - 200, 22), on ? "<b>" + n + "</b>" : "<color=#999999>" + n + "</color>", UIStyle.label);
                GUI.enabled = on;
                if (GUI.Button(new Rect(row.xMax - 170, row.y + 2, 84, 24), Loc.T("Napsat"), UIStyle.buttonSmall)) { StartWhisper(n); showFriends = false; }
                GUI.enabled = true;
                if (GUI.Button(new Rect(row.xMax - 82, row.y + 2, 80, 24), Loc.T("Odebrat"), UIStyle.buttonSmall)) { RemoveFriend(n); break; }
            }
            GUI.EndScrollView();
            if (f.Count == 0) GUI.Label(new Rect(x, y + 10, w, 60), "<color=#aaaaaa>" + Loc.T("Zatím nikdo. Přidej jméno nahoře nebo pravým tlačítkem na hráče → Přidat do přátel.") + "</color>", UIStyle.labelCenter);
            GUI.Label(new Rect(x, r.yMax - 30, w, 22), "<color=#aaaaaa>" + Loc.T("Soukromá zpráva: /w jméno text, odpověď: /r text") + "</color>", UIStyle.labelSmall);
        }
    }
}
