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

    private CastleGarrison garrison;
    private int lastCastlePurchases = -1;
    private int lastArcherPurchases = -1;
    private float missingHealth;

    public float MaxHealth => player != null ? DefenseProgression.CastleHealth(player.CastlePurchases) : 100f;
    public float Health => Mathf.Max(0f, MaxHealth - missingHealth);
    public CastleGarrison Garrison => garrison;

    private void Start()
    {
        if (castleButton != null) castleButton.interactable = false;
        if (archerButton != null) archerButton.interactable = false;
        if (player == null || !player.IsReady || garrisonPrefab == null) return;

        garrison = Instantiate(garrisonPrefab, transform.position, Quaternion.identity);
        // Keep the garrison in the castle's scene, independent of the tower artwork's scale.
        garrison.transform.SetParent(transform, true);
        if (castleButton != null) castleButton.onClick.AddListener(BuyCastleUpgrade);
        if (archerButton != null) archerButton.onClick.AddListener(BuyArcherUpgrade);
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

    private void RefreshHealth()
    {
        if (healthLabel != null)
            healthLabel.text = Mathf.CeilToInt(Health).ToString();
        if (healthBar != null)
            healthBar.fillAmount = MaxHealth > 0f ? Health / MaxHealth : 0f;
    }

    private void Refresh()
    {
        int castle = player.CastlePurchases;
        int archers = player.ArcherPurchases;
        long castlePrice = DefenseProgression.CastlePrice(castle);
        long archerPrice = DefenseProgression.ArcherPrice(archers);

        if (castleButton != null) castleButton.interactable = player.Coin >= castlePrice;
        if (archerButton != null) archerButton.interactable = player.Coin >= archerPrice;

        if (castle == lastCastlePurchases && archers == lastArcherPurchases) return;
        bool highlight = lastCastlePurchases >= 0;
        lastCastlePurchases = castle;
        lastArcherPurchases = archers;

        if (garrison != null)
            garrison.Deploy(castle, archers, highlight);

        if (castleLabel != null)
        {
            int castleLevel = DefenseProgression.CastleLevel(castle);
            int heroes = DefenseProgression.HeroCapacity(castle);
            castleLabel.text =
                $"Upgrade Castle  Lv.{castleLevel}\n<size=78%>{castlePrice:N0} G   {heroes}/{DefenseProgression.MaxHeroes} Heroes</size>";
        }

        if (archerLabel != null)
        {
            int count = DefenseProgression.ArcherCount(archers);
            int archerLevel = DefenseProgression.ArcherLevel(archers);
            if (count < DefenseProgression.MaxArchers)
            {
                int gain = DefenseProgression.NextRecruitmentGain(archers);
                archerLabel.text =
                    $"Upgrade Archer  {count}/{DefenseProgression.MaxArchers}\n<size=78%>+{gain} Archer   {archerPrice:N0} G</size>";
            }
            else
            {
                int nextSlot = DefenseProgression.NextTrainedArcherSlot(archers);
                int nextRank = DefenseProgression.TrainingRank(archers, nextSlot) + 1;
                string nextColor = DefenseProgression.HairTierName(nextRank);
                archerLabel.text =
                    $"Upgrade Archer  Lv.{archerLevel}\n<size=78%>#{nextSlot + 1} {nextColor}   {archerPrice:N0} G</size>";
            }
        }

        RefreshHealth();
    }
}
