#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Mahjong.Editor
{
    public static class ProjectSetup
    {
        [MenuItem("Mahjong/Setup Basic UI Scene")]
        public static void SetupBasicUiScene()
        {
            Directory.CreateDirectory("Assets/Scenes");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorSceneManager.SaveScene(scene, "Assets/Scenes/Main.unity");
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene("Assets/Scenes/Main.unity", true) };
            PlayerSettings.productName = "麻将框架 · 单机版";
            PlayerSettings.companyName = "Mahjong Framework";
            PlayerSettings.defaultScreenWidth = 1600;
            PlayerSettings.defaultScreenHeight = 900;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Standalone, "com.mahjong.offline.framework");
            AssetDatabase.SaveAssets();
            Debug.Log("Mahjong basic UI scene and build settings created.");
        }

        [MenuItem("Mahjong/Build Windows Prototype")]
        public static void BuildWindowsPrototype()
        {
            SetupBasicUiScene();
            Directory.CreateDirectory("Builds/Windows");
            var options = new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/Main.unity" },
                locationPathName = "Builds/Windows/MahjongFramework.exe",
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };
            var report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded)
                throw new System.Exception("Windows prototype build failed: " + report.summary.result);
            Debug.Log("Windows prototype built: " + report.summary.outputPath);
        }

    }
}
#endif
