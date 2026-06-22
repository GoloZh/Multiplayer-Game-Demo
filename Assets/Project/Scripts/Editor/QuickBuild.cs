#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using System.IO;

/// <summary>
/// 快速打包工具 - 原型测试专用
/// Window → Quick Build (Ctrl+Shift+B)
/// </summary>
public static class QuickBuild
{
    private const string BUILD_PATH = "Builds/TankDemo";

    [MenuItem("Window/Quick Build %#b")]
    public static void BuildWindows()
    {
        // 确保目录存在
        string fullPath = Path.GetFullPath(BUILD_PATH);
        if (!Directory.Exists(fullPath))
            Directory.CreateDirectory(fullPath);

        // 收集场景
        string[] scenes = GetEnabledScenes();
        if (scenes.Length == 0)
        {
            Debug.LogError("No scenes enabled in Build Settings!");
            return;
        }

        // 构建选项 - 最快速度
        BuildPlayerOptions options = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = Path.Combine(fullPath, "TankDemo.exe"),
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.Development    // Development Build，跳过部分优化
                                                  // 不加 CompressWithLz4HC，使用 No Compression
        };

        Debug.Log("=== Quick Build Start ===");
        Debug.Log("Settings: Mono + No Compression + Development");
        Debug.Log("This should be MUCH faster than normal builds.");

        var report = BuildPipeline.BuildPlayer(options);

        if (report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded)
        {
            Debug.Log($"=== Build Succeeded! ===");
            Debug.Log($"Path: {fullPath}");
            Debug.Log($"Size: {report.summary.totalSize / (1024 * 1024)} MB");
            Debug.Log($"Time: {report.summary.totalTime.TotalSeconds:F1}s");

            // 打开输出目录
            EditorUtility.RevealInFinder(fullPath);
        }
        else
        {
            Debug.LogError($"Build Failed: {report.summary.result}");
        }
    }

    private static string[] GetEnabledScenes()
    {
        var scenes = new System.Collections.Generic.List<string>();
        foreach (var scene in EditorBuildSettings.scenes)
        {
            if (scene.enabled && !string.IsNullOrEmpty(scene.path))
                scenes.Add(scene.path);
        }
        return scenes.ToArray();
    }
}
#endif
