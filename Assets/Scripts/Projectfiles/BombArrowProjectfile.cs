using System.Collections.Generic;
using UnityEngine;
using UngrownCastle.Enemies;

[RequireComponent(typeof(Rigidbody2D))]
public class BombArrowProjectile : MonoBehaviour
{
    private Rigidbody2D rb;
    private bool hasExploded = false;
    private float damage = 10f;
    private HeroElement sourceElements = HeroElement.Fire;

    [Header("Physics")]
    [SerializeField] private float gravityScale = 1.5f;
    [SerializeField] private float rotationOffset = -90f;
    [SerializeField] private float lifeTime = 5f;

    private bool launched;

    [Header("Explosion")]
    [SerializeField] private GameObject explosionPrefab;
    [SerializeField] private float explosionRadius = 1.5f;

    [Header("Target")]
    [SerializeField] private LayerMask targetLayers;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();

        rb.gravityScale = gravityScale;
        rb.freezeRotation = true;
        rb.linearDamping = 0f;
    }

    public void Launch(
        Vector2 targetPosition,
        float flightTime,
        float attackDamage = -1f,
        HeroElement attackerElements = HeroElement.Fire)
    {
        sourceElements = attackerElements;
        if (attackDamage >= 0f)
        {
            damage = attackDamage;
        }

        Vector2 startPosition = transform.position;
        Vector2 distance = targetPosition - startPosition;

        Vector2 gravity = Physics2D.gravity * gravityScale;

        Vector2 velocity =
            (distance - 0.5f * gravity *
            flightTime * flightTime) / flightTime;

        rb.linearVelocity = velocity;
        launched = true;
        Destroy(gameObject, lifeTime);
    }

    private void Update()
    {
        if (hasExploded || !launched) return;

        Vector2 velocity = rb.linearVelocity;

        if (ProjectileGroundHelper.HasReachedGround(transform.position, velocity))
        {
            hasExploded = true;
            Destroy(gameObject);
            return;
        }

        if (velocity.sqrMagnitude > 0.01f)
        {
            float angle = Mathf.Atan2(
                velocity.y, velocity.x
            ) * Mathf.Rad2Deg;

            transform.rotation = Quaternion.Euler(
                0f, 0f, angle + rotationOffset
            );
        }
    }

    // Dành cho Collider Is Trigger
    private void OnTriggerEnter2D(Collider2D other)
    {
        CheckHit(other);
    }

    // Dành cho Collider không bật Is Trigger
    private void OnCollisionEnter2D(Collision2D collision)
    {
        CheckHit(collision.collider);
    }

    private void CheckHit(Collider2D other)
    {
        if (hasExploded || other == null)
            return;

        // Kiểm tra layer của Collider và các object cha
        Transform current = other.transform;

        bool isTarget = false;

        while (current != null)
        {
            int layer = current.gameObject.layer;

            if ((targetLayers.value & (1 << layer)) != 0)
            {
                isTarget = true;
                break;
            }

            // Kiểm tra tên Layer nếu chưa cấu hình LayerMask
            string layerName = LayerMask.LayerToName(layer);

            if (layerName == "Enemy" || layerName == "Dummy")
            {
                isTarget = true;
                break;
            }

            current = current.parent;
        }

        if (!isTarget)
        {
            if (ProjectileGroundHelper.IsGroundCollider(other))
            {
                hasExploded = true;
                Destroy(gameObject);
            }
            return;
        }

        Explode(other);
    }

    private void Explode(Collider2D other)
    {
        if (hasExploded)
            return;

        hasExploded = true;

        Debug.Log("BombArrow đã chạm mục tiêu: " + other.name);

        Vector2 hitPosition =
            other.ClosestPoint(transform.position);

        ApplyExplosionDamage(hitPosition, other);

        if (explosionPrefab != null)
        {
            GameObject explosion = Instantiate(
                explosionPrefab,
                hitPosition,
                explosionPrefab.transform.rotation
            );

            BombArrowExplosion bombExplosion = explosion.GetComponent<BombArrowExplosion>();

            if (bombExplosion != null)
            {
                bombExplosion.SetExplosionRadius(explosionRadius);
            }
            else
            {
                TNTExplosion tntExplosion = explosion.GetComponent<TNTExplosion>();

                if (tntExplosion != null)
                {
                    tntExplosion.SetExplosionRadius(explosionRadius);
                }
                else
                {
                    SpriteRenderer sr = explosion.GetComponentInChildren<SpriteRenderer>();

                    if (sr != null && sr.sprite != null && explosionRadius > 0f)
                    {
                        Vector2 spriteSize = sr.sprite.bounds.size;
                        float baseDiameter = Mathf.Max(spriteSize.x, spriteSize.y);

                        if (baseDiameter > 0f)
                        {
                            float scale = (explosionRadius * 2f) / baseDiameter;
                            explosion.transform.localScale = new Vector3(scale, scale, 1f);
                        }
                    }
                }
            }
        }
        else
        {
            Debug.LogError("Chưa gán Explosion Prefab!");
        }

        Destroy(gameObject);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, explosionRadius);
    }

    private void ApplyExplosionDamage(Vector2 hitPosition, Collider2D directHit)
    {
        HashSet<Enemy> damagedEnemies = new HashSet<Enemy>();

        if (directHit != null)
        {
            Enemy directEnemy = directHit.GetComponentInParent<Enemy>();
            if (directEnemy != null && !directEnemy.IsDead && damagedEnemies.Add(directEnemy))
            {
                directEnemy.TakeDamage(damage);
                ElementSynergyManager.NotifyEnemyHit(directEnemy, sourceElements);
            }
        }

        if (explosionRadius > 0f)
        {
            Collider2D[] hits = Physics2D.OverlapCircleAll(hitPosition, explosionRadius);
            foreach (Collider2D col in hits)
            {
                Enemy enemy = col.GetComponentInParent<Enemy>();
                if (enemy == null || enemy.IsDead || !damagedEnemies.Add(enemy))
                    continue;

                enemy.TakeDamage(damage);
                ElementSynergyManager.NotifyEnemyHit(enemy, sourceElements);
            }
        }
    }
}