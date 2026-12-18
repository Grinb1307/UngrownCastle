using UnityEngine;

public class MilitaryBandM : Heroes
{
    protected override HeroElement DefaultElements => HeroElement.None;
    public override bool HasActiveSkill => false;
    protected override bool ConsumesCastleMana => false;
    public override string SkillDetails => GameLanguage.Vietnamese
        ? GameLanguage.Format($"<b>Khúc quân hành</b>\nNội tại: Tăng {bonusGoldPercent:P0} Vàng nhận được.")
        : GameLanguage.Format($"<b>War March</b>\nPassive: Increases Gold earned by {bonusGoldPercent:P0}.");

    [Header("Military Band (M) Support")]
    [SerializeField] private float bonusGoldPercent = 0.40f;

    public MilitaryBandM()
    {
        elements = HeroElement.None;
        damage = 0f;
        attackSpeed = 0f;
        critChance = 0f;
        critMultiplier = 1f;
        maxMana = 100f;
        manaRegen = 0f;
        attackRange = 0f;
    }

    public static float GetTotalBonusGoldMultiplier()
    {
        MilitaryBandM[] bands = FindObjectsByType<MilitaryBandM>(FindObjectsSortMode.None);
        float bonus = 0f;
        for (int i = 0; i < bands.Length; i++)
        {
            MilitaryBandM band = bands[i];
            if (band != null && band.gameObject.activeInHierarchy)
            {
                bonus += Mathf.Max(0f, band.bonusGoldPercent);
            }
        }
        return 1f + bonus;
    }

    protected override void PerformAttack()
    {
        // Support hero does not perform basic attacks
    }

    public override void UseSkill()
    {
        // Passive support only
    }
}
