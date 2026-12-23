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

    private Texture2D pillBgTex;
    private Texture2D buttonTex;
    private Texture2D buttonHoverTex;
    private GUIStyle labelStyle;
    private GUIStyle subLabelStyle;
    private GUIStyle countdownStyle;
    private GUIStyle buttonStyle;
    private bool stylesReady;

    private void Start()
    {
        playerController = GameObject.Find("Player").GetComponent<PlayerController>();
        playerTransform = playerController.transform;
        lastPlayerZ = playerTransform.position.z;
        playerController.SetActiveAnimator(false);

        if (GetComponent<CoinSpawner>() == null)
            gameObject.AddComponent<CoinSpawner>();

        if (GetComponent<VisualEnhancer>() == null)
            gameObject.AddComponent<VisualEnhancer>();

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
        if (_gameOver) return;
        _gameOver = true;
        _go = false;
        CameraFollow.Shake(0.42f, 0.35f);
        playerController.Die();
    }

    private Texture2D MakeColorTex(Color c)
    {
        Texture2D tex = new Texture2D(1, 1);
        tex.SetPixel(0, 0, c);
        tex.Apply();
        return tex;
    }

    private void EnsureStyles()
    {
        if (stylesReady) return;
        stylesReady = true;

        pillBgTex = MakeColorTex(new Color(0.06f, 0.08f, 0.14f, 0.72f));
        buttonTex = MakeColorTex(new Color(0.0f, 0.72f, 0.42f, 0.96f));
        buttonHoverTex = MakeColorTex(new Color(0.08f, 0.84f, 0.50f, 1f));

        labelStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 26,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft,
        };
        labelStyle.normal.textColor = Color.white;

        subLabelStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 18,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
        };
        subLabelStyle.normal.textColor = new Color(1f, 0.86f, 0.25f);

        countdownStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 86,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
        };
        countdownStyle.normal.textColor = new Color(1f, 0.95f, 0.55f);

        buttonStyle = new GUIStyle(GUI.skin.button)
        {
            fontSize = 18,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
        };
        buttonStyle.normal.textColor = Color.black;
        buttonStyle.hover.textColor = Color.black;
        buttonStyle.active.textColor = Color.black;
        buttonStyle.normal.background = buttonTex;
        buttonStyle.hover.background = buttonHoverTex;
        buttonStyle.active.background = buttonHoverTex;
    }

    private void OnGUI()
    {
        EnsureStyles();

        GUIStyle cardStyle = new GUIStyle();
        cardStyle.normal.background = pillBgTex;

        // Top-left Score & Coins pill
        GUI.Box(new Rect(18, 18, 210, 82), GUIContent.none, cardStyle);
        GUI.Label(new Rect(34, 24, 185, 36), $"SCORE  {Score}", labelStyle);
        labelStyle.normal.textColor = new Color(1f, 0.85f, 0.2f);
        GUI.Label(new Rect(34, 60, 185, 32), $"COINS  {coins}", labelStyle);
        labelStyle.normal.textColor = Color.white;

        // Top-right quick restart button
        if (GUI.Button(new Rect(Screen.width - 138, 18, 120, 42), "RESTART", buttonStyle))
        {
            SceneManager.LoadScene("Prototype");
        }

        // Centered countdown pop
        if (timeToStart > 0)
        {
            GUI.Label(
                new Rect(Screen.width / 2f - 80, Screen.height / 2f - 70, 160, 140),
                Mathf.CeilToInt(timeToStart).ToString(),
                countdownStyle);
        }

        // Clean Game Over card
        if (_gameOver)
        {
            float w = 320f, h = 190f;
            float x = (Screen.width - w) * 0.5f;
            float y = (Screen.height - h) * 0.5f;
            GUI.Box(new Rect(x, y, w, h), GUIContent.none, cardStyle);

            var titleStyle = new GUIStyle(labelStyle) { fontSize = 32, alignment = TextAnchor.MiddleCenter };
            GUI.Label(new Rect(x, y + 18, w, 42), "GAME OVER", titleStyle);
            GUI.Label(new Rect(x, y + 66, w, 34), $"SCORE: {Score}   |   COINS: {coins}", subLabelStyle);

            if (GUI.Button(new Rect(x + 70, y + 118, w - 140, 48), "PLAY AGAIN", buttonStyle))
            {
                SceneManager.LoadScene("Prototype");
            }
        }
    }
}
