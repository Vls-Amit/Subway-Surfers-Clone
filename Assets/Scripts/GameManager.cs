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
    private float magnetTimeRemaining;
    private float magnetDuration = 10f;
    private float ghostTimeRemaining;
    private float ghostDuration = 8f;

    public bool GameOver { get => _gameOver; set => _gameOver = value; }
    public bool Go { get => _go; set => _go = value; }
    public int Score => Mathf.FloorToInt(distanceScore) + coins * scorePerCoin;
    public int Coins => coins;
    public bool IsMagnetActive => magnetTimeRemaining > 0f;
    public float MagnetTimeRemaining => magnetTimeRemaining;
    public bool IsGhostActive => ghostTimeRemaining > 0f;
    public float GhostTimeRemaining => ghostTimeRemaining;
    public float PlayerSpeed => playerController != null ? playerController.CurrentForwardSpeed : 10f;

    private Texture2D pillBgTex;
    private Texture2D buttonTex;
    private Texture2D buttonHoverTex;
    private Texture2D magnetBgTex;
    private Texture2D magnetFillTex;
    private Texture2D ghostFillTex;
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

        if (GetComponent<MagnetSpawner>() == null)
            gameObject.AddComponent<MagnetSpawner>();

        if (GetComponent<GhostSpawner>() == null)
            gameObject.AddComponent<GhostSpawner>();

        if (GetComponent<ObstacleRandomizer>() == null)
            gameObject.AddComponent<ObstacleRandomizer>();

        if (GetComponent<SoundManager>() == null)
            gameObject.AddComponent<SoundManager>();

        if (GetComponent<VisualFX>() == null)
            gameObject.AddComponent<VisualFX>();

        if (GetComponent<SkinSelector>() == null)
            gameObject.AddComponent<SkinSelector>();

        if (GetComponent<CinematicPostProcess>() == null)
            gameObject.AddComponent<CinematicPostProcess>();

        if (GetComponent<PlanarReflection>() == null)
            gameObject.AddComponent<PlanarReflection>();

        if (GetComponent<CyberWorldFX>() == null)
            gameObject.AddComponent<CyberWorldFX>();

        _ = StartCoroutine(CountDownCourutine());
    }

    private void Update()
    {
        if (!_go || _gameOver || playerTransform == null) return;

        if (magnetTimeRemaining > 0f)
            magnetTimeRemaining = Mathf.Max(0f, magnetTimeRemaining - Time.deltaTime);

        if (ghostTimeRemaining > 0f)
            ghostTimeRemaining = Mathf.Max(0f, ghostTimeRemaining - Time.deltaTime);

        float playerZ = playerTransform.position.z;
        float delta = playerZ - lastPlayerZ;
        if (delta > 0f)
        {
            float roofBonus = (playerController != null && playerController.IsOnTrainRoof) ? 2f : 1f;
            distanceScore += delta * scorePerMeter * roofBonus;
        }
        lastPlayerZ = playerZ;
    }

    public void ActivateMagnet(float duration)
    {
        if (_gameOver) return;
        magnetDuration = Mathf.Max(1f, duration);
        magnetTimeRemaining = magnetDuration;
    }

    public void ActivateGhost(float duration)
    {
        if (_gameOver) return;
        ghostDuration = Mathf.Max(1f, duration);
        ghostTimeRemaining = ghostDuration;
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
        SoundManager.PlayCrash();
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
        magnetBgTex = MakeColorTex(new Color(0.12f, 0.18f, 0.28f, 0.85f));
        magnetFillTex = MakeColorTex(new Color(0.10f, 0.86f, 1.0f, 1f));
        ghostFillTex = MakeColorTex(new Color(0.72f, 0.42f, 1.0f, 1f));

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

        // Top-left Score, Coins & Speed pill
        GUI.Box(new Rect(18, 18, 224, 108), GUIContent.none, cardStyle);
        GUI.Label(new Rect(34, 24, 198, 32), $"SCORE  {Score}", labelStyle);
        labelStyle.normal.textColor = new Color(1f, 0.85f, 0.2f);
        GUI.Label(new Rect(34, 56, 198, 30), $"COINS  {coins}", labelStyle);
        float mult = playerController != null ? playerController.SpeedMultiplier : 1f;
        labelStyle.normal.textColor = new Color(0.45f, 0.88f, 1f);
        labelStyle.fontSize = 18;
        GUI.Label(new Rect(34, 86, 198, 26), $"SPEED  {mult:0.0}x", labelStyle);
        labelStyle.fontSize = 26;
        labelStyle.normal.textColor = Color.white;

        // Active buff bars (Magnet, Ghost, Roof 2x bonus)
        float buffY = 136f;
        var buffStyle = new GUIStyle(labelStyle) { fontSize = 16 };

        if (IsMagnetActive)
        {
            float pct = Mathf.Clamp01(magnetTimeRemaining / Mathf.Max(0.01f, magnetDuration));
            GUI.Box(new Rect(18, buffY, 224, 42), GUIContent.none, cardStyle);
            buffStyle.normal.textColor = new Color(0.25f, 0.94f, 1f);
            GUI.Label(new Rect(32, buffY + 4, 196, 20), $"MAGNET  {magnetTimeRemaining:0.0}s", buffStyle);
            GUI.DrawTexture(new Rect(32, buffY + 26, 196, 8), magnetBgTex);
            GUI.DrawTexture(new Rect(32, buffY + 26, 196 * pct, 8), magnetFillTex);
            buffY += 50f;
        }

        if (IsGhostActive)
        {
            float pct = Mathf.Clamp01(ghostTimeRemaining / Mathf.Max(0.01f, ghostDuration));
            GUI.Box(new Rect(18, buffY, 224, 42), GUIContent.none, cardStyle);
            buffStyle.normal.textColor = new Color(0.82f, 0.58f, 1f);
            GUI.Label(new Rect(32, buffY + 4, 196, 20), $"GHOST  {ghostTimeRemaining:0.0}s", buffStyle);
            GUI.DrawTexture(new Rect(32, buffY + 26, 196, 8), magnetBgTex);
            GUI.DrawTexture(new Rect(32, buffY + 26, 196 * pct, 8), ghostFillTex);
            buffY += 50f;
        }

        if (playerController != null && playerController.IsOnTrainRoof && !_gameOver)
        {
            GUI.Box(new Rect(18, buffY, 224, 30), GUIContent.none, cardStyle);
            buffStyle.normal.textColor = new Color(1f, 0.88f, 0.28f);
            GUI.Label(new Rect(32, buffY + 5, 196, 20), "ROOF RUN  2x SCORE", buffStyle);
        }

        // Top-right quick restart + sound mute buttons
        if (GUI.Button(new Rect(Screen.width - 138, 18, 120, 42), "RESTART", buttonStyle))
        {
            SceneManager.LoadScene("Prototype");
        }
        if (GUI.Button(new Rect(Screen.width - 266, 18, 120, 42), SoundManager.IsMuted ? "SOUND: OFF" : "SOUND: ON", buttonStyle))
        {
            SoundManager.ToggleMute();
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
