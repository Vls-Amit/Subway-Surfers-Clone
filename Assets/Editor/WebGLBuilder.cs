using System.IO;
using UnityEditor;
using UnityEngine;

public static class WebGLBuilder
{
    [MenuItem("Build/WebGL")]
    public static void Build()
    {
        var outputPath = Path.Combine(Directory.GetCurrentDirectory(), "Builds", "WebGL");
        Directory.CreateDirectory(outputPath);

        var scenes = EditorBuildSettings.scenes;
        if (scenes == null || scenes.Length == 0)
        {
            Debug.LogError("No scenes in Build Settings.");
            EditorApplication.Exit(1);
            return;
        }

        var options = new BuildPlayerOptions
        {
            scenes = System.Array.ConvertAll(scenes, s => s.path),
            locationPathName = outputPath,
            target = BuildTarget.WebGL,
            options = BuildOptions.None
        };

        var report = BuildPipeline.BuildPlayer(options);
        var success = report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded;
        if (success)
        {
            InjectPoseControl(outputPath);
            Debug.Log($"WebGL build succeeded: {outputPath}");
        }
        else
        {
            Debug.LogError($"WebGL build failed: {report.summary.result}");
        }

        if (Application.isBatchMode)
            EditorApplication.Exit(success ? 0 : 1);
    }

    private static void InjectPoseControl(string outputPath)
    {
        var poseSrc = Path.Combine(Directory.GetCurrentDirectory(), "Builds", "pose-control", "pose-control.js");
        var poseDst = Path.Combine(outputPath, "pose-control.js");
        if (!File.Exists(poseSrc))
        {
            Debug.LogWarning($"Pose control script missing: {poseSrc}");
            return;
        }

        File.Copy(poseSrc, poseDst, true);

        var indexPath = Path.Combine(outputPath, "index.html");
        var html = File.ReadAllText(indexPath);
        if (!html.Contains("pose-control.js"))
        {
            html = html.Replace(
                "<body>",
                "<body>\n    <script src=\"pose-control.js\"></script>");
        }

        // Expose Unity instance for pose SendMessage bridge
        if (!html.Contains("window.unityInstance"))
        {
            html = html.Replace(
                ").then((unityInstance) => {",
                ").then((unityInstance) => {\n                window.unityInstance = unityInstance;");
        }

        // Preserve modern dark theme CSS across Unity rebuilds
        var themeSrc = Path.Combine(Directory.GetCurrentDirectory(), "Builds", "pose-control", "webgl-theme.css");
        var styleDst = Path.Combine(outputPath, "TemplateData", "style.css");
        if (File.Exists(themeSrc))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(styleDst));
            File.Copy(themeSrc, styleDst, true);
        }

        // Cache-bust WebGL data/wasm URLs so browsers always fetch the latest build
        var version = System.DateTime.UtcNow.ToString("yyyyMMddHHmmss");
        html = System.Text.RegularExpressions.Regex.Replace(
            html,
            @"(WebGL\.(?:data|framework\.js|wasm)\.unityweb)(?:\?v=[0-9]+)?",
            $"$1?v={version}");
        html = System.Text.RegularExpressions.Regex.Replace(
            html,
            @"pose-control\.js(?:\?v=[0-9]+)?",
            $"pose-control.js?v={version}");

        File.WriteAllText(indexPath, html);
        Debug.Log("Injected pose-control.js and theme into WebGL build.");
    }
}
