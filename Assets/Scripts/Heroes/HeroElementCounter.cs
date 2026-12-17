using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class HeroElementCounter : MonoBehaviour
{
    public static HeroElementCounter Instance { get; private set; }

    [Header("Tracking Settings")]
    [SerializeField] private float refreshInterval = 0.2f;
    [SerializeField] private bool excludeTownArchers = true;

    [Header("HUD Display")]
    [SerializeField] private bool showHudOverlay = true;
    [SerializeField] private bool hideZeroElements = false;
    [SerializeField] private Vector2 hudMargin = new Vector2(14f, 14f);
    [SerializeField] private float panelWidth = 285f;

    [Header("Live Element Counts (Read Only)")]
    [SerializeField] private int totalHeroCount;
    [SerializeField] private int fireCount;
    [SerializeField] private int iceCount;
    [SerializeField] private int lightningCount;
    [SerializeField] private int poisonCount;
    [SerializeField] private int summonCount;
    [SerializeField] private int noneElementCount;
    [SerializeField] private List<string> activeHeroes = new List<string>();

    public event Action<IReadOnlyDictionary<HeroElement, int>> OnElementCountsChanged;

    private readonly Dictionary<HeroElement, int> elementCounts = new Dictionary<HeroElement, int>();
    private readonly HashSet<GameObject> seenHeroObjects = new HashSet<GameObject>();

    private float refreshTimer;
    private bool isCollapsed;

    // Cached GUI resources
    private Font uiFont;
    private Texture2D panelBgTex;
    private Texture2D headerBgTex;
    private Texture2D rowActiveBgTex;
    private Texture2D rowIdleBgTex;
    private Texture2D whiteTex;
    private GUIStyle headerStyle;
    private GUIStyle labelStyle;
    private GUIStyle countStyle;
    private GUIStyle tierStyle;
    private GUIStyle synergyDescStyle;
    private GUIStyle collapseBtnStyle;
    private bool stylesInitialized;

    public int TotalHeroCount => totalHeroCount;
    public int NoneElementCount => noneElementCount;
    public IReadOnlyDictionary<HeroElement, int> ElementCounts => elementCounts;
    public IReadOnlyList<string> ActiveHeroes => activeHeroes;

    private struct ElementDisplayInfo
    {
        public HeroElement Element;
        public Color Color;

        public ElementDisplayInfo(HeroElement element, Color color)
        {
            Element = element;
            Color = color;
        }
    }

    private static readonly ElementDisplayInfo[] DisplayRows =
    {
        new ElementDisplayInfo(HeroElement.Fire,      new Color(1.00f, 0.42f, 0.21f, 1f)),
        new ElementDisplayInfo(HeroElement.Ice,       new Color(0.30f, 0.82f, 0.88f, 1f)),
        new ElementDisplayInfo(HeroElement.Lightning, new Color(1.00f, 0.84f, 0.31f, 1f)),
        new ElementDisplayInfo(HeroElement.Poison,    new Color(0.40f, 0.78f, 0.42f, 1f)),
        new ElementDisplayInfo(HeroElement.Summon,    new Color(0.76f, 0.46f, 0.86f, 1f)),
        new ElementDisplayInfo(HeroElement.None,      new Color(0.70f, 0.75f, 0.78f, 1f))
    };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoEnsureInstance()
    {
        if (Instance != null)
            return;

        HeroElementCounter existing = FindFirstObjectByType<HeroElementCounter>();
        if (existing != null)
            return;

        GameObject counterObject = new GameObject("HeroElementCounter");
        counterObject.AddComponent<HeroElementCounter>();
        DontDestroyOnLoad(counterObject);
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        InitializeCountDictionary();
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    private void Start()
    {
        RefreshNow();
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;

        if (Instance == this)
        {
            Instance = null;
        }

        DestroyTexture(ref panelBgTex);
        DestroyTexture(ref headerBgTex);
        DestroyTexture(ref rowActiveBgTex);
        DestroyTexture(ref rowIdleBgTex);
        DestroyTexture(ref whiteTex);

        if (uiFont != null)
        {
            Destroy(uiFont);
            uiFont = null;
        }
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        RefreshNow();
    }

    private void Update()
    {
        refreshTimer += Time.unscaledDeltaTime;
        if (refreshTimer >= Mathf.Max(0.05f, refreshInterval))
        {
            refreshTimer = 0f;
            RefreshNow();
        }
    }

    private void InitializeCountDictionary()
    {
        elementCounts.Clear();
        foreach (HeroElement element in HeroElementExtensions.SingleElements)
        {
            elementCounts[element] = 0;
        }
        elementCounts[HeroElement.None] = 0;
    }

    public int GetCount(HeroElement element)
    {
        if (elementCounts.TryGetValue(element, out int count))
            return count;

        return 0;
    }

    public bool HasActiveElement(HeroElement element)
    {
        return GetCount(element) > 0;
    }

    public void RefreshNow()
    {
        int prevTotal = totalHeroCount;
        int prevFire = fireCount;
        int prevIce = iceCount;
        int prevLightning = lightningCount;
        int prevPoison = poisonCount;
        int prevSummon = summonCount;
        int prevNone = noneElementCount;

        int newTotal = 0;
        int newFire = 0;
        int newIce = 0;
        int newLightning = 0;
        int newPoison = 0;
        int newSummon = 0;
        int newNone = 0;

        seenHeroObjects.Clear();
        activeHeroes.Clear();

        MonoBehaviour[] behaviours = FindObjectsByType<MonoBehaviour>(
            FindObjectsInactive.Exclude,
            FindObjectsSortMode.None
        );

        foreach (MonoBehaviour behaviour in behaviours)
        {
            if (behaviour == null || !behaviour.isActiveAndEnabled)
                continue;

            if (!(behaviour is IHeroElement heroElement))
                continue;

            GameObject heroObj = behaviour.gameObject;
            if (!heroObj.activeInHierarchy || !heroObj.scene.IsValid())
                continue;

            if (excludeTownArchers && heroObj.GetComponentInParent<TownArcherGroup>() != null)
                continue;

            if (!seenHeroObjects.Add(heroObj))
                continue;

            newTotal++;
            HeroElement elem = heroElement.Elements;

            if (elem == HeroElement.None)
            {
                newNone++;
            }
            else
            {
                if ((elem & HeroElement.Fire) != 0) newFire++;
                if ((elem & HeroElement.Ice) != 0) newIce++;
                if ((elem & HeroElement.Lightning) != 0) newLightning++;
                if ((elem & HeroElement.Poison) != 0) newPoison++;
                if ((elem & HeroElement.Summon) != 0) newSummon++;
            }

            activeHeroes.Add($"{heroObj.name} [{FormatElements(elem)}]");
        }

        activeHeroes.Sort(StringComparer.OrdinalIgnoreCase);

        totalHeroCount = newTotal;
        fireCount = newFire;
        iceCount = newIce;
        lightningCount = newLightning;
        poisonCount = newPoison;
        summonCount = newSummon;
        noneElementCount = newNone;

        elementCounts[HeroElement.Fire] = fireCount;
        elementCounts[HeroElement.Ice] = iceCount;
        elementCounts[HeroElement.Lightning] = lightningCount;
        elementCounts[HeroElement.Poison] = poisonCount;
        elementCounts[HeroElement.Summon] = summonCount;
        elementCounts[HeroElement.None] = noneElementCount;

        bool changed =
            prevTotal != totalHeroCount ||
            prevFire != fireCount ||
            prevIce != iceCount ||
            prevLightning != lightningCount ||
            prevPoison != poisonCount ||
            prevSummon != summonCount ||
            prevNone != noneElementCount;

        if (changed)
        {
            OnElementCountsChanged?.Invoke(elementCounts);
        }
    }

    internal static string FormatElements(HeroElement elem)
    {
        if (elem == HeroElement.None)
            return GameLanguage.Element(elem);

        List<string> parts = new List<string>(3);
        if ((elem & HeroElement.Fire) != 0) parts.Add(GameLanguage.Element(HeroElement.Fire));
        if ((elem & HeroElement.Ice) != 0) parts.Add(GameLanguage.Element(HeroElement.Ice));
        if ((elem & HeroElement.Lightning) != 0) parts.Add(GameLanguage.Element(HeroElement.Lightning));
        if ((elem & HeroElement.Poison) != 0) parts.Add(GameLanguage.Element(HeroElement.Poison));
        if ((elem & HeroElement.Summon) != 0) parts.Add(GameLanguage.Element(HeroElement.Summon));

        return string.Join(" + ", parts);
    }

    private void EnsureStyles()
    {
        if (stylesInitialized && panelBgTex != null)
            return;

        uiFont = Font.CreateDynamicFontFromOSFont(new[] { "Segoe UI", "Arial", "Tahoma" }, 13);
        if (uiFont != null)
        {
            uiFont.hideFlags = HideFlags.HideAndDontSave;
        }

        panelBgTex = MakeSolidTexture(new Color(0.08f, 0.10f, 0.14f, 0.88f));
        headerBgTex = MakeSolidTexture(new Color(0.14f, 0.17f, 0.24f, 0.96f));
        rowActiveBgTex = MakeSolidTexture(new Color(0.17f, 0.21f, 0.29f, 0.90f));
        rowIdleBgTex = MakeSolidTexture(new Color(0.10f, 0.12f, 0.16f, 0.55f));
        whiteTex = MakeSolidTexture(Color.white);

        headerStyle = new GUIStyle(GUI.skin.label)
        {
            font = uiFont,
            fontSize = 13,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft,
            padding = new RectOffset(10, 8, 4, 4)
        };
        headerStyle.normal.textColor = new Color(0.95f, 0.97f, 1f, 1f);

        labelStyle = new GUIStyle(GUI.skin.label)
        {
            font = uiFont,
            fontSize = 13,
            alignment = TextAnchor.MiddleLeft
        };

        countStyle = new GUIStyle(GUI.skin.label)
        {
            font = uiFont,
            fontSize = 14,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleRight
        };

        tierStyle = new GUIStyle(GUI.skin.label)
        {
            font = uiFont,
            fontSize = 11,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleRight
        };

        synergyDescStyle = new GUIStyle(GUI.skin.label)
        {
            font = uiFont,
            fontSize = 11,
            wordWrap = true,
            alignment = TextAnchor.UpperLeft
        };
        synergyDescStyle.normal.textColor = new Color(1f, 0.88f, 0.58f, 1f);

        collapseBtnStyle = new GUIStyle(GUI.skin.button)
        {
            font = uiFont,
            fontSize = 12,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            padding = new RectOffset(0, 0, 0, 0)
        };
        collapseBtnStyle.normal.textColor = Color.white;

        stylesInitialized = true;
    }

    private void OnGUI()
    {
        if (!showHudOverlay || CastleLobby.GuideVisible)
            return;

        EnsureStyles();

        const float headerHeight = 30f;
        const float rowHeight = 26f;
        const float rowSpacing = 4f;
        const float padding = 8f;

        List<string> activeSynergyDescs = null;
        if (!isCollapsed && ElementSynergyManager.Instance != null)
        {
            activeSynergyDescs = ElementSynergyManager.Instance.GetActiveSynergyDescriptions();
        }

        int visibleRows = 0;
        if (!isCollapsed)
        {
            for (int i = 0; i < DisplayRows.Length; i++)
            {
                int count = GetCount(DisplayRows[i].Element);
                if (!hideZeroElements || count > 0)
                {
                    visibleRows++;
                }
            }
        }

        float synergySectionHeight = 0f;
        if (!isCollapsed && activeSynergyDescs != null && activeSynergyDescs.Count > 0)
        {
            synergySectionHeight = 10f; // top divider spacing
            float contentWidth = panelWidth - padding * 2f - 8f;
            for (int i = 0; i < activeSynergyDescs.Count; i++)
            {
                float h = synergyDescStyle.CalcHeight(new GUIContent("• " + activeSynergyDescs[i]), contentWidth);
                synergySectionHeight += Mathf.Max(16f, h) + 2f;
            }
        }

        float bodyHeight = isCollapsed
            ? 0f
            : padding * 2f + visibleRows * rowHeight + Mathf.Max(0, visibleRows - 1) * rowSpacing + synergySectionHeight;

        float totalHeight = headerHeight + bodyHeight;
        Rect panelRect = new Rect(hudMargin.x, hudMargin.y, panelWidth, totalHeight);

        // Panel background
        GUI.DrawTexture(panelRect, panelBgTex);

        // Header bar
        Rect headerRect = new Rect(panelRect.x, panelRect.y, panelRect.width, headerHeight);
        GUI.DrawTexture(headerRect, headerBgTex);

        Rect titleRect = new Rect(headerRect.x, headerRect.y, headerRect.width - 34f, headerRect.height);
        GUI.Label(titleRect, $"{GameLanguage.Pick("HỆ TRÊN SÂN", "ELEMENTS")} ({totalHeroCount})", headerStyle);

        Rect toggleRect = new Rect(headerRect.xMax - 28f, headerRect.y + 4f, 22f, 22f);
        if (GUI.Button(toggleRect, isCollapsed ? "+" : "-", collapseBtnStyle))
        {
            isCollapsed = !isCollapsed;
        }

        if (isCollapsed)
            return;

        float currentY = headerRect.yMax + padding;

        for (int i = 0; i < DisplayRows.Length; i++)
        {
            ElementDisplayInfo info = DisplayRows[i];
            int count = GetCount(info.Element);

            if (hideZeroElements && count == 0)
                continue;

            int activeTier = ElementSynergyManager.Instance != null
                ? ElementSynergyManager.Instance.GetActiveTier(info.Element)
                : 0;

            bool isActive = count > 0;
            Rect rowRect = new Rect(panelRect.x + padding, currentY, panelRect.width - padding * 2f, rowHeight);
            GUI.DrawTexture(rowRect, isActive ? rowActiveBgTex : rowIdleBgTex);

            // Colored vertical accent bar on the left
            Color prevColor = GUI.color;
            GUI.color = isActive
                ? info.Color
                : new Color(info.Color.r, info.Color.g, info.Color.b, 0.30f);
            GUI.DrawTexture(new Rect(rowRect.x, rowRect.y, 4f, rowRect.height), whiteTex);
            GUI.color = prevColor;

            // Element label
            labelStyle.normal.textColor = isActive
                ? new Color(0.96f, 0.97f, 0.99f, 1f)
                : new Color(0.55f, 0.60f, 0.66f, 1f);
            Rect nameRect = new Rect(rowRect.x + 12f, rowRect.y, rowRect.width - 95f, rowRect.height);
            GUI.Label(nameRect, GameLanguage.Element(info.Element), labelStyle);

            // Active tier badge (e.g. [Mốc 3] / [Mốc 5])
            if (activeTier > 0)
            {
                tierStyle.normal.textColor = info.Color;
                Rect tierRect = new Rect(rowRect.xMax - 92f, rowRect.y, 54f, rowRect.height);
                GUI.Label(tierRect, $"[{GameLanguage.Pick("Mốc", "Tier")} {activeTier}]", tierStyle);
            }

            // Count value
            countStyle.normal.textColor = isActive
                ? info.Color
                : new Color(0.45f, 0.50f, 0.56f, 1f);
            Rect countRect = new Rect(rowRect.xMax - 36f, rowRect.y, 28f, rowRect.height);
            GUI.Label(countRect, count.ToString(), countStyle);

            currentY += rowHeight + rowSpacing;
        }

        if (activeSynergyDescs != null && activeSynergyDescs.Count > 0)
        {
            currentY += 4f;
            Color prevColor = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, 0.16f);
            GUI.DrawTexture(new Rect(panelRect.x + padding, currentY, panelRect.width - padding * 2f, 1f), whiteTex);
            GUI.color = prevColor;
            currentY += 5f;

            float contentWidth = panelRect.width - padding * 2f - 8f;
            for (int i = 0; i < activeSynergyDescs.Count; i++)
            {
                string line = "• " + activeSynergyDescs[i];
                float h = Mathf.Max(16f, synergyDescStyle.CalcHeight(new GUIContent(line), contentWidth));
                GUI.Label(new Rect(panelRect.x + padding + 4f, currentY, contentWidth, h), line, synergyDescStyle);
                currentY += h + 2f;
            }
        }
    }

    private static Texture2D MakeSolidTexture(Color color)
    {
        Texture2D tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        tex.SetPixel(0, 0, color);
        tex.Apply();
        tex.hideFlags = HideFlags.HideAndDontSave;
        return tex;
    }

    private static void DestroyTexture(ref Texture2D tex)
    {
        if (tex != null)
        {
            Destroy(tex);
            tex = null;
        }
    }
}
