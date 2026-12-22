using System.Text;
using System.Linq;
using System.Collections.Generic;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace M2
{
    /// <summary>
    /// Vstupní bod hry: postaví svět, kameru, světla, UI a řídí přechody menu → hra → menu.
    /// Argumenty: -server [port] = dedikovaný server bez grafiky hráče, -autotest &lt;složka&gt; = automatický test se screenshoty.
    /// </summary>
    public partial class GameBootstrap : MonoBehaviour
    {
        public static GameBootstrap I;
        World world;
        CameraRig camRig;
        GameUI gameUI;
        MenuUI menu;
        LocalPlayer player;
        GameObject preview;
        GameMode mode;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoCreate()
        {
            if (FindAnyObjectByType<GameBootstrap>() != null) return;
            new GameObject("Bootstrap").AddComponent<GameBootstrap>();
        }

        void Awake()
        {
            if (I != null && I != this) { Destroy(gameObject); return; }
            I = this;
            {   // v0.17.0 (O2): mapy se staví až při vstupu; testy jednoho hráče, srovnání -noopt a server staví vše hned
                var a0 = System.Environment.GetCommandLineArgs();
                foreach (var f in new[] { "-allmaps", "-featuretest", "-questtest", "-balancetest", "-server", "-noopt" })
                    if (System.Array.IndexOf(a0, f) >= 0) World.BuildAllAtStart = true;
            }
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-noopt") >= 0)
            {   // v0.15.0: srovnávací měření – nové optimalizace vypnuté (slučování, skrývání map, dávkování čísel, cache lišty)
                MeshMerge.Enabled = false; Instancer.Enabled = false; RigJobs.Enabled = false; MapCulling.Enabled = false; GameUI.BarCache = false; GameUI.BatchNumbers = false;
            }
            Loc.Init();   // tabulky Unity Localization před daty hry (DB) – ta se tvoří už v cílovém jazyce
            DB.Init();
            Application.targetFrameRate = 144;
            QualitySettings.vSyncCount = 1;
            Application.runInBackground = true;

            // vypnout kamery/světla z případné výchozí scény
            foreach (var c in FindObjectsByType<Camera>()) c.gameObject.SetActive(false);
            foreach (var l in FindObjectsByType<Light>()) l.gameObject.SetActive(false);

            SetupLighting();

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.2f; cam.farClipPlane = 420f; cam.fieldOfView = 50f;
            cam.clearFlags = CameraClearFlags.Skybox;
            camGo.AddComponent<AudioListener>();
            camRig = camGo.AddComponent<CameraRig>();
            WaterReflection.Attach(cam);   // v0.17.0 (G2)
            camRig.menuMode = true;

            var wgo = new GameObject("World");
            world = wgo.AddComponent<World>();
            world.Build();

            gameObject.AddComponent<Music>();
            gameObject.AddComponent<Ambience>();
            SettingsUI.ApplyStartup();   // hlasitost, VSync a limit snímků z nastavení
            GameCursor.Set(GameCursor.Kind.Normal);
            PostFX.Ensure();
            gameUI = gameObject.AddComponent<GameUI>();
            menu = gameObject.AddComponent<MenuUI>();
            menu.OnStart = StartGame;
            menu.OnQuit = Quit;
            menu.OnPreview = ShowPreview;
            menu.OnPreviewNew = (job, gender) => ShowPreviewData(PlayerData.CreateNew("", job, gender));
            gameUI.OnLogout = Logout;
            gameUI.OnMainMenu = () => { Logout(); menu.Show(MenuUI.Screen2.Login); };
            gameUI.OnQuit = Quit;

            string[] args = System.Environment.GetCommandLineArgs();
            int si = System.Array.IndexOf(args, "-server");
            int ti = System.Array.IndexOf(args, "-autotest");
#if UNITY_SERVER
            if (si < 0) { System.Array.Resize(ref args, args.Length + 1); args[args.Length - 1] = "-server"; si = args.Length - 1; }   // serverový build = vždy dedikovaný server
#endif
            if (si >= 0)
            {
                int port = Net.DefaultPort;
                if (si + 1 < args.Length) int.TryParse(args[si + 1], out port);
                if (port <= 0) port = Net.DefaultPort;
                StartDedicated(port);
            }
            else if (System.Array.IndexOf(args, "-mptest") >= 0)
            {
                int mi = System.Array.IndexOf(args, "-mptest");
                string role = mi + 1 < args.Length ? args[mi + 1] : "host";
                string dir = mi + 2 < args.Length ? args[mi + 2] : Path.Combine(Application.persistentDataPath, "mptest");
                HostGuard.Relaxed = true;
                StartCoroutine(MpTest(role, dir));
            }
            else if (System.Array.IndexOf(args, "-mploottest") >= 0)   // v0.28.0
            {
                int mi = System.Array.IndexOf(args, "-mploottest");
                HostGuard.Relaxed = true;
                StartCoroutine(MpLootTest(args[mi + 1], args[mi + 2]));
            }
            else if (System.Array.IndexOf(args, "-mpforesttest") >= 0)   // v0.29.0
            {
                int mi = System.Array.IndexOf(args, "-mpforesttest");
                HostGuard.Relaxed = true;
                StartCoroutine(ForestMpTest(args[mi + 1], args[mi + 2]));
            }
            else if (System.Array.IndexOf(args, "-mptempletest") >= 0)
            {
                int mi = System.Array.IndexOf(args, "-mptempletest");
                string role = mi + 1 < args.Length ? args[mi + 1] : "host";
                string dir = mi + 2 < args.Length ? args[mi + 2] : Path.Combine(Application.persistentDataPath, "mptempletest");
                HostGuard.Relaxed = true;
                StartCoroutine(TempleMpTest(role, dir));
            }
            else if (System.Array.IndexOf(args, "-pvptest") >= 0)
            {
                int mi = System.Array.IndexOf(args, "-pvptest");
                string role = mi + 1 < args.Length ? args[mi + 1] : "host";
                string dir = mi + 2 < args.Length ? args[mi + 2] : Path.Combine(Application.persistentDataPath, "pvptest");
                HostGuard.Relaxed = true;
                StartCoroutine(PvpSkillTest(role, dir));
            }
            else if (System.Array.IndexOf(args, "-nettest") >= 0)
            {
                int mi = System.Array.IndexOf(args, "-nettest");
                string role = mi + 1 < args.Length ? args[mi + 1] : "host";
                string dir = mi + 2 < args.Length ? args[mi + 2] : Path.Combine(Application.persistentDataPath, "nettest");
                string url = mi + 3 < args.Length ? args[mi + 3] : Net.DefaultRelay;
                StartCoroutine(NetTest(role, dir, url));
            }
            else if (System.Array.IndexOf(args, "-tradetest") >= 0)
            {
                int mi = System.Array.IndexOf(args, "-tradetest");
                string role = mi + 1 < args.Length ? args[mi + 1] : "host";
                string dir = mi + 2 < args.Length ? args[mi + 2] : Path.Combine(Application.persistentDataPath, "tradetest");
                HostGuard.Relaxed = true;
                StartCoroutine(TradeTest(role, dir));
            }
            else if (System.Array.IndexOf(args, "-balancetest") >= 0)
            {
                int bi = System.Array.IndexOf(args, "-balancetest");
                StartCoroutine(BalanceTest(bi + 1 < args.Length ? args[bi + 1] : Path.Combine(Application.persistentDataPath, "balancetest")));
            }
            else if (System.Array.IndexOf(args, "-questtest") >= 0)
            {
                int qi = System.Array.IndexOf(args, "-questtest");
                StartCoroutine(QuestTest(qi + 1 < args.Length ? args[qi + 1] : Path.Combine(Application.persistentDataPath, "questtest")));
            }
            else if (System.Array.IndexOf(args, "-perftest") >= 0)
            {
                int pi2 = System.Array.IndexOf(args, "-perftest");
                StartCoroutine(PerfTest(pi2 + 1 < args.Length ? args[pi2 + 1] : Path.Combine(Application.persistentDataPath, "perftest")));
            }
            else if (System.Array.IndexOf(args, "-featuretest") >= 0)
            {
                int fi = System.Array.IndexOf(args, "-featuretest");
                StartCoroutine(FeatureTest(fi + 1 < args.Length ? args[fi + 1] : Path.Combine(Application.persistentDataPath, "featuretest")));
            }
            else if (ti >= 0)
            {
                string dir = ti + 1 < args.Length ? args[ti + 1] : Path.Combine(Application.persistentDataPath, "autotest");
                StartCoroutine(AutoTest(dir));
            }
            else menu.Show(MenuUI.Screen2.Login);
        }

        void SetupLighting()
        {
            var sunGo = new GameObject("Sun");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.95f, 0.85f);
            sun.intensity = 1.25f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.75f;
            sunGo.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.62f, 0.7f, 0.82f);
            RenderSettings.ambientEquatorColor = new Color(0.5f, 0.52f, 0.48f);
            RenderSettings.ambientGroundColor = new Color(0.28f, 0.25f, 0.2f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.72f, 0.78f, 0.82f);
            RenderSettings.fogStartDistance = 70f;
            RenderSettings.fogEndDistance = 260f;
            var sky = Resources.Load<Material>("Materials/Skybox");
            if (sky != null) RenderSettings.skybox = sky;
            gameObject.AddComponent<Sky>();   // v0.26.0 (G1): obloha podle mapy
        }

        // ---------- Náhled postavy ve výběru ----------
        void ShowPreview(int slot)
        {
            var d = menu.Slot(slot);
            if (d == null) { if (preview) Destroy(preview); camRig.menuMode = true; return; }
            ShowPreviewData(d);
        }

        void ShowPreviewData(PlayerData d)
        {
            if (preview) Destroy(preview);
            preview = new GameObject("Preview");
            Vector3 p = WorldMap.GroundAt(new Vector3(0, 0, -16f));
            preview.transform.position = p;
            preview.transform.rotation = Quaternion.Euler(0, 180f, 0);
            var rig = HumanoidRig.Build(preview.transform, Color.gray, new Color(0.25f, 0.2f, 0.18f));
            rig.SetJob(d.job, d.gender);
            var e = d.equipment;
            rig.SetEquipment(e[0]?.id, e[0]?.plus ?? 0, e[1]?.id, e[1]?.plus ?? 0, e[2]?.id, e[3]?.id, e[4]?.id, e[5]?.id);
            preview.AddComponent<Spin>();
            camRig.menuMode = false;
            camRig.target = null;
            camRig.transform.position = p + new Vector3(1.2f, 1.6f, -4.2f);
            camRig.transform.rotation = Quaternion.LookRotation(p + new Vector3(0.9f, 1.1f, 0) - camRig.transform.position);
        }

        class Spin : MonoBehaviour { void Update() { transform.Rotate(0, 20f * Time.deltaTime, 0); } }

        // ---------- Start hry ----------
        void StartGame(int slot, PlayerData data, GameMode m, string ip, int port)
        {
            mode = m;
            world.ResetAll();
            if (m == GameMode.Client)
            {
                var net = Net.Create();
                bool ok = menu.relay ? net.StartClientRelay(menu.relayUrl, menu.roomCode, data.name) : net.StartClient(ip, port, data.name);
                if (!ok) { menu.SetError(net.status); return; }
                world.authority = false;
                net.OnDisconnected = null;
                net.OnDisconnected += msg => { gameUI.AddChat(msg, new Color(1f, 0.4f, 0.3f)); StartCoroutine(DelayedLogout(msg)); };
            }
            else
            {
                world.authority = true;
                if (m == GameMode.Host)
                {
                    var net = Net.Create();
                    if (!(menu.relay ? net.StartHostRelay(menu.relayUrl, menu.PublicRoomChosen, data.name, data.level) : net.StartHost(port))) { menu.SetError(net.status); return; }
                }
                world.CreateSpawns();
            }
            if (preview) Destroy(preview);
            camRig.menuMode = false;
            player = LocalPlayer.Create(data, slot, camRig, 1);
            world.EnsureMapAt(player.transform.position);   // v0.17.0 (O2): mapa, kde se postava objeví
            player.TeleportTo(player.transform.position, player.transform.eulerAngles.y);   // na skutečný terén
            var pl = player;
            world.StartBackgroundBuild(() => pl != null ? pl.transform.position : Vector3.zero);   // v0.17.0 (O3): ostatní mapy postupně na pozadí
            if (m == GameMode.Client) player.playerId = 0; // přidělí server
            gameUI.Bind(player);
            menu.Show(MenuUI.Screen2.Hidden);
            gameUI.AddChat(Loc.T("Vítej ve hře Fuanoh, ") + data.name + Loc.T("! Stiskni H pro ovládání."), UIStyle.goldC);
            if (m == GameMode.Host && Net.I != null) gameUI.AddChat(Net.I.status, new Color(0.6f, 1f, 0.6f));
            if (m == GameMode.Host && Net.I != null && !string.IsNullOrEmpty(Net.I.roomCode)) gameUI.AddChat(Loc.T("Pošli kamarádům kód ") + Net.I.roomCode + Loc.T(" – připojí se v menu přes „Připojit se kódem“."), new Color(0.6f, 1f, 0.6f));
            if (m == GameMode.Client && Net.I != null) gameUI.AddChat(Net.I.status, new Color(0.6f, 1f, 0.6f));
        }

        IEnumerator DelayedLogout(string msg)
        {
            yield return new WaitForSeconds(2f);
            Logout();
            menu.SetError(msg);
        }

        void Logout()
        {
            if (player != null) { player.Save(); Destroy(player.gameObject); player = null; }
            gameUI.player = null;
            if (Net.I != null) { Net.I.Shutdown(); }
            world.ResetAll();
            world.authority = true;
            camRig.menuMode = true;
            camRig.target = null;
            menu.Show(MenuUI.Screen2.CharSelect);
        }

        void Quit()
        {
            if (player != null) player.Save();
            Net.I?.Shutdown();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        void OnApplicationQuit()
        {
            if (player != null) player.Save();
            SaveSystem.Flush();   // v0.28.0 (O1): zápis běží ve vlákně, před koncem hry ho dokončit
        }

        // ---------- Dedikovaný server ----------
        void StartDedicated(int port)
        {
            var net = Net.Create();
            net.dedicated = true;
            world.authority = true;
            world.EnsureAll();   // server hlídá všechny mapy najednou
            if (!net.StartHost(port)) { Debug.LogError(net.status); }
            // headless (Linux server, -batchmode -nographics): takt 30 snímků/s, ať server nežere celé jádro
            if (Application.isBatchMode || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                Application.targetFrameRate = 30;
                QualitySettings.vSyncCount = 0;
                AudioListener.volume = 0f;
            }
            world.CreateSpawns();
            menu.Show(MenuUI.Screen2.Server);
            StartCoroutine(ServerStatus());
        }

        IEnumerator ServerStatus()
        {
            while (true)
            {
                menu.serverStatus = (Net.I != null ? Net.I.status : "") + Loc.T("\nPřipojených hráčů: ") + (Net.I != null ? Net.I.PlayerCount : 0) + "\nMonster: " + world.monsters.Count;
                if (Application.isBatchMode && Time.frameCount % 900 < 30) Debug.Log("[Fuanoh server] " + menu.serverStatus.Replace("\n", " | "));   // stav do konzole (bez okna)
                yield return new WaitForSeconds(1f);
            }
        }

        // ---------- Test multiplayeru: dvě instance (host + klient) na 127.0.0.1 ----------
        IEnumerator MpTest(string role, string dir)
        {
            Directory.CreateDirectory(dir);
            var log = new System.Text.StringBuilder();
            var margs = System.Environment.GetCommandLineArgs();
            int mji = System.Array.IndexOf(margs, "-job"), mjob = 0;
            if (mji >= 0 && mji + 1 < margs.Length) int.TryParse(margs[mji + 1], out mjob);
            var data = PlayerData.CreateNew(role == "host" ? "Hostitel" : "Klient", mjob);
            data.playTimeSeconds = 100;
            data.level = 8;
            data.equipment[0] = new ItemInstance(mjob == DB.JobShaman ? "crane_fan" : "crescent_sword", 1, role == "host" ? 4 : 8);
            if (role != "host") { data.equipment[4] = new ItemInstance("steel_shoes"); data.equipment[5] = new ItemInstance("silver_bracelet"); }
            bool hostSawClientDrop = false;
            if (role == "host")
            {
                StartGame(-1, data, GameMode.Host, null, 7790);
                player.TeleportTo(new Vector3(0, 0, 70f), 0f);
                for (int i = 0; i < 40; i++)
                {
                    yield return new WaitForSeconds(1f);
                    if (i == 20) ScreenCapture.CaptureScreenshot(Path.Combine(dir, "host.png"));
                    foreach (var g in world.drops.Values) if (g != null && g.item != null && g.item.id == "lion_shield") hostSawClientDrop = true;
                }
                log.AppendLine("HOST: client drop seen=" + hostSawClientDrop);
                // dojít ke klientovi, aby byl jeho třpyt na dohled kamery
                foreach (var av in world.avatars)
                    if (av is RemotePlayer) { player.TeleportTo(av.Pos + new Vector3(0, 0, -3f), 0f); break; }
                yield return new WaitForSeconds(1.5f);
                ScreenCapture.CaptureScreenshot(Path.Combine(dir, "host_sees_client.png"));
                yield return new WaitForSeconds(0.3f);
                int remoteSparkle = 0, remoteStars = 0;
                foreach (var av in world.avatars)
                    if (av != null && av is RemotePlayer)
                        foreach (var sp in av.GetComponentsInChildren<ItemSparkle>()) { remoteSparkle = Mathf.Max(remoteSparkle, sp.plus); remoteStars += sp.Active; }
                log.AppendLine("HOST: remote player sparkle plus=" + remoteSparkle + " stars=" + remoteStars);
                {
                    var worn = new List<string>();
                    foreach (var av in world.avatars)
                        if (av != null && av is RemotePlayer)
                            foreach (var wg in av.GetComponentsInChildren<WornGear>()) worn.Add(wg.name);
                    log.AppendLine("HOST: remote player worn gear=" + string.Join(",", worn));
                }
                log.AppendLine("HOST: players=" + Net.I.PlayerCount + " avatars=" + world.avatars.Count + " monsters=" + world.monsters.Count + " drops=" + world.drops.Count);
                foreach (var a in world.avatars) log.AppendLine("  avatar " + a.playerId + " " + a.playerName + " lvl" + a.level + " pos=" + a.Pos + " dead=" + a.IsDead);
                // --- parta, sdílená EXP, souboj, kůň klienta ---
                RemotePlayer rp = null;
                foreach (var av in world.avatars) if (av is RemotePlayer r0) { rp = r0; break; }
                if (rp != null)
                {
                    Social.InviteParty(rp);
                    float t = 0; while (t < 10f && !Social.InParty) { t += Time.deltaTime; yield return null; }
                    log.AppendLine("HOST party: inParty=" + Social.InParty + " members=" + Social.partyIds.Count + " sameParty=" + Social.SameParty(player.playerId, rp.playerId) + " after " + t.ToString("0.0") + "s");
                    yield return new WaitForSeconds(2f);
                    ScreenCapture.CaptureScreenshot(Path.Combine(dir, "host_party.png"));
                    long hostExp0 = player.ch.data.exp;
                    var pm = world.NearestMonster(player.transform.position, 150f);
                    if (pm != null)
                    {
                        player.TeleportTo(pm.transform.position + new Vector3(2f, 0, 0), 270f);
                        yield return new WaitForSeconds(3f);   // klient přijde za námi
                        log.AppendLine("HOST kill " + pm.def.id + " mobExp=" + pm.def.exp + " distToClient=" + Vector3.Distance(rp.Pos, pm.transform.position).ToString("0") + " rewardTargets=" + Social.HostRewardTargets(player.playerId, pm.transform.position).Count);
                        pm.ApplyDamage(pm.hp + 10, player, 0f);
                    }
                    yield return new WaitForSeconds(1.5f);
                    log.AppendLine("HOST exp gain from shared kill=" + (player.ch.data.exp - hostExp0));
                    // souboj
                    Social.ChallengeDuel(rp);
                    t = 0; while (t < 10f && Social.duelWith == 0) { t += Time.deltaTime; yield return null; }
                    log.AppendLine("HOST duel accepted=" + (Social.duelWith != 0) + " with=" + Social.duelWith);
                    yield return new WaitForSeconds(1f);
                    ScreenCapture.CaptureScreenshot(Path.Combine(dir, "host_duel_countdown.png"));
                    t = 0; while (t < 5f && !Social.DuelActive) { t += Time.deltaTime; yield return null; }
                    float hp0 = rp.HP01;
                    t = 0;
                    while (t < 25f && Social.duelWith != 0)
                    {
                        t += Time.deltaTime;
                        if (player.pvpTarget == null && !rp.IsDead) player.pvpTarget = rp;
                        if (t > 1.5f && t < 1.6f) ScreenCapture.CaptureScreenshot(Path.Combine(dir, "host_duel_fight.png"));
                        player.ch.hp = player.ch.stats.maxHP;
                        yield return null;
                    }
                    log.AppendLine("HOST duel ended=" + (Social.duelWith == 0) + " after " + t.ToString("0.0") + "s clientHp " + hp0.ToString("0.00") + "->" + rp.HP01.ToString("0.00") + " clientDead=" + rp.IsDead);
                    player.pvpTarget = null;
                    // klient po souboji nasedne na koně
                    t = 0; while (t < 8f && rp.rig.horse == null) { t += Time.deltaTime; yield return null; }
                    log.AppendLine("HOST sees client horse=" + (rp.rig.horse != null));
                    player.TeleportTo(rp.Pos + new Vector3(-4f, 0, 0), 90f);
                    camRig.yaw = 90f;
                    yield return new WaitForSeconds(1.5f);
                    ScreenCapture.CaptureScreenshot(Path.Combine(dir, "host_sees_horse.png"));
                    yield return new WaitForSeconds(0.5f);
                    Social.LeaveParty();
                    yield return new WaitForSeconds(1.5f);
                    log.AppendLine("HOST after leave: inParty=" + Social.InParty);
                }
                else log.AppendLine("HOST: no remote player for social test");
            }
            else
            {
                yield return new WaitForSeconds(6f);
                int cport = 7790; int pi = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-port");
                if (pi >= 0) int.TryParse(System.Environment.GetCommandLineArgs()[pi + 1], out cport);
                StartGame(-1, data, GameMode.Client, "127.0.0.1", cport);
                yield return new WaitForSeconds(3f);
                log.AppendLine("CLIENT: id=" + (player != null ? player.playerId : -1) + " monsters=" + world.monsters.Count + " avatars=" + world.avatars.Count + " status=" + Net.I.status);
                if (player != null)
                {
                    player.TeleportTo(new Vector3(3f, 0, 72f), 0f);
                    yield return new WaitForSeconds(1f);
                    for (int k = 0; k < 4; k++)
                    {
                        var m = world.NearestMonster(player.transform.position, 120f);
                        if (m == null) break;
                        player.TeleportTo(m.transform.position + new Vector3(2f, 0, 0), 270f);
                        player.attackTarget = m; player.selected = m;
                        float t = 0; while (t < 4f && m != null && !m.dead && player != null) { t += Time.deltaTime; yield return null; }
                        if (player == null) break;
                        yield return new WaitForSeconds(0.6f);
                        for (int i = 0; i < 6; i++) { player.PickupNearest(); yield return new WaitForSeconds(0.15f); }
                    }
                    yield return new WaitForSeconds(1f);
                    if (player == null) { log.AppendLine("CLIENT: odpojen před koncem testu"); File.WriteAllText(Path.Combine(dir, role + "_log.txt"), log.ToString()); Application.Quit(); yield break; }
                    ScreenCapture.CaptureScreenshot(Path.Combine(dir, "client.png"));
                    yield return new WaitForSeconds(0.5f);
                    log.AppendLine("CLIENT after fight: kills=" + player.ch.data.kills + " exp=" + player.ch.data.exp + " yang=" + player.ch.data.yang + " inv=" + player.ch.data.inventory.Count + " hp=" + player.ch.hp + " monsters=" + world.monsters.Count + " drops=" + world.drops.Count);
                    // klient vyhodí předmět na zem – host ho musí položit pro všechny, pak ho klient sebere zpátky
                    player.ch.inv.Add(new ItemInstance("lion_shield"));
                    InvEntry dropE = null;
                    foreach (var x in player.ch.data.inventory) if (x.item.id == "lion_shield") dropE = x;
                    player.DropItem(dropE);
                    yield return new WaitForSeconds(1.5f);
                    GroundItem seen = null;
                    foreach (var g in world.drops.Values) if (g != null && g.item != null && g.item.id == "lion_shield") seen = g;
                    log.AppendLine("CLIENT drop: inInvAfterDrop=" + player.ch.inv.Count("lion_shield") + " seenOnGround=" + (seen != null) + " owner=" + (seen != null ? seen.ownerId : -1));
                    if (seen != null) player.RequestPickup(seen);
                    yield return new WaitForSeconds(1.5f);
                    log.AppendLine("CLIENT pick back: inInv=" + player.ch.inv.Count("lion_shield") + " stillOnGround=" + (seen != null && world.drops.ContainsKey(seen.id)));
                    Net.I.SendChat(Loc.T("ahoj ze klienta"), player);
                    player.TeleportTo(new Vector3(2f, 0, 4f), 0f); // počkat v bezpečí vesnice
                    yield return new WaitForSeconds(1f);
                    // zůstat připojen, dokud hostitel nezapíše svůj log a neskončí (max. 25 s)
                    // parta, souboj a kůň: přijmout pozvánky, chodit za hostitelem, po souboji nasednout
                    player.ch.inv.Add(new ItemInstance("horse_medal"));
                    long exp0 = player.ch.data.exp;
                    bool wasDuel = false, rode = false, wasParty = false;
                    float wait = 0f, follow = 0f;
                    while (wait < 110f && player != null && Net.I != null && Net.I.status.StartsWith(Loc.T("Připojeno")))
                    {
                        wait += Time.deltaTime; follow -= Time.deltaTime;
                        if (Social.pending != null) { log.AppendLine("CLIENT invite: " + Social.pending.kind + " from " + Social.pending.name); Social.Answer(true); }
                        if (Social.InParty && !wasParty) { wasParty = true; log.AppendLine("CLIENT party: members=" + Social.partyIds.Count + " names=" + string.Join(",", Social.partyNames)); }
                        if (Social.InParty && follow <= 0f)
                        {
                            follow = 1f;
                            foreach (var av in world.avatars)
                                if (av is RemotePlayer h && Vector3.Distance(h.Pos, player.Pos) > 5f) { player.TeleportTo(h.Pos + new Vector3(1.5f, 0, 1.5f), 0f); break; }
                        }
                        if (Social.duelWith != 0 && !wasDuel)
                        {
                            wasDuel = true;
                            log.AppendLine("CLIENT duel with=" + Social.duelWith + " name=" + Social.duelName + " exp gained in party=" + (player.ch.data.exp - exp0));
                            player.ch.hp = Mathf.Min(player.ch.hp, 160f);
                        }
                        if (wasDuel && Social.duelWith == 0 && !rode)
                        {
                            rode = true;
                            log.AppendLine("CLIENT duel over: hp=" + player.ch.hp.ToString("0") + "/" + player.ch.stats.maxHP + " dead=" + player.IsDead);
                            var med = player.ch.FindItem("horse_medal");
                            if (med != null) player.UseItem(med);
                            log.AppendLine("CLIENT mounted=" + player.Mounted + " medals=" + player.ch.inv.Count("horse_medal"));
                        }
                        if (!wasDuel) player.ch.hp = player.ch.stats.maxHP;   // monstra kolem nesmí klienta zabít před soubojem
                        yield return null;
                    }
                    if (player != null) log.AppendLine("CLIENT end: inParty=" + Social.InParty + " mounted=" + player.Mounted);
                }
            }
            File.WriteAllText(Path.Combine(dir, role + "_log.txt"), log.ToString());
            yield return new WaitForSeconds(0.5f);
            Application.Quit();
        }

        // ---------- Automatický test (screenshoty pro kontrolu) ----------
        IEnumerator AutoTest(string dir)
        {
            Directory.CreateDirectory(dir);
            var log = new System.Text.StringBuilder();
            menu.Show(MenuUI.Screen2.Login);
            yield return new WaitForSeconds(2f);
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, "01_login.png"));
            yield return new WaitForSeconds(0.5f);
            var cargs = System.Environment.GetCommandLineArgs();
            int ji = System.Array.IndexOf(cargs, "-job");
            int job = 0;
            if (ji >= 0 && ji + 1 < cargs.Length) int.TryParse(cargs[ji + 1], out job);
            int gi = System.Array.IndexOf(cargs, "-group");
            int group = 1;
            if (gi >= 0 && gi + 1 < cargs.Length) int.TryParse(cargs[gi + 1], out group);
            group = Mathf.Clamp(group, 1, 2);
            bool shaman = job == DB.JobShaman;
            bool second = group == 2;
            var data = PlayerData.CreateNew("Tester", job);
            data.playTimeSeconds = 100;
            data.level = 12; data.statPoints = 5; data.skillPoints = 5;
            data.skillGroup = group;
            var js = DB.SkillsOf(job, group);
            data.skillLevels[js[0]] = 5; data.skillLevels[js[1]] = 5; data.skillLevels[js[2]] = 3;
            if (shaman && !second) { data.skillLevels[js[3]] = 3; data.skillLevels[js[4]] = 3; data.skillLevels[js[5]] = 3; }
            if (shaman) data.intel = 20;
            if (second) foreach (var sk in js) data.skillLevels[sk] = 5;
            data.hotbar[2] = new HotbarEntry { kind = 1, skill = js[0] };
            data.hotbar[3] = new HotbarEntry { kind = 1, skill = js[1] };
            data.equipment[0] = new ItemInstance(shaman ? "silver_bell" : job == DB.JobNinja ? (second ? "long_bow" : "nine_blade") : "bamboo_sword", 1, 7);
            log.AppendLine("Job: " + DB.JobName(job) + " group: " + DB.GroupName(job, group));
            int tracks = 0;
            foreach (var tn in new[] { "fuanoh_title", "fuanoh_heroes", "reeka_calm_village", "reeka_calm_fields", "soden_rock_village", "soden_rock_steppe", "valley_mix_camp", "valley_mix_war", "nevreth_mystery", "temple_rock", "temple_boss", "boss_battle" })
                if (Resources.Load<AudioClip>("BGM/" + tn) != null) tracks++;
            log.AppendLine("Music tracks loaded: " + tracks + "/12");
            data.yang = 100000;
            var inv = new Inventory(data);
            inv.Add(new ItemInstance("mat_boar_tusk", 20));
            inv.Add(new ItemInstance("blessing_scroll", 3));
            inv.Add(new ItemInstance("iron_plate", 1, 3));
            StartGame(-1, data, GameMode.Single, null, 0);
            yield return new WaitForSeconds(2.5f);
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, "02_village.png"));
            yield return new WaitForSeconds(0.5f);
            // k monstrům
            player.TeleportTo(new Vector3(0, 0, 100f), 0f);
            camRig.yaw = 0f;
            yield return new WaitForSeconds(1.5f);
            var m = world.NearestMonster(player.transform.position, 60f);
            log.AppendLine("Monster count: " + world.monsters.Count + ", nearest: " + (m != null ? m.def.name + " at " + m.Dist(player.transform.position).ToString("0.0") : "none"));
            if (m != null)
            {
                player.TeleportTo(m.transform.position + new Vector3(2.5f, 0, 0), 270f);
                player.attackTarget = m; player.selected = m;
            }
            yield return new WaitForSeconds(1.2f);
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, "03_combat.png"));
            // série snímků animace základního útoku
            for (int i = 0; i < 6; i++)
            {
                yield return new WaitForSeconds(0.13f);
                ScreenCapture.CaptureScreenshot(Path.Combine(dir, "03_anim_" + i + ".png"));
            }
            yield return new WaitForSeconds(3.2f);
            if (second)
            {
                // všechny dovednosti druhé skupiny jedna po druhé
                int shot = 0;
                foreach (var sk in js)
                {
                    var tm = world.NearestMonster(player.transform.position, 14f) ?? world.NearestMonster(player.transform.position, 60f);
                    if (tm != null && tm.Dist(player.transform.position) > 10f) player.TeleportTo(tm.transform.position + new Vector3(4f, 0, 0), 270f);
                    if (tm != null) { player.attackTarget = tm; player.selected = tm; }
                    player.ch.sp = player.ch.stats.maxSP; player.ch.hp = player.ch.stats.maxHP;
                    int k0 = player.ch.data.kills;
                    player.UseSkill((SkillId)sk);
                    yield return new WaitForSeconds(0.45f);
                    ScreenCapture.CaptureScreenshot(Path.Combine(dir, "04_skill_" + (shot++) + "_" + sk + ".png"));
                    yield return new WaitForSeconds(1.2f);
                    log.AppendLine("Skill " + DB.Skills[sk].name + ": buffs=" + player.ch.buffs.Count + " target hp=" + (tm != null ? tm.hp.ToString() : "-") + " kills+" + (player.ch.data.kills - k0) + " sp=" + player.ch.sp.ToString("0"));
                }
                log.AppendLine("Stats with buffs: atk=" + player.ch.stats.atkMin + "-" + player.ch.stats.atkMax + " def=" + player.ch.stats.def + " move=" + player.ch.stats.moveSpeed);
                yield return new WaitForSeconds(3f);
            }
            else if (shaman)
            {
                player.UseSkill(SkillId.Blessing);
                yield return new WaitForSeconds(0.8f);
                player.UseSkill(SkillId.ShootingDragon);
                yield return new WaitForSeconds(0.5f);
                ScreenCapture.CaptureScreenshot(Path.Combine(dir, "04_skill.png"));
                yield return new WaitForSeconds(1f);
                player.UseSkill(SkillId.DragonRoar);
                yield return new WaitForSeconds(0.35f);
                ScreenCapture.CaptureScreenshot(Path.Combine(dir, "04b_roar.png"));
                yield return new WaitForSeconds(1.5f);
                log.AppendLine("Shaman: def=" + player.ch.stats.def + " bless=" + player.ch.blessTime.ToString("0") + " atk=" + player.ch.stats.atkMin + "-" + player.ch.stats.atkMax + " sp=" + player.ch.sp.ToString("0"));
            }
            else
            {
                player.UseSkill((SkillId)js[1]);
                yield return new WaitForSeconds(0.3f);
                ScreenCapture.CaptureScreenshot(Path.Combine(dir, "04_skill.png"));
                yield return new WaitForSeconds(1.5f);
                if (job == DB.JobNinja)
                {
                    data.skillLevels[(int)SkillId.Stealth] = 3; data.skillLevels[(int)SkillId.PoisonCloud] = 3;
                    player.UseSkill(SkillId.PoisonCloud);
                    yield return new WaitForSeconds(0.6f);
                    player.UseSkill(SkillId.Stealth);
                    yield return new WaitForSeconds(0.5f);
                    ScreenCapture.CaptureScreenshot(Path.Combine(dir, "04b_stealth.png"));
                    log.AppendLine("Ninja: hidden=" + player.Hidden + " crit=" + player.ch.stats.crit + " atk=" + player.ch.stats.atkMin + "-" + player.ch.stats.atkMax);
                    yield return new WaitForSeconds(1f);
                }
                else if (job == DB.JobSura)
                {
                    data.skillLevels[(int)SkillId.EnchantedBlade] = 3;
                    player.UseSkill(SkillId.EnchantedBlade);
                    yield return new WaitForSeconds(0.8f);
                    player.UseSkill(SkillId.FingerStrike);
                    yield return new WaitForSeconds(0.35f);
                    ScreenCapture.CaptureScreenshot(Path.Combine(dir, "04b_finger.png"));
                    log.AppendLine("Sura: blade=" + player.ch.bladeTime.ToString("0") + " atk=" + player.ch.stats.atkMin + "-" + player.ch.stats.atkMax);
                    yield return new WaitForSeconds(1f);
                }
                else yield return new WaitForSeconds(1.5f);
            }
            log.AppendLine("After fight: kills=" + player.ch.data.kills + " exp=" + player.ch.data.exp + " hp=" + player.ch.hp + " drops=" + world.drops.Count);
            // sebrat dropy
            for (int i = 0; i < 10; i++) { player.PickupNearest(); yield return null; }
            gameUI.SendMessage("TestOpen", SendMessageOptions.DontRequireReceiver);
            yield return new WaitForSeconds(0.6f);
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, "05_windows.png"));
            yield return new WaitForSeconds(0.5f);
            // Metin
            Monster metin = null;
            foreach (var mm in world.monsters.Values) if (mm.def.isMetin && (metin == null || mm.Dist(player.transform.position) < metin.Dist(player.transform.position))) metin = mm;
            if (metin != null)
            {
                player.TeleportTo(metin.transform.position + new Vector3(0, 0, -4f), 0f);
                camRig.yaw = 0f;
                player.attackTarget = metin; player.selected = metin;
                yield return new WaitForSeconds(3f);
                ScreenCapture.CaptureScreenshot(Path.Combine(dir, "06_metin.png"));
                yield return new WaitForSeconds(0.5f);
                log.AppendLine("Metin " + metin.def.name + " hp=" + metin.hp + " monsters=" + world.monsters.Count);
            }
            // přehlídka všech kamenů Fuanoh (modely z Blenderu)
            {
                gameUI.TestClose();
                var show = new GameObject("StoneShowcase").transform;
                Vector3 c0 = player.transform.position + new Vector3(0, 0, 14f);
                int n = 0, fromModel = 0;
                foreach (var md in DB.Mobs.Values)
                {
                    if (!md.isMetin) continue;
                    var holder = new GameObject(md.id).transform;
                    holder.SetParent(show, false);
                    Vector3 p = c0 + new Vector3((n - 5) * 4.6f, 0, 0);   // podstavce v0.21.1 mají ~2 m poloměr
                    p.y = WorldMap.At(p).Ground(p).y;
                    holder.position = p;
                    var rig = MetinRig.Build(holder, md.color, 1f, md.id);
                    if (rig.transform.Find("stone/model") != null) fromModel++;
                    n++;
                }
                player.attackTarget = null; player.selected = null;
                camRig.yaw = 0f;
                yield return new WaitForSeconds(1.5f);
                ScreenCapture.CaptureScreenshot(Path.Combine(dir, "06b_stones.png"));
                yield return new WaitForSeconds(0.5f);
                log.AppendLine("Stone models: " + fromModel + "/" + n);
                Destroy(show.gameObject);
                // přehlídka zvířat z první mapy (modely z Blenderu), v chůzi
                var hidden = new List<Monster>();
                foreach (var mm in world.monsters.Values) if (mm.Dist(player.transform.position) < 14f) { mm.gameObject.SetActive(false); hidden.Add(mm); } // ať nepřekáží
                camRig.distance = 7f;
                show = new GameObject("AnimalShowcase").transform;
                string[] ids = { "wild_dog", "wolf", "wild_boar", "bear", "tiger", "white_tiger", "boss_rock_ape" };
                var rigs = new List<Rig>();
                n = 0; fromModel = 0;
                foreach (var id in ids)
                {
                    var md = DB.Mobs[id];
                    var holder = new GameObject(id).transform;
                    holder.SetParent(show, false);
                    Vector3 p = player.transform.position + new Vector3((n - 3) * 2.3f, 0, 3.5f);
                    p.y = WorldMap.At(p).Ground(p).y;
                    holder.position = p;
                    holder.rotation = Quaternion.Euler(0, 200f, 0);
                    Rig rig = md.model == ModelKind.Ape ? (Rig)ApeRig.Build(holder, md.color, md.scale * 0.45f) : QuadrupedRig.Build(holder, md.model, md.color, md.scale);
                    if (rig.transform.Find("body/Body") != null || rig.transform.Find("move/body/Body") != null) fromModel++;
                    rig.move01 = 1f;
                    rigs.Add(rig);
                    n++;
                }
                yield return new WaitForSeconds(1.0f);
                ScreenCapture.CaptureScreenshot(Path.Combine(dir, "06c_animals.png"));
                yield return new WaitForSeconds(0.35f);
                foreach (var r in rigs) { r.move01 = 0f; r.PlayAttack(0, 0.6f); }
                yield return new WaitForSeconds(0.25f);
                ScreenCapture.CaptureScreenshot(Path.Combine(dir, "06d_animals_attack.png"));
                yield return new WaitForSeconds(0.4f);
                log.AppendLine("Animal models: " + fromModel + "/" + n);
                Destroy(show.gameObject);
                // přehlídka postav hráčů (4 povolání × muž/žena) a NPC z vesnice – modely z Blenderu
                camRig.distance = 8.5f;
                show = new GameObject("HumanShowcase").transform;
                var hrigs = new List<HumanoidRig>();
                n = 0; fromModel = 0; int handModels = 0;
                string[,] weapons = { { "long_sword", "dragon_sword" }, { "crane_fan", "jade_bell" }, { "cobra_dagger", "horn_bow" }, { "crescent_sword", "full_moon_sword" } };
                for (int sj = 0; sj < DB.JobCount; sj++)
                    for (int g = 0; g < 2; g++)
                    {
                        var holder = new GameObject("p" + sj + g).transform;
                        holder.SetParent(show, false);
                        Vector3 p = player.transform.position + new Vector3((n - 3.5f) * 1.25f, 0, 3.5f);
                        p.y = WorldMap.At(p).Ground(p).y;
                        holder.position = p;
                        holder.rotation = Quaternion.Euler(0, 195f, 0);
                        var hr = HumanoidRig.Build(holder, Color.gray, new Color(0.25f, 0.2f, 0.18f));
                        hr.SetJob(sj, g);
                        string[] helms = { "trad_helmet", "iron_helmet", "horned_helmet" };
                        string[] shields = { "battle_shield", "round_shield", "lion_shield" };
                        string[] shoes = { "leather_shoes", "iron_shoes", "steel_shoes" };
                        string[] brace = { "wood_bracelet", "copper_bracelet", "silver_bracelet" };
                        hr.SetEquipment(weapons[sj, g], Mathf.Min(9, n + 2), "monk_plate", Mathf.Min(9, n + 2), n % 4 == 3 ? null : helms[n % 3], sj == 0 || sj == 3 ? shields[n % 3] : null,
                            shoes[n % 3], n == 7 ? null : brace[(n + 1) % 3]);
                        if (hr.modelPath != null) fromModel++;
                        if (hr.GetComponentsInChildren<Transform>(true).Any(t => t.name.StartsWith("weapon_"))) handModels++;
                        hr.move01 = (n % 2 == 0) ? 1f : 0f;
                        hrigs.Add(hr);
                        n++;
                    }
                player.rig.gameObject.SetActive(false);
                yield return new WaitForSeconds(1.0f);
                ScreenCapture.CaptureScreenshot(Path.Combine(dir, "06e_players.png"));
                yield return new WaitForSeconds(0.35f);
                foreach (var r in hrigs) { r.move01 = 0f; r.PlayAttack(0, 0.6f); }
                yield return new WaitForSeconds(0.25f);
                ScreenCapture.CaptureScreenshot(Path.Combine(dir, "06f_players_attack.png"));
                yield return new WaitForSeconds(0.4f);
                // detail helem a štítů zboku
                camRig.distance = 4f;
                yield return new WaitForSeconds(0.8f);
                ScreenCapture.CaptureScreenshot(Path.Combine(dir, "06f2_gear_front.png"));
                yield return new WaitForSeconds(0.3f);
                foreach (var r in hrigs) r.transform.parent.rotation = Quaternion.Euler(0, 120f, 0);
                yield return new WaitForSeconds(0.5f);
                ScreenCapture.CaptureScreenshot(Path.Combine(dir, "06f3_gear_side.png"));
                yield return new WaitForSeconds(0.4f);
                // detail bot, náramků a odlesků na zbroji zepředu zblízka
                foreach (var r in hrigs) r.transform.parent.rotation = Quaternion.Euler(0, 180f, 0);
                camRig.distance = 2.6f;
                yield return new WaitForSeconds(0.9f);
                ScreenCapture.CaptureScreenshot(Path.Combine(dir, "06f4_worn_closeup.png"));
                yield return new WaitForSeconds(0.3f);
                {
                    int boots = 0, bracelets = 0, glintsNow = 0;
                    foreach (var r in hrigs)
                        foreach (var wg in r.GetComponentsInChildren<WornGear>())
                        {
                            if (wg.name.EndsWith("_shoes")) boots++;
                            else if (wg.name.EndsWith("_bracelet")) bracelets++;
                        }
                    int sparkOnWorn = 0;
                    foreach (var r in hrigs)
                    {
                        foreach (var sp in r.GetComponentsInChildren<ItemSparkle>()) glintsNow += sp.ActiveGlints;
                        foreach (var wg in r.GetComponentsInChildren<WornGear>()) sparkOnWorn += wg.GetComponentsInChildren<ItemSparkle>().Length;
                    }
                    log.AppendLine("Worn gear: boots=" + boots + "/" + (hrigs.Count * 2) + " bracelets=" + bracelets + "/" + ((hrigs.Count - 1) * 2) + " sparkle on worn=" + sparkOnWorn + " armor glints now=" + glintsNow);
                }
                {
                    // jedna postava zblízka (Cromer, zbroj +8): boty, náramky a odlesky na zbroji
                    var solo = hrigs[6].transform.parent;
                    foreach (var r in hrigs) if (r.transform.parent != solo) r.gameObject.SetActive(false);
                    var sp0 = player.transform.position + new Vector3(0, 0, 1.1f);
                    sp0.y = WorldMap.At(sp0).Ground(sp0).y;
                    solo.position = sp0;
                    solo.rotation = Quaternion.Euler(0, 180f, 0);
                    hrigs[6].move01 = 0f;
                    camRig.distance = 2.2f;
                    yield return new WaitForSeconds(1.0f);
                    for (int f = 0; f < 3; f++)
                    {
                        ScreenCapture.CaptureScreenshot(Path.Combine(dir, "06f5_solo_" + f + ".png"));
                        yield return new WaitForSeconds(0.35f);
                    }
                    foreach (var r in hrigs) r.gameObject.SetActive(true);
                }
                camRig.distance = 8.5f;
                log.AppendLine("Player models: " + fromModel + "/" + n + "  weapon models in hand=" + handModels + "/" + n);
                {
                    var sbs = new StringBuilder("Sparkle by plus:");
                    for (int k = 0; k < hrigs.Count; k++)
                    {
                        int stars = 0; foreach (var sp in hrigs[k].GetComponentsInChildren<ItemSparkle>()) stars += sp.Active;
                        sbs.Append(" +" + Mathf.Min(9, k + 2) + "=" + stars);
                    }
                    log.AppendLine(sbs.ToString());
                }
                Destroy(show.gameObject);
                show = new GameObject("NpcShowcase").transform;
                var kinds = new (NpcKind, string, Color)[] {
                    (NpcKind.Blacksmith, "npc_blacksmith", new Color(0.45f, 0.3f, 0.2f)), (NpcKind.WeaponShop, "npc_weapon_merchant", new Color(0.6f, 0.2f, 0.18f)),
                    (NpcKind.ArmorShop, "npc_armor_merchant", new Color(0.25f, 0.35f, 0.55f)), (NpcKind.GeneralStore, "npc_general_store", new Color(0.65f, 0.5f, 0.6f)),
                    (NpcKind.Guard, "npc_guard", new Color(0.5f, 0.15f, 0.12f)), (NpcKind.Teleporter, "npc_teleporter", new Color(0.25f, 0.3f, 0.6f)),
                    (NpcKind.SkillTeacher, "npc_skill_master", new Color(0.55f, 0.45f, 0.2f)), (NpcKind.OldWoman, "npc_old_woman", new Color(0.35f, 0.3f, 0.4f)),
                    (NpcKind.Villager, "npc_villager", new Color(0.5f, 0.55f, 0.4f)) };
                n = 0; fromModel = 0;
                foreach (var (kind, model, col) in kinds)
                {
                    Vector3 p = player.transform.position + new Vector3((n - 4f) * 1.15f, 0, 3.5f);
                    p.y = WorldMap.At(p).Ground(p).y;
                    var npc = Npc.Create(show, kind, model, p, 195f, col, null, model);
                    if (npc.rig.modelPath != null) fromModel++;
                    n++;
                }
                yield return new WaitForSeconds(1.0f);
                ScreenCapture.CaptureScreenshot(Path.Combine(dir, "06g_npcs.png"));
                yield return new WaitForSeconds(0.4f);
                log.AppendLine("NPC models: " + fromModel + "/" + n + "  local player model=" + player.rig.modelPath);
                Destroy(show.gameObject);
                // NPC ze Sodenu, která mají vlastní model (ostatní sdílí modely z Reeky)
                show = new GameObject("NpcShowcaseSoden").transform;
                var sodenKinds = new (NpcKind, string, Color)[] {
                    (NpcKind.Blacksmith, "npc_soden_blacksmith", new Color(0.45f, 0.3f, 0.2f)), (NpcKind.WeaponShop, "npc_soden_weapon_master", new Color(0.55f, 0.35f, 0.12f)),
                    (NpcKind.ArmorShop, "npc_soden_armorer", new Color(0.2f, 0.3f, 0.55f)), (NpcKind.GeneralStore, "npc_soden_merchant", new Color(0.6f, 0.45f, 0.55f)),
                    (NpcKind.Guard, "npc_soden_guard", new Color(0.2f, 0.28f, 0.5f)), (NpcKind.Villager, "npc_soden_resident", new Color(0.6f, 0.55f, 0.35f)) };
                n = 0; fromModel = 0;
                foreach (var (kind, model, col) in sodenKinds)
                {
                    Vector3 p = player.transform.position + new Vector3((n - 2.5f) * 1.3f, 0, 3.5f);
                    p.y = WorldMap.At(p).Ground(p).y;
                    var npc = Npc.Create(show, kind, model, p, 195f, col, null, model);
                    if (npc.rig.modelPath != null) fromModel++;
                    n++;
                }
                yield return new WaitForSeconds(1.0f);
                ScreenCapture.CaptureScreenshot(Path.Combine(dir, "06h_npcs_soden.png"));
                yield return new WaitForSeconds(0.4f);
                log.AppendLine("Soden NPC models: " + fromModel + "/" + n);
                Destroy(show.gameObject);
                player.rig.gameObject.SetActive(true);
                foreach (var mm in hidden) if (mm != null) mm.gameObject.SetActive(true);
                camRig.distance = 9f;
                gameUI.TestOpen();
            }
            // inventář se 2 stránkami a ikonami zbraní z Blenderu, sklad u Skladníka (sdílený, 5 stránek)
            {
                var pinv = player.ch.inv;
                var storeBackup = JsonUtility.ToJson(SaveSystem.Storage);   // sklad patří hráči – po testu ho vrátíme
                var invBackup = new List<InvEntry>(player.ch.data.inventory);
                int added = 0;
                foreach (var d in DB.Items.Values)
                    if (d.type == ItemType.Weapon && pinv.Add(new ItemInstance(d.id))) added++;
                int onPage2 = 0, bad = 0;
                foreach (var e in player.ch.data.inventory)
                {
                    if (Inventory.PageOf(e.slot) == 1) onPage2++;
                    if (Inventory.RowOf(e.slot) + e.item.Def.height > Inventory.Rows) bad++;   // nesmí přesahovat přes okraj stránky
                }
                int iconsFromBlender = 0, weapons = 0;
                foreach (var d in DB.Items.Values)
                    if (d.type == ItemType.Weapon) { weapons++; if (Resources.Load<Texture2D>("Icons/Weapons/" + d.id) != null) iconsFromBlender++; }
                player.ch.Changed();
                gameUI.TestClose(); gameUI.TestOpen();
                gameUI.TestInvTab(0);
                yield return new WaitForSeconds(0.6f);
                ScreenCapture.CaptureScreenshot(Path.Combine(dir, "06i_inventory_page1.png"));
                yield return new WaitForSeconds(0.3f);
                gameUI.TestInvTab(1);
                yield return new WaitForSeconds(0.4f);
                ScreenCapture.CaptureScreenshot(Path.Combine(dir, "06j_inventory_page2.png"));
                yield return new WaitForSeconds(0.3f);
                log.AppendLine("Inventory: weapons added=" + added + " onPage2=" + onPage2 + " overflow=" + bad + " size=" + pinv.Size + " weapon icons from Blender=" + iconsFromBlender + "/" + weapons);
                // sklad: přesunout všechny zbraně do skladu, ukázat stránky I a II
                Npc keeper = null;
                foreach (var nn in world.npcs) if (nn != null && nn.kind == NpcKind.Storekeeper && WorldMap.At(nn.transform.position).index == 0) keeper = nn;
                if (keeper != null)
                {
                    player.TeleportTo(keeper.transform.position + keeper.transform.forward * 2.5f, keeper.transform.eulerAngles.y + 180f);
                    camRig.yaw = keeper.transform.eulerAngles.y + 180f;
                    yield return new WaitForSeconds(0.8f);
                    var store = new Inventory(() => SaveSystem.Storage.items, DB.StoragePages);
                    int moved = 0;
                    foreach (var e in player.ch.data.inventory.ToArray())
                        if (e.item.Def.type == ItemType.Weapon && pinv.TransferAuto(store, e)) moved++;
                    SaveSystem.SaveStorage();
                    player.ch.Changed();
                    gameUI.TestStorage(keeper, 0);
                    gameUI.TestInvTab(0);
                    yield return new WaitForSeconds(0.6f);
                    ScreenCapture.CaptureScreenshot(Path.Combine(dir, "06k_storage.png"));
                    yield return new WaitForSeconds(0.3f);
                    gameUI.TestStorage(keeper, 1);
                    yield return new WaitForSeconds(0.4f);
                    ScreenCapture.CaptureScreenshot(Path.Combine(dir, "06l_storage_page2.png"));
                    yield return new WaitForSeconds(0.4f);
                    // zpět jeden meč do inventáře
                    InvEntry back = null;
                    foreach (var e in SaveSystem.Storage.items) if (e.item.id == "dragon_sword") back = e;
                    bool backOk = back != null && store.TransferAuto(pinv, back);
                    // sklad je sdílený: nová instance ho načte ze souboru
                    var reread = SaveSystem.ReadStorage();
                    log.AppendLine("Storage: keeper=" + keeper.npcName + " model=" + keeper.rig.modelPath + " moved=" + moved + " inStorage=" + SaveSystem.Storage.items.Count +
                                   " onDisk=" + reread.items.Count + " pages=" + store.pages + " backToInv=" + backOk);
                    gameUI.TestStorage(null, 0);
                }
                else log.AppendLine("Storage: keeper NOT FOUND");
                // úklid: inventář i sklad do původního stavu
                JsonUtility.FromJsonOverwrite(storeBackup, SaveSystem.Storage);
                SaveSystem.SaveStorage();
                player.ch.data.inventory.Clear();
                player.ch.data.inventory.AddRange(invBackup);
                player.ch.Changed();
                gameUI.TestInvTab(0);
            }
            // vyhazování na zem, sebrání zpět, magnet na peníze, mizení po 5 minutách, ikony výbavy, velikosti 1×1
            {
                var pinv = player.ch.inv;
                string[] gearIds = { "trad_helmet", "iron_helmet", "horned_helmet", "battle_shield", "round_shield", "lion_shield", "leather_shoes", "iron_shoes", "steel_shoes", "wood_bracelet", "copper_bracelet", "silver_bracelet" };
                int gearIcons = 0;
                foreach (var id in gearIds) if (Resources.Load<Texture2D>("Icons/Gear/" + id) != null) gearIcons++;
                log.AppendLine("Sizes: dagger=" + DB.Item("dagger").height + " shield=" + DB.Item("round_shield").height + " sword=" + DB.Item("sword").height + " bow=" + DB.Item("short_bow").height +
                               " fan=" + DB.Item("fan").height + "  gear icons from Blender=" + gearIcons + "/" + gearIds.Length);
                // pár věcí do inventáře a ven na zem
                string[] toDrop = { "dragon_sword", "lion_shield", "horned_helmet", "steel_shoes", "silver_bracelet", "cobra_dagger" };
                foreach (var id in toDrop) pinv.Add(new ItemInstance(id));
                player.ch.Changed();
                gameUI.TestClose(); gameUI.TestOpen();
                yield return new WaitForSeconds(0.5f);
                ScreenCapture.CaptureScreenshot(Path.Combine(dir, "06m_gear_inventory.png"));
                yield return new WaitForSeconds(0.3f);
                int dropsBefore = world.drops.Count;
                foreach (var id in toDrop)
                {
                    InvEntry e = null;
                    foreach (var x in player.ch.data.inventory) if (x.item.id == id) e = x;
                    player.DropItem(e);
                    player.transform.Rotate(0, 60f, 0);
                }
                int dropped = world.drops.Count - dropsBefore;
                bool anyoneCanTake = true;
                foreach (var g in world.drops.Values) if (g != null && g.item != null && System.Array.IndexOf(toDrop, g.item.id) >= 0 && !g.CanPick(9999)) anyoneCanTake = false;
                gameUI.TestClose();
                camRig.distance = 5f;
                yield return new WaitForSeconds(0.8f);
                ScreenCapture.CaptureScreenshot(Path.Combine(dir, "06n_ground_drops.png"));
                yield return new WaitForSeconds(0.3f);
                // sebrat zpátky
                int back = 0;
                foreach (var g in new List<GroundItem>(world.drops.Values))
                    if (g != null && g.item != null && System.Array.IndexOf(toDrop, g.item.id) >= 0) { player.RequestPickup(g); back++; }
                yield return null;
                int inInv = 0;
                foreach (var id in toDrop) inInv += pinv.Count(id);
                // peníze se samy přitáhnou
                long yangBefore = player.ch.data.yang;
                var coin = world.SpawnDrop(null, 777, WorldMap.GroundAt(player.transform.position + new Vector3(4f, 0, 2f)), player.playerId);
                int coinId = coin.id;
                yield return new WaitForSeconds(2f);
                bool magnet = !world.drops.ContainsKey(coinId) && player.ch.data.yang == yangBefore + 777;
                // mizení: předmět „starý“ 5 minut zmizí
                var old = world.SpawnDrop(new ItemInstance("red_potion_s", 1), 0, WorldMap.GroundAt(player.transform.position + new Vector3(-3f, 0, 0)), 0);
                int oldId = old.id;
                old.spawnTime -= GroundItem.DespawnSeconds + 1f;
                yield return null; yield return null;
                bool despawned = !world.drops.ContainsKey(oldId);
                log.AppendLine("Ground drops: dropped=" + dropped + "/" + toDrop.Length + " anyoneCanTake=" + anyoneCanTake + " pickedBack=" + back + " inInventory=" + inInv +
                               " moneyMagnet=" + magnet + " despawnAfter=" + GroundItem.DespawnSeconds + "s despawned=" + despawned);
                foreach (var id in toDrop) pinv.Remove(id, pinv.Count(id));
                player.ch.Changed();
                camRig.distance = 9f;
                gameUI.TestOpen();

                // tiery dovedností: body do 5, knihy S1–S5, Cenný drahokam G1–G5
                {
                    var c = player.ch; var dd = c.data;
                    var gs = DB.SkillsOf(dd.job, dd.skillGroup);
                    var lvBackup = (int[])dd.skillLevels.Clone();
                    int ptsBackup = dd.skillPoints;
                    int s0 = gs[0];
                    dd.skillLevels[s0] = 9; dd.skillPoints = 3;
                    bool add5 = c.AddSkill(s0), add6 = c.AddSkill(s0);
                    pinv.Add(new ItemInstance("skill_book", 11)); pinv.Add(new ItemInstance("precious_gem", 7));
                    bool gemBeforeS5 = c.CanTrainSkill(s0, "precious_gem");
                    player.UseItem(c.FindItem("skill_book"));
                    bool chooser = c.chooseSkillItem == "skill_book";
                    yield return new WaitForSeconds(0.5f);
                    ScreenCapture.CaptureScreenshot(Path.Combine(dir, "06o_skill_book_choose.png"));
                    yield return new WaitForSeconds(0.3f);
                    int books = 0, gems = 0;
                    for (int k = 0; k < 11; k++) if (c.TrainSkill(s0, "skill_book")) books++;
                    string afterBooks = DB.SkillTierLabel(dd.skillLevels[s0]);
                    player.UseItem(c.FindItem("precious_gem"));
                    for (int k = 0; k < 7; k++) if (c.TrainSkill(s0, "precious_gem")) gems++;
                    string afterGems = DB.SkillTierLabel(dd.skillLevels[s0]);
                    c.chooseSkillItem = null;
                    if (gs.Length > 1) dd.skillLevels[gs[1]] = 14;
                    if (gs.Length > 2) dd.skillLevels[gs[2]] = 23;
                    c.Changed();
                    yield return new WaitForSeconds(0.4f);
                    ScreenCapture.CaptureScreenshot(Path.Combine(dir, "06p_skill_tiers.png"));
                    yield return new WaitForSeconds(0.3f);
                    log.AppendLine("Skill tiers: +point to 5=" + add5 + " +point past 5=" + add6 + " chooserOpened=" + chooser + " gemBeforeS5=" + gemBeforeS5 +
                                   " booksUsed=" + books + " -> " + afterBooks + " gemsUsed=" + gems + " -> " + afterGems + " power(10/20/26)=" + DB.SkillPower(10) + "/" + DB.SkillPower(20) + "/" + DB.SkillPower(26) +
                                   " booksLeft=" + pinv.Count("skill_book") + " gemsLeft=" + pinv.Count("precious_gem") + " gemDropFromMetin=" + DB.Mobs["metin_sorrow"].drops.Exists(x => x.itemId == "precious_gem"));
                    pinv.Remove("skill_book", pinv.Count("skill_book")); pinv.Remove("precious_gem", pinv.Count("precious_gem"));
                    dd.skillLevels = lvBackup; dd.skillPoints = ptsBackup;

                    // rychlost útoku podle druhu zbraně
                    var wBackup = dd.equipment[(int)EquipSlot.Weapon];
                    var sb2 = new StringBuilder("Attack speed by weapon:");
                    foreach (var wid in new[] { "long_sword", "crane_fan", "jade_bell", "cobra_dagger", "horn_bow" })
                    {
                        dd.equipment[(int)EquipSlot.Weapon] = new ItemInstance(wid);
                        c.Recompute();
                        sb2.Append(" " + wid + "=" + DB.Item(wid).AttackSpeed + "%(stat " + c.stats.attackSpeed + ")");
                    }
                    dd.equipment[(int)EquipSlot.Weapon] = wBackup;
                    c.Recompute(); c.Changed();
                    log.AppendLine(sb2.ToString());

                    // popisek aktivního efektu (ikona vlevo nahoře)
                    gameUI.TestClose();
                    c.auraTime = 42.3f; c.auraBonus = 26; c.berserkTime = 17f; c.berserkBonus = 20; c.Recompute();
                    gameUI.testBuffTip = true;
                    yield return new WaitForSeconds(0.4f);
                    ScreenCapture.CaptureScreenshot(Path.Combine(dir, "06r_buff_tooltip.png"));
                    yield return new WaitForSeconds(0.3f);
                    gameUI.testBuffTip = false;
                    c.auraTime = 0; c.berserkTime = 0; c.Recompute();
                    // ikony dovedností ve vyšším rozlišení: arch všech ikon
                    {
                        int cnt = (int)SkillId.Count, cols = 8, rows = (cnt + cols - 1) / cols, cell = 132;
                        var sheet = new Texture2D(cols * cell, rows * cell, TextureFormat.RGBA32, false);
                        var clear = new Color[sheet.width * sheet.height];
                        for (int k = 0; k < clear.Length; k++) clear[k] = new Color(0.1f, 0.1f, 0.1f, 1f);
                        sheet.SetPixels(clear);
                        for (int k = 0; k < cnt; k++)
                        {
                            var ic = Icons.Skill((SkillId)k);
                            sheet.SetPixels((k % cols) * cell + 2, (rows - 1 - k / cols) * cell + 2, ic.width, ic.height, ic.GetPixels());
                        }
                        sheet.Apply();
                        File.WriteAllBytes(Path.Combine(dir, "06s_skill_icons.png"), sheet.EncodeToPNG());
                        log.AppendLine("Skill icons: " + cnt + " size=" + Icons.Skill(0).width + "x" + Icons.Skill(0).height + " mips=" + Icons.Skill(0).mipmapCount);
                    }

                    // nastavení
                    gameUI.TestSettings(true);
                    yield return new WaitForSeconds(0.5f);
                    ScreenCapture.CaptureScreenshot(Path.Combine(dir, "06q_settings.png"));
                    yield return new WaitForSeconds(0.3f);
                    gameUI.TestSettings(false);
                    log.AppendLine("Settings: master=" + AudioListener.volume + " sfx=" + Sfx.volume + " music=" + (Music.I != null ? Music.I.volume : -1) + " vsync=" + QualitySettings.vSyncCount + " fps=" + Application.targetFrameRate + " resolutions=" + Screen.resolutions.Length);
                    gameUI.TestOpen();
                }
            }
            // boss
            player.TeleportTo(WorldMap.BossWolfLair + new Vector3(0, 0, -18f), 0f);
            camRig.yaw = 0f;
            yield return new WaitForSeconds(2f);
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, "07_boss.png"));
            yield return new WaitForSeconds(0.5f);
            log.AppendLine("Player hp=" + player.ch.hp + " dead=" + player.IsDead);
            // portál do Bakry
            var maps = WorldMap.All;
            player.ch.hp = player.ch.stats.maxHP;
            player.TeleportTo(maps[0].portalPos + new Vector3(-9f, 0, 9f), 135f);
            camRig.yaw = 135f;
            yield return new WaitForSeconds(1.5f);
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, "08_portal_jongan.png"));
            yield return new WaitForSeconds(0.5f);
            player.TeleportTo(maps[0].portalPos, 135f);
            yield return new WaitForSeconds(1f);
            log.AppendLine("After portal: pos=" + player.transform.position + " area=" + WorldMap.AreaName(player.transform.position) + " map=" + WorldMap.At(player.transform.position).mapName);
            camRig.yaw = 180f;
            yield return new WaitForSeconds(0.5f);
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, "09_bakra_portal.png"));
            yield return new WaitForSeconds(0.5f);
            player.TeleportTo(maps[1].townSpawn, 0f);
            camRig.yaw = 0f; camRig.pitch = 25f;
            yield return new WaitForSeconds(1.5f);
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, "10_bakra_village.png"));
            yield return new WaitForSeconds(0.5f);
            Monster archer = null;
            foreach (var mo in world.monsters.Values) if (mo != null && !mo.dead && mo.def.id == "savage_archer") { archer = mo; break; }
            if (archer != null)
            {
                player.ch.hp = player.ch.stats.maxHP;
                player.TeleportTo(archer.transform.position + new Vector3(0, 0, -9f), 0f);
                camRig.yaw = 0f;
                yield return new WaitForSeconds(3f);
                ScreenCapture.CaptureScreenshot(Path.Combine(dir, "11_bakra_mobs.png"));
                yield return new WaitForSeconds(0.5f);
                log.AppendLine("Archer test: player hp=" + player.ch.hp + "/" + player.ch.stats.maxHP);
            }
            else log.AppendLine("Archer NOT FOUND");
            player.ch.hp = player.ch.stats.maxHP;
            player.TeleportTo(WorldMap.BossCaptainLair + new Vector3(0, 0, -20f), 0f);
            camRig.yaw = 0f;
            yield return new WaitForSeconds(2f);
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, "12_bakra_captain.png"));
            yield return new WaitForSeconds(0.5f);
            int bakraMobs = 0;
            foreach (var mo in world.monsters.Values) if (mo != null && mo.transform.position.x > 500f) bakraMobs++;
            log.AppendLine("Soden monsters=" + bakraMobs + " total=" + world.monsters.Count);
            // teleportér zpět
            player.TeleportTo(maps[0].townSpawn, 0f);
            log.AppendLine("Back: " + WorldMap.AreaName(player.transform.position));
            // Mistr dovedností: dialog volby cesty
            Npc teacher = null;
            foreach (var n in world.npcs) if (n != null && n.kind == NpcKind.SkillTeacher && WorldMap.At(n.transform.position).index == 0) teacher = n;
            if (teacher != null)
            {
                player.TeleportTo(teacher.transform.position + teacher.transform.forward * 3f, teacher.transform.eulerAngles.y + 180f);
                camRig.yaw = teacher.transform.eulerAngles.y + 180f;
                int savedGroup = data.skillGroup;
                data.skillGroup = 0;
                gameUI.OpenNpc(teacher);
                yield return new WaitForSeconds(1.2f);
                ScreenCapture.CaptureScreenshot(Path.Combine(dir, "13_skill_teacher.png"));
                yield return new WaitForSeconds(0.5f);
                data.skillGroup = savedGroup;
                log.AppendLine("Skill teacher found at " + teacher.transform.position);
            }
            else log.AppendLine("Skill teacher NOT FOUND");
            // Stařenka: změna cesty dovedností
            Npc oldWoman = null;
            foreach (var n in world.npcs) if (n != null && n.kind == NpcKind.OldWoman && WorldMap.At(n.transform.position).index == 0) oldWoman = n;
            if (oldWoman != null)
            {
                player.TeleportTo(oldWoman.transform.position + oldWoman.transform.forward * 3f, oldWoman.transform.eulerAngles.y + 180f);
                camRig.yaw = oldWoman.transform.eulerAngles.y + 180f;
                gameUI.OpenNpc(oldWoman);
                yield return new WaitForSeconds(1.2f);
                ScreenCapture.CaptureScreenshot(Path.Combine(dir, "14_old_woman.png"));
                yield return new WaitForSeconds(0.5f);
                int before = data.skillGroup, pts = data.skillPoints;
                long yangBefore = data.yang;
                bool changed = player.ch.ChangeSkillGroup(before == 1 ? 2 : 1);
                int lv = 0; foreach (int sk in DB.SkillsOf(job, before)) lv += data.skillLevels[sk];
                log.AppendLine("Group change: ok=" + changed + " " + before + "->" + data.skillGroup + " points " + pts + "->" + data.skillPoints + " yang " + yangBefore + "->" + data.yang + " oldLevels=" + lv + " hotbarSkill=" + (data.hotbar[2] != null));
                yield return new WaitForSeconds(0.4f);
                ScreenCapture.CaptureScreenshot(Path.Combine(dir, "15_after_change.png"));
                gameUI.TestOpen();
                yield return new WaitForSeconds(0.6f);
                ScreenCapture.CaptureScreenshot(Path.Combine(dir, "16_skills_after_change.png"));
                yield return new WaitForSeconds(0.3f);
            }
            else log.AppendLine("Old woman NOT FOUND");
            // logika kováře
            var item = new ItemInstance("sword");
            data.inventory.Add(new InvEntry { slot = 44, item = item });
            int ok = 0, destroyed = 0;
            for (int i = 0; i < 9; i++)
            {
                var res = player.ch.Refine(item, false);
                if (res == RefineResult.Success) ok++;
                if (res == RefineResult.FailDestroyed) { destroyed++; break; }
            }
            log.AppendLine("Refine test: success=" + ok + " destroyed=" + destroyed + " plus=" + item.plus);
            // přepnutí jazyka za běhu (bez uložení do nastavení)
            {
                var sw = System.Diagnostics.Stopwatch.StartNew();
                Loc.SetLanguage(!Loc.English, false);
                sw.Stop();
                log.AppendLine("Language switch: english=" + Loc.English + " ms=" + sw.ElapsedMilliseconds + " job=" + DB.JobNames[job] + " group=" + DB.GroupName(job, data.skillGroup)
                    + " item=" + DB.Item("sword").name + " mob=" + DB.Mobs["wolf"].name + " skill=" + DB.Skills[DB.SkillsOf(job, data.skillGroup)[0]].name + " quest=" + Quests.List[0].title
                    + " map=" + WorldMap.At(player.transform.position).mapName);
                gameUI.TestOpen();
                yield return new WaitForSeconds(0.6f);
                ScreenCapture.CaptureScreenshot(Path.Combine(dir, "17_language_switched.png"));
                yield return new WaitForSeconds(0.3f);
            }
            File.WriteAllText(Path.Combine(dir, "log.txt"), log.ToString());
            yield return new WaitForSeconds(0.5f);
            Application.Quit();
        }
    }
}
