using System;
using System.IO;
using UnityEngine;

namespace M2
{
    /// <summary>
    /// v0.28.0 (K2): režim fotek (F10) skryje celé UI i kurzor; F12 uloží snímek (i mimo režim, tehdy s UI).
    /// Snímky jdou do složky Snimky vedle hry; když tam hra nesmí zapisovat, do složky s uloženými daty.
    /// </summary>
    public static class PhotoMode
    {
        public static bool Active { get; private set; }
        public static string LastFile;
        static float hintUntil; static string hint;
        static int quietFrame = -1;   // do tohoto snímku se nic nekreslí (právě se fotí)
        static string announce; static int announceFrame;

        public static void Toggle()
        {
            Active = !Active;
            if (Active)
            {
                hint = string.Format(Loc.T("Režim fotek: {0} = vyfotit, {1} nebo Esc = konec"), Keybinds.Name(Keybinds.Get(Act.Screenshot)), Keybinds.Name(Keybinds.Get(Act.Photo)));
                hintUntil = Time.unscaledTime + 3f;
            }
            else { hintUntil = 0f; Cursor.visible = !CameraRig.Rotating; }
        }

        public static void Exit() { if (Active) Toggle(); }

        /// <summary>Volá GameUI každý snímek.</summary>
        public static void Tick()
        {
            if (Active) Cursor.visible = false;   // otáčení kamery kurzor po puštění zase zapíná
            if (announce != null && Time.frameCount > announceFrame)
            {
                Sfx.Play(SfxId.Click, 0.8f);
                if (Active) { hint = announce; hintUntil = Time.unscaledTime + 2.5f; }
                else GameUI.I?.AddChat(announce, new Color(0.7f, 0.9f, 1f));
                announce = null;
            }
        }

        public static string Folder()
        {
            try
            {
                if (Application.platform == RuntimePlatform.WindowsPlayer || Application.platform == RuntimePlatform.LinuxPlayer)
                {
                    string d = Path.Combine(Path.GetDirectoryName(Application.dataPath), "Snimky");
                    Directory.CreateDirectory(d);
                    string probe = Path.Combine(d, ".zapis");
                    File.WriteAllText(probe, ""); File.Delete(probe);
                    return d;
                }
            }
            catch (Exception) { }
            string p = Path.Combine(Application.persistentDataPath, "Snimky");
            Directory.CreateDirectory(p);
            return p;
        }

        public static void Shoot()
        {
            try
            {
                string name = "Fuanoh_" + DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss_fff") + ".png";
                LastFile = Path.Combine(Folder(), name);
                if (Active) quietFrame = Time.frameCount + 1;   // nápověda nesmí být na snímku
                ScreenCapture.CaptureScreenshot(LastFile);
                announce = Loc.T("Snímek uložen: ") + LastFile; announceFrame = Time.frameCount + 1;
            }
            catch (Exception e) { GameUI.I?.AddChat(Loc.T("Snímek se nepodařilo uložit: ") + e.Message, new Color(1f, 0.6f, 0.4f)); }
        }

        /// <summary>Jediné, co se v režimu fotek kreslí: krátká nápověda dole.</summary>
        public static void DrawHint(float W, float H)
        {
            if (Event.current.type != EventType.Repaint || Time.frameCount <= quietFrame || Time.unscaledTime > hintUntil) return;
            UIStyle.Shadow(new Rect(20, H - 50, W - 40, 24), hint, UIStyle.labelCenter, Color.white);
        }
    }
}
