
using UnityEngine;
using UngrownCastle.Enemies;

public class Fireball : MonoBehaviour
{
    private Transform target;
    private float damage;
    private float speed;
    private HeroElement sourceElements = HeroElement.Fire;

    private bool hasHit;

    public void Initialize(
        Transform target,
        float damage,
        float speed,
        HeroElement attackerElements = HeroElement.Fire)
    {
        this.target = target;
        this.damage = damage;
        this.speed = speed;
        this.sourceElements = attackerElements;
    }

    private void Update()
    {
        if (hasHit)
            return;

        if (target == null)
        {
            Destroy(gameObject);
            return;
        }

        // Hướng bay đến tâm collider của Enemy (hỗ trợ Enemy bay có offset Y)
        Vector2 direction =
            (ProjectileGroundHelper.GetTargetAimPoint(target) -
            (Vector2)transform.position).normalized;

        // Di chuyển Fireball
        transform.position +=
            (Vector3)(direction * speed * Time.deltaTime);

        if (ProjectileGroundHelper.HasReachedGround(transform.position, direction * speed))
        {
            hasHit = true;
            Destroy(gameObject);
            return;
        }

        // Xoay Fireball theo hướng bay
        float angle = Mathf.Atan2(
            direction.y,
            direction.x
        ) * Mathf.Rad2Deg;

        transform.rotation = Quaternion.Euler(
            0f,
            0f,
            angle
        );
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (hasHit || target == null)
            return;

        if (ProjectileGroundHelper.IsGroundCollider(other))
        {
            hasHit = true;
            Destroy(gameObject);
            return;
        }

        // Kiểm tra có chạm đúng Enemy đang nhắm
        if (other.transform == target ||
            other.transform.IsChildOf(target))
        {
            Enemy enemy =
                other.GetComponentInParent<Enemy>();

            if (enemy != null && !enemy.IsDead)
            {
                hasHit = true;

                // Gây sát thương trực tiếp
                enemy.TakeDamage(damage);
                ElementSynergyManager.NotifyEnemyHit(enemy, sourceElements);

                Debug.Log(
                    $"Fireball hit {enemy.EnemyName} " +
                    $"for {damage} damage!"
                );

                Destroy(gameObject);
            }
        }
    }
}
