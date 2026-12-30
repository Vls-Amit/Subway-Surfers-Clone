using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Spawns a translucent glowing Ghost/Phase orb power-up along the track.
/// While active, the player turns semi-transparent and phases straight through
/// any obstacle or train (while still staying safely on top of train roofs).
/// </summary>
public class GhostSpawner : MonoBehaviour
{
    [Header("Spawn Settings")]
    [SerializeField] private float firstSpawnDistance = 145f;
    [SerializeField] private float minSpawnIntervalDist = 210f;
    [SerializeField] private float maxSpawnIntervalDist = 310f;
    [SerializeField] private float pickupHeight = 1.3f;
    [SerializeField] private float ghostDuration = 8f;

    private static readonly float[] Lanes = { -2f, 0f, 2f };

    private Transform playerTransform;
    private CharacterController playerCC;
    private GameManager gameManager;
    private float nextSpawnZ;
    private float lastPlayerZ;
    private GameObject activePickup;
    private GameObject auraRing;

    private Material orbCoreMat;
    private Material orbRingMat;
    private Material ghostBodyMat;

    private bool wasGhostActive;
    private readonly List<Collider> ignoredColliders = new List<Collider>();
    private readonly Dictionary<Renderer, Material[]> savedMaterials = new Dictionary<Renderer, Material[]>();
    private Renderer[] playerRenderers;

    private void Start()
    {
        GameObject playerObj = GameObject.Find("Player");
        if (playerObj != null)
        {
            playerTransform = playerObj.transform;
            playerCC = playerObj.GetComponent<CharacterController>();
            playerRenderers = playerObj.GetComponentsInChildren<Renderer>(true);
        }
        gameManager = GetComponent<GameManager>();

        CreateMaterials();
        if (playerTransform != null)
        {
            lastPlayerZ = playerTransform.position.z;
            nextSpawnZ = playerTransform.position.z + firstSpawnDistance;
            CreatePlayerAura();
        }
    }

    private void Update()
    {
        if (playerTransform == null || gameManager == null) return;

        bool ghostActive = gameManager.IsGhostActive && !gameManager.GameOver;
        if (ghostActive != wasGhostActive)
        {
            if (ghostActive)
                EnterGhostVisuals();
            else
                ExitGhostState();
            wasGhostActive = ghostActive;
        }

        if (ghostActive)
        {
            UpdateGhostPassThrough();
            UpdateGhostPulse();
        }

        UpdatePlayerAura(ghostActive);

        if (gameManager.GameOver) return;

        float playerZ = playerTransform.position.z;
        if (playerZ < lastPlayerZ - 100f)
        {
            if (activePickup != null) Destroy(activePickup);
            nextSpawnZ = playerZ + firstSpawnDistance;
        }
        lastPlayerZ = playerZ;

        if (!gameManager.Go) return;

        if (activePickup != null && activePickup.transform.position.z < playerZ - 15f)
        {
            Destroy(activePickup);
            activePickup = null;
        }

        if (activePickup == null && nextSpawnZ < playerZ + 85f)
        {
            float laneX = Lanes[Random.Range(0, Lanes.Length)];
            float y = pickupHeight;
            if (Physics.Raycast(new Vector3(laneX, 6f, nextSpawnZ), Vector3.down, out RaycastHit hit, 6.5f))
            {
                if (hit.collider.CompareTag("Train") || hit.collider.CompareTag("MovingTrain") || hit.collider.CompareTag("Ramp"))
                    y = hit.point.y + pickupHeight;
            }
            activePickup = SpawnGhostOrb(new Vector3(laneX, y, nextSpawnZ));
            nextSpawnZ += Random.Range(minSpawnIntervalDist, maxSpawnIntervalDist);
        }
    }

    private void CreateMaterials()
    {
        Shader std = Shader.Find("Standard") ?? Shader.Find("Unlit/Color");

        orbCoreMat = MakeTransparentMat(std, new Color(0.68f, 0.38f, 1.0f, 0.72f), new Color(0.58f, 0.28f, 1.0f) * 1.1f, false);
        orbRingMat = MakeTransparentMat(std, new Color(0.28f, 0.92f, 1.0f, 0.85f), new Color(0.2f, 0.88f, 1.0f) * 1.2f, false);
        // ZWrite=1 prevents SkinnedMeshRenderer body parts from self-sorting/flickering in WebGL
        ghostBodyMat = MakeTransparentMat(std, new Color(0.52f, 0.82f, 1.0f, 0.46f), new Color(0.42f, 0.45f, 1.0f) * 0.75f, true);
    }

    private static Material MakeTransparentMat(Shader shader, Color albedo, Color emission, bool zWrite)
    {
        Material mat = new Material(shader);
        mat.color = albedo;

        // Configure Standard shader for clean alpha transparency
        if (mat.HasProperty("_Mode")) mat.SetFloat("_Mode", 3f);
        mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        mat.SetInt("_ZWrite", zWrite ? 1 : 0);
        mat.DisableKeyword("_ALPHATEST_ON");
        mat.EnableKeyword("_ALPHABLEND_ON");
        mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;

        if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0.85f);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.85f);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.2f);
        if (mat.HasProperty("_EmissionColor"))
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emission);
        }
        return mat;
    }

    private GameObject SpawnGhostOrb(Vector3 pos)
    {
        GameObject root = new GameObject("GhostPickup");
        root.transform.position = pos;

        // Translucent glowing core sphere
        var core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        core.name = "GhostCore";
        core.transform.SetParent(root.transform, false);
        core.transform.localScale = new Vector3(0.58f, 0.58f, 0.58f);
        DestroyImmediate(core.GetComponent<Collider>());
        core.GetComponent<MeshRenderer>().sharedMaterial = orbCoreMat;

        // Orbiting inner cyan ring
        var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        ring.name = "GhostRing";
        ring.transform.SetParent(root.transform, false);
        ring.transform.localScale = new Vector3(0.95f, 0.03f, 0.95f);
        ring.transform.localRotation = Quaternion.Euler(22f, 0f, 18f);
        DestroyImmediate(ring.GetComponent<Collider>());
        ring.GetComponent<MeshRenderer>().sharedMaterial = orbRingMat;

        // Second angled halo ring for a crisp "phase shield" look
        var ring2 = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        ring2.name = "GhostRing2";
        ring2.transform.SetParent(root.transform, false);
        ring2.transform.localScale = new Vector3(0.86f, 0.025f, 0.86f);
        ring2.transform.localRotation = Quaternion.Euler(-28f, 0f, -24f);
        DestroyImmediate(ring2.GetComponent<Collider>());
        ring2.GetComponent<MeshRenderer>().sharedMaterial = orbCoreMat;

        var trigger = root.AddComponent<SphereCollider>();
        trigger.isTrigger = true;
        trigger.radius = 0.95f;

        var pickup = root.AddComponent<GhostPickup>();
        pickup.Init(gameManager, ghostDuration);

        return root;
    }

    private void CreatePlayerAura()
    {
        auraRing = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        auraRing.name = "GhostAuraRing";
        DestroyImmediate(auraRing.GetComponent<Collider>());
        auraRing.transform.SetParent(playerTransform, false);
        auraRing.transform.localPosition = new Vector3(0f, 0.16f, 0f);
        auraRing.transform.localScale = new Vector3(1.55f, 0.02f, 1.55f);
        auraRing.GetComponent<MeshRenderer>().sharedMaterial = orbRingMat;
        auraRing.SetActive(false);
    }

    private void UpdatePlayerAura(bool active)
    {
        if (auraRing == null) return;
        if (auraRing.activeSelf != active)
            auraRing.SetActive(active);

        if (active)
        {
            float pulse = 1.38f + Mathf.Sin(Time.time * 12f) * 0.2f;
            auraRing.transform.localScale = new Vector3(pulse, 0.028f, pulse);
        }
    }

    private void EnterGhostVisuals()
    {
        savedMaterials.Clear();
        if (playerRenderers == null) return;
        foreach (var r in playerRenderers)
        {
            if (r == null || r is ParticleSystemRenderer) continue;
            if (r.gameObject.name == "MagnetAuraRing" || r.gameObject.name == "GhostAuraRing") continue;
            savedMaterials[r] = r.sharedMaterials;
            var ghostMats = new Material[r.sharedMaterials.Length];
            for (int i = 0; i < ghostMats.Length; i++)
                ghostMats[i] = ghostBodyMat;
            r.sharedMaterials = ghostMats;
        }
    }

    private void UpdateGhostPulse()
    {
        if (ghostBodyMat == null) return;
        float rem = gameManager.GhostTimeRemaining;
        // Steady translucent glow — smoothly fades back solid in the final 0.7s (no harsh flicker)
        float alpha = rem < 0.7f ? Mathf.Lerp(0.9f, 0.46f, rem / 0.7f) : 0.46f;

        Color c = ghostBodyMat.color;
        c.a = alpha;
        ghostBodyMat.color = c;
    }

    private void UpdateGhostPassThrough()
    {
        if (playerCC == null) return;
        Vector3 scanCenter = playerTransform.position + Vector3.forward * 2.5f + Vector3.up * 0.8f;
        Collider[] cols = Physics.OverlapSphere(scanCenter, 6.5f);

        foreach (var col in cols)
        {
            if (col == null || col.isTrigger) continue;
            if (col.transform.IsChildOf(playerTransform)) continue;

            bool isObstacleOrTrain = col.CompareTag("Obstacle") || col.CompareTag("Train") || col.CompareTag("MovingTrain");
            if (!isObstacleOrTrain) continue;

            // Keep train roofs solid when player is already running on top of them
            bool isTrain = col.CompareTag("Train") || col.CompareTag("MovingTrain");
            if (isTrain && playerTransform.position.y >= col.bounds.max.y - 0.35f)
                continue;

            if (!ignoredColliders.Contains(col))
            {
                Physics.IgnoreCollision(playerCC, col, true);
                ignoredColliders.Add(col);
            }
        }
    }

    private void ExitGhostState()
    {
        // Restore original character materials
        foreach (var kv in savedMaterials)
        {
            if (kv.Key != null)
                kv.Key.sharedMaterials = kv.Value;
        }
        savedMaterials.Clear();

        // Restore all ignored obstacle/train colliders cleanly
        if (playerCC != null)
        {
            foreach (var col in ignoredColliders)
            {
                if (col != null)
                    Physics.IgnoreCollision(playerCC, col, false);
            }
        }
        ignoredColliders.Clear();
        SkinSelector.ReapplyIfNotGhost(false);
    }

    private void OnDestroy()
    {
        ExitGhostState();
    }
}

public class GhostPickup : MonoBehaviour
{
    private GameManager gameManager;
    private float duration = 8f;
    private float baseY;
    private bool collected;

    public void Init(GameManager gm, float buffDuration)
    {
        gameManager = gm;
        duration = buffDuration;
        baseY = transform.position.y;
    }

    private void Update()
    {
        if (collected) return;
        transform.Rotate(24f * Time.deltaTime, 150f * Time.deltaTime, 0f, Space.World);
        Vector3 p = transform.position;
        p.y = baseY + Mathf.Sin(Time.time * 4f) * 0.2f;
        transform.position = p;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (collected || !other.CompareTag("Player")) return;
        collected = true;
        if (gameManager != null)
            gameManager.ActivateGhost(duration);
        SoundManager.PlayPowerup();
        VisualFX.SpawnPowerupWave(other.transform.position + Vector3.up * 0.4f, new Color(0.72f, 0.40f, 1f));
        CameraFollow.Shake(0.14f, 0.14f);
        StartCoroutine(CollectPop());
    }

    private IEnumerator CollectPop()
    {
        Collider col = GetComponent<Collider>();
        if (col != null) col.enabled = false;
        Vector3 startScale = transform.localScale;
        float t = 0f;
        while (t < 0.22f)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / 0.22f);
            transform.localScale = startScale * Mathf.Lerp(1f, 1.8f, k) * (1f - k);
            transform.position += Vector3.up * (2.6f * Time.deltaTime);
            yield return null;
        }
        Destroy(gameObject);
    }
}
