using UnityEngine;
using UngrownCastle.Enemies;

public class MilitaryBandM : Heroes
{
    protected override HeroElement DefaultElements => HeroElement.None;
    public override string SkillDetails => $"<b>War March</b>\nBoosts all castle heroes' damage by {(damageBuffMultiplier - 1f):P0} for {buffDuration:0.#} s and grants +{bonusGold} G.";

    [Header("Military Band (M) Skill")]
    [SerializeField] private float damageBuffMultiplier = 1.30f;
    [SerializeField] private float buffDuration = 6f;
    [SerializeField] private int bonusGold = 25;

    public MilitaryBandM()
    {
        elements = HeroElement.None;
        damage = 10f;
        attackSpeed = 0.8f;
        critChance = 0.20f;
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
            if (hero == null || !hero.gameObject.activeInHierarchy) continue;
            hero.ApplyTemporaryBuff(damageBuffMultiplier, 1f, buffDuration);
        }

        CastleUpgrades castle = FindFirstObjectByType<CastleUpgrades>();
        if (castle != null && castle.Owner != null && bonusGold > 0)
        {
            castle.Owner.AwardGold(bonusGold);
        }
    }
}
