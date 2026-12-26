using System;
using UnityEngine;
using UnityEngine.UI;

public sealed class WaveClearPopup : MonoBehaviour
{
    [SerializeField] private GameObject winBanner, loseBanner;
    [SerializeField] private Text title;
    [SerializeField] private Text level;
    [SerializeField] private Text gold;
    [SerializeField] private Text experience;
    [SerializeField] private Image experienceIcon;
    [SerializeField] private Sprite diamondSprite;
    [SerializeField] private Text loot;
    [SerializeField] private Image lootIcon;
    [SerializeField] private Text goldLabel, experienceLabel, continueLabel;
    [SerializeField] private Button continueButton;
    private WaveResult result;
    private int secondsLeft;

    private void OnDestroy() => GameLanguage.Changed -= Refresh;

    public void Show(WaveResult result, bool autoAdvance, Action<bool> onContinue)
    {
        this.result = result;
        winBanner.SetActive(result.Won);
        loseBanner.SetActive(!result.Won);
        if (result.Diamonds.HasValue)
        {
            experienceIcon.sprite = diamondSprite;
            experienceIcon.rectTransform.sizeDelta = new Vector2(64f, 54f);
        }
        title.color = result.Won ? new Color(.255f, .126f, .035f) : Color.white;
        bool hasLoot = result.Won && !string.IsNullOrEmpty(result.Loot);
        loot.gameObject.SetActive(hasLoot);
        if (hasLoot)
        {
            // Reserve extra space only for victories with an item.
            var panel = (RectTransform)transform;
            panel.sizeDelta += Vector2.up * 48f;
            ((RectTransform)continueButton.transform).anchoredPosition += Vector2.down * 44f;
            lootIcon.sprite = Resources.Load<Sprite>("WaveDrops/" + result.Loot);
            lootIcon.enabled = lootIcon.sprite != null;
        }
        GameLanguage.Changed += Refresh;
        secondsLeft = autoAdvance && result.Won ? 5 : 0;
        Refresh();
        continueButton.onClick.AddListener(() => onContinue(false));
        if (secondsLeft > 0) StartCoroutine(CountDown(onContinue));
    }

    private System.Collections.IEnumerator CountDown(Action<bool> onContinue)
    {
        while (secondsLeft > 0)
        {
            yield return new WaitForSeconds(1f);
            if (!Player.HasEffect(ItemCatalog.AutoBattle))
            {
                secondsLeft = 0;
                Refresh();
                yield break;
            }
            secondsLeft--;
            if (secondsLeft > 0) Refresh();
        }
        onContinue(true);
    }

    private void Refresh()
    {
        goldLabel.text = GameLanguage.Pick("VÀNG", "GOLD");
        experienceLabel.text = result.Diamonds.HasValue
            ? GameLanguage.Pick("KIM CƯƠNG", "DIAMONDS")
            : GameLanguage.Pick("KINH NGHIỆM", "EXPERIENCE");
        continueLabel.text = GameLanguage.Pick("Tiếp tục", "Continue");
        title.text = result.Won
            ? (result.SkippedWaves > 0
                ? GameLanguage.Pick($"Đã vượt đợt {result.Wave}! (+{result.SkippedWaves} wave)", $"Wave {result.Wave} cleared! (+{result.SkippedWaves} waves)")
                : GameLanguage.Pick($"Đã vượt đợt {result.Wave}!", $"Wave {result.Wave} cleared!"))
            : GameLanguage.Pick("Thua", "Lose");
        level.text = result.Level > result.PreviousLevel
            ? $"{GameLanguage.Pick("Lên cấp!", "Level up!")}   {result.PreviousLevel} > {result.Level}"
            : $"{GameLanguage.Pick("Cấp người chơi", "Player level")} {result.Level}";
        if (secondsLeft > 0)
        {
            level.text += GameLanguage.Pick($"   Đợt tiếp theo sau {secondsLeft}s", $"   Next wave in {secondsLeft}s");
            continueLabel.text = GameLanguage.Pick("Về sảnh", "Return to lobby");
        }
        gold.text = $"+{GameLanguage.Number(result.Gold)}";
        experience.text = $"+{GameLanguage.Number(result.Diamonds ?? result.Experience)}";
        if (!loot.gameObject.activeSelf) return;

        loot.text = $"+1  {HeroMarket.ItemName(result.Loot)}";
        // Center the icon and localized text together, even when the name changes.
        float width = Mathf.Min(loot.preferredWidth + 8f, 490f);
        loot.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
        var position = loot.rectTransform.anchoredPosition;
        position.x = lootIcon.enabled ? (lootIcon.rectTransform.rect.width + 10f) / 2f : 0f;
        loot.rectTransform.anchoredPosition = position;
    }
}
