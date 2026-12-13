using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class CastleUpgrades : MonoBehaviour
{
    [SerializeField] private Player player;
    [SerializeField] private CastleGarrison garrisonPrefab;
    [SerializeField] private Button castleButton;
    [SerializeField] private Button archerButton;
    [SerializeField] private TMP_Text castleLabel;
    [SerializeField] private TMP_Text archerLabel;
    [SerializeField] private TMP_Text healthLabel;
    [SerializeField] private Image healthBar;

    private Image experienceBar;
    private TMP_Text levelLabel;
    private CastleGarrison garrison;
    private bool deployed;
    private TMP_Text castleCost;
    private TMP_Text archerCost;
    private float missingHealth;

    public Player Owner => player;
    public float MaxHealth => player != null ? DefenseProgression.CastleHealth(player.CastlePurchases) : 100f;
    public float Health => Mathf.Max(0f, MaxHealth - missingHealth);
    public CastleGarrison Garrison => garrison;

    private void Start()
    {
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
        gameObject.AddComponent<CastleLobby>().Initialize(this, experienceBar);
        castleCost = SplitLabel(castleLabel, "Upgrade Castle");
        archerCost = SplitLabel(archerLabel, "Upgrade Archer");
        player.EconomyChanged += Refresh;
        Refresh();
    }

    private void OnDestroy()
    {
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
        if (amount <= 0f || player == null || !player.IsReady) return;
        missingHealth = Mathf.Min(MaxHealth, missingHealth + amount);
        RefreshHealth();
    }

    public void RestoreHealth()
    {
        missingHealth = 0f;
        RefreshHealth();
    }

    public void Heal(float amount)
    {
        if (amount <= 0f || player == null || !player.IsReady) return;
        missingHealth = Mathf.Max(0f, missingHealth - amount);
        RefreshHealth();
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
            levelLabel = child.Find("Blackbar_Level/Level_value").GetComponent<TMP_Text>();
            experienceBar = child.Find("Blackbar_Level/Level_bar").GetComponent<Image>();
            experienceBar.transform.parent.GetComponent<Image>().color = Color.black;
            break;
        }
        SetHorizontalFill(healthBar);
        SetHorizontalFill(experienceBar);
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

        if (castleCost) castleCost.text = $"Lv.{DefenseProgression.CastleLevel(castle)}    {castlePrice:N0} G";
        int count = DefenseProgression.ArcherCount(archers);
        string target = count < DefenseProgression.MaxArchers
            ? $"{count}/{DefenseProgression.MaxArchers}"
            : $"#{DefenseProgression.NextTrainedArcherSlot(archers) + 1}";
        if (archerCost) archerCost.text = $"{target}    {archerPrice:N0} G";

        RefreshHealth();
    }

    private static TMP_Text SplitLabel(TMP_Text title, string caption)
    {
        if (!title) return null;
        TMP_Text cost = Instantiate(title, title.transform.parent);
        cost.name = caption + " cost";
        SetBand(title, .53f, .94f, 23);
        SetBand(cost, .08f, .48f, 18);
        title.text = caption;
        cost.color = new Color(1f, .85f, .48f);
        return cost;
    }

    private static void SetBand(TMP_Text label, float bottom, float top, float maxSize)
    {
        label.rectTransform.anchorMin = new Vector2(.04f, bottom);
        label.rectTransform.anchorMax = new Vector2(.96f, top);
        label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;
        label.margin = Vector4.zero;
        label.alignment = TextAlignmentOptions.Center;
        label.enableAutoSizing = true;
        label.fontSizeMin = 8;
        label.fontSizeMax = maxSize;
        label.raycastTarget = false;
    }
}
