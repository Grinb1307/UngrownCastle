using UnityEngine;
using TMPro;
using UnityEngine.UI;

public class PlayerSkillsPanelController : MonoBehaviour
{
    [SerializeField] private Player player;
    [SerializeField] private TMP_Text skillPointsText;
    private int selectedSkillIndex = -1;
    [SerializeField] private TMP_Text skillInfoText;
    [SerializeField] private Button levelButton;
    [SerializeField] private string[] skillDescriptions;
    private readonly (string vi, string en)[] skillNames =
    {
        ("Vàng thưởng", "Gold earned"),
        ("Kinh nghiệm", "Experience gained"),
        ("Thời gian hồi chiêu", "Skill cooldown"),
        ("Sát thương đánh thường", "Basic attack damage"),
        ("Tỉ lệ chí mạng", "Critical chance"),
        ("Sát thương thành nhận", "Castle damage taken"),
        ("Tốc đánh", "Attack speed"),
        ("Sát thương tướng", "Hero damage"),
        ("Sát thương lính triệu hồi nhận", "Summon damage taken")
    };

    public void SelectSkill(int index)
    {
        if (index < 0 || index >= skillNames.Length) return;

        selectedSkillIndex = index;
        RefreshSkillUI();

    }


    // Start is called once before the first execution of Update after the MonoBehaviour is created
    private void Start()
    {
        RefreshSkillUI();
    }

    private void OnEnable()
    {
        if (player == null) return;
        player.EconomyChanged += RefreshSkillUI;
        GameLanguage.Changed += RefreshSkillUI;
        RefreshSkillUI();

    }

    private void OnDisable()
    {
        GameLanguage.Changed -= RefreshSkillUI;
        if (player == null) return;

        player.EconomyChanged -= RefreshSkillUI;
    }

    private void RefreshSkillUI()
    {
        if (player == null || !player.IsReady || skillPointsText == null || skillInfoText == null || levelButton == null) return;

        skillInfoText.enableAutoSizing = true;
        skillInfoText.fontSizeMin = 12;
        skillPointsText.text = $"SP: {player.SkillPoints}";

        levelButton.interactable = player.CanUpgradeSkill(selectedSkillIndex);
        if (selectedSkillIndex < 0)
        {
            skillInfoText.text = GameLanguage.Pick("Chọn kỹ năng", "Select a skill");
            return;
        }

        int level = player.GetSkillLevel(selectedSkillIndex);
        float bonus = player.GetSkillBonus(selectedSkillIndex);
        string bonusText = bonus.ToString("+0.#;-0.#;0", GameLanguage.Culture);
        string unit = selectedSkillIndex == 4 ? GameLanguage.Pick(" điểm %", " pp") : "%";
        string maxText = level >= Player.MaxSkillLevel ? GameLanguage.Pick(" (Tối đa)", " (MAX)") : "";
        var skill = skillNames[selectedSkillIndex];
        skillInfoText.text =
            $"{GameLanguage.Pick(skill.vi, skill.en)}\n" +
            $"{GameLanguage.Pick("Cấp", "Level")} {level}/{Player.MaxSkillLevel}{maxText} " +
            $"<color=#A8FF35>{bonusText}{unit}</color>";
    }

    public void UpgradeSelectedSkill()
    {
        if (player == null || selectedSkillIndex < 0) return;

        bool success = player.TryUpgradeSkill(selectedSkillIndex);

        if (success)
        {
            Debug.Log($"Upgrade {skillNames[selectedSkillIndex].en} successfully!");
        }
    }
    // Update is called once per frame
    void Update()
    {

    }


}
