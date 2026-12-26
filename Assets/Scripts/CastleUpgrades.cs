using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class CastleUpgrades : MonoBehaviour
{
    [SerializeField] private Player player;
    [SerializeField] private CastleGarrison garrisonPrefab;
    [SerializeField] private Button castleButton;
    [SerializeField] private Button archerButton;
    [Header("First login guide")]
    [SerializeField] private Button battleButton;
    [SerializeField] private Button replayButton;
    [SerializeField] private Button skillsButton;
    [SerializeField] private RectTransform inventoryGuideTarget;
    [SerializeField] private RectTransform settingsGuideTarget;
    [SerializeField] private RectTransform calendarGuideTarget;
    [Header("Status")]
    [SerializeField] private TMP_Text castleLabel;
    [SerializeField] private TMP_Text archerLabel;
    [SerializeField] private TMP_Text castleCost;
    [SerializeField] private TMP_Text archerCost;
    [SerializeField] private TMP_Text healthLabel;
    [SerializeField] private Image healthBar;
    [SerializeField] private TMP_Text manaLabel;
    [SerializeField] private Image manaBar;
    [SerializeField] private float manaRegenPerSecond = 10f;

    public static CastleUpgrades ActiveCastle { get; private set; }

    [Header("Lobby artwork")]
    [SerializeField] internal Sprite closeIcon;
    [SerializeField] internal Sprite heroBanner;
    [SerializeField] internal Color heroBannerTint = new Color(0.74f, 0.67f, 0.11f, 1f);
    [SerializeField] internal Sprite reviewButton;
    [SerializeField] internal Sprite portraitFrame;
    [SerializeField] internal Sprite heroInfoFrame;
    [SerializeField] internal RectTransform heroSlots;

    private Image experienceBar;
    private TMP_Text levelLabel;
    private CastleGarrison garrison;
    private bool deployed;
    private float missingHealth;
    private float itemShield;
    private float missingMana;

    public Player Owner => player;
    public float MaxHealth => player != null ? DefenseProgression.CastleHealth(player.CastlePurchases) : 100f;
    public float Health => Mathf.Max(0f, MaxHealth - missingHealth);
    public event System.Action Defeated;
    public float MaxMana => player != null
        ? DefenseProgression.CastleMaxMana(player.CastlePurchases, player.WonWaves)
        : DefenseProgression.StartingCastleMana;
    public float EffectiveManaRegen => DefenseProgression.CastleManaRegen(MaxMana, manaRegenPerSecond);
    public float Mana => Mathf.Max(0f, MaxMana - missingMana);
    public CastleGarrison Garrison => garrison;
    internal Button BattleButton => battleButton;
    internal Button ReplayButton => replayButton;

    private void Awake()
    {
        ActiveCastle = this;
    }

    private void Start()
    {
        ActiveCastle = this;
        if (castleButton != null) castleButton.interactable = false;
        if (archerButton != null) archerButton.interactable = false;
        if (player == null || !player.IsReady || garrisonPrefab == null) return;

        BindStatusBars();
        garrison = Instantiate(garrisonPrefab, transform.position, Quaternion.identity);
        // Keep the garrison in the castle's scene, independent of the tower artwork's scale.
        garrison.transform.SetParent(transform, true);
        if (castleButton != null) castleButton.onClick.AddListener(BuyCastleUpgrade);
        if (archerButton != null) archerButton.onClick.AddListener(BuyArcherUpgrade);
        garrison.Owner = player;
        var lobby = gameObject.AddComponent<CastleLobby>();
        lobby.Initialize(this, experienceBar);
        player.EconomyChanged += Refresh;
        GameLanguage.Changed += RefreshCaptions;
        Refresh();
        RestoreHealth();
        RestoreMana();
        lobby.InitializeGuide(battleButton, replayButton, castleButton, archerButton,
            skillsButton, inventoryGuideTarget, settingsGuideTarget, calendarGuideTarget);
    }

#if UNITY_EDITOR
    [ContextMenu("Test/Preview first login")]
    private void PreviewFirstLogin()
    {
        if (Application.isPlaying && TryGetComponent<CastleLobby>(out var lobby))
            lobby.PreviewGuide();
    }
#endif

    private void Update()
    {
        if (missingMana > 0f && CastleLobby.IsLobbyModeActive)
        {
            missingMana = 0f;
            RefreshMana();
        }
        else if (missingMana > 0f && EffectiveManaRegen > 0f)
        {
            missingMana = Mathf.Max(0f, missingMana - EffectiveManaRegen * Time.deltaTime);
            RefreshMana();
        }
    }

    private void OnDestroy()
    {
        if (ActiveCastle == this) ActiveCastle = null;
        GameLanguage.Changed -= RefreshCaptions;
        if (player != null) player.EconomyChanged -= Refresh;
        if (castleButton != null) castleButton.onClick.RemoveListener(BuyCastleUpgrade);
        if (archerButton != null) archerButton.onClick.RemoveListener(BuyArcherUpgrade);
    }

    private void BuyCastleUpgrade()
    {
        if (player != null && player.TryUpgradeCastle() && Round1Settings.Instance != null)
            Round1Settings.Instance.PlayClick();
    }

    private void BuyArcherUpgrade()
    {
        if (player != null && player.TryUpgradeArchers() && Round1Settings.Instance != null)
            Round1Settings.Instance.PlayClick();
    }

    public void TakeDamage(float amount)
    {
        if (amount <= 0f || Health <= 0f || player == null || !player.IsReady) return;
        amount *= 1f - Defender.GetTotalDamageReduction();
        amount = player.ApplySkillBonus(PlayerSkill.CastleDamageTaken, amount);
        float absorbed = Mathf.Min(itemShield, amount);
        itemShield -= absorbed;
        amount -= absorbed;
        if (amount <= 0) return;
        missingHealth = Mathf.Min(MaxHealth, missingHealth + amount);
        if (Health <= 0f)
        {
            if (player.TriggerProtection("phoenix")) missingHealth = MaxHealth * .6f;
        }
        else if (Health <= MaxHealth * .35f && player.TriggerProtection("repair-kit"))
            missingHealth = Mathf.Max(0, missingHealth - MaxHealth * .3f);
        RefreshHealth();
        // Phoenix gets the first chance to revive the castle on a lethal hit.
        if (Health <= 0f) Defeated?.Invoke();
    }

    public void RestoreHealth()
    {
        missingHealth = 0f;
        itemShield = Player.HasEffect("fortress-crest") ? MaxHealth * .25f : 0f;
        RefreshHealth();
    }

#if UNITY_EDITOR
    internal void ForceDefeatForTest()
    {
        missingHealth = MaxHealth;
        RefreshHealth();
        Defeated?.Invoke();
    }
#endif
    public void Heal(float amount)
    {
        if (amount <= 0f || Health <= 0f || player == null || !player.IsReady) return;
        missingHealth = Mathf.Max(0f, missingHealth - amount);
        RefreshHealth();
    }

    public bool HasEnoughMana(float amount)
    {
        return amount <= 0f || Mana >= amount;
    }

    public bool TrySpendMana(float amount)
    {
        if (amount <= 0f) return true;
        if (Mana < amount) return false;
        missingMana = Mathf.Min(MaxMana, missingMana + amount);
        RefreshMana();
        return true;
    }

    public void GainMana(float amount)
    {
        if (amount <= 0f) return;
        missingMana = Mathf.Max(0f, missingMana - amount);
        RefreshMana();
    }

    public void RestoreMana()
    {
        missingMana = 0f;
        RefreshMana();
        if (garrison != null) garrison.RestoreAllHeroManaFull();
    }

    private void BindStatusBars()
    {
        // The editable Round 1 HUD has been rebuilt with new scene object IDs.
        Canvas canvas = castleButton.GetComponentInParent<Canvas>().rootCanvas;
        foreach (var child in canvas.GetComponentsInChildren<RectTransform>(true))
        {
            if (child.name != "Status_bar") continue;
            healthBar = child.Find("Blackbar_HP/HP_bar").GetComponent<Image>();
            healthLabel = child.Find("Blackbar_HP/HP_value").GetComponent<TMP_Text>();
            ConfigureStatusValueLabel(healthLabel, 190f);
            Transform mpBarTransform = child.Find("Blackbar_MP/MP_bar");
            if (mpBarTransform != null) manaBar = mpBarTransform.GetComponent<Image>();
            Transform mpValueTransform = child.Find("Blackbar_MP/MP_value");
            if (mpValueTransform != null)
            {
                manaLabel = mpValueTransform.GetComponent<TMP_Text>();
                ConfigureStatusValueLabel(manaLabel, 190f);
            }
            levelLabel = child.Find("Blackbar_Level/Level_value").GetComponent<TMP_Text>();
            ConfigureStatusValueLabel(levelLabel, 120f);
            experienceBar = child.Find("Blackbar_Level/Level_bar").GetComponent<Image>();
            experienceBar.transform.parent.GetComponent<Image>().color = Color.black;
            break;
        }
        SetHorizontalFill(healthBar);
        SetHorizontalFill(manaBar);
        SetHorizontalFill(experienceBar);
    }

    private static void ConfigureStatusValueLabel(TMP_Text label, float preferredWidth)
    {
        if (label == null) return;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.overflowMode = TextOverflowModes.Overflow;
        label.alignment = TextAlignmentOptions.MidlineRight;
        float maxSize = label.fontSize > 0f ? label.fontSize : 28f;
        label.enableAutoSizing = true;
        label.fontSizeMax = maxSize;
        label.fontSizeMin = 16f;

        RectTransform rt = label.rectTransform;
        if (rt != null)
        {
            float oldWidth = rt.sizeDelta.x;
            float newWidth = Mathf.Max(oldWidth, preferredWidth);
            float newHeight = Mathf.Max(rt.sizeDelta.y, 38f);
            float widthDelta = newWidth - oldWidth;
            rt.sizeDelta = new Vector2(newWidth, newHeight);
            if (widthDelta > 0.01f)
            {
                // Shift left so the right edge stays pinned regardless of pivot.
                rt.anchoredPosition = new Vector2(rt.anchoredPosition.x - widthDelta * (1f - rt.pivot.x), rt.anchoredPosition.y);
            }
        }
    }

    private static void SetHorizontalFill(Image bar)
    {
        if (!bar) return;
        bar.type = Image.Type.Filled;
        bar.fillMethod = Image.FillMethod.Horizontal;
        bar.fillOrigin = (int)Image.OriginHorizontal.Left;
    }

    private void RefreshHealth()
    {
        if (healthLabel != null)
            healthLabel.text = Mathf.CeilToInt(Health).ToString();
        if (healthBar != null)
            healthBar.fillAmount = MaxHealth > 0f ? Health / MaxHealth : 0f;
    }

    private void RefreshMana()
    {
        if (manaLabel != null)
            manaLabel.text = Mathf.FloorToInt(Mana).ToString();
        if (manaBar != null)
            manaBar.fillAmount = MaxMana > 0f ? Mathf.Clamp01(Mana / MaxMana) : 0f;
    }

    private void Refresh()
    {
        if (levelLabel) levelLabel.text = player.PlayerLevel.ToString();
        if (experienceBar) experienceBar.fillAmount = (float)player.Experience / player.NextLevelExperience;
        int castle = player.CastlePurchases;
        int archers = player.ArcherPurchases;
        long castlePrice = DefenseProgression.CastlePrice(castle);
        long archerPrice = DefenseProgression.ArcherPrice(archers);

        if (castleButton != null) castleButton.interactable = player.Coin >= castlePrice;
        if (archerButton != null) archerButton.interactable = player.Coin >= archerPrice;

        bool highlight = deployed;
        deployed = true;

        if (garrison != null)
            garrison.Deploy(castle, archers, highlight);

        RefreshCaptions();
        RefreshHealth();
        RefreshMana();
    }

    private void RefreshCaptions()
    {
        int castle = player.CastlePurchases;
        int archers = player.ArcherPurchases;
        if (castleLabel) castleLabel.text = GameLanguage.Pick("Nâng cấp thành", "Upgrade Castle");
        if (archerLabel) archerLabel.text = GameLanguage.Pick("Nâng cấp cung thủ", "Upgrade Archer");
        if (castleCost) castleCost.text = $"{GameLanguage.Pick("Cấp ", "Lv.")}{DefenseProgression.CastleLevel(castle)}    {GameLanguage.Number(DefenseProgression.CastlePrice(castle))} G";
        int count = DefenseProgression.ArcherCount(archers);
        string target = count < DefenseProgression.MaxArchers
            ? $"{count}/{DefenseProgression.MaxArchers}"
            : $"#{DefenseProgression.NextTrainedArcherSlot(archers) + 1}";
        if (archerCost) archerCost.text = $"{target}    {GameLanguage.Number(DefenseProgression.ArcherPrice(archers))} G";
    }
}
