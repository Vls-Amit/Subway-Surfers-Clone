using System.Collections;
using UnityEngine;

/// <summary>
/// Periodically spawns a U-shaped Coin Magnet pickup along the track.
/// When collected, activates GameManager's magnet buff and adds a visual aura ring.
/// </summary>
public class MagnetSpawner : MonoBehaviour
{
    [Header("Spawn Settings")]
    [SerializeField] private float firstSpawnDistance = 95f;
    [SerializeField] private float minSpawnIntervalDist = 175f;
    [SerializeField] private float maxSpawnIntervalDist = 270f;
    [SerializeField] private float pickupHeight = 1.25f;
    [SerializeField] private float magnetDuration = 10f;

    private static readonly float[] Lanes = { -2f, 0f, 2f };

    private Transform playerTransform;
    private GameManager gameManager;
    private float nextSpawnZ;
    private float lastPlayerZ;
    private GameObject activePickup;
    private GameObject auraRing;

    private Material redMat;
    private Material silverMat;
    private Material glowMat;

    private void Start()
    {
        GameObject playerObj = GameObject.Find("Player");
        if (playerObj != null)
            playerTransform = playerObj.transform;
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

        UpdatePlayerAura();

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
            activePickup = SpawnMagnet(new Vector3(laneX, pickupHeight, nextSpawnZ));
            nextSpawnZ = nextSpawnZ + Random.Range(minSpawnIntervalDist, maxSpawnIntervalDist);
        }
    }

    private void CreateMaterials()
    {
        Shader shader = Shader.Find("Standard") ?? Shader.Find("Unlit/Color");

        redMat = new Material(shader) { color = new Color(0.95f, 0.16f, 0.22f) };
        ApplyEmission(redMat, new Color(1f, 0.12f, 0.18f) * 0.55f, 0.7f, 0.4f);

        silverMat = new Material(shader) { color = new Color(0.88f, 0.92f, 0.98f) };
        ApplyEmission(silverMat, new Color(0.6f, 0.85f, 1f) * 0.35f, 0.85f, 0.85f);

        glowMat = new Material(shader) { color = new Color(0.15f, 0.9f, 1f) };
        ApplyEmission(glowMat, new Color(0.1f, 0.85f, 1f) * 0.9f, 0.8f, 0.2f);
    }

    private static void ApplyEmission(Material mat, Color emission, float smoothness, float metallic)
    {
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
        if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smoothness);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
        if (mat.HasProperty("_EmissionColor"))
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emission);
        }
    }

    private GameObject SpawnMagnet(Vector3 pos)
    {
        GameObject root = new GameObject("MagnetPickup");
        root.transform.position = pos;

        // Build a crisp U-shaped magnet out of 3 primitives
        var leftArm = MakePart("LeftArm", PrimitiveType.Cube, root.transform,
            new Vector3(-0.24f, 0.12f, 0f), new Vector3(0.16f, 0.48f, 0.16f), redMat);
        var rightArm = MakePart("RightArm", PrimitiveType.Cube, root.transform,
            new Vector3(0.24f, 0.12f, 0f), new Vector3(0.16f, 0.48f, 0.16f), redMat);
        MakePart("Base", PrimitiveType.Cube, root.transform,
            new Vector3(0f, -0.18f, 0f), new Vector3(0.64f, 0.18f, 0.16f), redMat);

        // Metallic silver pole tips
        MakePart("LeftTip", PrimitiveType.Cube, root.transform,
            new Vector3(-0.24f, 0.39f, 0f), new Vector3(0.165f, 0.12f, 0.165f), silverMat);
        MakePart("RightTip", PrimitiveType.Cube, root.transform,
            new Vector3(0.24f, 0.39f, 0f), new Vector3(0.165f, 0.12f, 0.165f), silverMat);

        // Subtle glowing cyan halo ring beneath the magnet
        MakePart("Halo", PrimitiveType.Cylinder, root.transform,
            new Vector3(0f, -0.45f, 0f), new Vector3(0.95f, 0.02f, 0.95f), glowMat);

        // Keep unused locals clear of warnings
        _ = leftArm;
        _ = rightArm;

        var trigger = root.AddComponent<SphereCollider>();
        trigger.isTrigger = true;
        trigger.radius = 0.9f;

        var pickup = root.AddComponent<MagnetPickup>();
        pickup.Init(gameManager, magnetDuration);

        return root;
    }

    private static GameObject MakePart(string name, PrimitiveType type, Transform parent,
        Vector3 localPos, Vector3 localScale, Material mat)
    {
        var part = GameObject.CreatePrimitive(type);
        part.name = name;
        part.transform.SetParent(parent, false);
        part.transform.localPosition = localPos;
        part.transform.localScale = localScale;
        DestroyImmediate(part.GetComponent<Collider>());
        part.GetComponent<MeshRenderer>().sharedMaterial = mat;
        return part;
    }

    private void CreatePlayerAura()
    {
        auraRing = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        auraRing.name = "MagnetAuraRing";
        DestroyImmediate(auraRing.GetComponent<Collider>());
        auraRing.transform.SetParent(playerTransform, false);
        auraRing.transform.localPosition = new Vector3(0f, 0.12f, 0f);
        auraRing.transform.localScale = new Vector3(1.5f, 0.02f, 1.5f);
        auraRing.GetComponent<MeshRenderer>().sharedMaterial = glowMat;
        auraRing.SetActive(false);
    }

    private void UpdatePlayerAura()
    {
        if (auraRing == null) return;
        bool active = gameManager.IsMagnetActive && !gameManager.GameOver;
        if (auraRing.activeSelf != active)
            auraRing.SetActive(active);

        if (active)
        {
            float pulse = 1.35f + Mathf.Sin(Time.time * 10f) * 0.18f;
            auraRing.transform.localScale = new Vector3(pulse, 0.025f, pulse);
        }
    }
}

public class MagnetPickup : MonoBehaviour
{
    private GameManager gameManager;
    private float duration = 10f;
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
        transform.Rotate(0f, 130f * Time.deltaTime, 0f, Space.World);
        Vector3 p = transform.position;
        p.y = baseY + Mathf.Sin(Time.time * 3.5f) * 0.18f;
        transform.position = p;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (collected || !other.CompareTag("Player")) return;
        collected = true;
        if (gameManager != null)
            gameManager.ActivateMagnet(duration);
        SoundManager.PlayPowerup();
        VisualFX.SpawnPowerupWave(other.transform.position + Vector3.up * 0.4f, new Color(0.15f, 0.92f, 1f));
        CameraFollow.Shake(0.12f, 0.12f);
        StartCoroutine(CollectPop());
    }

    private IEnumerator CollectPop()
    {
        Collider col = GetComponent<Collider>();
        if (col != null) col.enabled = false;
        Vector3 startScale = transform.localScale;
        float t = 0f;
        while (t < 0.2f)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / 0.2f);
            transform.localScale = startScale * Mathf.Lerp(1f, 0f, k);
            transform.position += Vector3.up * (2.5f * Time.deltaTime);
            yield return null;
        }
        Destroy(gameObject);
    }
}
