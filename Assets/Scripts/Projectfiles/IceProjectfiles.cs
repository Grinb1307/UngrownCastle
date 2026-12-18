using UnityEngine;
using UngrownCastle.Enemies;

[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(Collider2D))]
public class IceProjectile : MonoBehaviour
{
    [Header("Projectile Settings")]
    [SerializeField] private float lifeTime = 5f;

    private Rigidbody2D rb;
    private Transform target;
    private float damage;
    private float freezeChance;
    private float freezeDuration;
    private bool hasHit;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
    }

    // Khởi tạo và bắn đạn về phía Enemy
    public void Initialize(
        Transform enemy,
        float attackDamage,
        float speed,
        float freezeChanceOnHit = 0f,
        float freezeDurationOnHit = 0f)
    {
        target = enemy;
        damage = attackDamage;
        freezeChance = Mathf.Clamp01(freezeChanceOnHit);
        freezeDuration = Mathf.Max(0f, freezeDurationOnHit);

        if (target == null)
        {
            Destroy(gameObject);
            return;
        }

        // Tính hướng từ đạn đến tâm collider của Enemy (hỗ trợ Enemy bay có offset Y)
        Vector2 direction =
            (ProjectileGroundHelper.GetTargetAimPoint(target) -
             (Vector2)transform.position).normalized;

        // Cho đạn bay
        rb.linearVelocity = direction * speed;

        // Xoay sprite theo hướng bay
        float angle = Mathf.Atan2(
            direction.y,
            direction.x
        ) * Mathf.Rad2Deg;

        transform.rotation = Quaternion.Euler(
            0f, 0f, angle
        );

        Destroy(gameObject, lifeTime);
    }

    private void FixedUpdate()
    {
        if (hasHit || rb == null)
            return;

        if (ProjectileGroundHelper.HasReachedGround(transform.position, rb.linearVelocity))
        {
            hasHit = true;
            Destroy(gameObject);
        }
    }

    // Va chạm với Enemy khi Collider bật Is Trigger
    private void OnTriggerEnter2D(Collider2D other)
    {
        HitTarget(other);
    }

    // Va chạm với Enemy khi Collider không bật Is Trigger
    private void OnCollisionEnter2D(Collision2D collision)
    {
        HitTarget(collision.collider);
    }

    private void HitTarget(Collider2D other)
    {
        if (hasHit)
            return;

        if (ProjectileGroundHelper.IsGroundCollider(other))
        {
            hasHit = true;
            Destroy(gameObject);
            return;
        }

        if (target == null)
            return;

        Transform hitTransform = other.transform;

        bool isTarget =
            hitTransform == target ||
            hitTransform.IsChildOf(target) ||
            target.IsChildOf(hitTransform);

        if (!isTarget)
            return;

        Enemy enemy = other.GetComponentInParent<Enemy>();

        if (enemy == null || enemy.IsDead)
            return;

        hasHit = true;

        enemy.TakeDamage(damage);

        if (freezeChance > 0f && freezeDuration > 0f && Random.value < freezeChance)
        {
            enemy.Freeze(freezeDuration);
            Debug.Log($"Ice Projectile đóng băng {enemy.EnemyName} trong {freezeDuration}s!");
        }

        Debug.Log($"Ice Projectile gây {damage} damage cho {enemy.EnemyName}");

        Destroy(gameObject);
    }
}