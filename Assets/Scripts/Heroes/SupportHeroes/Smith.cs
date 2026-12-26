using UnityEngine;

public class Smith : Heroes
{
    protected override HeroElement DefaultElements => HeroElement.Fire;
    public override string SkillDetails => GameLanguage.Vietnamese
        ? GameLanguage.Format($"<b>Thợ rèn bậc thầy</b>\nSửa chữa tường thành, hồi {castleHealPercent:P0} máu tối đa của thành.")
        : GameLanguage.Format($"<b>Master Forge</b>\nRepairs the castle HP by {castleHealPercent:P0} of Max HP.");

    [Header("Smith Support Skill")]
    [SerializeField] private float castleHealPercent = 0.20f;

    public Smith()
    {
        elements = HeroElement.Fire;
        damage = 0f;
        attackSpeed = 0f;
        critChance = 0f;
        critMultiplier = 1f;
        maxMana = 100f;
        manaRegen = 10f;
        attackRange = 0f;
    }

    protected override void PerformAttack()
    {
        // Support hero does not perform basic attacks
    }

    protected override bool CanUseSkill()
    {
        CastleUpgrades castle = CastleUpgrades.ActiveCastle != null
            ? CastleUpgrades.ActiveCastle
            : FindFirstObjectByType<CastleUpgrades>();
        return castle != null && castle.Health < castle.MaxHealth * 0.999f;
    }

    public override void UseSkill()
    {
        CastleUpgrades castle = CastleUpgrades.ActiveCastle != null
            ? CastleUpgrades.ActiveCastle
            : FindFirstObjectByType<CastleUpgrades>();
        if (castle != null)
        {
            castle.Heal(castle.MaxHealth * Mathf.Max(0f, castleHealPercent));
        }
    }
}
