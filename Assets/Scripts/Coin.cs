using System.Collections;
using UnityEngine;

public class Coin : MonoBehaviour
{
    [SerializeField] private float spinSpeed = 220f;
    [SerializeField] private float bobAmplitude = 0.14f;
    [SerializeField] private float bobSpeed = 3.2f;
    [SerializeField] private float magnetPullRadius = 18f;
    [SerializeField] private int value = 1;

    private GameManager gameManager;
    private Transform playerTransform;
    private bool collected;
    private bool magnetized;
    private float baseY;
    private float phase;

    private void Start()
    {
        gameManager = GameObject.Find("GameManager").GetComponent<GameManager>();
        GameObject playerObj = GameObject.Find("Player");
        if (playerObj != null)
            playerTransform = playerObj.transform;
        gameObject.tag = "Coin";
        baseY = transform.position.y;
        phase = transform.position.z * 0.45f;
    }

    private void Update()
    {
        if (collected) return;

        transform.Rotate(0f, spinSpeed * Time.deltaTime, 0f, Space.World);

        // Smoothly pull coins toward the player when Magnet buff is active
        if (playerTransform != null && gameManager != null && gameManager.IsMagnetActive)
        {
            Vector3 target = playerTransform.position + Vector3.up * 0.7f;
            float dist = Vector3.Distance(transform.position, target);
            if (magnetized || dist <= magnetPullRadius)
            {
                magnetized = true;
                float pullSpeed = Mathf.Max(28f, (gameManager.PlayerSpeed * 2.4f));
                transform.position = Vector3.MoveTowards(transform.position, target, pullSpeed * Time.deltaTime);
                if (dist < 0.9f)
                {
                    collected = true;
                    gameManager.AddCoin(value);
                    SoundManager.PlayCoin();
                    VisualFX.SpawnCoinBurst(transform.position);
                    StartCoroutine(CollectPop());
                }
                return;
            }
        }

        Vector3 pos = transform.position;
        pos.y = baseY + Mathf.Sin(Time.time * bobSpeed + phase) * bobAmplitude;
        transform.position = pos;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (collected || !other.CompareTag("Player")) return;

        collected = true;
        gameManager.AddCoin(value);
        SoundManager.PlayCoin();
        VisualFX.SpawnCoinBurst(transform.position);
        StartCoroutine(CollectPop());
    }

    private IEnumerator CollectPop()
    {
        Collider col = GetComponent<Collider>();
        if (col != null) col.enabled = false;

        Vector3 startScale = transform.localScale;
        Vector3 startPos = transform.position;
        float elapsed = 0f;
        const float duration = 0.16f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            transform.position = startPos + Vector3.up * (0.9f * t);
            float s = t < 0.4f ? Mathf.Lerp(1f, 1.45f, t / 0.4f) : Mathf.Lerp(1.45f, 0f, (t - 0.4f) / 0.6f);
            transform.localScale = startScale * s;
            transform.Rotate(0f, spinSpeed * 3.5f * Time.deltaTime, 0f, Space.World);
            yield return null;
        }

        Destroy(gameObject);
    }
}
