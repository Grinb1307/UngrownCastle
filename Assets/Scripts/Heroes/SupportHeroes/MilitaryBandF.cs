using UnityEngine;

public class MilitaryBandF : Heroes
{
    protected override HeroElement DefaultElements => HeroElement.None;
    public override bool HasActiveSkill => false;
    protected override bool ConsumesCastleMana => false;
    public override string SkillDetails => GameLanguage.Vietnamese
        ? GameLanguage.Format($"<b>Nhịp điệu chiến trận</b>\nNội tại: Tăng {bonusExpPercent:P0} EXP nhận được.")
        : GameLanguage.Format($"<b>Battle Cadence</b>\nPassive: Increases EXP earned by {bonusExpPercent:P0}.");

    [Header("Military Band (F) Support")]
    [SerializeField] private float bonusExpPercent = 0.02f;

    public MilitaryBandF()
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

    public static float GetTotalBonusExpMultiplier()
    {
        MilitaryBandF[] bands = FindObjectsByType<MilitaryBandF>(FindObjectsSortMode.None);
        float bonus = 0f;
        for (int i = 0; i < bands.Length; i++)
        {
            MilitaryBandF band = bands[i];
            if (band != null && band.gameObject.activeInHierarchy)
            {
                bonus += Mathf.Max(0f, band.bonusExpPercent);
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
