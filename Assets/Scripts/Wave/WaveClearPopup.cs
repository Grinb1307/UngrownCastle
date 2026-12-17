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
    [SerializeField] private Text loot;
    [SerializeField] private Text goldLabel, experienceLabel, continueLabel;
    [SerializeField] private Button continueButton;
    private WaveResult result;

    private void OnDestroy() => GameLanguage.Changed -= Refresh;

    public void Show(WaveResult result, Action onContinue)
    {
        this.result = result;
        winBanner.SetActive(result.Won);
        loseBanner.SetActive(!result.Won);
        title.color = result.Won ? new Color(.255f, .126f, .035f) : Color.white;
        GameLanguage.Changed += Refresh;
        Refresh();
        continueButton.onClick.AddListener(onContinue.Invoke);
    }

    private void Refresh()
    {
        goldLabel.text = GameLanguage.Pick("VÀNG", "GOLD");
        experienceLabel.text = GameLanguage.Pick("KINH NGHIỆM", "EXPERIENCE");
        continueLabel.text = GameLanguage.Pick("Tiếp tục", "Continue");
        title.text = result.Won
            ? GameLanguage.Pick($"Đã vượt đợt {result.Wave}!", $"Wave {result.Wave} cleared!")
            : GameLanguage.Pick("Thua", "Lose");
        level.text = result.Level > result.PreviousLevel
            ? $"{GameLanguage.Pick("Lên cấp!", "Level up!")}   {result.PreviousLevel} > {result.Level}"
            : $"{GameLanguage.Pick("Cấp người chơi", "Player level")} {result.Level}";
        gold.text = $"+{GameLanguage.Number(result.Gold)}";
        experience.text = $"+{GameLanguage.Number(result.Experience)}";
        loot.gameObject.SetActive(result.Loot != null);
        if (result.Loot != null) loot.text = HeroMarket.ItemName(result.Loot);
    }
}
