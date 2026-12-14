using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace GemPuzzle
{
    public static class BuildTools
    {
        [MenuItem("Mana Puzzle/Build Windows player")]
        public static void Build()
        {
            AssetDatabase.Refresh();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var cam = new GameObject("Main Camera") { tag = "MainCamera" };
            cam.AddComponent<Camera>();
            cam.AddComponent<AudioListener>();

            var go = new GameObject("Game");
            var gc = go.AddComponent<GameController>();
            gc.glassShader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/FlatToken.shader");
            gc.glintShader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/Glint.shader");
            gc.boardShader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/BoardLit.shader");
            if (gc.glassShader == null || gc.glintShader == null || gc.boardShader == null) throw new System.Exception("shader not found");

            Directory.CreateDirectory("Assets/Scenes");
            EditorSceneManager.SaveScene(scene, "Assets/Scenes/Main.unity");
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene("Assets/Scenes/Main.unity", true) };

            PlayerSettings.companyName = "WilBrown Creative";
            PlayerSettings.productName = "Mana Puzzle";
            IconTools.Apply();
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.defaultScreenWidth = 1280;
            PlayerSettings.defaultScreenHeight = 960;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;

            Directory.CreateDirectory("Build");
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/Main.unity" },
                locationPathName = "Build/ManaPuzzle.exe",
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            });
            Debug.Log("BUILD RESULT: " + report.summary.result + " errors=" + report.summary.totalErrors + " size=" + report.summary.totalSize);
            EditorApplication.Exit(report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0 : 1);
        }

        /// <summary>Builds an Android .apk (64-bit ARM, debug-signed) for sideloading onto a tablet. Run after Build() has created Assets/Scenes/Main.unity.</summary>
        public static void BuildAndroid()
        {
            IconTools.Apply();
            var nbt = UnityEditor.Build.NamedBuildTarget.Android;
            PlayerSettings.companyName = "WilBrown Creative";
            PlayerSettings.productName = "Mana Puzzle";
            PlayerSettings.SetApplicationIdentifier(nbt, "net.wilbrown.manapuzzle");
            PlayerSettings.SetScriptingBackend(nbt, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            // Landscape only for now: the layout is too wide for a phone held upright.
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.Android.bundleVersionCode = 1;
            PlayerSettings.bundleVersion = "1.0.0";

            // Release signing: the key lives outside the project (and outside git) in <user>/GemPuzzleKeys/keystore-info.txt.
            // Android updates only install over an app signed with the SAME key, so never lose or regenerate it.
            var keyDir = Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile), "GemPuzzleKeys");
            var info = Path.Combine(keyDir, "keystore-info.txt");
            if (!File.Exists(info)) throw new System.Exception("Release key not found: " + info);
            string ks = "", alias = "", pw = "";
            foreach (var line in File.ReadAllLines(info))
            {
                int eq = line.IndexOf('=');
                if (eq < 0) continue;
                var k = line.Substring(0, eq).Trim(); var v = line.Substring(eq + 1).Trim();
                if (k == "keystore") ks = v; else if (k == "alias") alias = v; else if (k == "password") pw = v;
            }
            PlayerSettings.Android.useCustomKeystore = true;
            PlayerSettings.Android.keystoreName = ks;
            PlayerSettings.Android.keystorePass = pw;
            PlayerSettings.Android.keyaliasName = alias;
            PlayerSettings.Android.keyaliasPass = pw;
            // Older, widely supported graphics mode: some tablets draw Vulkan UI text/buttons wrongly.
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { UnityEngine.Rendering.GraphicsDeviceType.OpenGLES3 });
            EditorUserBuildSettings.buildAppBundle = false;
            Directory.CreateDirectory("Build-android");
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/Main.unity" },
                locationPathName = "Build-android/ManaPuzzle.apk",
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = BuildOptions.None,
            });
            Debug.Log("ANDROID BUILD RESULT: " + report.summary.result + " errors=" + report.summary.totalErrors + " size=" + report.summary.totalSize);
            EditorApplication.Exit(report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0 : 1);
        }

        /// <summary>Builds the macOS player (Intel + Apple Silicon) from the same scene. Run after Build() has created Assets/Scenes/Main.unity.</summary>
        public static void BuildMac()
        {
            IconTools.Apply();
            Directory.CreateDirectory("Build-mac");
            UnityEditor.OSXStandalone.UserBuildSettings.architecture = UnityEditor.Build.OSArchitecture.x64ARM64;
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/Main.unity" },
                locationPathName = "Build-mac/ManaPuzzle.app",
                target = BuildTarget.StandaloneOSX,
                options = BuildOptions.None,
            });
            Debug.Log("MAC BUILD RESULT: " + report.summary.result + " errors=" + report.summary.totalErrors + " size=" + report.summary.totalSize);
            EditorApplication.Exit(report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0 : 1);
        }
    }
}
