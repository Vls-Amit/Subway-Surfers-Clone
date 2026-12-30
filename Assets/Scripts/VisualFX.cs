using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Tier 1 WebGL-safe visual polish:
/// - Coin collect golden sparkle bursts
/// - Landing / roll dust shockwave puffs
/// - Power-up expanding glow wave rings (cyan for Magnet, violet for Ghost)
/// - Glowing side guide rails on every Train_ramp so climbable ramps pop
/// - Bright headlights + red warning strip on every MovingTrain
/// - Stylized drifting sky clouds synced ahead of the runner
/// - Track-side glowing light poles scrolling continuously along both edges
/// </summary>
public class VisualFX : MonoBehaviour
{
    private static VisualFX instance;

    private Transform playerTransform;
    private GameManager gameManager;
    private Material particleMat;
    private Material rampGlowMat;
    private Material headlightMat;
    private Material tailWarnMat;
    private Material poleMat;
    private Material lampGlowMat;
    private Material cloudMat;

    private readonly List<Transform> cloudGroups = new List<Transform>();
    private readonly List<Transform> lightPoles = new List<Transform>();
    private const float PoleSpacing = 22f;
    private const int PolePairCount = 8;

    private void Awake()
    {
        instance = this;
    }

    private void Start()
    {
        GameObject playerObj = GameObject.Find("Player");
        if (playerObj != null) playerTransform = playerObj.transform;
        gameManager = GetComponent<GameManager>();

        CreateMaterials();
        EnhanceTrainRamps();
        EnhanceMovingTrains();
        CreateClouds();
        CreateTrackLightPoles();
    }

    private void LateUpdate()
    {
        if (playerTransform == null) return;
        float pz = playerTransform.position.z;

        // Drift clouds smoothly ahead of runner and gently tint toward current fog/sky
        if (cloudMat != null)
        {
            Color tint = Color.Lerp(Color.white, RenderSettings.fogColor, 0.35f);
            tint.a = 0.85f;
            cloudMat.color = tint;
        }
        for (int i = 0; i < cloudGroups.Count; i++)
        {
            Transform c = cloudGroups[i];
            if (c == null) continue;
            Vector3 p = c.position;
            p.x += Mathf.Sin(Time.time * 0.12f + i * 1.7f) * Time.deltaTime * 0.6f;
            if (p.z < pz - 15f)
                p.z = pz + Random.Range(115f, 165f);
            c.position = p;
        }

        // Recycle scrolling track-side light poles smoothly along both sides
        float totalSpan = PoleSpacing * PolePairCount;
        for (int i = 0; i < lightPoles.Count; i++)
        {
            Transform pole = lightPoles[i];
            if (pole == null) continue;
            Vector3 p = pole.position;
            if (p.z < pz - 18f)
                p.z += totalSpan;
            else if (p.z > pz + totalSpan + 10f)
                p.z -= totalSpan;
            pole.position = p;
        }

        // Gently brighten lamp glow when twilight/fog darkens
        if (lampGlowMat != null && lampGlowMat.HasProperty("_EmissionColor"))
        {
            float darkness = 1f - Mathf.Clamp01((RenderSettings.fogColor.r + RenderSettings.fogColor.g + RenderSettings.fogColor.b) / 2.4f);
            float intensity = Mathf.Lerp(0.55f, 1.8f, darkness);
            lampGlowMat.SetColor("_EmissionColor", new Color(1f, 0.88f, 0.55f) * intensity);
        }
    }

    private void CreateMaterials()
    {
        Shader unlit = Shader.Find("Unlit/Color") ?? Shader.Find("Sprites/Default");
        Shader std = Shader.Find("Standard") ?? unlit;
        Shader pShader = Shader.Find("Particles/Standard Unlit")
            ?? Shader.Find("Legacy Shaders/Particles/Additive")
            ?? Shader.Find("Sprites/Default");

        particleMat = new Material(pShader) { color = Color.white };

        rampGlowMat = MakeEmissive(std, new Color(0.18f, 0.92f, 1f), new Color(0.12f, 0.88f, 1f) * 1.15f);
        headlightMat = new Material(unlit) { color = new Color(1f, 0.96f, 0.78f) };
        tailWarnMat = MakeEmissive(std, new Color(1f, 0.22f, 0.18f), new Color(1f, 0.15f, 0.12f) * 1.5f);
        poleMat = MakeEmissive(std, new Color(0.22f, 0.25f, 0.34f), Color.black);
        lampGlowMat = MakeEmissive(std, new Color(1f, 0.92f, 0.65f), new Color(1f, 0.86f, 0.5f) * 0.9f);
        cloudMat = new Material(unlit) { color = new Color(1f, 0.98f, 0.96f) };
    }

    private static Material MakeEmissive(Shader s, Color col, Color emission)
    {
        var m = new Material(s) { color = col };
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.35f);
        if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.7f);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.7f);
        if (m.HasProperty("_EmissionColor") && emission.maxColorComponent > 0.01f)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emission);
        }
        return m;
    }

    private void EnhanceTrainRamps()
    {
        GameObject[] ramps = GameObject.FindGameObjectsWithTag("Ramp");
        foreach (var r in ramps)
        {
            if (r == null || r.name != "Collision") continue;
            Transform parent = r.transform.parent;
            if (parent == null || parent.Find("RampGlowLeft") != null) continue;

            // Add sleek glowing side rails along the ramp slope so climbable ramps pop immediately
            AddRampRail(parent, r.transform, "RampGlowLeft", -0.82f);
            AddRampRail(parent, r.transform, "RampGlowRight", 0.82f);
        }
    }

    private void AddRampRail(Transform rampRoot, Transform colPlane, string name, float xOffset)
    {
        var rail = GameObject.CreatePrimitive(PrimitiveType.Cube);
        rail.name = name;
        DestroyImmediate(rail.GetComponent<Collider>());
        rail.transform.SetParent(rampRoot, false);
        rail.transform.localPosition = colPlane.localPosition + new Vector3(xOffset, 0.08f, 0f);
        rail.transform.localRotation = colPlane.localRotation;
        rail.transform.localScale = new Vector3(0.08f, 0.08f, 8.6f);
        rail.GetComponent<MeshRenderer>().sharedMaterial = rampGlowMat;
    }

    private void EnhanceMovingTrains()
    {
        TrainController[] movers = FindObjectsByType<TrainController>(FindObjectsSortMode.None);
        foreach (var tc in movers)
        {
            if (tc == null || tc.transform.Find("HeadlightL") != null) continue;
            Collider col = tc.GetComponent<Collider>();
            float frontZ = col != null ? -col.bounds.extents.z - 0.05f : -2.9f;

            // Bright twin headlights facing the player
            AddTrainLamp(tc.transform, "HeadlightL", new Vector3(-0.52f, 1.05f, frontZ), new Vector3(0.28f, 0.22f, 0.1f), headlightMat);
            AddTrainLamp(tc.transform, "HeadlightR", new Vector3(0.52f, 1.05f, frontZ), new Vector3(0.28f, 0.22f, 0.1f), headlightMat);

            // Red warning stripe across the nose
            AddTrainLamp(tc.transform, "WarnStripe", new Vector3(0f, 0.62f, frontZ), new Vector3(1.5f, 0.1f, 0.08f), tailWarnMat);
        }
    }

    private static void AddTrainLamp(Transform parent, string name, Vector3 localPos, Vector3 localScale, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = localScale;
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
    }

    private void CreateClouds()
    {
        float startZ = playerTransform != null ? playerTransform.position.z : 0f;
        for (int i = 0; i < 8; i++)
        {
            GameObject cluster = new GameObject($"SkyCloud_{i}");
            cluster.transform.SetParent(transform, false);
            float side = (i % 2 == 0 ? -1f : 1f) * Random.Range(14f, 44f);
            float y = Random.Range(18f, 30f);
            float z = startZ + 30f + i * 18f;
            cluster.transform.position = new Vector3(side, y, z);

            int puffs = Random.Range(3, 5);
            for (int p = 0; p < puffs; p++)
            {
                var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                DestroyImmediate(sphere.GetComponent<Collider>());
                sphere.transform.SetParent(cluster.transform, false);
                sphere.transform.localPosition = new Vector3((p - puffs * 0.5f) * 3.2f, Random.Range(-0.6f, 1.0f), Random.Range(-1f, 1f));
                float sx = Random.Range(4.8f, 8.2f);
                sphere.transform.localScale = new Vector3(sx, sx * 0.42f, sx * 0.55f);
                sphere.GetComponent<MeshRenderer>().sharedMaterial = cloudMat;
            }
            cloudGroups.Add(cluster.transform);
        }
    }

    private void CreateTrackLightPoles()
    {
        float startZ = playerTransform != null ? playerTransform.position.z : 0f;
        for (int i = 0; i < PolePairCount; i++)
        {
            float z = startZ + 8f + i * PoleSpacing;
            lightPoles.Add(BuildPole(new Vector3(-4.1f, 0f, z), 1f));
            lightPoles.Add(BuildPole(new Vector3(4.1f, 0f, z), -1f));
        }
    }

    private Transform BuildPole(Vector3 pos, float inwardSign)
    {
        GameObject root = new GameObject("TrackLightPole");
        root.transform.SetParent(transform, false);
        root.transform.position = pos;

        var post = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        DestroyImmediate(post.GetComponent<Collider>());
        post.transform.SetParent(root.transform, false);
        post.transform.localPosition = new Vector3(0f, 2.75f, 0f);
        post.transform.localScale = new Vector3(0.14f, 2.75f, 0.14f);
        post.GetComponent<MeshRenderer>().sharedMaterial = poleMat;

        var arm = GameObject.CreatePrimitive(PrimitiveType.Cube);
        DestroyImmediate(arm.GetComponent<Collider>());
        arm.transform.SetParent(root.transform, false);
        arm.transform.localPosition = new Vector3(inwardSign * 0.45f, 5.45f, 0f);
        arm.transform.localScale = new Vector3(0.95f, 0.1f, 0.12f);
        arm.GetComponent<MeshRenderer>().sharedMaterial = poleMat;

        var bulb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        DestroyImmediate(bulb.GetComponent<Collider>());
        bulb.transform.SetParent(root.transform, false);
        bulb.transform.localPosition = new Vector3(inwardSign * 0.85f, 5.32f, 0f);
        bulb.transform.localScale = new Vector3(0.32f, 0.18f, 0.32f);
        bulb.GetComponent<MeshRenderer>().sharedMaterial = lampGlowMat;

        return root.transform;
    }

    // --- One-shot juice helpers ---

    public static void SpawnCoinBurst(Vector3 pos)
    {
        if (instance == null || instance.particleMat == null) return;
        instance.SpawnBurst(pos, new Color(1f, 0.88f, 0.25f), 10, 0.12f, 4.2f, 0.32f);
    }

    public static void SpawnLandingPuff(Vector3 pos, bool big = false)
    {
        if (instance == null || instance.particleMat == null) return;
        instance.SpawnBurst(pos + Vector3.up * 0.08f, new Color(0.96f, 0.94f, 0.88f, 0.7f),
            big ? 14 : 8, big ? 0.2f : 0.14f, big ? 3.8f : 2.6f, 0.35f);
    }

    public static void SpawnPowerupWave(Vector3 pos, Color color)
    {
        if (instance == null) return;
        instance.StartCoroutine(instance.ExpandRingRoutine(pos, color));
        if (instance.particleMat != null)
            instance.SpawnBurst(pos, color, 18, 0.15f, 6.2f, 0.45f);
    }

    private void SpawnBurst(Vector3 pos, Color color, int count, float size, float speed, float life)
    {
        GameObject go = new GameObject("FXBurst");
        go.transform.position = pos;
        var ps = go.AddComponent<ParticleSystem>();

        var main = ps.main;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.65f, life);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.45f, speed);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size);
        main.startColor = color;
        main.gravityModifier = 0.25f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = count;

        var em = ps.emission;
        em.rateOverTime = 0f;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, count) });

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.18f;

        var col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(color, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        col.color = g;

        go.GetComponent<ParticleSystemRenderer>().material = particleMat;
        ps.Play();
        Destroy(go, life + 0.25f);
    }

    private IEnumerator ExpandRingRoutine(Vector3 pos, Color color)
    {
        var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        DestroyImmediate(ring.GetComponent<Collider>());
        ring.transform.position = pos;
        ring.transform.localScale = new Vector3(0.4f, 0.04f, 0.4f);

        Shader s = Shader.Find("Sprites/Default") ?? Shader.Find("Unlit/Color");
        var mat = new Material(s) { color = new Color(color.r, color.g, color.b, 0.85f) };
        ring.GetComponent<MeshRenderer>().sharedMaterial = mat;

        float t = 0f;
        const float dur = 0.36f;
        while (t < dur)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / dur);
            float r = Mathf.Lerp(0.4f, 4.8f, 1f - (1f - k) * (1f - k));
            ring.transform.localScale = new Vector3(r, 0.04f, r);
            Color c = mat.color;
            c.a = Mathf.Lerp(0.85f, 0f, k);
            mat.color = c;
            yield return null;
        }
        Destroy(ring);
        Destroy(mat);
    }
}
