using UnityEngine;

public abstract class IceHeroes : Heroes
{
    protected override HeroElement DefaultElements => HeroElement.Ice;

    protected IceHeroes()
    {
        elements = HeroElement.Ice;
    }

    [Header("Ice Attack")]
    [SerializeField] protected GameObject iceProjectilePrefab;
    [SerializeField] protected Transform firePoint;
    [SerializeField] protected float projectileSpeed = 10f;

    protected Vector2 aimDirection = Vector2.right;

    // Xác định hướng ngắm
    protected override void UpdateAim()
    {
        if (target == null || firePoint == null)
            return;

        aimDirection =
            (ProjectileGroundHelper.GetTargetAimPoint(target) - (Vector2)firePoint.position).normalized;
    }

    protected virtual float BasicAttackFreezeChance => 0f;
    protected virtual float BasicAttackFreezeDuration => 0f;

    // Đánh thường
    protected override void PerformAttack()
    {
        ShootIceProjectile();
    }

    protected virtual void ShootIceProjectile()
    {
        if (target == null ||
            iceProjectilePrefab == null ||
            firePoint == null)
            return;

        GameObject projectile = Instantiate(
            iceProjectilePrefab,
            firePoint.position,
            Quaternion.identity
        );

        IceProjectile ice =
            projectile.GetComponent<IceProjectile>();

        if (ice != null)
        {
            float durationMult = ElementSynergyManager.Instance != null
                ? ElementSynergyManager.Instance.GetSkillDurationMultiplier(Elements)
                : 1f;

            ice.Initialize(
                target,
                CalculateDamage(),
                projectileSpeed,
                BasicAttackFreezeChance,
                BasicAttackFreezeDuration * durationMult
            );
        }
        else
        {
            Debug.LogError("Ice Projectile thiếu IceProjectile!");
            Destroy(projectile);
        }
    }
}