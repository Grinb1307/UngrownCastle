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

    public float MaxHealth => DefenseProgression.CastleHealth(player.CastlePurchases);
    public float Health => Mathf.Max(0, MaxHealth - missingHealth);

    private void Start()
    {
        castleButton.interactable = archerButton.interactable = false;
        if (!player.IsReady) return;

        garrison = Instantiate(garrisonPrefab, transform.position, Quaternion.identity);
        // Keep the garrison in the castle's scene, independent of the tower artwork's scale.
        garrison.transform.SetParent(transform, true);
        castleButton.onClick.AddListener(BuyCastleUpgrade);
        archerButton.onClick.AddListener(BuyArcherUpgrade);
        player.EconomyChanged += Refresh;
        Refresh();
    }

    private void OnDestroy()
    {
        if (player != null) player.EconomyChanged -= Refresh;
        if (castleButton != null) castleButton.onClick.RemoveListener(BuyCastleUpgrade);
        if (archerButton != null) archerButton.onClick.RemoveListener(BuyArcherUpgrade);
    }

    private void BuyCastleUpgrade() => player.TryUpgradeCastle();
    private void BuyArcherUpgrade() => player.TryUpgradeArchers();

    public void TakeDamage(float amount)
    {
        if (amount <= 0 || !player.IsReady) return;
        missingHealth = Mathf.Min(MaxHealth, missingHealth + amount);
        RefreshHealth();
    }

    public void RestoreHealth()
    {
        missingHealth = 0;
        RefreshHealth();
    }

    private void RefreshHealth()
    {
        healthLabel.text = Mathf.CeilToInt(Health).ToString();
        healthBar.fillAmount = Health / MaxHealth;
    }

    private void Refresh()
    {
        int castle = player.CastlePurchases;
        int archers = player.ArcherPurchases;
        long castlePrice = DefenseProgression.CastlePrice(castle);
        long archerPrice = DefenseProgression.ArcherPrice(archers);
        castleButton.interactable = player.Coin >= castlePrice;
        archerButton.interactable = player.Coin >= archerPrice;

        if (castle == lastCastlePurchases && archers == lastArcherPurchases) return;
        lastCastlePurchases = castle;
        lastArcherPurchases = archers;
        garrison.Deploy(castle, archers);
        castleLabel.text = $"Upgrade Castle\n<size=80%>Lv.{castle + 1}   {castlePrice:N0} G</size>";
        int count = DefenseProgression.ArcherCount(archers);
        int nextArcher = (archers - DefenseProgression.RecruitmentUpgrades) % DefenseProgression.MaxArchers + 1;
        archerLabel.text = count < DefenseProgression.MaxArchers
            ? $"Upgrade Archer\n<size=80%>{count}/20   {archerPrice:N0} G</size>"
            : $"Train Archer\n<size=80%>#{nextArcher}   {archerPrice:N0} G</size>";
        RefreshHealth();
    }
}
