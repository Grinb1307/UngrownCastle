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
    [SerializeField] private bool hideZeroElements = true;
    [SerializeField] private Vector2 hudMargin = new Vector2(14f, 118f);
    [SerializeField] private float cardWidth = 158f;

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
    private readonly List<int> sortedRowIndices = new List<int>(5);

    private float refreshTimer;

    // Cached GUI resources
    private Font uiFont;
    private Texture2D cardInactiveTex;
    private Texture2D cardPartialTex;
    private Texture2D cardTier3Tex;
    private Texture2D cardTier5Tex;
    private Texture2D tooltipBgTex;
    private Texture2D hexInactiveTex;
    private Texture2D hexPartialTex;
    private Texture2D hexTier3Tex;
    private Texture2D hexTier5Tex;
    private Texture2D whiteTex;
    private Texture2D[] elementIcons;

    private GUIStyle nameStyle;
    private GUIStyle milestoneStyle;
    private GUIStyle tooltipTitleStyle;
    private GUIStyle tooltipLineStyle;
    private bool stylesInitialized;

    public int TotalHeroCount => totalHeroCount;
    public int NoneElementCount => noneElementCount;
    public IReadOnlyDictionary<HeroElement, int> ElementCounts => elementCounts;
    public IReadOnlyList<string> ActiveHeroes => activeHeroes;

    private struct ElementDisplayInfo
    {
        public HeroElement Element;
        public string DisplayName;
        public string IconResourcePath;
        public Color AccentColor;
        public string Tier3Vi;
        public string Tier3En;
        public string Tier5Vi;
        public string Tier5En;

        public string Tier3Summary => GameLanguage.Pick(Tier3Vi, Tier3En);
        public string Tier5Summary => GameLanguage.Pick(Tier5Vi, Tier5En);

        public ElementDisplayInfo(
            HeroElement element,
            string displayName,
            string iconResourcePath,
            Color accentColor,
            string tier3Vi,
            string tier3En,
            string tier5Vi,
            string tier5En)
        {
            Element = element;
            DisplayName = displayName;
            IconResourcePath = iconResourcePath;
            AccentColor = accentColor;
            Tier3Vi = tier3Vi;
            Tier3En = tier3En;
            Tier5Vi = tier5Vi;
            Tier5En = tier5En;
        }
    }

    private static readonly ElementDisplayInfo[] DisplayRows =
    {
        new ElementDisplayInfo(
            HeroElement.Fire,
            "Hỏa",
            "textures/icons/FireElement",
            new Color(1.00f, 0.45f, 0.22f, 1f),
            "(3) +25% Sát thương, +25% Chí mạng, +50% ST chí mạng",
            "(3) +25% DMG, +25% Crit Chance, +50% Crit DMG",
            "(5) Thiêu đốt 10% Máu tối đa mỗi 0.5s (2.5s)",
            "(5) Burn 10% Max HP every 0.5s (2.5s)"
        ),
        new ElementDisplayInfo(
            HeroElement.Ice,
            "Băng",
            "textures/icons/ColdElement",
            new Color(0.35f, 0.85f, 0.96f, 1f),
            "(3) +30% Thời gian & +30% Sát thương kỹ năng",
            "(3) +30% Skill Duration & +30% Skill DMG",
            "(5) Kẻ địch giảm 50% Tốc chạy, -25% Sát thương",
            "(5) Enemies -50% Move Speed, -25% DMG"
        ),
        new ElementDisplayInfo(
            HeroElement.Lightning,
            "Điện",
            "textures/icons/LightningElement",
            new Color(1.00f, 0.85f, 0.30f, 1f),
            "(3) Tướng Điện +50% Tốc đánh, -15% Hồi chiêu",
            "(3) Lightning +50% Attack Speed, -15% Cooldown",
            "(5) Điện +100% Tốc đánh, -30% Hồi chiêu | Hệ khác +50% Tốc đánh",
            "(5) Lightning +100% AS, -30% CD | Others +50% AS"
        ),
        new ElementDisplayInfo(
            HeroElement.Poison,
            "Độc",
            "textures/icons/PoisonElement",
            new Color(0.42f, 0.84f, 0.42f, 1f),
            "(3) Tối đa 30 cộng dồn, 0.2% Máu tối đa / 2s",
            "(3) Up to 30 stacks, 0.2% Max HP / 2s",
            "(5) Tối đa 50 cộng dồn, 0.5% Máu tối đa / 4s",
            "(5) Up to 50 stacks, 0.5% Max HP / 4s"
        ),
        new ElementDisplayInfo(
            HeroElement.Summon,
            "Triệu hồi",
            "textures/icons/SummonElement",
            new Color(0.78f, 0.48f, 0.92f, 1f),
            "(3) Lính triệu hồi +20% Sát thương & +20% Thời gian",
            "(3) Summons +20% DMG & +20% Duration",
            "(5) Nhân đôi số lượng lính triệu hồi",
            "(5) Double the number of summons"
        )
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

        DestroyTexture(ref cardInactiveTex);
        DestroyTexture(ref cardPartialTex);
        DestroyTexture(ref cardTier3Tex);
        DestroyTexture(ref cardTier5Tex);
        DestroyTexture(ref tooltipBgTex);
        DestroyTexture(ref hexInactiveTex);
        DestroyTexture(ref hexPartialTex);
        DestroyTexture(ref hexTier3Tex);
        DestroyTexture(ref hexTier5Tex);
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

    private bool ShouldHideForOverlay()
    {
        if (Round1Settings.Instance != null && Round1Settings.Instance.IsOpen)
            return true;

        GameManager gm = GameManager._i;
        if (gm != null && (gm.isPause || gm.isInventoryActive || gm.isCalendarActive || gm.isPlayerSkillsActive))
            return true;

        if (CastleLobby.Instance != null && CastleLobby.Instance.IsModalOpen)
            return true;

        return false;
    }

    private void EnsureStyles()
    {
        if (stylesInitialized && hexInactiveTex != null)
            return;

        uiFont = Font.CreateDynamicFontFromOSFont(new[] { "Segoe UI", "Arial", "Tahoma" }, 14);
        if (uiFont != null)
        {
            uiFont.hideFlags = HideFlags.HideAndDontSave;
        }

        cardInactiveTex = MakeCardTexture(
            new Color(0.06f, 0.08f, 0.12f, 0.62f),
            new Color(0.24f, 0.29f, 0.36f, 0.55f)
        );
        cardPartialTex = MakeCardTexture(
            new Color(0.09f, 0.12f, 0.18f, 0.86f),
            new Color(0.42f, 0.50f, 0.62f, 0.85f)
        );
        cardTier3Tex = MakeCardTexture(
            new Color(0.14f, 0.12f, 0.10f, 0.90f),
            new Color(0.80f, 0.56f, 0.32f, 0.95f)
        );
        cardTier5Tex = MakeCardTexture(
            new Color(0.18f, 0.15f, 0.07f, 0.93f),
            new Color(0.96f, 0.80f, 0.30f, 1.00f)
        );
        tooltipBgTex = MakeCardTexture(
            new Color(0.06f, 0.08f, 0.13f, 0.95f),
            new Color(0.76f, 0.64f, 0.34f, 0.92f)
        );

        hexInactiveTex = MakeHexBadgeTexture(
            new Color(0.10f, 0.13f, 0.18f, 0.88f),
            new Color(0.28f, 0.34f, 0.42f, 0.85f)
        );
        hexPartialTex = MakeHexBadgeTexture(
            new Color(0.14f, 0.19f, 0.27f, 0.96f),
            new Color(0.54f, 0.63f, 0.75f, 0.95f)
        );
        hexTier3Tex = MakeHexBadgeTexture(
            new Color(0.45f, 0.27f, 0.14f, 0.98f),
            new Color(0.88f, 0.63f, 0.36f, 1.00f)
        );
        hexTier5Tex = MakeHexBadgeTexture(
            new Color(0.68f, 0.50f, 0.12f, 1.00f),
            new Color(1.00f, 0.87f, 0.40f, 1.00f)
        );

        whiteTex = MakeSolidTexture(Color.white);

        elementIcons = new Texture2D[DisplayRows.Length];
        for (int i = 0; i < DisplayRows.Length; i++)
        {
            elementIcons[i] = Resources.Load<Texture2D>(DisplayRows[i].IconResourcePath);
        }

        nameStyle = new GUIStyle(GUI.skin.label)
        {
            font = uiFont,
            fontSize = 14,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.LowerLeft,
            clipping = TextClipping.Overflow,
            padding = new RectOffset(0, 0, 0, 0)
        };

        milestoneStyle = new GUIStyle(GUI.skin.label)
        {
            font = uiFont,
            fontSize = 12,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.UpperLeft,
            clipping = TextClipping.Overflow,
            padding = new RectOffset(0, 0, 0, 0)
        };

        tooltipTitleStyle = new GUIStyle(GUI.skin.label)
        {
            font = uiFont,
            fontSize = 14,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft
        };

        tooltipLineStyle = new GUIStyle(GUI.skin.label)
        {
            font = uiFont,
            fontSize = 12,
            wordWrap = true,
            alignment = TextAnchor.UpperLeft
        };

        stylesInitialized = true;
    }

    private void OnGUI()
    {
        if (!showHudOverlay || CastleLobby.GuideVisible || ShouldHideForOverlay())
            return;

        EnsureStyles();

        float uiScale = Mathf.Clamp(Screen.height / 720f, 0.82f, 1.45f);
        nameStyle.fontSize = Mathf.RoundToInt(14f * uiScale);
        milestoneStyle.fontSize = Mathf.RoundToInt(12f * uiScale);
        tooltipTitleStyle.fontSize = Mathf.RoundToInt(14f * uiScale);
        tooltipLineStyle.fontSize = Mathf.RoundToInt(12f * uiScale);

        sortedRowIndices.Clear();
        for (int i = 0; i < DisplayRows.Length; i++)
        {
            int count = GetCount(DisplayRows[i].Element);
            if (!hideZeroElements || count > 0)
            {
                sortedRowIndices.Add(i);
            }
        }

        if (sortedRowIndices.Count == 0)
            return;

        // Sort TFT-style: active tier desc -> count desc -> canonical element order
        sortedRowIndices.Sort((a, b) =>
        {
            int countA = GetCount(DisplayRows[a].Element);
            int countB = GetCount(DisplayRows[b].Element);
            int tierA = GetDisplayTier(DisplayRows[a].Element, countA);
            int tierB = GetDisplayTier(DisplayRows[b].Element, countB);

            int tierCmp = tierB.CompareTo(tierA);
            if (tierCmp != 0) return tierCmp;

            int countCmp = countB.CompareTo(countA);
            if (countCmp != 0) return countCmp;

            return a.CompareTo(b);
        });

        float leftX = hudMargin.x * uiScale;
        float topY = Mathf.Max(hudMargin.y * uiScale, Screen.height * 0.18f);
        float rowWidth = cardWidth * uiScale;
        float rowHeight = 46f * uiScale;
        float rowSpacing = 6f * uiScale;
        float hexSize = 38f * uiScale;
        float iconSize = 23f * uiScale;

        int hoveredRowIndex = -1;
        Rect hoveredRect = default;
        Vector2 mousePos = Event.current != null ? Event.current.mousePosition : new Vector2(-999f, -999f);

        float currentY = topY;
        for (int s = 0; s < sortedRowIndices.Count; s++)
        {
            int idx = sortedRowIndices[s];
            ElementDisplayInfo info = DisplayRows[idx];
            int count = GetCount(info.Element);
            int tier = GetDisplayTier(info.Element, count);

            // Exact milestone format: x/3 when < 3, x/5 when >= 3
            string milestoneText = count < 3 ? $"{count}/3" : $"{count}/5";

            Rect rowRect = new Rect(leftX, currentY, rowWidth, rowHeight);

            Texture2D cardTex = tier >= 5
                ? cardTier5Tex
                : tier >= 3
                    ? cardTier3Tex
                    : count > 0
                        ? cardPartialTex
                        : cardInactiveTex;

            // Draw card body offset slightly right of hex center (TFT trait ribbon look)
            Rect bodyRect = new Rect(rowRect.x + hexSize * 0.42f, rowRect.y + 3f * uiScale,
                rowRect.width - hexSize * 0.42f, rowRect.height - 6f * uiScale);
            GUI.DrawTexture(bodyRect, cardTex, ScaleMode.StretchToFill);

            // Subtle colored accent bar on right edge for active synergies
            if (tier >= 3)
            {
                Color prevAccent = GUI.color;
                GUI.color = tier >= 5
                    ? new Color(1.00f, 0.85f, 0.34f, 0.95f)
                    : info.AccentColor;
                GUI.DrawTexture(new Rect(bodyRect.xMax - 3f * uiScale, bodyRect.y + 3f * uiScale,
                    2.5f * uiScale, bodyRect.height - 6f * uiScale), whiteTex);
                GUI.color = prevAccent;
            }

            // Left hexagonal logo slot
            Rect hexRect = new Rect(rowRect.x, rowRect.y + (rowHeight - hexSize) * 0.5f, hexSize, hexSize);
            Texture2D hexTex = tier >= 5
                ? hexTier5Tex
                : tier >= 3
                    ? hexTier3Tex
                    : count > 0
                        ? hexPartialTex
                        : hexInactiveTex;
            GUI.DrawTexture(hexRect, hexTex, ScaleMode.StretchToFill);

            // Element logo inside hex slot
            Rect iconRect = new Rect(
                hexRect.x + (hexRect.width - iconSize) * 0.5f,
                hexRect.y + (hexRect.height - iconSize) * 0.5f,
                iconSize,
                iconSize
            );
            Color prevColor = GUI.color;
            Texture2D iconTex = elementIcons != null && idx < elementIcons.Length ? elementIcons[idx] : null;
            if (iconTex != null)
            {
                GUI.color = count > 0
                    ? Color.white
                    : new Color(0.55f, 0.60f, 0.68f, 0.50f);
                GUI.DrawTexture(iconRect, iconTex, ScaleMode.ScaleToFit);
            }
            else
            {
                GUI.color = count > 0
                    ? info.AccentColor
                    : new Color(info.AccentColor.r, info.AccentColor.g, info.AccentColor.b, 0.35f);
                GUI.DrawTexture(iconRect, whiteTex);
            }
            GUI.color = prevColor;

            // Right of logo: Element name (top) and active milestone x/3 or x/5 (bottom)
            float textX = hexRect.xMax + 8f * uiScale;
            float textW = Mathf.Max(40f, bodyRect.xMax - textX - 8f * uiScale);
            float halfH = bodyRect.height * 0.5f;

            nameStyle.normal.textColor = tier >= 5
                ? new Color(1.00f, 0.91f, 0.55f, 1f)
                : tier >= 3
                    ? new Color(0.98f, 0.96f, 0.90f, 1f)
                    : count > 0
                        ? new Color(0.90f, 0.93f, 0.97f, 0.96f)
                        : new Color(0.54f, 0.60f, 0.68f, 0.78f);

            Rect nameRect = new Rect(textX, bodyRect.y + 2f * uiScale, textW, halfH - 1f * uiScale);
            GUI.Label(nameRect, GameLanguage.Element(info.Element), nameStyle);

            milestoneStyle.normal.textColor = tier >= 5
                ? new Color(1.00f, 0.84f, 0.28f, 1f)
                : tier >= 3
                    ? new Color(0.95f, 0.74f, 0.44f, 1f)
                    : count > 0
                        ? new Color(0.68f, 0.76f, 0.85f, 0.95f)
                        : new Color(0.45f, 0.50f, 0.58f, 0.70f);

            Rect milestoneRect = new Rect(textX, bodyRect.y + halfH + 1f * uiScale, textW, halfH - 2f * uiScale);
            GUI.Label(milestoneRect, milestoneText, milestoneStyle);

            if (rowRect.Contains(mousePos))
            {
                hoveredRowIndex = idx;
                hoveredRect = rowRect;
            }

            currentY += rowHeight + rowSpacing;
        }

        if (hoveredRowIndex >= 0)
        {
            DrawTraitTooltip(hoveredRowIndex, hoveredRect, uiScale);
        }
    }

    private void DrawTraitTooltip(int idx, Rect anchorRect, float uiScale)
    {
        ElementDisplayInfo info = DisplayRows[idx];
        int count = GetCount(info.Element);
        string milestoneText = count < 3 ? $"{count}/3" : $"{count}/5";

        float pad = 10f * uiScale;
        float tipWidth = 248f * uiScale;
        float contentWidth = tipWidth - pad * 2f;

        float hTitle = 22f * uiScale;
        float hTier3 = Mathf.Max(18f * uiScale, tooltipLineStyle.CalcHeight(new GUIContent(info.Tier3Summary), contentWidth));
        float hTier5 = Mathf.Max(18f * uiScale, tooltipLineStyle.CalcHeight(new GUIContent(info.Tier5Summary), contentWidth));
        float tipHeight = pad * 2f + hTitle + 6f * uiScale + hTier3 + 4f * uiScale + hTier5;

        float tipX = anchorRect.xMax + 8f * uiScale;
        float tipY = Mathf.Clamp(anchorRect.y, 10f, Mathf.Max(10f, Screen.height - tipHeight - 10f));
        Rect tipRect = new Rect(tipX, tipY, tipWidth, tipHeight);

        GUI.DrawTexture(tipRect, tooltipBgTex, ScaleMode.StretchToFill);

        float y = tipRect.y + pad;
        tooltipTitleStyle.normal.textColor = info.AccentColor;
        GUI.Label(new Rect(tipRect.x + pad, y, contentWidth, hTitle), $"{GameLanguage.Element(info.Element)}  ({milestoneText})", tooltipTitleStyle);
        y += hTitle + 6f * uiScale;

        tooltipLineStyle.normal.textColor = count >= 3
            ? new Color(1.00f, 0.92f, 0.62f, 1f)
            : new Color(0.62f, 0.67f, 0.74f, 0.85f);
        GUI.Label(new Rect(tipRect.x + pad, y, contentWidth, hTier3), info.Tier3Summary, tooltipLineStyle);
        y += hTier3 + 4f * uiScale;

        tooltipLineStyle.normal.textColor = count >= 5
            ? new Color(1.00f, 0.86f, 0.34f, 1f)
            : new Color(0.62f, 0.67f, 0.74f, 0.85f);
        GUI.Label(new Rect(tipRect.x + pad, y, contentWidth, hTier5), info.Tier5Summary, tooltipLineStyle);
    }

    private static int GetDisplayTier(HeroElement element, int count)
    {
        if (ElementSynergyManager.Instance != null)
        {
            int activeTier = ElementSynergyManager.Instance.GetActiveTier(element);
            if (activeTier > 0) return activeTier;
        }

        if (count >= 5) return 5;
        if (count >= 3) return 3;
        return 0;
    }

    private static Texture2D MakeSolidTexture(Color color)
    {
        Texture2D tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        tex.SetPixel(0, 0, color);
        tex.Apply();
        tex.hideFlags = HideFlags.HideAndDontSave;
        return tex;
    }

    private static Texture2D MakeCardTexture(Color fill, Color border)
    {
        const int w = 64;
        const int h = 32;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                bool isBorder = x == 0 || x == w - 1 || y == 0 || y == h - 1;
                if (isBorder)
                {
                    tex.SetPixel(x, y, border);
                }
                else
                {
                    float grad = 0.92f + 0.14f * (y / (float)h);
                    tex.SetPixel(x, y, new Color(
                        Mathf.Clamp01(fill.r * grad),
                        Mathf.Clamp01(fill.g * grad),
                        Mathf.Clamp01(fill.b * grad),
                        fill.a
                    ));
                }
            }
        }

        tex.Apply();
        tex.hideFlags = HideFlags.HideAndDontSave;
        return tex;
    }

    private static Texture2D MakeHexBadgeTexture(Color fill, Color border)
    {
        const int size = 64;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        float half = (size - 1) * 0.5f;
        float outerRadius = 0.92f;
        float innerRadius = 0.77f;
        const float sqrt3Half = 0.8660254f;

        for (int y = 0; y < size; y++)
        {
            float ny = (y - half) / half;
            for (int x = 0; x < size; x++)
            {
                float nx = (x - half) / half;
                // Pointy-top hexagon signed distance approximation
                float ax = Mathf.Abs(nx);
                float ay = Mathf.Abs(ny);
                float hexDist = Mathf.Max(ax, ax * 0.5f + ay * sqrt3Half);

                if (hexDist > outerRadius + 0.04f)
                {
                    tex.SetPixel(x, y, Color.clear);
                }
                else if (hexDist > innerRadius)
                {
                    float alpha = 1f - Mathf.SmoothStep(outerRadius - 0.03f, outerRadius + 0.04f, hexDist);
                    float bevel = 0.88f + 0.22f * ((ny + 1f) * 0.5f);
                    tex.SetPixel(x, y, new Color(
                        Mathf.Clamp01(border.r * bevel),
                        Mathf.Clamp01(border.g * bevel),
                        Mathf.Clamp01(border.b * bevel),
                        border.a * alpha
                    ));
                }
                else
                {
                    float grad = 0.82f + 0.28f * ((ny + 1f) * 0.5f);
                    tex.SetPixel(x, y, new Color(
                        Mathf.Clamp01(fill.r * grad),
                        Mathf.Clamp01(fill.g * grad),
                        Mathf.Clamp01(fill.b * grad),
                        fill.a
                    ));
                }
            }
        }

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
