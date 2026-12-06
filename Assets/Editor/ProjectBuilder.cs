using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

// Собирает сцену и Windows-билд из командной строки:
// Unity.exe -batchmode -quit -projectPath ... -executeMethod ProjectBuilder.BuildAll
public static class ProjectBuilder
{
    [MenuItem("Маршрутка/Открыть главную сцену")]
    public static void OpenMainScene()
    {
        if (File.Exists("Assets/Scenes/Main.unity"))
            EditorSceneManager.OpenScene("Assets/Scenes/Main.unity", OpenSceneMode.Single);
    }

    [MenuItem("Маршрутка/Собрать сцену и билд")]
    public static void BuildAll()
    {
        Directory.CreateDirectory("Assets/Scenes");
        Directory.CreateDirectory("Build");

        // Материал в Resources гарантирует, что шейдер Standard попадёт в билд:
        // 3D-мир создаётся в рантайме через Shader.Find.
        Directory.CreateDirectory("Assets/Resources");
        const string worldMatPath = "Assets/Resources/WorldMaterial.mat";
        if (AssetDatabase.LoadAssetAtPath<Material>(worldMatPath) == null)
        {
            var worldMat = new Material(Shader.Find("Standard"));
            worldMat.name = "WorldMaterial";
            AssetDatabase.CreateAsset(worldMat, worldMatPath);
            AssetDatabase.SaveAssets();
        }

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var go = new GameObject("MarshrutkaGame");
        go.AddComponent<MarshrutkaGame>();
        EditorSceneManager.SaveScene(scene, "Assets/Scenes/Main.unity");

        EditorBuildSettings.scenes = new[]
        {
            new EditorBuildSettingsScene("Assets/Scenes/Main.unity", true)
        };

        PlayerSettings.companyName = "Omsk Routes";
        PlayerSettings.productName = "Маршрутка Омской области";
        PlayerSettings.defaultScreenWidth = 1280;
        PlayerSettings.defaultScreenHeight = 720;
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.resizableWindow = true;
        PlayerSettings.runInBackground = true;

        var options = new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Scenes/Main.unity" },
            locationPathName = "Build/MarshrutkaOmsk.exe",
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        };

        BuildReport report = BuildPipeline.BuildPlayer(options);
        if (report.summary.result != BuildResult.Succeeded)
            throw new Exception("Build failed: " + report.summary.result);

        Debug.Log("BUILD_OK " + Path.GetFullPath("Build/MarshrutkaOmsk.exe"));
    }
}
