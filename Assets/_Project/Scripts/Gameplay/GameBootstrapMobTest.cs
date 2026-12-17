using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace M2
{
    /// <summary>
    /// v0.23.0: galerie mobů (-featuretest &lt;složka&gt; -mobtest [-mobs id1,id2]). Každé monstrum zvlášť zboku vlastní kamerou:
    /// klid, chůze, 4 fáze běžného útoku a 3 fáze silného útoku (boss). Pevný krok času (Time.captureDeltaTime), takže fáze
    /// útoku jsou vždy stejné. Listy po 6 monstrech: mobs_00.png, mobs_01.png …
    /// </summary>
    public partial class GameBootstrap
    {
        IEnumerator MobTest(string dir, System.Text.StringBuilder log)
        {
            var args = System.Environment.GetCommandLineArgs();
            int ai = System.Array.IndexOf(args, "-mobs");
            var ids = new List<string>();
            if (ai >= 0 && ai + 1 < args.Length) ids.AddRange(args[ai + 1].Split(','));
            else foreach (var m in DB.Mobs.Values) if (!m.isMetin) ids.Add(m.id);
            foreach (var mm in world.monsters.Values) mm.gameObject.SetActive(false);
            player.rig.gameObject.SetActive(false);
            // volné místo za vesnicí (stejné jako přehlídka výbavy)
            player.TeleportTo(WorldMap.All[0].origin + new Vector3(110f, 0, 130f), 0f);
            yield return new WaitForSeconds(0.5f);
            Vector3 at = WorldMap.GroundAt(player.transform.position + player.transform.forward * 10f);

            var cg = new GameObject("MobCam"); var cam = cg.AddComponent<Camera>();
            cam.enabled = false; cam.nearClipPlane = 0.05f; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.55f, 0.6f, 0.66f);
            cam.fieldOfView = 30f;
            cam.cullingMask = 1 << 31;
            const int W = 300, H = 260, COLS = 9, ROWS = 6;
            var rt = new RenderTexture(W, H, 24); cam.targetTexture = rt;
            var tile = new Texture2D(W, H, TextureFormat.RGB24, false);
            Texture2D sheet = null;
            int row = 0, sheetN = 0;
            float oldCap = Time.captureDeltaTime;
            Time.captureDeltaTime = 1f / 60f;
            float[] normal = { 0.2f, 0.42f, 0.55f, 0.75f }, heavy = { 0.4f, 0.55f, 0.68f };
            foreach (var id in ids)
            {
                // v0.23.2: "player:<povolání>:<0 muž/1 žena>" = postava hráče, snímky chůze po 7 snímcích (roucho, kyčle, kolena)
                bool isPlayer = id.StartsWith("player:");
                MobDef d = null;
                if (!isPlayer && !DB.Mobs.TryGetValue(id, out d)) { log.AppendLine("MOB ? " + id); continue; }
                if (sheet == null) { sheet = new Texture2D(W * COLS, H * ROWS, TextureFormat.RGB24, false); var px = sheet.GetPixels(); for (int i = 0; i < px.Length; i++) px[i] = new Color(0.3f, 0.3f, 0.32f); sheet.SetPixels(px); }
                var holder = new GameObject("gal_" + id).transform;
                holder.position = at;
                holder.rotation = Quaternion.identity;
                Rig rig;
                if (isPlayer)
                {
                    var pp = id.Split(':');
                    var hr = HumanoidRig.Build(holder, Color.gray, new Color(0.25f, 0.2f, 0.18f));
                    hr.SetJob(int.Parse(pp[1]), int.Parse(pp[2]));
                    rig = hr;
                }
                else rig = Monster.BuildRig(holder, d, out _);
                yield return null;
                // jen monstrum na vlastní vrstvě – okolí (kameny, stromy) nepřekáží
                foreach (var tr in holder.GetComponentsInChildren<Transform>(true)) tr.gameObject.layer = 31;
                // velikost podle skutečného modelu
                var b = new Bounds(holder.position + Vector3.up, Vector3.one * 0.5f);
                foreach (var r in holder.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
                float size = Mathf.Max(b.size.y, b.size.z * 0.8f, 1.2f);
                // střed trochu vpředu – výpady a skoky vyrazí dopředu
                Vector3 c = new Vector3(holder.position.x, holder.position.y + size * 0.5f, b.center.z + size * 0.15f);
                Vector3 dirV = Quaternion.Euler(0, 62f, 0) * Vector3.forward;   // zepředu a z boku
                float dist = size * (rig is HumanoidRig ? 0.58f : 0.8f) / Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) + 0.6f;
                cam.transform.position = c + dirV * dist + Vector3.up * size * 0.25f;
                cam.transform.LookAt(c);
                int col = 0;
                void Grab()
                {
                    foreach (var tr in holder.GetComponentsInChildren<Transform>(true)) tr.gameObject.layer = 31;   // i nově vzniklé stopy zbraní
                    cam.Render();
                    RenderTexture.active = rt; tile.ReadPixels(new Rect(0, 0, W, H), 0, 0); RenderTexture.active = null;
                    sheet.SetPixels(col * W, (ROWS - 1 - row) * H, W, H, tile.GetPixels());
                    col++;
                }
                IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return new WaitForEndOfFrame(); }
                if (isPlayer)
                {
                    rig.move01 = 0f; yield return Frames(20); Grab();
                    rig.move01 = 1f; yield return Frames(30);
                    for (int i = 0; i < COLS - 1; i++) { yield return Frames(7); Grab(); }
                    log.AppendLine("MOB " + id + " size=" + size.ToString("0.00") + " rig=" + rig.GetType().Name);
                    Destroy(holder.gameObject); row++;
                    if (row == ROWS)
                    {
                        File.WriteAllBytes(Path.Combine(dir, "mobs_" + sheetN.ToString("00") + ".png"), sheet.EncodeToPNG());
                        Destroy(sheet); sheet = null; row = 0; sheetN++;
                    }
                    continue;
                }
                // klid
                rig.move01 = 0f;
                yield return Frames(20); Grab();
                // chůze (do strany se nehýbe, jen animace)
                rig.move01 = 1f;
                yield return Frames(23); Grab();
                rig.move01 = 0f;
                yield return Frames(30);
                // běžný útok: 1 s, snímky ve fázích
                rig.PlayAttack(0, 1f);
                int f0 = 0;
                foreach (var ph in normal) { int f = Mathf.RoundToInt(ph * 60f); yield return Frames(f - f0); f0 = f; Grab(); }
                yield return Frames(70 - f0);
                // silný útok (slam bosse) – u ostatních taky, ať je vidět, že nic neutrhne
                rig.PlayAttack(2, 1.2f);
                f0 = 0;
                foreach (var ph in heavy) { int f = Mathf.RoundToInt(ph * 72f); yield return Frames(f - f0); f0 = f; Grab(); }
                yield return Frames(20);
                log.AppendLine("MOB " + id + " model=" + d.model + " size=" + size.ToString("0.00") + " rig=" + rig.GetType().Name);
                Destroy(holder.gameObject);
                row++;
                if (row == ROWS)
                {
                    File.WriteAllBytes(Path.Combine(dir, "mobs_" + sheetN.ToString("00") + ".png"), sheet.EncodeToPNG());
                    Destroy(sheet); sheet = null; row = 0; sheetN++;
                }
            }
            if (sheet != null) { File.WriteAllBytes(Path.Combine(dir, "mobs_" + sheetN.ToString("00") + ".png"), sheet.EncodeToPNG()); Destroy(sheet); }
            Time.captureDeltaTime = oldCap;
            cam.targetTexture = null; Destroy(rt); Destroy(cg); Destroy(tile);
            log.AppendLine("MOBTEST OK " + ids.Count);
        }
    }
}
