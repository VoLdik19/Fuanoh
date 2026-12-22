using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace M2.EditorTools
{
    /// <summary>
    /// Připraví projekt: základní materiály (URP), scénu Game.unity a build settings.
    /// Menu: Metin2 → Setup / Build Windows. Batch: -executeMethod M2.EditorTools.ProjectSetup.SetupBatch / BuildBatch
    /// </summary>
    public static class ProjectSetup
    {
        const string MatDir = "Assets/_Project/Resources/Materials";
        const string ScenePath = "Assets/Scenes/Game.unity";

        [MenuItem("Fuanoh/Setup (materiály + scéna)")]
        public static void Setup()
        {
            CreateMaterials();
            LocalizationSetup.Import();   // překlady ze strings.txt do tabulky Unity Localization
            CreateScene();
            AssetDatabase.SaveAssets();
            Debug.Log("[M2] Setup hotov.");
        }

        public static void SetupBatch()
        {
            Setup();
        }

        static Shader Find(string name)
        {
            var s = Shader.Find(name);
            if (s == null) Debug.LogError("[M2] Shader nenalezen: " + name);
            return s;
        }

        static void SaveMat(Material m, string name)
        {
            string p = MatDir + "/" + name + ".mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (existing != null)
            {
                existing.shader = m.shader;
                existing.CopyPropertiesFromMaterial(m);
                existing.shaderKeywords = m.shaderKeywords;
                existing.renderQueue = m.renderQueue;
                EditorUtility.SetDirty(existing);
            }
            else AssetDatabase.CreateAsset(m, p);
        }

        static void CreateMaterials()
        {
            Directory.CreateDirectory(MatDir);
            var lit = Find("Universal Render Pipeline/Lit");
            var unlit = Find("Universal Render Pipeline/Unlit");

            var m = new Material(lit);
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", 0.15f);
            m.enableInstancing = true;
            SaveMat(m, "Lit");

            // v0.17.0 (O1, O4): materiály se shaderem M2/LitVC jen proto, aby build ponechal jeho varianty – s instancingem
            // (stromy, kameny, ploty přes RenderMeshInstanced) a se září (sloučené svítící díly). Bez nich by se instance nevykreslily.
            var vc = Find("M2/LitVC");
            if (vc != null && vc.name == "M2/LitVC")
            {
                var vi = new Material(vc); vi.SetColor("_BaseColor", Color.white); vi.enableInstancing = true;
                SaveMat(vi, "LitVCInstanced");
                var ve = new Material(vc); ve.SetColor("_BaseColor", Color.white); ve.EnableKeyword("_EMISSION"); ve.SetColor("_EmissionColor", Color.white);
                SaveMat(ve, "LitVCEmissive");
            }
            else Debug.LogError("[M2] Shader M2/LitVC chybí – instance a sloučené modely by se nevykreslily");

            var e = new Material(lit);
            e.SetColor("_BaseColor", Color.white);
            e.EnableKeyword("_EMISSION");
            e.SetColor("_EmissionColor", Color.white);
            e.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            SaveMat(e, "LitEmissive");

            // terén: Lit s detailní texturou (MULX2) a detailní normálou – textury a dlaždicování dosadí WorldMap za běhu
            var tr = new Material(lit);
            tr.SetColor("_BaseColor", Color.white);
            tr.SetFloat("_Smoothness", 0.05f);
            tr.SetFloat("_DetailAlbedoMapScale", 1f);
            tr.SetFloat("_DetailNormalMapScale", 1f);
            // URP si klíčová slova odvozuje od přiřazených textur – bez nich by varianty s detailem vypadly z buildu
            string stubPath = MatDir + "/TerrainDetailStub.asset";
            var stub = AssetDatabase.LoadAssetAtPath<Texture2D>(stubPath);
            if (stub == null)
            {
                stub = new Texture2D(4, 4, TextureFormat.RGBA32, false, true);
                var px = new Color[16]; for (int i = 0; i < 16; i++) px[i] = new Color(0.5f, 0.5f, 1f, 1f);
                stub.SetPixels(px); stub.Apply();
                AssetDatabase.CreateAsset(stub, stubPath);
            }
            tr.SetTexture("_DetailAlbedoMap", stub);
            tr.SetTexture("_DetailNormalMap", stub);
            tr.EnableKeyword("_DETAIL_MULX2");
            tr.EnableKeyword("_NORMALMAP");
            SaveMat(tr, "Terrain");

            var u = new Material(unlit);
            u.SetColor("_BaseColor", Color.white);
            SaveMat(u, "Unlit");

            var t = new Material(unlit);
            t.SetColor("_BaseColor", new Color(1, 1, 1, 0.5f));
            t.SetFloat("_Surface", 1f);
            t.SetFloat("_Blend", 0f);
            t.SetOverrideTag("RenderType", "Transparent");
            t.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            t.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            t.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            t.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            t.SetFloat("_ZWrite", 0f);
            t.SetFloat("_Cull", 0f);
            t.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            t.renderQueue = (int)RenderQueue.Transparent;
            SaveMat(t, "Transparent");

            var skyShader = Find("Skybox/Procedural");
            if (skyShader != null)
            {
                var s = new Material(skyShader);
                s.SetFloat("_SunSize", 0.04f);
                s.SetFloat("_AtmosphereThickness", 0.9f);
                s.SetColor("_SkyTint", new Color(0.55f, 0.62f, 0.75f));
                s.SetColor("_GroundColor", new Color(0.45f, 0.45f, 0.42f));
                s.SetFloat("_Exposure", 1.25f);
                SaveMat(s, "Skybox");
            }
        }

        static void CreateScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var go = new GameObject("Bootstrap");
            go.AddComponent<M2.GameBootstrap>();
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 70f;
            RenderSettings.fogEndDistance = 260f;
            var sky = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/Skybox.mat");
            if (sky != null) RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            Directory.CreateDirectory("Assets/Scenes");
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }

        const string IconPath = "Assets/_Project/Icon/fuanoh_icon.png";

        /// <summary>Ikona hry (zkřížené meče) místo ikony Unity – okno, spodní lišta i soubor hry, pro všechny platformy.</summary>
        static void SetGameIcon()
        {
            if (AssetImporter.GetAtPath(IconPath) is TextureImporter ti && (ti.textureCompression != TextureImporterCompression.Uncompressed || !ti.alphaIsTransparency || ti.npotScale != TextureImporterNPOTScale.None))
            {
                ti.textureCompression = TextureImporterCompression.Uncompressed;   // bez kompresních artefaktů v malých velikostech
                ti.alphaIsTransparency = true;
                ti.npotScale = TextureImporterNPOTScale.None;
                ti.SaveAndReimport();
            }
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(IconPath);
            if (icon == null) { Debug.LogError("[M2] Chybí ikona hry: " + IconPath); return; }
            PlayerSettings.SetIcons(UnityEditor.Build.NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);   // výchozí ikona
        }

        [MenuItem("Fuanoh/Build Windows")]
        public static void Build() => Build(BuildTarget.StandaloneWindows64);

        /// <summary>Build pro danou platformu. Složka: M2_OUT, jinak Build/ (Windows), Build_Linux/, Build_Mac/ vedle projektu.</summary>
        public static bool Build(BuildTarget target)
        {
            Setup();
            // bez úvodního loga Unity (Unity 6 ho nevyžaduje) – start hry o ~2 s rychlejší
            PlayerSettings.SplashScreen.show = false;
            PlayerSettings.SplashScreen.showUnityLogo = false;
            string sub = target == BuildTarget.StandaloneWindows64 ? "Build" : target == BuildTarget.StandaloneLinux64 ? "Build_Linux" : "Build_Mac";
            string outDir = System.Environment.GetEnvironmentVariable("M2_OUT");
            // v0.27.1: CI (GitHub Actions / game-ci) předává složku parametrem -m2out <cesta k Build>
            var args = System.Environment.GetCommandLineArgs();
            int ai = System.Array.IndexOf(args, "-m2out");
            if (ai >= 0 && ai + 1 < args.Length) outDir = args[ai + 1];
            if (string.IsNullOrEmpty(outDir)) outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../" + sub));
            else if (target != BuildTarget.StandaloneWindows64) outDir = Path.Combine(Path.GetDirectoryName(outDir.TrimEnd('/', '\\')), sub);
            Directory.CreateDirectory(outDir);
            string file = target == BuildTarget.StandaloneWindows64 ? "Fuanoh.exe" : target == BuildTarget.StandaloneLinux64 ? "Fuanoh.x86_64" : "Fuanoh.app";
            PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Standalone, "cz.skolniprojekt.fuanoh");
            PlayerSettings.bundleVersion = GameVersion.Number;
            PostFXFeatureProfile();
            SetGameIcon();
            // v0.27.0 (O3): ořezání nepoužitého kódu .NET (Medium); link.xml chrání hru, URP, lokalizaci a Addressables
            PlayerSettings.SetManagedStrippingLevel(UnityEditor.Build.NamedBuildTarget.Standalone, ManagedStrippingLevel.Medium);
            if (target == BuildTarget.StandaloneOSX && !SetMacUniversal()) return false;
            var opts = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = Path.Combine(outDir, file),
                target = target,
                options = BuildOptions.None
            };
            // tabulky překladů jsou v Addressables – sestavit pro cílovou platformu
            if (EditorUserBuildSettings.activeBuildTarget != target) EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Standalone, target);
            if (!LocalizationSetup.BuildContent()) return false;
            var report = BuildPipeline.BuildPlayer(opts);
            Debug.Log("[M2] Build " + target + ": " + report.summary.result + " -> " + opts.locationPathName + " (" + report.summary.totalErrors + " chyb)");
            return report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded;
        }

        /// <summary>
        /// macOS build pro Intel i Apple Silicon. Přes reflexi: UnityEditor.OSXStandalone existuje jen s nainstalovaným
        /// modulem macOS a bez něj (Windows a Linux build na GitHubu) by se skript nepřeložil.
        /// </summary>
        static bool SetMacUniversal()
        {
            foreach (var asm in System.AppDomain.CurrentDomain.GetAssemblies())
            {
                var prop = asm.GetType("UnityEditor.OSXStandalone.UserBuildSettings")?.GetProperty("architecture");
                if (prop == null) continue;
                prop.SetValue(null, UnityEditor.Build.OSArchitecture.x64ARM64);
                Debug.Log("[M2] macOS architektura: " + prop.GetValue(null));
                return true;
            }
            Debug.LogError("[M2] Chybí modul Unity pro build macOS");
            return false;
        }

        static void Finish(bool ok) { if (Application.isBatchMode && !ok) EditorApplication.Exit(1); }

        [MenuItem("Fuanoh/Build Linux")] public static void BuildLinux() => Build(BuildTarget.StandaloneLinux64);
        [MenuItem("Fuanoh/Build macOS")] public static void BuildMac() => Build(BuildTarget.StandaloneOSX);
        public static void BuildLinuxBatch() => Finish(Build(BuildTarget.StandaloneLinux64));
        public static void BuildMacBatch() => Finish(Build(BuildTarget.StandaloneOSX));
        /// <summary>Windows + Linux + macOS najednou.</summary>
        public static void BuildAllBatch()
        {
            bool ok = Build(BuildTarget.StandaloneLinux64);
            ok &= Build(BuildTarget.StandaloneOSX);
            ok &= Build(BuildTarget.StandaloneWindows64); // naposled, ať editor zůstane na Windows
            Finish(ok);
        }

        /// <summary>v0.27.0 (O3): URP odstraní nepoužité post-processing varianty a zdroje (hlavně šumové textury zrnitosti filmu)
        /// podle profilů v Assets. Hra si profil skládá až za běhu (PostFX.Ensure), proto tento asset popisuje, co skutečně
        /// používá – bez něj by URP vyhodil i Bloom a Tonemapping.</summary>
        static void PostFXFeatureProfile()
        {
            const string path = "Assets/Settings/M2PostFXFeatures.asset";
            var p = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (p != null && p.components.Count == 4 && !p.components.Exists(c => c == null)) return;   // hotový asset se nepřepisuje
            if (p != null) AssetDatabase.DeleteAsset(path);
            p = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(p, path);
            var bloom = p.Add<UnityEngine.Rendering.Universal.Bloom>(true);
            bloom.intensity.Override(0.8f); bloom.highQualityFiltering.Override(false);
            var tone = p.Add<UnityEngine.Rendering.Universal.Tonemapping>(true);
            tone.mode.Override(UnityEngine.Rendering.Universal.TonemappingMode.Neutral);
            p.Add<UnityEngine.Rendering.Universal.Vignette>(true).intensity.Override(0.3f);
            p.Add<UnityEngine.Rendering.Universal.ColorAdjustments>(true).contrast.Override(9f);
            // komponenty musí být uložené v assetu (jinak je Unity po přepnutí platformy zahodí a URP je při ořezávání nevidí)
            foreach (var c in p.components) { c.name = c.GetType().Name; c.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy; AssetDatabase.AddObjectToAsset(c, p); }
            EditorUtility.SetDirty(p);
            AssetDatabase.SaveAssets();
        }

        public static void BuildBatch() => Finish(Build(BuildTarget.StandaloneWindows64));

        // ---------------------------------------------------------------- headless Linux server (v0.11, připraveno)
        /// <summary>
        /// Dedikovaný server pro Linux bez grafiky do Build_LinuxServer/ (nebo M2_OUT/../Build_LinuxServer).
        /// Když je v Unity Hubu doinstalovaný modul „Linux Dedicated Server Build Support“, použije se skutečný
        /// serverový build (bez grafiky a zvuku, menší). Jinak běžný Linux build, který se spouští s -batchmode -nographics.
        /// Vedle binárky přibude start_server.sh a fuanoh-server.service (systemd).
        /// </summary>
        [MenuItem("Fuanoh/Build Linux Server (headless)")]
        public static bool BuildLinuxServer()
        {
            Setup();
            const BuildTarget target = BuildTarget.StandaloneLinux64;
            string outDir = System.Environment.GetEnvironmentVariable("M2_OUT");
            outDir = string.IsNullOrEmpty(outDir) ? Path.GetFullPath(Path.Combine(Application.dataPath, "../../../Build_LinuxServer"))
                                                  : Path.Combine(Path.GetDirectoryName(outDir.TrimEnd('/', '\\')), "Build_LinuxServer");
            Directory.CreateDirectory(outDir);
            PlayerSettings.bundleVersion = GameVersion.Number;
            bool serverModule = HasServerModule(target);
            var opts = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = Path.Combine(outDir, "FuanohServer.x86_64"),
                target = target,
                subtarget = serverModule ? (int)StandaloneBuildSubtarget.Server : (int)StandaloneBuildSubtarget.Player,
                options = BuildOptions.None
            };
            if (EditorUserBuildSettings.activeBuildTarget != target) EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Standalone, target);
            if (!LocalizationSetup.BuildContent()) return false;
            var report = BuildPipeline.BuildPlayer(opts);
            bool ok = report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded;
            Debug.Log("[M2] Build Linux server (" + (serverModule ? "Dedicated Server" : "player -nographics") + "): " + report.summary.result + " -> " + opts.locationPathName);
            if (ok) WriteServerScripts(outDir);
            return ok;
        }

        public static void BuildLinuxServerBatch()
        {
            bool ok = BuildLinuxServer();
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.StandaloneWindows64)
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64);
            Finish(ok);
        }

        /// <summary>Je nainstalovaný modul Dedicated Server pro danou platformu? (Variations/*server*)</summary>
        static bool HasServerModule(BuildTarget target)
        {
            try
            {
                string dir = BuildPipeline.GetPlaybackEngineDirectory(target, BuildOptions.None);
                string v = Path.Combine(dir, "Variations");
                return Directory.Exists(v) && Directory.GetDirectories(v, "*server*").Length > 0;
            }
            catch { return false; }
        }

        static void WriteServerScripts(string outDir)
        {
            string sh = "#!/bin/sh\n" +
                        "# Fuanoh - dedikovany server bez grafiky. Port: prvni argument (vychozi 7790).\n" +
                        "cd \"$(dirname \"$0\")\"\n" +
                        "PORT=${1:-7790}\n" +
                        "chmod +x ./FuanohServer.x86_64 2>/dev/null\n" +
                        "exec ./FuanohServer.x86_64 -batchmode -nographics -server \"$PORT\" -logFile -\n";
            File.WriteAllText(Path.Combine(outDir, "start_server.sh"), sh);
            string unit = "[Unit]\nDescription=Fuanoh game server\nAfter=network.target\n\n[Service]\nType=simple\n" +
                          "WorkingDirectory=/opt/fuanoh\nExecStart=/bin/sh /opt/fuanoh/start_server.sh 7790\nRestart=on-failure\nRestartSec=5\n" +
                          "User=fuanoh\n\n[Install]\nWantedBy=multi-user.target\n";
            File.WriteAllText(Path.Combine(outDir, "fuanoh-server.service"), unit);
        }
    }
}
