using System;
using System.Globalization;
using TMPro;
using UnityEngine;

// Scene labels are bound by reference, including labels on initially hidden panels.
public sealed class GameLanguage : MonoBehaviour
{
    [Serializable]
    private class Caption
    {
        public TMP_Text target;
        public string vi, en;
    }

    [SerializeField] private Caption[] captions;
    public static bool Vietnamese { get; private set; } = true;
    public static event Action Changed;
    public static string Pick(string vi, string en) => Vietnamese ? vi : en;

    public static CultureInfo Culture => CultureInfo.GetCultureInfo(Pick("vi-VN", "en-US"));
    public static string Number(long value) => value.ToString("N0", Culture);
    public static string Format(FormattableString value) => value.ToString(Culture);

    public static void Select(bool vietnamese)
    {
        Vietnamese = vietnamese;
        Changed?.Invoke();
    }

    private void OnEnable()
    {
        Changed += Refresh;
        Refresh();
    }

    private void OnDisable() => Changed -= Refresh;

    private void Refresh()
    {
        foreach (var entry in captions)
        {
            var label = entry.target;
            if (!label) continue;
            label.fontSizeMax = label.enableAutoSizing ? label.fontSizeMax : label.fontSize;
            label.fontSizeMin = Mathf.Min(10f, label.fontSizeMax);
            label.enableAutoSizing = true;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.text = Pick(entry.vi, entry.en);
        }
    }

    public static string HeroName(string id) => id switch
    {
        "Hunter" => Pick("Thợ săn", "Hunter"),
        "Archer" => Pick("Cung thủ", "Archer"),
        "Elf" => Pick("Tinh linh", "Elf"),
        "FireMage" => Pick("Pháp sư lửa", "Fire Mage"),
        "IceMage" => Pick("Pháp sư băng", "Ice Mage"),
        "Ice Socceress" => Pick("Phù thủy băng", "Ice Sorceress"),
        "Bazooka Man" => Pick("Pháo thủ", "Bazooka Man"),
        "Slinger" => Pick("Lính phóng lao", "Slinger"),
        "Druid" => Pick("Tu sĩ rừng", "Druid"),
        "Goblin" => Pick("Yêu tinh", "Goblin"),
        _ => id
    };

    public static string Element(HeroElement element) => element switch
    {
        HeroElement.Fire => Pick("Hỏa", "Fire"),
        HeroElement.Ice => Pick("Băng", "Ice"),
        HeroElement.Lightning => Pick("Điện", "Lightning"),
        HeroElement.Poison => Pick("Độc", "Poison"),
        HeroElement.Summon => Pick("Triệu hồi", "Summon"),
        _ => Pick("Không hệ", "None")
    };
}
