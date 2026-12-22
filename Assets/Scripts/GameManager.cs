using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public class GameManager : MonoBehaviour
{
    [Header("Game Settings")]
    [SerializeField] private float timeToStart = 3.0f;
    [SerializeField] private float scorePerMeter = 1f;
    [SerializeField] private int scorePerCoin = 10;

    private PlayerController playerController;
    private Transform playerTransform;

    private bool _gameOver = false;
    private bool _go = false;

    private float distanceScore;
    private int coins;
    private float lastPlayerZ;

    public bool GameOver { get => _gameOver; set => _gameOver = value; }
    public bool Go { get => _go; set => _go = value; }
    public int Score => Mathf.FloorToInt(distanceScore) + coins * scorePerCoin;
    public int Coins => coins;

    private void Start()
    {
        playerController = GameObject.Find("Player").GetComponent<PlayerController>();
        playerTransform = playerController.transform;
        lastPlayerZ = playerTransform.position.z;
        playerController.SetActiveAnimator(false);

        if (GetComponent<CoinSpawner>() == null)
            gameObject.AddComponent<CoinSpawner>();

        _ = StartCoroutine(CountDownCourutine());
    }

    private void Update()
    {
        if (!_go || _gameOver || playerTransform == null) return;

        float playerZ = playerTransform.position.z;
        float delta = playerZ - lastPlayerZ;
        if (delta > 0f)
            distanceScore += delta * scorePerMeter;
        lastPlayerZ = playerZ;
    }

    public void AddCoin(int amount = 1)
    {
        if (_gameOver) return;
        coins += amount;
    }

    IEnumerator CountDownCourutine()
    {
        while (timeToStart > 0)
        {
            yield return new WaitForSeconds(1f);
            timeToStart -= 1;
        }

        StartGame();

        yield return null;
    }

    private void StartGame()
    {
        playerController.SetActiveAnimator(true);
        _gameOver = false;
        _go = true;
        lastPlayerZ = playerTransform.position.z;
    }

    public void EndGame()
    {
        _gameOver = true;
        _go = false;
        playerController.Die();
    }

    private void OnGUI()
    {
        GUIStyle style = new GUIStyle();
        style.fontSize = 40;
        style.fontStyle = FontStyle.Bold;
        style.normal.textColor = Color.white;

        GUI.Label(new Rect(20, 20, 300, 50), $"Score: {Score}", style);
        GUI.Label(new Rect(20, 70, 300, 50), $"Coins: {coins}", style);

        if (timeToStart > 0)
            GUI.Label(new Rect(Screen.width - 120, 0, 100, 50), timeToStart.ToString(), style);

        if (_gameOver)
            GUI.Label(new Rect(Screen.width / 2 - 100, Screen.height / 2 - 40, 250, 50), $"Final: {Score}", style);

        if (GUI.Button(new Rect(Screen.width - 120, 60, 100, 50), "RESTART"))
        {
            SceneManager.LoadScene("Prototype");
        }
    }
}
