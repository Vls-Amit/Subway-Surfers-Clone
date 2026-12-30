using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Runtime visual magic for Subway Surfers Clone (WebGL-safe, Built-in RP).
/// Features:
/// - Smooth morning -> golden sunset -> vibrant twilight sky/fog/sun cycle
/// - Cool opposite-angle rim/fill light for cinematic depth
/// - Glowing horizon sun disc + halo above the curved track
/// - Ambient floating dust sparkles, dynamic speed lines, and runner footstep puffs
/// </summary>
public class VisualEnhancer : MonoBehaviour
{
    [Header("Sky Cycle Colors")]
    [SerializeField] private float cyclePeriodSeconds = 90f;

    private Transform playerTransform;
    private PlayerController playerController;
    private GameManager gameManager;

    private Light keySun;
    private Light rimLight;
    private Camera mainCam;

    private GameObject horizonSun;
    private Material sunCoreMat;
    private Material sunHaloMat;
    private Material proceduralSkyMat;
    private GameObject contactShadow;
    private Material contactShadowMat;

    private ParticleSystem ambientParticles;
    private ParticleSystem speedLines;
    private ParticleSystem footDust;
    private ParticleSystem.EmissionModule speedLineEmission;
    private ParticleSystem.EmissionModule footDustEmission;

    // Morning -> Golden Sunset -> Twilight
    private readonly Color[] fogPalette =
    {
        new Color(0.64f, 0.84f, 0.99f, 1f),
        new Color(0.99f, 0.72f, 0.50f, 1f),
        new Color(0.30f, 0.34f, 0.62f, 1f),
    };
    private readonly Color[] skyAmbientPalette =
    {
        new Color(0.55f, 0.80f, 1.00f, 1f),
        new Color(1.00f, 0.68f, 0.45f, 1f),
        new Color(0.42f, 0.48f, 0.86f, 1f),
    };
    private readonly Color[] equatorPalette =
    {
        new Color(0.98f, 0.88f, 0.74f, 1f),
        new Color(1.00f, 0.58f, 0.38f, 1f),
        new Color(0.68f, 0.40f, 0.62f, 1f),
    };
    private readonly Color[] sunColorPalette =
    {
        new Color(1.00f, 0.96f, 0.85f, 1f),
        new Color(1.00f, 0.74f, 0.46f, 1f),
        new Color(0.76f, 0.78f, 1.00f, 1f),
    };

    private float cycleTime;

    private void Start()
    {
        GameObject playerObj = GameObject.Find("Player");
        if (playerObj != null)
        {
            playerTransform = playerObj.transform;
            playerController = playerObj.GetComponent<PlayerController>();
        }
        gameManager = GetComponent<GameManager>();
        mainCam = Camera.main;

        SetupLighting();
        SetupProceduralSkybox();
        CreateHorizonSun();
        CreateContactShadow();
        AttachAmbientParticles();
        AttachSpeedLines();
        AttachFootDust();
        ApplyAtmosphere(0f);
    }

    private void LateUpdate()
    {
        if (gameManager != null && gameManager.Go && !gameManager.GameOver)
            cycleTime += Time.deltaTime;

        float phase = (cycleTime / Mathf.Max(20f, cyclePeriodSeconds)) % 1f;
        ApplyAtmosphere(phase);

        if (playerTransform == null) return;

        UpdateContactShadow();

        // Track horizon sun far ahead down the lane
        if (horizonSun != null && proceduralSkyMat == null)
        {
            float sunHeight = 17f + Mathf.Sin(phase * Mathf.PI * 2f) * 3.5f;
            horizonSun.transform.position = new Vector3(
                playerTransform.position.x * 0.25f,
                sunHeight,
                playerTransform.position.z + 135f);
        }

        if (ambientParticles != null)
            ambientParticles.transform.position = playerTransform.position + new Vector3(0f, 2.5f, 16f);

        if (speedLines != null && mainCam != null)
        {
            speedLines.transform.position = mainCam.transform.position + mainCam.transform.forward * 14f;
            float mult = playerController != null ? playerController.SpeedMultiplier : 1f;
            float rate = Mathf.Clamp01(Mathf.InverseLerp(1.15f, 2.4f, mult)) * 38f;
            speedLineEmission.rateOverTime = (gameManager != null && gameManager.Go && !gameManager.GameOver) ? rate : 0f;
        }

        if (footDust != null && playerController != null)
        {
            footDust.transform.position = playerTransform.position + new Vector3(0f, 0.1f, -0.25f);
            bool runningOnSurface = gameManager != null && gameManager.Go && !gameManager.GameOver && playerController.IsGroundedNow;
            footDustEmission.rateOverTime = runningOnSurface ? (playerController.IsOnTrainRoof ? 26f : 14f) : 0f;
        }
    }

    private void SetupLighting()
    {
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogDensity = 0.011f;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientGroundColor = new Color(0.28f, 0.32f, 0.44f, 1f);

        Light[] lights = FindObjectsByType<Light>(FindObjectsSortMode.None);
        foreach (var l in lights)
        {
            if (l.type == LightType.Directional)
            {
                keySun = l;
                break;
            }
        }

        if (keySun != null)
        {
            keySun.intensity = 1.32f;
            keySun.shadows = LightShadows.Soft;
            keySun.shadowStrength = 0.62f;
            keySun.shadowBias = 0.03f;
            keySun.shadowNormalBias = 0.35f;
        }

        // Cool opposite-angle rim/fill light for vivid 3D separation
        GameObject rimObj = new GameObject("RimFillLight");
        rimObj.transform.SetParent(transform, false);
        rimObj.transform.rotation = Quaternion.Euler(22f, -135f, 0f);
        rimLight = rimObj.AddComponent<Light>();
        rimLight.type = LightType.Directional;
        rimLight.color = new Color(0.55f, 0.85f, 1f, 1f);
        rimLight.intensity = 0.38f;
        rimLight.shadows = LightShadows.None;

        if (QualitySettings.antiAliasing < 2)
            QualitySettings.antiAliasing = 2;
        QualitySettings.shadows = ShadowQuality.All;
        QualitySettings.shadowResolution = ShadowResolution.High;
        QualitySettings.shadowDistance = 80f;

        if (mainCam != null)
            mainCam.farClipPlane = Mathf.Max(mainCam.farClipPlane, 240f);
    }

    private void ApplyAtmosphere(float phase)
    {
        float scaled = phase * fogPalette.Length;
        int i0 = Mathf.FloorToInt(scaled) % fogPalette.Length;
        int i1 = (i0 + 1) % fogPalette.Length;
        float t = Mathf.SmoothStep(0f, 1f, scaled - Mathf.Floor(scaled));

        Color fog = Color.Lerp(fogPalette[i0], fogPalette[i1], t);
        RenderSettings.fogColor = fog;
        RenderSettings.ambientSkyColor = Color.Lerp(skyAmbientPalette[i0], skyAmbientPalette[i1], t);
        RenderSettings.ambientEquatorColor = Color.Lerp(equatorPalette[i0], equatorPalette[i1], t);

        Color sunCol = Color.Lerp(sunColorPalette[i0], sunColorPalette[i1], t);
        if (keySun != null)
            keySun.color = sunCol;

        if (mainCam != null)
            mainCam.backgroundColor = fog;

        if (sunCoreMat != null)
            sunCoreMat.color = Color.Lerp(Color.white, sunCol, 0.55f);
        if (sunHaloMat != null)
        {
            Color h = sunCol;
            h.a = 0.28f;
            sunHaloMat.color = h;
        }

        if (proceduralSkyMat != null)
        {
            proceduralSkyMat.SetColor("_SkyTint", Color.Lerp(skyAmbientPalette[i0], skyAmbientPalette[i1], t));
            proceduralSkyMat.SetColor("_GroundColor", Color.Lerp(fog, new Color(0.18f, 0.2f, 0.26f), 0.55f));
            float atm = Mathf.Lerp(0.9f, 2.2f, phase < 0.5f ? phase * 2f : (1f - phase) * 2f);
            proceduralSkyMat.SetFloat("_AtmosphereThickness", atm);
            proceduralSkyMat.SetFloat("_Exposure", Mathf.Lerp(1.22f, 0.88f, Mathf.Clamp01((phase - 0.5f) * 2f)));
        }
    }

    private void SetupProceduralSkybox()
    {
        Shader skyShader = Shader.Find("Skybox/Procedural");
        if (skyShader == null) return;

        proceduralSkyMat = new Material(skyShader);
        proceduralSkyMat.SetFloat("_SunSize", 0.045f);
        proceduralSkyMat.SetFloat("_SunSizeConvergence", 6f);
        proceduralSkyMat.SetFloat("_AtmosphereThickness", 1.15f);
        proceduralSkyMat.SetFloat("_Exposure", 1.18f);
        RenderSettings.skybox = proceduralSkyMat;
        if (mainCam != null)
            mainCam.clearFlags = CameraClearFlags.Skybox;
    }

    private void CreateContactShadow()
    {
        Shader s = Shader.Find("Sprites/Default") ?? Shader.Find("Unlit/Color");
        if (s == null) return;

        // Soft radial gradient texture so the shadow fades smoothly at the edges
        const int size = 64;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        float half = (size - 1) * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(half, half)) / half;
                float a = Mathf.Clamp01(1f - d * d) * 0.52f;
                tex.SetPixel(x, y, new Color(0f, 0f, 0f, a));
            }
        }
        tex.Apply();

        contactShadow = GameObject.CreatePrimitive(PrimitiveType.Quad);
        contactShadow.name = "ContactShadow";
        DestroyImmediate(contactShadow.GetComponent<Collider>());
        contactShadow.transform.SetParent(transform, false);
        contactShadow.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        contactShadowMat = new Material(s) { mainTexture = tex, color = Color.white };
        contactShadow.GetComponent<MeshRenderer>().sharedMaterial = contactShadowMat;
    }

    private void UpdateContactShadow()
    {
        if (contactShadow == null || playerTransform == null) return;
        RaycastHit[] hits = Physics.RaycastAll(playerTransform.position + Vector3.up * 0.5f, Vector3.down, 12f);
        float bestY = float.NegativeInfinity;
        foreach (var h in hits)
        {
            if (h.transform.IsChildOf(playerTransform) || h.collider.isTrigger || h.collider.CompareTag("Coin"))
                continue;
            if (h.point.y > playerTransform.position.y + 0.12f)
                continue;
            if (h.point.y > bestY) bestY = h.point.y;
        }
        if (bestY <= float.NegativeInfinity) bestY = 0f;

        float height = Mathf.Max(0f, playerTransform.position.y - bestY);
        contactShadow.transform.position = new Vector3(playerTransform.position.x, bestY + 0.04f, playerTransform.position.z);
        float scale = Mathf.Lerp(1.15f, 0.52f, Mathf.Clamp01(height / 3f));
        contactShadow.transform.localScale = new Vector3(scale, scale * 1.15f, 1f);
        if (contactShadowMat != null)
        {
            Color c = contactShadowMat.color;
            c.a = Mathf.Lerp(1f, 0.28f, Mathf.Clamp01(height / 3f));
            contactShadowMat.color = c;
        }
    }

    private void CreateHorizonSun()
    {
        if (proceduralSkyMat != null) return;
        Shader unlit = Shader.Find("Unlit/Color") ?? Shader.Find("Sprites/Default");
        Shader transp = Shader.Find("Sprites/Default") ?? unlit;

        horizonSun = new GameObject("HorizonSun");
        horizonSun.transform.SetParent(transform, false);

        var disc = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        disc.name = "SunCore";
        disc.transform.SetParent(horizonSun.transform, false);
        disc.transform.localScale = new Vector3(22f, 22f, 2f);
        DestroyImmediate(disc.GetComponent<Collider>());
        sunCoreMat = new Material(unlit) { color = new Color(1f, 0.96f, 0.82f) };
        disc.GetComponent<MeshRenderer>().sharedMaterial = sunCoreMat;

        var halo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        halo.name = "SunHalo";
        halo.transform.SetParent(horizonSun.transform, false);
        halo.transform.localScale = new Vector3(44f, 44f, 1.5f);
        DestroyImmediate(halo.GetComponent<Collider>());
        sunHaloMat = new Material(transp) { color = new Color(1f, 0.88f, 0.62f, 0.28f) };
        halo.GetComponent<MeshRenderer>().sharedMaterial = sunHaloMat;
    }

    private static Material CreateParticleMaterial(Color color)
    {
        Shader s = Shader.Find("Particles/Standard Unlit")
            ?? Shader.Find("Legacy Shaders/Particles/Additive")
            ?? Shader.Find("Sprites/Default");
        if (s == null) return null;
        var mat = new Material(s);
        mat.color = color;
        return mat;
    }

    private void AttachAmbientParticles()
    {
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
            new Color(1f, 0.96f, 0.8f, 0.6f),
            new Color(0.72f, 0.92f, 1f, 0.45f));
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 90;

        var emission = ambientParticles.emission;
        emission.rateOverTime = 26f;

        var shape = ambientParticles.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(14f, 6f, 24f);

        var velocity = ambientParticles.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World;
        velocity.x = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
        velocity.y = new ParticleSystem.MinMaxCurve(0.1f, 0.5f);
        velocity.z = new ParticleSystem.MinMaxCurve(-3.5f, -1.5f);

        var col = ambientParticles.colorOverLifetime;
        col.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.7f, 0.35f), new GradientAlphaKey(0f, 1f) }
        );
        col.color = g;

        var mat = CreateParticleMaterial(new Color(1f, 0.98f, 0.9f, 0.7f));
        if (mat != null) fx.GetComponent<ParticleSystemRenderer>().material = mat;
    }

    private void AttachSpeedLines()
    {
        GameObject fx = new GameObject("SpeedLinesFX");
        fx.transform.SetParent(transform, false);
        speedLines = fx.AddComponent<ParticleSystem>();

        var main = speedLines.main;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.32f, 0.55f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(22f, 34f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.09f);
        main.startColor = new Color(1f, 1f, 1f, 0.42f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 60;

        speedLineEmission = speedLines.emission;
        speedLineEmission.rateOverTime = 0f;

        var shape = speedLines.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(11f, 6.5f, 2f);
        fx.transform.rotation = Quaternion.Euler(0f, 180f, 0f);

        var renderer = fx.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Stretch;
        renderer.lengthScale = 6f;
        var mat = CreateParticleMaterial(new Color(1f, 1f, 1f, 0.45f));
        if (mat != null) renderer.material = mat;
    }

    private void AttachFootDust()
    {
        GameObject fx = new GameObject("FootDustFX");
        fx.transform.SetParent(transform, false);
        footDust = fx.AddComponent<ParticleSystem>();

        var main = footDust.main;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.52f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.8f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.28f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.95f, 0.92f, 0.86f, 0.45f),
            new Color(1f, 0.97f, 0.9f, 0.35f));
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 50;

        footDustEmission = footDust.emission;
        footDustEmission.rateOverTime = 0f;

        var shape = footDust.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.22f;

        var col = footDust.colorOverLifetime;
        col.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0.55f, 0f), new GradientAlphaKey(0f, 1f) }
        );
        col.color = g;

        var mat = CreateParticleMaterial(new Color(1f, 0.97f, 0.9f, 0.45f));
        if (mat != null) fx.GetComponent<ParticleSystemRenderer>().material = mat;
    }
}
