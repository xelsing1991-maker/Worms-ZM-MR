using System;
using System.IO;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class RoomBattleBuild
{
    private const string ScenePath = "Assets/RoomBattle/Scenes/RoomBattle.unity";

    public static void CreateScene()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        InstantiatePrefab("Assets/Phanto/CameraRig/Prefabs/GameCameraRig.prefab", "RoomBattle camera rig");
        InstantiatePrefab("Assets/Phanto/Environment/Prefabs/GameOVRSceneManager.prefab", "MRUK scene manager");

        var game = new GameObject("RoomBattleGame");
        game.AddComponent<RoomBattle.RoomBattleGame>();

        var light = new GameObject("BattleLight").AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 0.8f;
        light.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

        Directory.CreateDirectory(Path.GetDirectoryName(ScenePath) ?? "Assets");
        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        AssetDatabase.SaveAssets();
        Debug.Log("ROOM_BATTLE_SCENE_CREATED");
    }

    public static void BuildAndroid()
    {
        if (!File.Exists(ScenePath)) CreateScene();

        var sdkRoot = Environment.GetEnvironmentVariable("ROOM_BATTLE_ANDROID_SDK_ROOT");
        if (!string.IsNullOrWhiteSpace(sdkRoot)) AndroidExternalToolsSettings.sdkRootPath = sdkRoot;

        PlayerSettings.productName = "Room Battle MR";
        PlayerSettings.companyName = "LocalMR";
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "localmr.roombattle");
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel32;
        PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)35;
        EditorUserBuildSettings.buildAppBundle = false;

        var output = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Builds", "RoomBattle-MR.apk"));
        Directory.CreateDirectory(Path.GetDirectoryName(output) ?? throw new InvalidOperationException());
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = output,
            target = BuildTarget.Android,
            targetGroup = BuildTargetGroup.Android,
            options = BuildOptions.None
        });

        Debug.Log($"ROOM_BATTLE_BUILD result={report.summary.result} errors={report.summary.totalErrors} size={report.summary.totalSize} output={output}");
        if (report.summary.result != BuildResult.Succeeded)
            throw new InvalidOperationException($"Room Battle build failed: {report.summary.result}");
    }

    private static void InstantiatePrefab(string path, string description)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (!prefab) throw new FileNotFoundException($"Missing {description}: {path}");
        PrefabUtility.InstantiatePrefab(prefab);
    }
}
