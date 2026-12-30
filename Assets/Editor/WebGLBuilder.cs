using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.PostProcessing;

public static class WebGLBuilder
{
    [MenuItem("Build/WebGL")]
    public static void Build()
    {
        BuildSkinCatalog();
        BuildPostProcessAssets();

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

    private static void BuildSkinCatalog()
    {
        string[] matPaths = Directory.GetFiles(Path.Combine("Assets", "Materials", "Character"), "avatar_*.mat");
        System.Array.Sort(matPaths);
        if (matPaths.Length == 0) return;

        Directory.CreateDirectory(Path.Combine("Assets", "Resources"));
        string assetPath = "Assets/Resources/SkinCatalog.asset";
        var catalog = AssetDatabase.LoadAssetAtPath<SkinCatalog>(assetPath);
        if (catalog == null)
        {
            catalog = ScriptableObject.CreateInstance<SkinCatalog>();
            AssetDatabase.CreateAsset(catalog, assetPath);
        }

        var names = new System.Collections.Generic.List<string>();
        var mats = new System.Collections.Generic.List<Material>();
        foreach (var raw in matPaths)
        {
            string path = raw.Replace('\\', '/');
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) continue;
            string shortName = Path.GetFileNameWithoutExtension(path).Replace("avatar_", "");
            names.Add(shortName);
            mats.Add(mat);
        }

        catalog.names = names.ToArray();
        catalog.materials = mats.ToArray();
        EditorUtility.SetDirty(catalog);
        AssetDatabase.SaveAssets();
        Debug.Log($"SkinCatalog built with {mats.Count} skins.");
    }

    private static void BuildPostProcessAssets()
    {
        Directory.CreateDirectory(Path.Combine("Assets", "Resources"));

        // Create/update cinematic WebGL-friendly PostProcessProfile (ACES + Bloom + Vignette)
        string profilePath = "Assets/Resources/CinematicProfile.asset";
        var profile = AssetDatabase.LoadAssetAtPath<PostProcessProfile>(profilePath);
        if (profile == null)
        {
            profile = ScriptableObject.CreateInstance<PostProcessProfile>();
            AssetDatabase.CreateAsset(profile, profilePath);
        }

        // Neon Bloom (fast mode so WebGL & phones stay silky smooth)
        if (!profile.TryGetSettings<Bloom>(out var bloom))
            bloom = profile.AddSettings<Bloom>();
        bloom.enabled.Override(true);
        bloom.intensity.Override(2.05f);
        bloom.threshold.Override(0.72f);
        bloom.softKnee.Override(0.65f);
        bloom.fastMode.Override(true);

        // Motion Blur (WebGL-friendly shutter angle & sample count)
        if (!profile.TryGetSettings<MotionBlur>(out var mb))
            mb = profile.AddSettings<MotionBlur>();
        mb.enabled.Override(true);
        mb.shutterAngle.Override(210f);
        mb.sampleCount.Override(6);

        // ACES Filmic Tonemapping + richer contrast & saturation
        if (!profile.TryGetSettings<ColorGrading>(out var cg))
            cg = profile.AddSettings<ColorGrading>();
        cg.enabled.Override(true);
        cg.tonemapper.Override(Tonemapper.ACES);
        cg.postExposure.Override(0.22f);
        cg.contrast.Override(18f);
        cg.saturation.Override(18f);

        // Subtle cinematic vignette
        if (!profile.TryGetSettings<Vignette>(out var vig))
            vig = profile.AddSettings<Vignette>();
        vig.enabled.Override(true);
        vig.intensity.Override(0.22f);
        vig.smoothness.Override(0.45f);
        vig.rounded.Override(false);

        EditorUtility.SetDirty(profile);

        // Find PostProcessResources inside the installed package
        var resGuids = AssetDatabase.FindAssets("t:PostProcessResources");
        PostProcessResources res = null;
        if (resGuids.Length > 0)
            res = AssetDatabase.LoadAssetAtPath<PostProcessResources>(AssetDatabase.GUIDToAssetPath(resGuids[0]));

        string refsPath = "Assets/Resources/PostProcessRefs.asset";
        var refs = AssetDatabase.LoadAssetAtPath<PostProcessRefs>(refsPath);
        if (refs == null)
        {
            refs = ScriptableObject.CreateInstance<PostProcessRefs>();
            AssetDatabase.CreateAsset(refs, refsPath);
        }
        refs.resources = res;
        refs.profile = profile;
        refs.clearCoatShader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/HardSurfaceClearCoat.shader");
        refs.wetReflectionShader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/WetTrackReflection.shader");
        refs.godRayShader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/GodRay.shader");
        EditorUtility.SetDirty(refs);
        AssetDatabase.SaveAssets();
        Debug.Log($"PostProcessRefs built (resources={(res != null ? "OK" : "MISSING")}, shaders={refs.clearCoatShader != null}/{refs.wetReflectionShader != null}/{refs.godRayShader != null}).");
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
            @"TemplateData/style\.css(?:\?v=[0-9]+)?",
            $"TemplateData/style.css?v={version}");
        html = System.Text.RegularExpressions.Regex.Replace(
            html,
            @"pose-control\.js(?:\?v=[0-9]+)?",
            $"pose-control.js?v={version}");

        File.WriteAllText(indexPath, html);
        Debug.Log("Injected pose-control.js and theme into WebGL build.");
    }
}
