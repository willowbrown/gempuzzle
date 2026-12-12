using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace GemPuzzle
{
    public static class BuildTools
    {
        [MenuItem("Gem Puzzle/Build Windows player")]
        public static void Build()
        {
            AssetDatabase.Refresh();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var cam = new GameObject("Main Camera") { tag = "MainCamera" };
            cam.AddComponent<Camera>();
            cam.AddComponent<AudioListener>();

            var go = new GameObject("Game");
            var gc = go.AddComponent<GameController>();
            gc.glassShader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/GemGlass.shader");
            gc.glintShader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/Glint.shader");
            gc.boardShader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/BoardLit.shader");
            if (gc.glassShader == null || gc.glintShader == null || gc.boardShader == null) throw new System.Exception("shader not found");

            Directory.CreateDirectory("Assets/Scenes");
            EditorSceneManager.SaveScene(scene, "Assets/Scenes/Main.unity");
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene("Assets/Scenes/Main.unity", true) };

            PlayerSettings.companyName = "Gem Puzzle";
            PlayerSettings.productName = "Gem Puzzle";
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
                locationPathName = "Build/GemPuzzle.exe",
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            });
            Debug.Log("BUILD RESULT: " + report.summary.result + " errors=" + report.summary.totalErrors + " size=" + report.summary.totalSize);
            EditorApplication.Exit(report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0 : 1);
        }
    }
}
