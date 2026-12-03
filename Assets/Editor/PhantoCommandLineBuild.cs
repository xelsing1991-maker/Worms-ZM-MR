using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class PhantoCommandLineBuild
{
    public static void BuildAndroid()
    {
        var sdkRoot = Environment.GetEnvironmentVariable("PHANTO_ANDROID_SDK_ROOT");
        if (!string.IsNullOrWhiteSpace(sdkRoot))
        {
            if (!Directory.Exists(sdkRoot))
            {
                throw new DirectoryNotFoundException($"Android SDK root does not exist: {sdkRoot}");
            }

            AndroidExternalToolsSettings.sdkRootPath = sdkRoot;
            Debug.Log($"PHANTO_ANDROID_SDK_ROOT={sdkRoot}");
        }

        var outputPath = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Builds", "Project-Phanto.apk"));
        Directory.CreateDirectory(Path.GetDirectoryName(outputPath) ?? throw new InvalidOperationException("Build output directory is invalid."));

        var scenes = EditorBuildSettings.scenes
            .Where(scene => scene.enabled)
            .Select(scene => scene.path)
            .ToArray();

        if (scenes.Length == 0)
        {
            throw new InvalidOperationException("No enabled scenes were found in EditorBuildSettings.");
        }

        EditorUserBuildSettings.buildAppBundle = false;
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;

        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = outputPath,
            target = BuildTarget.Android,
            targetGroup = BuildTargetGroup.Android,
            options = BuildOptions.None
        });

        var summary = report.summary;
        Debug.Log($"PHANTO_BUILD_RESULT result={summary.result} errors={summary.totalErrors} warnings={summary.totalWarnings} size={summary.totalSize} output={outputPath}");

        if (summary.result != BuildResult.Succeeded)
        {
            throw new InvalidOperationException($"Project Phanto build failed: {summary.result}; errors={summary.totalErrors}.");
        }
    }
}
