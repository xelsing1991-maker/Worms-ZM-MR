using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEditor.XR.Management;
using UnityEngine;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features;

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

    [MenuItem("CATS ARMAGEDON/Build/Quest 3")]
    public static void BuildAndroid() => Build(BuildTarget.Android, "CATS-ARMAGEDON.apk", BuildOptions.None);

    [MenuItem("CATS ARMAGEDON/Build/Quest 3 Development")]
    public static void BuildDevelopment() => Build(BuildTarget.Android, "CATS-ARMAGEDON-Dev.apk", BuildOptions.Development | BuildOptions.AllowDebugging);

    private static bool _buildingRoomBattle;

    [MenuItem("CATS ARMAGEDON/Build/PCVR")]
    public static void BuildPCVR() => BuildWindows("PCVR");

    [MenuItem("CATS ARMAGEDON/Build/Steam Windows x64")]
    public static void BuildSteam()
    {
        const string folder = "CatsSteam/content";
        var general = XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(BuildTargetGroup.Standalone);
        var autoStart = general.InitManagerOnStart;
        try
        {
            general.InitManagerOnStart = false;
            EditorUtility.SetDirty(general);
            AssetDatabase.SaveAssetIfDirty(general);
            BuildWindows(folder);
            // XR Management adds native pre-init even with automatic XR startup disabled.
            // Keep the OpenXR loader for -openxr, skip the unconditional device probe on desktop.
            var boot = Path.Combine("Builds",folder,"CATS ARMAGEDON_Data","boot.config");
            var lines = File.ReadAllLines(boot);
            File.WriteAllLines(boot, lines.Where(line => line != "xrsdk-pre-init-library=UnityOpenXR"));
            File.WriteAllText(Path.Combine("Builds",folder,"version.txt"),PlayerSettings.bundleVersion);
            foreach (var notice in new[] { "LICENSE.txt", "THIRD_PARTY_NOTICES.txt" })
                File.Copy(notice, Path.Combine("Builds", folder, notice), true);
        }
        finally
        {
            general = XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(BuildTargetGroup.Standalone);
            general.InitManagerOnStart = autoStart;
            EditorUtility.SetDirty(general);
            AssetDatabase.SaveAssetIfDirty(general);
        }
    }

    private static void BuildWindows(string folder)
    {
        var settings = OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Standalone);
        AssetDatabase.SaveAssetIfDirty(settings);
        var path = AssetDatabase.GetAssetPath(settings);
        var original = File.ReadAllBytes(path);
        // Meta XR 83 copies this generated file without overwriting a previous build.
        var bindings = Path.GetFullPath(Path.Combine("Builds",folder,"RuntimeActionBindings.json"));
        var previous = Path.GetFullPath("Library/RoomBattlePCVRBindings.bak");
        var hadBindings = File.Exists(bindings);
        if (hadBindings)
        {
            File.Copy(bindings, previous, true);
            File.Delete(bindings);
        }
        try
        {
            Build(BuildTarget.StandaloneWindows64, Path.Combine(folder,"CATS ARMAGEDON.exe"), BuildOptions.None);
        }
        finally
        {
            // Some feature sub-assets are unloaded during the build. Restore by GUID and file ID.
            File.WriteAllBytes(path, original);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            if (hadBindings && !File.Exists(bindings))
                File.Copy(previous, bindings);
        }
    }

    // OpenXR rebuilds its feature list during preprocessing. Filter after that refresh.
    public sealed class PlayerFeatures : IPreprocessBuildWithReport
    {
        public int callbackOrder => int.MaxValue;

        public void OnPreprocessBuild(BuildReport report)
        {
            if (!_buildingRoomBattle) return;
            // AR Foundation adds an Editor-only simulation settings asset to player startup.
            var preload = PlayerSettings.GetPreloadedAssets();
            var runtime = preload.Where(a => !a || AssetDatabase.GetAssetPath(a) != "Assets/XR/Settings/XRSimulationSettings.asset").ToArray();
            if (runtime.Length != preload.Length) PlayerSettings.SetPreloadedAssets(runtime);
            if (report.summary.platform != BuildTarget.StandaloneWindows64) return;
            var settings = OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Standalone);
            var all = settings.GetFeatures<OpenXRFeature>();
            // Unity.XR.MetaOpenXR 2.2.0 ships only for Android and the Editor.
            var supported = all.Where(f => f.GetType().Assembly.GetName().Name != "Unity.XR.MetaOpenXR").ToArray();
            SetPlayerFeatures(settings, supported);
            Debug.Log($"ROOM_BATTLE_PCVR excluded={all.Length - supported.Length}");
        }
    }

    private static void SetPlayerFeatures(OpenXRSettings settings, OpenXRFeature[] features)
    {
        using var serialized = new SerializedObject(settings);
        var items = serialized.FindProperty("features");
        items.arraySize = features.Length;
        for (int i = 0; i < features.Length; i++)
            items.GetArrayElementAtIndex(i).objectReferenceValue = features[i];
        serialized.ApplyModifiedPropertiesWithoutUndo();
        AssetDatabase.SaveAssetIfDirty(settings);
    }

    private static void Build(BuildTarget target, string filename, BuildOptions options)
    {
        if (!File.Exists(ScenePath)) throw new FileNotFoundException(ScenePath);
        if (target == BuildTarget.Android) ConfigureQuest();

        var output = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Builds", filename));
        Directory.CreateDirectory(Path.GetDirectoryName(output) ?? throw new InvalidOperationException());
        var player = new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = output,
            target = target,
            targetGroup = BuildPipeline.GetBuildTargetGroup(target),
            options = options
        };
        BuildReport report;
        _buildingRoomBattle = true;
        try { report = BuildPipeline.BuildPlayer(player); }
        finally { _buildingRoomBattle = false; }
        Debug.Log($"ROOM_BATTLE_BUILD result={report.summary.result} errors={report.summary.totalErrors} size={report.summary.totalSize} output={output}");
        if (report.summary.result != BuildResult.Succeeded || report.summary.totalErrors != 0 || !File.Exists(output))
            throw new InvalidOperationException($"Room Battle build failed: {report.summary.result}");
    }

    private static void ConfigureQuest()
    {
        var sdkRoot = Environment.GetEnvironmentVariable("ROOM_BATTLE_ANDROID_SDK_ROOT");
        if (!string.IsNullOrWhiteSpace(sdkRoot)) AndroidExternalToolsSettings.sdkRootPath = sdkRoot;

        PlayerSettings.productName = "CATS ARMAGEDON";
        PlayerSettings.companyName = "LocalMR";
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "localmr.roombattle");
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel32;
        PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)35;
        EditorUserBuildSettings.buildAppBundle = false;

    }

    private static void InstantiatePrefab(string path, string description)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (!prefab) throw new FileNotFoundException($"Missing {description}: {path}");
        PrefabUtility.InstantiatePrefab(prefab);
    }
}
