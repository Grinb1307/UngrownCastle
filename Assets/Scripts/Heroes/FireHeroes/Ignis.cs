
using UnityEngine;
using System.Collections;

public class Ignis : FireHeroes
{
    public override string SkillDetails => GameLanguage.Vietnamese
        ? GameLanguage.Format($"<b>Mưa tên nổ</b>\nBắn {volleyCount} mũi tên bom, mỗi mũi gây sát thương ×{skillDamageMultiplier:0.#}.")
        : GameLanguage.Format($"<b>Explosive Volley</b>\nFires {volleyCount} bomb arrows dealing {skillDamageMultiplier:0.#}× damage each.");

    [SerializeField] protected Transform bowTransform;

    [Header("Ignis Skill")]
    [SerializeField] private int volleyCount = 5;
    [SerializeField] private float volleyInterval = 0.12f;
    [SerializeField] private float skillDamageMultiplier = 1.6f;

    protected override void UpdateAim()
    {
        if (target == null || bowTransform == null)
            return;

        Vector2 direction =
            ProjectileGroundHelper.GetTargetAimPoint(target) -
            (Vector2)bowTransform.position;

        float angle = Mathf.Atan2(
            direction.y,
            direction.x
        ) * Mathf.Rad2Deg;

        // Xoay cây cung về phía Enemy
        bowTransform.rotation = Quaternion.Euler(
            0f, 0f, angle
        );
    }

    protected override void PerformAttack()
    {
        ThrowBombArrow(1f);
    }

    protected override bool CanUseSkill()
    {
        return target != null && ProjectilePrefab != null && firePoint != null;
    }

    public override void UseSkill()
    {
        if (target == null || ProjectilePrefab == null || firePoint == null)
            return;

        StartCoroutine(ExplosiveVolleyRoutine());
    }

    private IEnumerator ExplosiveVolleyRoutine()
    {
        Vector2 fallbackPos = target != null ? ProjectileGroundHelper.GetTargetAimPoint(target) : (Vector2)transform.position + Vector2.right * 4f;
        for (int i = 0; i < volleyCount; i++)
        {
            if (target != null)
            {
                ThrowBombArrow(skillDamageMultiplier);
            }
            else
            {
                Vector2 spread = fallbackPos + Random.insideUnitCircle * 0.8f;
                LaunchBombArrowAt(spread, skillDamageMultiplier);
            }
            yield return new WaitForSeconds(volleyInterval);
        }
    }

    private void ThrowBombArrow(float multiplier)
    {
        if (target == null || ProjectilePrefab == null || firePoint == null)
            return;

        Vector2 targetPosition = ProjectileGroundHelper.GetTargetAimPoint(target);

        LaunchBombArrowAt(targetPosition, multiplier);
    }

    private void LaunchBombArrowAt(Vector2 targetPosition, float multiplier)
    {
        if (ProjectilePrefab == null || firePoint == null)
            return;

        GameObject projectile = Instantiate(
            ProjectilePrefab,
            firePoint.position,
            Quaternion.identity
        );

        BombArrowProjectile arrow =
            projectile.GetComponent<BombArrowProjectile>();

        if (arrow != null)
        {
            arrow.Launch(targetPosition, 0.7f, CalculateDamageFromBase(damage * multiplier), Elements);
        }
        else
        {
            Debug.LogError("BombArrow thiếu BombArrowProjectile!");
            Destroy(projectile);
        }
    }
}
