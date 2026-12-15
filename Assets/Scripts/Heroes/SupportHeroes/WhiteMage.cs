using UnityEngine;
using UngrownCastle.Enemies;

public class WhiteMage : Heroes
{
    protected override HeroElement DefaultElements => HeroElement.None;
    public override string SkillDetails => $"<b>Arcane Blessing</b>\nRestores {manaRestorePercent:P0} mana to all other castle heroes and smites a target for {skillDamageMultiplier:0.#}× crit damage.";

    [Header("White Mage Skill")]
    [SerializeField] private float manaRestorePercent = 0.50f;
    [SerializeField] private float skillDamageMultiplier = 2.5f;

    public WhiteMage()
    {
        elements = HeroElement.None;
        damage = 12f;
        attackSpeed = 0.8f;
        critChance = 0.25f;
        critMultiplier = 2.0f;
        maxMana = 100f;
        manaRegen = 12f;
        attackRange = 12f;
    }

    protected override void PerformAttack()
    {
        if (target == null) return;
        Enemy enemy = target.GetComponentInParent<Enemy>();
        if (enemy != null && !enemy.IsDead)
        {
            enemy.TakeDamage(CalculateDamage());
            ElementSynergyManager.NotifyEnemyHit(enemy, Elements);
        }
    }

    public override void UseSkill()
    {
        Heroes[] allHeroes = FindObjectsByType<Heroes>(FindObjectsSortMode.None);
        foreach (Heroes hero in allHeroes)
        {
            if (hero == null || hero == this || !hero.gameObject.activeInHierarchy) continue;
            hero.RestoreMana(hero.ManaCost * manaRestorePercent);
        }

        if (CastleUpgrades.ActiveCastle != null)
        {
            CastleUpgrades.ActiveCastle.GainMana(CastleUpgrades.ActiveCastle.MaxMana * 0.15f);
        }

        if (target != null)
        {
            Enemy enemy = target.GetComponentInParent<Enemy>();
            if (enemy != null && !enemy.IsDead)
            {
                enemy.TakeDamage(CalculateDamageFromBase(damage * skillDamageMultiplier));
                ElementSynergyManager.NotifyEnemyHit(enemy, Elements);
            }
        }
    }
}
