using System.Collections.Generic;
using UnityEngine;

public class CoinSpawner : MonoBehaviour
{
    [Header("Spawn Settings")]
    [SerializeField] private float spacing = 4f;
    [SerializeField] private float spawnAhead = 60f;
    [SerializeField] private float despawnBehind = 15f;
    [SerializeField] private float coinHeight = 1.0f;
    [SerializeField] private float coinScale = 0.55f;

    private static readonly float[] Lanes = { -2f, 0f, 2f };

    private Transform playerTransform;
    private GameManager gameManager;
    private readonly List<GameObject> activeCoins = new List<GameObject>();
    private float nextSpawnZ;
    private float lastPlayerZ;
    private Material coinMaterial;

    private void Start()
    {
        playerTransform = GameObject.Find("Player").transform;
        gameManager = GameObject.Find("GameManager").GetComponent<GameManager>();
        lastPlayerZ = playerTransform.position.z;
        nextSpawnZ = playerTransform.position.z + 20f;
        coinMaterial = CreateCoinMaterial();
    }

    private void Update()
    {
        if (gameManager.GameOver) return;

        float playerZ = playerTransform.position.z;

        // Player wrapped back to start of the track
        if (playerZ < lastPlayerZ - 100f)
        {
            ClearCoins();
            nextSpawnZ = playerZ + 20f;
        }

        lastPlayerZ = playerZ;

        if (!gameManager.Go) return;

        while (nextSpawnZ < playerZ + spawnAhead)
        {
            SpawnPattern(nextSpawnZ);
            nextSpawnZ += spacing * Random.Range(3, 7);
        }

        CleanupBehind(playerZ);
    }

    private void SpawnPattern(float z)
    {
        int pattern = Random.Range(0, 4);
        int laneIndex = Random.Range(0, Lanes.Length);

        switch (pattern)
        {
            case 0: // single
                SpawnCoin(Lanes[laneIndex], z);
                break;
            case 1: // short line in one lane
                for (int i = 0; i < 5; i++)
                    SpawnCoin(Lanes[laneIndex], z + i * spacing);
                break;
            case 2: // zig-zag across lanes
                for (int i = 0; i < 5; i++)
                    SpawnCoin(Lanes[(laneIndex + i) % Lanes.Length], z + i * spacing);
                break;
            default: // all three lanes
                for (int i = 0; i < Lanes.Length; i++)
                    SpawnCoin(Lanes[i], z);
                break;
        }
    }

    private void SpawnCoin(float x, float z)
    {
        float y = coinHeight;
        // Lift coins onto train roofs and ramps when present below
        if (Physics.Raycast(new Vector3(x, 6.0f, z), Vector3.down, out RaycastHit hit, 6.5f))
        {
            if (hit.collider.CompareTag("Train") || hit.collider.CompareTag("MovingTrain") || hit.collider.CompareTag("Ramp"))
                y = hit.point.y + coinHeight;
        }

        var coin = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        coin.name = "Coin";
        coin.transform.position = new Vector3(x, y, z);
        coin.transform.localScale = new Vector3(coinScale, 0.08f, coinScale);
        coin.transform.rotation = Quaternion.Euler(90f, 0f, 0f);

        Object.DestroyImmediate(coin.GetComponent<Collider>());
        var trigger = coin.AddComponent<SphereCollider>();
        trigger.isTrigger = true;
        trigger.radius = 0.7f;

        var renderer = coin.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = coinMaterial;

        coin.AddComponent<Coin>();
        activeCoins.Add(coin);
    }

    private void CleanupBehind(float playerZ)
    {
        for (int i = activeCoins.Count - 1; i >= 0; i--)
        {
            var coin = activeCoins[i];
            if (coin == null)
            {
                activeCoins.RemoveAt(i);
                continue;
            }

            if (coin.transform.position.z < playerZ - despawnBehind)
            {
                Object.Destroy(coin);
                activeCoins.RemoveAt(i);
            }
        }
    }

    private void ClearCoins()
    {
        for (int i = 0; i < activeCoins.Count; i++)
        {
            if (activeCoins[i] != null)
                Object.Destroy(activeCoins[i]);
        }
        activeCoins.Clear();
    }

    private static Material CreateCoinMaterial()
    {
        var shader = Shader.Find("Universal Render Pipeline/Lit")
                     ?? Shader.Find("Standard")
                     ?? Shader.Find("Unlit/Color");
        var mat = new Material(shader);
        if (mat.HasProperty("_BaseColor"))
            mat.SetColor("_BaseColor", new Color(1f, 0.84f, 0.1f));
        if (mat.HasProperty("_Color"))
            mat.SetColor("_Color", new Color(1f, 0.84f, 0.1f));
        if (mat.HasProperty("_Metallic"))
            mat.SetFloat("_Metallic", 0.85f);
        if (mat.HasProperty("_Smoothness"))
            mat.SetFloat("_Smoothness", 0.82f);
        if (mat.HasProperty("_Glossiness"))
            mat.SetFloat("_Glossiness", 0.82f);
        if (mat.HasProperty("_EmissionColor"))
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", new Color(1f, 0.72f, 0.08f) * 0.45f);
        }
        return mat;
    }
}
