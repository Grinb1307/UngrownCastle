using System.Collections.Generic;
using UnityEngine;
using UngrownCastle.Enemies;

[RequireComponent(typeof(Rigidbody2D))]
public class TNTProjectile : MonoBehaviour
{
    [Header("Physics")]
    [SerializeField] private float flightTime = 0.8f;
    [SerializeField] private float spinSpeed = 360f;
    [SerializeField] private float lifeTime = 5f;

    [Header("Explosion")]
    [SerializeField] private GameObject explosionPrefab;
    [SerializeField] private float damage = 30f;
    [SerializeField] private float explosionRadius = 2f;

    private Rigidbody2D rb;
    private Transform target;
    private HeroElement sourceElements = HeroElement.Fire;

    private bool launched;
    private bool exploded;

    public float BaseDamage => damage;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
    }

    public void Launch(
        Transform targetTransform,
        float overrideDamage = -1f,
        HeroElement attackerElements = HeroElement.Fire)
    {
        target = targetTransform;
        sourceElements = attackerElements;

        if (overrideDamage >= 0f)
        {
            damage = overrideDamage;
        }

        if (target == null)
            return;

        float gravity = Physics2D.gravity.y * rb.gravityScale;

        Vector2 displacement =
            ProjectileGroundHelper.GetTargetAimPoint(target) - rb.position;

        float vx = displacement.x / flightTime;

        float vy = (
            displacement.y -
            0.5f * gravity * flightTime * flightTime
        ) / flightTime;

        rb.linearVelocity = new Vector2(vx, vy);
        rb.angularVelocity = spinSpeed;
        launched = true;
        Destroy(gameObject, lifeTime);
    }

    private void FixedUpdate()
    {
        if (!launched || exploded || rb == null)
            return;

        if (ProjectileGroundHelper.HasReachedGround(transform.position, rb.linearVelocity))
        {
            exploded = true;
            Destroy(gameObject);
        }
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        CheckHit(collision.collider);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        CheckHit(other);
    }

    private void CheckHit(Collider2D other)
    {
        if (exploded || other == null)
            return;

        if (ProjectileGroundHelper.IsGroundCollider(other))
        {
            exploded = true;
            Destroy(gameObject);
            return;
        }

        Enemy hitEnemy = other.GetComponentInParent<Enemy>();

        if (hitEnemy == null || hitEnemy.IsDead)
            return;

        Explode();
    }

    private void Explode()
    {
        if (exploded)
            return;

        exploded = true;

        Vector3 explosionPosition = transform.position;

        // Dừng vật lý
        rb.linearVelocity = Vector2.zero;
        rb.angularVelocity = 0f;
        rb.simulated = false;

        // Gây sát thương diện rộng
        Collider2D[] enemies = Physics2D.OverlapCircleAll(
            explosionPosition,
            explosionRadius
        );

        HashSet<Enemy> damagedEnemies = new HashSet<Enemy>();

        foreach (Collider2D col in enemies)
        {
            Enemy enemy =
                col.GetComponentInParent<Enemy>();

            if (enemy == null || enemy.IsDead || damagedEnemies.Contains(enemy))
                continue;

            damagedEnemies.Add(enemy);
            enemy.TakeDamage(damage);
            ElementSynergyManager.NotifyEnemyHit(enemy, sourceElements);
        }

        // Tạo hiệu ứng nổ khớp đúng kích thước vùng gây sát thương (đường kính = 2 * explosionRadius)
        if (explosionPrefab != null)
        {
            GameObject explosion = Instantiate(
                explosionPrefab,
                explosionPosition,
                explosionPrefab.transform.rotation
            );

            TNTExplosion tntExplosion = explosion.GetComponent<TNTExplosion>();

            if (tntExplosion != null)
            {
                tntExplosion.SetExplosionRadius(explosionRadius);
            }
            else
            {
                float scale = (explosionRadius * 2f) / 1.89f;
                explosion.transform.localScale = new Vector3(scale, scale, 1f);
            }
        }
        else
        {
            Debug.LogError("Chưa gán Explosion Prefab!");
        }

        // Hủy TNT ngay lập tức
        Destroy(gameObject);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, explosionRadius);
    }
}