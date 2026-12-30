using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Procedural hard-surface cyber-gantry arches with glossy clear-coat armor,
/// beveled side rails, HDR neon cyan/magenta trim (pops through Bloom), and
/// diagonal atmospheric God Rays streaming across the track.
/// </summary>
public class CyberWorldFX : MonoBehaviour
{
    private const float GantrySpacing = 38f;
    private const int GantryCount = 5;
    private const int RayCount = 5;

    private Transform playerTransform;
    private Material armorCoatMat;
    private Material chromeCoatMat;
    private Material neonCyanMat;
    private Material neonMagentaMat;
    private Material neonAmberMat;
    private Material godRayMat;

    private readonly List<Transform> gantries = new List<Transform>();
    private readonly List<Transform> sideRails = new List<Transform>();
    private readonly List<Transform> godRays = new List<Transform>();

    private void Start()
    {
        GameObject playerObj = GameObject.Find("Player");
        if (playerObj != null) playerTransform = playerObj.transform;

        CreateMaterials();
        BuildGantries();
        BuildHardSurfaceRails();
        BuildGodRays();
    }

    private void LateUpdate()
    {
        if (playerTransform == null) return;
        float pz = playerTransform.position.z;

        // Recycle cyber gantries endlessly ahead of the runner
        float gantrySpan = GantrySpacing * GantryCount;
        for (int i = 0; i < gantries.Count; i++)
        {
            Transform g = gantries[i];
            if (g == null) continue;
            Vector3 p = g.position;
            if (p.z < pz - 16f) p.z += gantrySpan;
            else if (p.z > pz + gantrySpan + 12f) p.z -= gantrySpan;
            g.position = p;
        }

        // Keep beveled metallic guard rails gliding smoothly alongside the runner
        for (int i = 0; i < sideRails.Count; i++)
        {
            Transform r = sideRails[i];
            if (r == null) continue;
            Vector3 p = r.position;
            p.z = pz + 52f;
            r.position = p;
        }

        // Recycle & gently tint diagonal god rays to match sky/sun warmth
        float raySpan = 120f;
        if (godRayMat != null)
        {
            Color rayCol = Color.Lerp(new Color(1f, 0.94f, 0.78f), RenderSettings.fogColor, 0.35f);
            rayCol.a = 0.14f;
            godRayMat.SetColor("_Color", rayCol);
        }
        for (int i = 0; i < godRays.Count; i++)
        {
            Transform r = godRays[i];
            if (r == null) continue;
            Vector3 p = r.position;
            if (p.z < pz - 12f) p.z += raySpan;
            else if (p.z > pz + raySpan + 10f) p.z -= raySpan;
            r.position = p;
        }
    }

    private void CreateMaterials()
    {
        var refs = Resources.Load<PostProcessRefs>("PostProcessRefs");
        Shader coatShader = (refs != null && refs.clearCoatShader != null)
            ? refs.clearCoatShader
            : (Shader.Find("Custom/HardSurfaceClearCoat") ?? Shader.Find("Standard"));
        Shader rayShader = (refs != null && refs.godRayShader != null)
            ? refs.godRayShader
            : (Shader.Find("Custom/GodRay") ?? Shader.Find("Sprites/Default"));
        Shader unlit = Shader.Find("Unlit/Color") ?? Shader.Find("Sprites/Default");

        // Dark titanium clear-coat armor (sharp lacquer highlight + cyan Fresnel rim)
        armorCoatMat = new Material(coatShader);
        SetCoat(armorCoatMat, new Color(0.11f, 0.14f, 0.21f), 0.85f, 0.72f, 1.35f, 140f, new Color(0.18f, 0.92f, 1f), Color.black);

        // Sleek brushed chrome trim with automotive clear-coat sheen
        chromeCoatMat = new Material(coatShader);
        SetCoat(chromeCoatMat, new Color(0.58f, 0.66f, 0.78f), 0.95f, 0.88f, 1.6f, 180f, new Color(1f, 0.9f, 0.7f), Color.black);

        // HDR neon colors (> 1.0 brightness drives real Post-Processing Bloom!)
        neonCyanMat = new Material(unlit) { color = new Color(0.15f, 1.85f, 2.2f) };
        neonMagentaMat = new Material(unlit) { color = new Color(2.1f, 0.25f, 1.65f) };
        neonAmberMat = new Material(unlit) { color = new Color(2.2f, 1.25f, 0.2f) };

        godRayMat = new Material(rayShader);
        godRayMat.SetColor("_Color", new Color(1f, 0.92f, 0.74f, 0.14f));
        godRayMat.SetFloat("_Speed", 0.65f);
    }

    private static void SetCoat(Material m, Color col, float met, float smooth, float coat, float power, Color rim, Color em)
    {
        if (m.HasProperty("_Color")) m.SetColor("_Color", col);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", met);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
        if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smooth);
        if (m.HasProperty("_CoatStrength")) m.SetFloat("_CoatStrength", coat);
        if (m.HasProperty("_CoatPower")) m.SetFloat("_CoatPower", power);
        if (m.HasProperty("_RimColor")) m.SetColor("_RimColor", rim);
        if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", em);
    }

    private void BuildGantries()
    {
        float startZ = playerTransform != null ? playerTransform.position.z : 0f;
        for (int i = 0; i < GantryCount; i++)
        {
            float z = startZ + 26f + i * GantrySpacing;
            Material accent = (i % 3 == 0) ? neonCyanMat : (i % 3 == 1 ? neonMagentaMat : neonAmberMat);
            gantries.Add(CreateCyberGantry(new Vector3(0f, 0f, z), accent));
        }
    }

    private Transform CreateCyberGantry(Vector3 pos, Material neonMat)
    {
        GameObject root = new GameObject("HardSurfaceGantry");
        root.transform.SetParent(transform, false);
        root.transform.position = pos;

        // Hard-surface chamfered twin pillars
        MakePart(root.transform, "PillarL", new Vector3(-4.5f, 3.6f, 0f), new Vector3(0.55f, 7.2f, 0.8f), Vector3.zero, armorCoatMat);
        MakePart(root.transform, "PillarR", new Vector3(4.5f, 3.6f, 0f), new Vector3(0.55f, 7.2f, 0.8f), Vector3.zero, armorCoatMat);

        // Beveled base armor plates
        MakePart(root.transform, "BaseL", new Vector3(-4.5f, 0.45f, 0f), new Vector3(0.9f, 0.9f, 1.25f), Vector3.zero, chromeCoatMat);
        MakePart(root.transform, "BaseR", new Vector3(4.5f, 0.45f, 0f), new Vector3(0.9f, 0.9f, 1.25f), Vector3.zero, chromeCoatMat);

        // Angled hard-surface gusset brackets supporting the overhead truss
        MakePart(root.transform, "BracketL", new Vector3(-3.7f, 6.2f, 0f), new Vector3(0.32f, 1.9f, 0.6f), new Vector3(0f, 0f, -45f), chromeCoatMat);
        MakePart(root.transform, "BracketR", new Vector3(3.7f, 6.2f, 0f), new Vector3(0.32f, 1.9f, 0.6f), new Vector3(0f, 0f, 45f), chromeCoatMat);

        // Overhead armored bridge truss
        MakePart(root.transform, "BeamTop", new Vector3(0f, 7.1f, 0f), new Vector3(9.8f, 0.55f, 0.95f), Vector3.zero, armorCoatMat);
        MakePart(root.transform, "BeamTrim", new Vector3(0f, 7.42f, 0f), new Vector3(9.2f, 0.14f, 0.7f), Vector3.zero, chromeCoatMat);

        // HDR Neon strips (glow dramatically with Bloom!)
        MakePart(root.transform, "NeonL", new Vector3(-4.18f, 3.6f, -0.35f), new Vector3(0.08f, 6.1f, 0.08f), Vector3.zero, neonMat);
        MakePart(root.transform, "NeonR", new Vector3(4.18f, 3.6f, -0.35f), new Vector3(0.08f, 6.1f, 0.08f), Vector3.zero, neonMat);
        MakePart(root.transform, "NeonTop", new Vector3(0f, 6.78f, -0.38f), new Vector3(8.5f, 0.09f, 0.09f), Vector3.zero, neonMat);

        return root.transform;
    }

    private void BuildHardSurfaceRails()
    {
        float startZ = playerTransform != null ? playerTransform.position.z + 52f : 52f;
        // Glossy clear-coat metallic side rails + glowing inner neon edge lines
        sideRails.Add(MakePart(transform, "SideRailL", new Vector3(-3.65f, 0.22f, startZ), new Vector3(0.22f, 0.44f, 130f), Vector3.zero, chromeCoatMat));
        sideRails.Add(MakePart(transform, "SideRailR", new Vector3(3.65f, 0.22f, startZ), new Vector3(0.22f, 0.44f, 130f), Vector3.zero, chromeCoatMat));
        sideRails.Add(MakePart(transform, "RailNeonL", new Vector3(-3.52f, 0.46f, startZ), new Vector3(0.06f, 0.06f, 130f), Vector3.zero, neonCyanMat));
        sideRails.Add(MakePart(transform, "RailNeonR", new Vector3(3.52f, 0.46f, startZ), new Vector3(0.06f, 0.06f, 130f), Vector3.zero, neonMagentaMat));
    }

    private void BuildGodRays()
    {
        float startZ = playerTransform != null ? playerTransform.position.z : 0f;
        for (int i = 0; i < RayCount; i++)
        {
            var ray = GameObject.CreatePrimitive(PrimitiveType.Quad);
            ray.name = $"GodRay_{i}";
            DestroyImmediate(ray.GetComponent<Collider>());
            ray.transform.SetParent(transform, false);
            float x = -3f + (i % 3) * 3f;
            float z = startZ + 18f + i * 24f;
            ray.transform.position = new Vector3(x, 7.2f, z);
            ray.transform.rotation = Quaternion.Euler(0f, 18f, -28f);
            ray.transform.localScale = new Vector3(6.5f, 19f, 1f);
            var mr = ray.GetComponent<MeshRenderer>();
            mr.sharedMaterial = godRayMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            godRays.Add(ray.transform);
        }
    }

    private static Transform MakePart(Transform parent, string name, Vector3 localPos, Vector3 localScale, Vector3 localEuler, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = localScale;
        go.transform.localEulerAngles = localEuler;
        var mr = go.GetComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go.transform;
    }
}
