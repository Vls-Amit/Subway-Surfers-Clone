using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Runtime visual polish for Subway Surfers Clone (WebGL-safe, Built-in RP).
/// Enhances lighting warmth, trilight ambient bounce, atmospheric horizon fog,
/// soft shadows, and subtle floating dust/speed particles.
/// </summary>
public class VisualEnhancer : MonoBehaviour
{
    [Header("Atmosphere & Fog")]
    [SerializeField] private Color fogColor = new Color(0.68f, 0.84f, 0.98f, 1f);
    [SerializeField] private float fogDensity = 0.0115f;

    [Header("Trilight Ambient Lighting")]
    [SerializeField] private Color skyAmbient = new Color(0.55f, 0.78f, 1.0f, 1f);
    [SerializeField] private Color equatorAmbient = new Color(0.98f, 0.86f, 0.72f, 1f);
    [SerializeField] private Color groundAmbient = new Color(0.32f, 0.36f, 0.48f, 1f);

    [Header("Key Sunlight")]
    [SerializeField] private Color sunColor = new Color(1.0f, 0.95f, 0.84f, 1f);
    [SerializeField] private float sunIntensity = 1.28f;

    private Transform playerTransform;
    private ParticleSystem ambientParticles;

    private void Start()
    {
        ApplyLightingAndAtmosphere();
        AttachAmbientParticles();
    }

    private void LateUpdate()
    {
        if (ambientParticles != null && playerTransform != null)
        {
            ambientParticles.transform.position = playerTransform.position + new Vector3(0f, 2.5f, 16f);
        }
    }

    private void ApplyLightingAndAtmosphere()
    {
        // Smooth horizon fog so curved world blends naturally into the sky
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = fogColor;
        RenderSettings.fogDensity = fogDensity;

        // Vibrant 3-tone ambient bounce so shadows stay rich instead of dark/muddy
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = skyAmbient;
        RenderSettings.ambientEquatorColor = equatorAmbient;
        RenderSettings.ambientGroundColor = groundAmbient;

        // Crisp warm key sunlight with clean soft shadows
        Light[] lights = FindObjectsByType<Light>(FindObjectsSortMode.None);
        Light sun = null;
        foreach (var l in lights)
        {
            if (l.type == LightType.Directional)
            {
                sun = l;
                break;
            }
        }

        if (sun != null)
        {
            sun.color = sunColor;
            sun.intensity = sunIntensity;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.62f;
            sun.shadowBias = 0.03f;
            sun.shadowNormalBias = 0.35f;
        }

        // Crisp anti-aliasing & shadow filtering
        if (QualitySettings.antiAliasing < 2)
            QualitySettings.antiAliasing = 2;
        QualitySettings.shadows = ShadowQuality.All;
        QualitySettings.shadowResolution = ShadowResolution.High;
        QualitySettings.shadowDistance = 75f;

        // Smooth camera background fallback tint to match horizon fog
        Camera cam = Camera.main;
        if (cam != null)
        {
            cam.backgroundColor = fogColor;
            cam.farClipPlane = Mathf.Max(cam.farClipPlane, 220f);
        }
    }

    private void AttachAmbientParticles()
    {
        GameObject playerObj = GameObject.Find("Player");
        if (playerObj == null) return;
        playerTransform = playerObj.transform;

        GameObject fx = new GameObject("AmbientSparkleFX");
        fx.transform.SetParent(transform, false);
        ambientParticles = fx.AddComponent<ParticleSystem>();

        var main = ambientParticles.main;
        main.loop = true;
        main.prewarm = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.8f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.8f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.14f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(1f, 0.96f, 0.8f, 0.55f),
            new Color(0.75f, 0.92f, 1f, 0.45f));
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 90;

        var emission = ambientParticles.emission;
        emission.rateOverTime = 24f;

        var shape = ambientParticles.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(14f, 6f, 24f);

        var velocity = ambientParticles.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World;
        velocity.x = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
        velocity.y = new ParticleSystem.MinMaxCurve(0.1f, 0.5f);
        velocity.z = new ParticleSystem.MinMaxCurve(-3.5f, -1.5f);

        var colorOverLifetime = ambientParticles.colorOverLifetime;
        colorOverLifetime.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.65f, 0.35f), new GradientAlphaKey(0f, 1f) }
        );
        colorOverLifetime.color = g;

        var renderer = fx.GetComponent<ParticleSystemRenderer>();
        Shader s = Shader.Find("Particles/Standard Unlit")
            ?? Shader.Find("Legacy Shaders/Particles/Additive")
            ?? Shader.Find("Sprites/Default");
        if (s != null)
        {
            var mat = new Material(s);
            mat.color = new Color(1f, 0.98f, 0.9f, 0.65f);
            renderer.material = mat;
        }
    }
}
