using System.Collections.Generic;
using UnityEngine;
using UngrownCastle.Enemies;

public class Defender : Heroes
{
    protected override HeroElement DefaultElements => HeroElement.None;
    public override string SkillDetails => $"<b>Fortress Guard</b>\nRepairs {castleHealPercent:P0} castle HP and slams nearby enemies for {skillDamageMultiplier:0.#}× crit damage.";

    [Header("Defender Skill")]
    [SerializeField] private float castleHealPercent = 0.15f;
    [SerializeField] private float shockwaveRadius = 6f;
    [SerializeField] private float skillDamageMultiplier = 2.5f;

    public Defender()
    {
        elements = HeroElement.None;
        damage = 14f;
        attackSpeed = 0.7f;
        critChance = 0.20f;
        critMultiplier = 2.0f;
        maxMana = 100f;
        manaRegen = 12f;
        attackRange = 10f;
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
        CastleUpgrades castle = FindFirstObjectByType<CastleUpgrades>();
        if (castle != null)
        {
            castle.Heal(castle.MaxHealth * castleHealPercent);
        }

        Vector2 center = castle != null ? (Vector2)castle.transform.position : (Vector2)transform.position;
        Collider2D[] hits = Physics2D.OverlapCircleAll(center, shockwaveRadius, enemyLayer);
        HashSet<Enemy> affected = new HashSet<Enemy>();
        foreach (Collider2D hit in hits)
        {
            if (hit == null) continue;
            Enemy enemy = hit.GetComponentInParent<Enemy>();
            if (enemy == null || enemy.IsDead || !affected.Add(enemy)) continue;
            enemy.TakeDamage(CalculateDamageFromBase(damage * skillDamageMultiplier));
            ElementSynergyManager.NotifyEnemyHit(enemy, Elements);
        }
    }
}
