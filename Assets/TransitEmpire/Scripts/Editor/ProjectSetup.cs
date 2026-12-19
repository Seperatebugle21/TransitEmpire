using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
#if TE_HAS_URP
using UnityEngine.Rendering.Universal;
#endif

namespace TransitEmpire.EditorTools
{
    /// <summary>
    /// One-click project configuration and builds. Runs automatically the first time the project
    /// is opened (and is safe to run again from the "Transit Empire" menu):
    ///  - player settings for a landscape iOS/Windows game,
    ///  - Input System + legacy input both enabled,
    ///  - TextMeshPro essentials imported and its shaders always included in builds,
    ///  - a URP 2D pipeline asset created and assigned,
    ///  - the Main scene created and added to the build.
    /// </summary>
    [InitializeOnLoad]
    public static class ProjectSetup
    {
        private const string Root = "Assets/TransitEmpire";
        private const string ScenePath = Root + "/Scenes/Main.unity";
        private const string SettingsFolder = Root + "/Settings";
        private const string MarkerKey = "TransitEmpire.SetupDone.v1";

        static ProjectSetup()
        {
            if (Application.isBatchMode) return;
            if (EditorPrefs.GetBool(MarkerKey + "." + Application.dataPath.GetHashCode(), false)) return;
            EditorApplication.delayCall += () =>
            {
                RunSetup(false);
                EditorPrefs.SetBool(MarkerKey + "." + Application.dataPath.GetHashCode(), true);
            };
        }

        [MenuItem("Transit Empire/Setup Project", priority = 1)]
        public static void SetupFromMenu() => RunSetup(true);

        /// <summary>Entry point for command-line/CI use: -executeMethod TransitEmpire.EditorTools.ProjectSetup.SetupBatch</summary>
        public static void SetupBatch() => RunSetup(false, true);

        public static void RunSetup(bool verbose) => RunSetup(verbose, true);

        /// <param name="changeInput">
        /// Switching Active Input Handling only takes effect after an editor restart. Inside a
        /// batch build it would make the editor and player script layouts disagree, so CI skips it
        /// (the game supports both the legacy and the new input path).
        /// </param>
        public static void RunSetup(bool verbose, bool changeInput)
        {
            var log = new List<string>();
            ConfigurePlayer(log);
            ConfigureIcon(log);
            if (changeInput) ConfigureInput(log);
            else log.Add("Input: left unchanged (batch build)");
            ImportTmpEssentials(log);
            ConfigureRenderPipeline(log);
            EnsureScene(log);
            AlwaysIncludeShaders(log);
            AssetDatabase.SaveAssets();
            string summary = "[TransitEmpire] Project setup:\n - " + string.Join("\n - ", log);
            Debug.Log(summary);
            if (verbose) EditorUtility.DisplayDialog("Transit Empire", string.Join("\n", log), "OK");
        }

        private static void ConfigurePlayer(List<string> log)
        {
            PlayerSettings.companyName = "Transit Empire";
            PlayerSettings.productName = "Transit Empire";
            PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.iOS, "com.transitempire.game");
            PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Standalone, "com.transitempire.game");
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.iOS, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetApiCompatibilityLevel(UnityEditor.Build.NamedBuildTarget.iOS, ApiCompatibilityLevel.NET_Standard);
            PlayerSettings.SetManagedStrippingLevel(UnityEditor.Build.NamedBuildTarget.iOS, ManagedStrippingLevel.Low);
            PlayerSettings.iOS.targetOSVersionString = "15.0";
            PlayerSettings.iOS.requiresFullScreen = true;
            PlayerSettings.iOS.hideHomeButton = false;
            PlayerSettings.iOS.appleEnableAutomaticSigning = false;
            PlayerSettings.statusBarHidden = true;
            PlayerSettings.runInBackground = false;
            PlayerSettings.defaultScreenWidth = 1600;
            PlayerSettings.defaultScreenHeight = 900;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.SplashScreen.showUnityLogo = false;
            PlayerSettings.SplashScreen.backgroundColor = new Color(0.02f, 0.035f, 0.06f);
            if (string.IsNullOrEmpty(PlayerSettings.bundleVersion) || PlayerSettings.bundleVersion == "0.1") PlayerSettings.bundleVersion = "0.1.0";
            log.Add("Player settings: landscape, iOS 15+, IL2CPP, bundle id com.transitempire.game");
        }

        private const string IconPath = Root + "/Art/AppIcon.png";

        /// <summary>
        /// The app icon (drawn by AppIconArt, saved by the verify tool's "previews icon"): imported
        /// opaque and uncompressed, set as the default icon and filled into every iOS and desktop slot.
        /// </summary>
        private static void ConfigureIcon(List<string> log)
        {
            if (!File.Exists(IconPath)) { log.Add("Icon: " + IconPath + " not found"); return; }
            AssetDatabase.ImportAsset(IconPath, ImportAssetOptions.ForceSynchronousImport);
            if (AssetImporter.GetAtPath(IconPath) is TextureImporter importer)
            {
                bool changed = importer.mipmapEnabled || importer.alphaSource != TextureImporterAlphaSource.None
                    || importer.textureCompression != TextureImporterCompression.Uncompressed || importer.maxTextureSize < 1024
                    || importer.textureType != TextureImporterType.Default;
                if (changed)
                {
                    importer.textureType = TextureImporterType.Default;
                    importer.mipmapEnabled = false;
                    importer.alphaSource = TextureImporterAlphaSource.None;
                    importer.textureCompression = TextureImporterCompression.Uncompressed;
                    importer.maxTextureSize = 1024;
                    importer.SaveAndReimport();
                }
            }
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(IconPath);
            if (icon == null) { log.Add("Icon: could not load " + IconPath); return; }
#if UNITY_2023_1_OR_NEWER
            PlayerSettings.SetIcons(UnityEditor.Build.NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
            var targets = new[] { UnityEditor.Build.NamedBuildTarget.iOS, UnityEditor.Build.NamedBuildTarget.Standalone };
#else
            PlayerSettings.SetIconsForTargetGroup(BuildTargetGroup.Unknown, new[] { icon }, IconKind.Any);
            var targets = new[] { BuildTargetGroup.iOS, BuildTargetGroup.Standalone };
#endif
            int slots = 0;
            foreach (var target in targets)
            {
                foreach (IconKind kind in new[] { IconKind.Any, IconKind.Application, IconKind.Settings, IconKind.Notification, IconKind.Spotlight, IconKind.Store })
                {
                    try
                    {
#if UNITY_2023_1_OR_NEWER
                        int[] sizes = PlayerSettings.GetIconSizes(target, kind);
#else
                        int[] sizes = PlayerSettings.GetIconSizesForTargetGroup(target, kind);
#endif
                        if (sizes == null || sizes.Length == 0) continue;
                        var icons = new Texture2D[sizes.Length];
                        for (int i = 0; i < icons.Length; i++) icons[i] = icon;
#if UNITY_2023_1_OR_NEWER
                        PlayerSettings.SetIcons(target, icons, kind);
#else
                        PlayerSettings.SetIconsForTargetGroup(target, icons, kind);
#endif
                        slots += sizes.Length;
                    }
                    catch (Exception e)
                    {
                        Debug.LogWarning($"[TransitEmpire] Icon slot {target}/{kind}: {e.Message}");
                    }
                }
            }
            log.Add($"Icon: {IconPath} set as default and in {slots} platform slots");
        }

        private static void ConfigureInput(List<string> log)
        {
            // 0 = legacy, 1 = Input System, 2 = both. "Both" keeps any legacy fallback working.
            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (assets == null || assets.Length == 0) { log.Add("Input: could not open ProjectSettings.asset"); return; }
            var so = new SerializedObject(assets[0]);
            SerializedProperty prop = so.FindProperty("activeInputHandler");
            if (prop == null) { log.Add("Input: activeInputHandler not found (set Active Input Handling to 'Both' manually)"); return; }
            if (prop.intValue != 2)
            {
                prop.intValue = 2;
                so.ApplyModifiedProperties();
                log.Add("Input: Active Input Handling set to Both (Unity may ask to restart)");
            }
            else log.Add("Input: already set to Both");
        }

        private const string TmpFolder = "Assets/TextMesh Pro";

        private static void ImportTmpEssentials(List<string> log)
        {
            if (AssetDatabase.IsValidFolder(TmpFolder + "/Shaders") && AssetDatabase.FindAssets("t:Shader", new[] { TmpFolder }).Length > 0)
            {
                log.Add("TextMeshPro essentials: present");
                return;
            }
            var info = UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/com.unity.ugui");
            string[] candidates =
            {
                info != null ? Path.Combine(info.resolvedPath, "Package Resources", "TMP Essential Resources.unitypackage") : null,
                Path.GetFullPath("Packages/com.unity.ugui/Package Resources/TMP Essential Resources.unitypackage"),
            };
            foreach (string path in candidates)
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path)) continue;
                string projectRoot = Path.GetDirectoryName(Application.dataPath);
                int files = UnityPackageExtractor.Extract(path, projectRoot);
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
                int shaders = AssetDatabase.FindAssets("t:Shader", new[] { TmpFolder }).Length;
                log.Add($"TextMeshPro essentials: extracted {files} files, {shaders} shaders");
                return;
            }
            log.Add("TextMeshPro essentials: NOT FOUND - use Window > TextMeshPro > Import TMP Essential Resources");
        }

        private static void ConfigureRenderPipeline(List<string> log)
        {
#if TE_HAS_URP
            if (GraphicsSettings.defaultRenderPipeline is UniversalRenderPipelineAsset)
            {
                log.Add("Render pipeline: URP already assigned");
                return;
            }
            try
            {
                Directory.CreateDirectory(SettingsFolder);
                string rendererPath = SettingsFolder + "/TransitEmpire_Renderer2D.asset";
                string pipelinePath = SettingsFolder + "/TransitEmpire_URP2D.asset";
                var renderer = AssetDatabase.LoadAssetAtPath<Renderer2DData>(rendererPath);
                if (renderer == null)
                {
                    renderer = ScriptableObject.CreateInstance<Renderer2DData>();
                    AssetDatabase.CreateAsset(renderer, rendererPath);
                }
                var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(pipelinePath);
                if (pipeline == null)
                {
                    pipeline = UniversalRenderPipelineAsset.Create(renderer);
                    pipeline.supportsHDR = false;
                    pipeline.msaaSampleCount = 1;
                    AssetDatabase.CreateAsset(pipeline, pipelinePath);
                }
                GraphicsSettings.defaultRenderPipeline = pipeline;
                for (int i = 0; i < QualitySettings.names.Length; i++)
                {
                    QualitySettings.SetQualityLevel(i, false);
                    QualitySettings.renderPipeline = pipeline;
                }
                log.Add("Render pipeline: URP 2D asset created and assigned");
            }
            catch (Exception e)
            {
                log.Add("Render pipeline: URP setup failed (" + e.Message + "); the game also runs on the built-in pipeline");
            }
#else
            log.Add("Render pipeline: URP package not found, using built-in (supported)");
#endif
        }

        private static void EnsureScene(List<string> log)
        {
            if (!File.Exists(ScenePath))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                // The bootstrap creates everything at runtime; the scene only needs to exist.
                var marker = new GameObject("Transit Empire (boots automatically)");
                marker.AddComponent<TransitEmpire.Game.GameBootstrap>();
                EditorSceneManager.SaveScene(scene, ScenePath);
                log.Add("Scene: created " + ScenePath);
            }
            List<EditorBuildSettingsScene> scenes = EditorBuildSettings.scenes.ToList();
            if (!scenes.Any(s => s.path == ScenePath))
            {
                scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
                EditorBuildSettings.scenes = scenes.ToArray();
                log.Add("Scene: added to build settings");
            }
        }

        private static void AlwaysIncludeShaders(List<string> log)
        {
            string[] names = { "TextMeshPro/Mobile/Distance Field", "TextMeshPro/Distance Field", "TextMeshPro/Sprite", "TransitEmpire/Sprite", "TransitEmpire/Mist", "TransitEmpire/Glow", "TransitEmpire/Water", "TransitEmpire/UIGlow" };
            var graphics = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset");
            if (graphics == null || graphics.Length == 0) return;
            var so = new SerializedObject(graphics[0]);
            SerializedProperty list = so.FindProperty("m_AlwaysIncludedShaders");
            if (list == null) return;
            int added = 0;
            var shaders = new List<Shader>();
            foreach (string name in names)
            {
                Shader found = Shader.Find(name);
                if (found != null) shaders.Add(found);
            }
            // Freshly imported shaders are not always visible to Shader.Find yet; load them by path.
            if (AssetDatabase.IsValidFolder(TmpFolder))
                foreach (string guid in AssetDatabase.FindAssets("t:Shader", new[] { TmpFolder }))
                {
                    var s = AssetDatabase.LoadAssetAtPath<Shader>(AssetDatabase.GUIDToAssetPath(guid));
                    if (s != null && (s.name == "TextMeshPro/Mobile/Distance Field" || s.name == "TextMeshPro/Distance Field" || s.name == "TextMeshPro/Sprite") && !shaders.Contains(s)) shaders.Add(s);
                }
            foreach (Shader shader in shaders)
            {
                if (shader == null) continue;
                bool present = false;
                for (int i = 0; i < list.arraySize; i++)
                    if (list.GetArrayElementAtIndex(i).objectReferenceValue == shader) { present = true; break; }
                if (present) continue;
                list.InsertArrayElementAtIndex(list.arraySize);
                list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = shader;
                added++;
            }
            so.ApplyModifiedProperties();
            log.Add($"Shaders: {added} added to Always Included");
        }

        // ------------------------------------------------------------------ builds

        [MenuItem("Transit Empire/Build iOS Xcode Project", priority = 20)]
        public static void BuildIosMenu() => BuildIos("Builds/iOS");

        /// <summary>CI entry point: -executeMethod TransitEmpire.EditorTools.ProjectSetup.BuildIosBatch</summary>
        public static void BuildIosBatch()
        {
            RunSetup(false, false);
            // GameCI passes -customBuildPath; a plain command line can use TE_IOS_OUTPUT.
            string output = CommandLineValue("-customBuildPath") ?? Environment.GetEnvironmentVariable("TE_IOS_OUTPUT");
            BuildIos(string.IsNullOrEmpty(output) ? "Builds/iOS" : output);
        }

        private static string CommandLineValue(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase)) return args[i + 1];
            return null;
        }

        private static void BuildIos(string path)
        {
            var options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = path,
                target = BuildTarget.iOS,
                options = BuildOptions.None,
            };
            Report(BuildPipeline.BuildPlayer(options), path);
        }

        [MenuItem("Transit Empire/Build Windows", priority = 21)]
        public static void BuildWindows()
        {
            var options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = "Builds/Windows/TransitEmpire.exe",
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            };
            Report(BuildPipeline.BuildPlayer(options), "Builds/Windows");
        }

        private static void Report(BuildReport report, string path)
        {
            BuildSummary s = report.summary;
            if (s.result == BuildResult.Succeeded) Debug.Log($"[TransitEmpire] Build succeeded: {path} ({s.totalSize / (1024 * 1024)} MB)");
            else
            {
                Debug.LogError($"[TransitEmpire] Build {s.result}: {s.totalErrors} errors");
                if (Application.isBatchMode) EditorApplication.Exit(1);
            }
        }

        // ------------------------------------------------------------------ tools

        [MenuItem("Transit Empire/Delete Save Data", priority = 40)]
        public static void DeleteSave()
        {
            TransitEmpire.Game.SaveSystem.Delete();
            Debug.Log("[TransitEmpire] Save deleted.");
        }

        [MenuItem("Transit Empire/Give €100k (Play Mode)", priority = 41)]
        public static void GiveMoney()
        {
            if (!Application.isPlaying || TransitEmpire.Game.Game.Sim == null) return;
            TransitEmpire.Game.Game.Sim.GrantMoney(100000);
        }
    }
}
