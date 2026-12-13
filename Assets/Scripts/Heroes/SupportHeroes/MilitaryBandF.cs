using UnityEngine;
using UngrownCastle.Enemies;

public class MilitaryBandF : Heroes
{
    protected override HeroElement DefaultElements => HeroElement.None;
    public override string SkillDetails => $"<b>Battle Cadence</b>\nIncreases all castle heroes' attack speed by {(speedBuffMultiplier - 1f):P0} for {buffDuration:0.#} s.";

    [Header("Military Band (F) Skill")]
    [SerializeField] private float speedBuffMultiplier = 1.30f;
    [SerializeField] private float buffDuration = 6f;

    public MilitaryBandF()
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
            hero.ApplyTemporaryBuff(1f, speedBuffMultiplier, buffDuration);
        }
    }
}
