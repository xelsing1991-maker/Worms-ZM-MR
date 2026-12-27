using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEditor.PackageManager;
using UnityEditor.TestTools.TestRunner.Api;

public static class RoomMRTools
{
    private const string ScenePath = "Assets/RoomBattle/Scenes/RoomBattle.unity";
    [MenuItem("CATS ARMAGEDON/Project Validator")]
    public static void ValidateBatch()
    {
        var issues = new List<string>();
        var report = new List<string>();
        var packages = UnityEditor.PackageManager.PackageInfo.GetAllRegisteredPackages().ToDictionary(p => p.name,p => p.version);
        foreach (var name in new[]{"com.meta.xr.sdk.core","com.meta.xr.mrutilitykit","com.unity.xr.openxr",
            "com.unity.xr.meta-openxr","com.unity.xr.management","com.unity.test-framework"})
            if (packages.TryGetValue(name,out string v)) report.Add(name+" "+v);
            else issues.Add("Отсутствует пакет "+name);
        if (!EditorBuildSettings.scenes.Any(s=>s.enabled && s.path==ScenePath)) issues.Add("Сцена выключена");
        var scene = SceneManager.GetSceneByPath(ScenePath);
        bool close = !scene.isLoaded;
        if (close) scene = EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Additive);
        int nodes=0, scripts=0, colliders=0, materials=0;
        void Inspect(GameObject go,string source)
        {
            foreach (var tr in go.GetComponentsInChildren<Transform>(true))
            {
                nodes++;
                var path = source+" / "+tr.name;
                if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(tr.gameObject)>0)
                    issues.Add("Missing Script "+path);
                foreach (var component in tr.GetComponents<Component>())
                {
                    if (!component) continue;
                    if (component is Collider col)
                    {
                        colliders++;
                        if (col is MeshCollider m && m.enabled && !m.sharedMesh)
                        {
                            if (m.TryGetComponent<Phantom.Environment.Scripts.PhantoSceneMesh>(out _))
                                report.Add("Меш назначает PhantoSceneMesh из MRUK при загрузке "+path);
                            else issues.Add("Нет меша коллайдера "+path);
                        }
                        if (col is BoxCollider b && b.size.sqrMagnitude==0) issues.Add("Пустой коллайдер "+path);
                    }
                    if (component is Renderer renderer)
                        foreach (var material in renderer.sharedMaterials)
                        {
                            materials++;
                            if (!material && !renderer.enabled) report.Add("Отключённый Renderer без материала "+path);
                            else if (!material || !material.shader || material.shader.name=="Hidden/InternalErrorShader")
                                issues.Add("Проверить материал "+path);
                        }
                    if (component is MonoBehaviour) scripts++;
                    using var so = new SerializedObject(component);
                    var prop = so.GetIterator();
                    while (prop.Next(true))
                        if (prop.propertyType==SerializedPropertyType.ObjectReference &&
                            prop.objectReferenceValue==null && prop.objectReferenceInstanceIDValue!=0)
                            issues.Add("Потеряна ссылка "+path+" / "+prop.propertyPath);
                }
            }
        }
        try
        {
            var roots=scene.GetRootGameObjects();
            foreach (var root in roots) Inspect(root,ScenePath);
            if (!roots.Any(g=>g.GetComponentInChildren<RoomBattle.RoomBattleGame>(true))) issues.Add("Нет RoomBattleGame");
            if (!roots.Any(g=>g.GetComponentInChildren<OVRCameraRig>(true))) issues.Add("Нет OVRCameraRig");
            if (!roots.Any(g=>g.GetComponentInChildren<Meta.XR.MRUtilityKit.MRUK>(true))) issues.Add("Нет MRUK");
            var dependencies=AssetDatabase.GetDependencies(ScenePath,true);
            foreach (var path in dependencies.Where(p=>p.StartsWith("Assets/") && p.EndsWith(".prefab")))
            {
                var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (!prefab) issues.Add("Нет префаба "+path);
                else Inspect(prefab,path);
            }
            report.Add($"Зависимостей сцены {dependencies.Length}, узлов {nodes}, скриптов {scripts}, коллайдеров {colliders}, слотов материалов {materials}");
        }
        finally { if (close) EditorSceneManager.CloseScene(scene,true); }
        var summary=$"ROOM_BATTLE_VALIDATION issues={issues.Count} nodes={nodes} scripts={scripts}";
        report.AddRange(issues);
        report.Add(summary);
        Directory.CreateDirectory("Logs");
        File.WriteAllLines("Logs/RoomMRValidation.txt",report);
        Debug.Log(summary);
        if (issues.Count>0) throw new InvalidOperationException(string.Join("\n",issues.Take(10)));
    }

    private static void Test(string filter)
    {
        var api=ScriptableObject.CreateInstance<TestRunnerApi>();
        api.Execute(new ExecutionSettings(new Filter { testMode=TestMode.PlayMode, testNames=new[]{filter} }));
    }
    [MenuItem("CATS ARMAGEDON/Tests/Match and bot")]
    private static void Bot() => Test("RoomMR.PlayMode.BattleTests.QuickMatchBotResultsAndRestart");
    [MenuItem("CATS ARMAGEDON/Tests/Destruction")]
    private static void Blast() => Test("RoomMR.PlayMode.BattleTests.TerrainCutAndRestoration");
    [MenuItem("CATS ARMAGEDON/Tests/Ballistics")]
    private static void Ballistics() => Test("RoomMR.PlayMode.BattleTests.PreviewAndGrenadeAgree");
    [MenuItem("CATS ARMAGEDON/Tests/Generate table")]
    private static void Table() => Test("RoomMR.PlayMode.BattleTests.ManualTableWithoutScan");
    [MenuItem("CATS ARMAGEDON/Tests/100 battles")]
    private static void Series() => Test("RoomMR.Stress.ConsecutiveMatches.HundredMatchesThousandShots");

    [MenuItem("CATS ARMAGEDON/Open battle scene")]
    private static void Open()
    {
        if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) EditorSceneManager.OpenScene(ScenePath);
    }
}
