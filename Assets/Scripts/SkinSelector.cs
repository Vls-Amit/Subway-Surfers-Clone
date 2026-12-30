using UnityEngine;

/// <summary>
/// Lets the player cycle through all 10 built-in character skins (saved via PlayerPrefs).
/// Coordinates cleanly with GhostSpawner so changing skins or exiting Ghost mode restores
/// the currently selected skin material.
/// </summary>
public class SkinSelector : MonoBehaviour
{
    private const string PrefKey = "SelectedSkinIndex";

    private static SkinSelector instance;

    private SkinCatalog catalog;
    private SkinnedMeshRenderer playerMesh;
    private GameManager gameManager;
    private int currentIndex;

    private GUIStyle pillStyle;
    private GUIStyle btnStyle;
    private GUIStyle nameStyle;
    private Texture2D bgTex;
    private Texture2D btnTex;
    private bool stylesReady;

    public static Material CurrentSkinMaterial
    {
        get
        {
            if (instance == null || instance.catalog == null || instance.catalog.materials == null || instance.catalog.materials.Length == 0)
                return null;
            return instance.catalog.materials[instance.currentIndex];
        }
    }

    private void Awake()
    {
        instance = this;
    }

    private void Start()
    {
        gameManager = GetComponent<GameManager>();
        catalog = Resources.Load<SkinCatalog>("SkinCatalog");

        GameObject playerObj = GameObject.Find("Player");
        if (playerObj != null)
            playerMesh = playerObj.GetComponentInChildren<SkinnedMeshRenderer>(true);

        if (catalog != null && catalog.materials != null && catalog.materials.Length > 0)
        {
            currentIndex = Mathf.Clamp(PlayerPrefs.GetInt(PrefKey, 0), 0, catalog.materials.Length - 1);
            ApplySkin();
        }
    }

    public static void ReapplyIfNotGhost(bool isGhost)
    {
        if (!isGhost && instance != null)
            instance.ApplySkin();
    }

    private void Cycle(int delta)
    {
        if (catalog == null || catalog.materials == null || catalog.materials.Length == 0) return;
        int n = catalog.materials.Length;
        currentIndex = (currentIndex + delta + n) % n;
        PlayerPrefs.SetInt(PrefKey, currentIndex);
        PlayerPrefs.Save();
        SoundManager.PlayDodge();
        ApplySkin();
    }

    private void ApplySkin()
    {
        if (playerMesh == null || catalog == null || catalog.materials == null || catalog.materials.Length == 0) return;
        if (gameManager != null && gameManager.IsGhostActive) return;

        Material m = catalog.materials[currentIndex];
        if (m != null)
            playerMesh.sharedMaterial = m;
    }

    private void EnsureStyles()
    {
        if (stylesReady) return;
        stylesReady = true;

        bgTex = new Texture2D(1, 1);
        bgTex.SetPixel(0, 0, new Color(0.06f, 0.08f, 0.14f, 0.72f));
        bgTex.Apply();

        btnTex = new Texture2D(1, 1);
        btnTex.SetPixel(0, 0, new Color(1f, 1f, 1f, 0.16f));
        btnTex.Apply();

        pillStyle = new GUIStyle();
        pillStyle.normal.background = bgTex;

        btnStyle = new GUIStyle(GUI.skin.button)
        {
            fontSize = 18,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
        };
        btnStyle.normal.background = btnTex;
        btnStyle.normal.textColor = Color.white;
        btnStyle.hover.background = btnTex;
        btnStyle.hover.textColor = new Color(0.35f, 0.95f, 0.72f);

        nameStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 14,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
        };
        nameStyle.normal.textColor = new Color(0.92f, 0.96f, 1f);
    }

    private void OnGUI()
    {
        if (catalog == null || catalog.names == null || catalog.names.Length == 0) return;
        EnsureStyles();

        float w = 248f;
        float h = 38f;
        float x = Screen.width - w - 18f;
        float y = 68f;

        GUI.Box(new Rect(x, y, w, h), GUIContent.none, pillStyle);
        if (GUI.Button(new Rect(x + 4, y + 4, 34, h - 8), "<", btnStyle))
            Cycle(-1);

        string label = $"SKIN: {catalog.names[currentIndex].ToUpper()}";
        GUI.Label(new Rect(x + 42, y, w - 84, h), label, nameStyle);

        if (GUI.Button(new Rect(x + w - 38, y + 4, 34, h - 8), ">", btnStyle))
            Cycle(1);
    }
}
