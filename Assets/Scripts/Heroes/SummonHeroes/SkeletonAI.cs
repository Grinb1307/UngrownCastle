using UnityEngine;
using UngrownCastle.Enemies;

public class SkeletonAI : SummonedUnitAI
{
    [Header("Lifetime")]
    [SerializeField] private float duration = 15f;

    [Header("Approach Offset")]
    [SerializeField] private float approachVerticalOffset = 0f;

    private float remainingDuration;
    private bool hasLifetime;

    public float RemainingDuration => remainingDuration;

    protected override void Reset()
    {
        base.Reset();

        damage = 45f;
        attackRange = 1.45f;
        attackSpeed = 1.0f;
        attackHitBuffer = 0.4f;
        attackFallbackDuration = 0.7f;
        moveSpeed = 2.6f;
        detectionRange = 30f;
        sortingYOffset = -0.45f;
        duration = 15f;
    }

    protected override void OnValidate()
    {
        base.OnValidate();

        duration = Mathf.Max(0f, duration);
    }

    protected override void Awake()
    {
        base.Awake();

        if (duration > 0f && !hasLifetime)
        {
            hasLifetime = true;
            remainingDuration = duration;
        }
    }

    public void Initialize(
        float skeletonDamage,
        float lifeDuration,
        LayerMask targetEnemyLayer,
        float verticalOffset = 0f)
    {
        SetDamage(skeletonDamage);
        enemyLayer = targetEnemyLayer;
        approachVerticalOffset = verticalOffset;

        duration = Mathf.Max(0f, lifeDuration);
        if (duration > 0f)
        {
            hasLifetime = true;
            remainingDuration = duration;
        }
        else
        {
            hasLifetime = false;
            remainingDuration = 0f;
        }
    }

    protected override void Update()
    {
        if (hasLifetime)
        {
            remainingDuration -= Time.deltaTime;

            if (remainingDuration <= 0f)
            {
                Destroy(gameObject);
                return;
            }
        }

        base.Update();
    }

    protected override Enemy FindNearestEnemy()
    {
        Enemy[] allEnemies = FindObjectsByType<Enemy>(FindObjectsSortMode.None);
        Enemy nearest = null;
        float minSqrDistance = Mathf.Infinity;
        float maxSqrRange = detectionRange * detectionRange;
        Vector2 selfPos = transform.position;

        for (int i = 0; i < allEnemies.Length; i++)
        {
            Enemy enemy = allEnemies[i];
            if (!IsTargetValid(enemy) || enemy.IsFlying)
                continue;

            float sqrDistance = ((Vector2)enemy.transform.position - selfPos).sqrMagnitude;
            if (sqrDistance <= maxSqrRange && sqrDistance < minSqrDistance)
            {
                minSqrDistance = sqrDistance;
                nearest = enemy;
            }
        }

        return nearest;
    }

    protected override bool IsInAttackRange(Enemy enemy, float extraBuffer = 0f)
    {
        if (!IsTargetValid(enemy))
            return false;

        Collider2D enemyCol = enemy.GetComponentInChildren<Collider2D>();
        if (unitCollider != null && unitCollider.enabled && enemyCol != null && enemyCol.enabled)
        {
            ColliderDistance2D dist = unitCollider.Distance(enemyCol);
            if (dist.isValid)
            {
                return dist.isOverlapped || dist.distance <= 0.12f + extraBuffer;
            }
        }

        float fallbackDist = Vector2.Distance(transform.position, enemy.transform.position);
        return fallbackDist <= 0.65f + extraBuffer;
    }

    protected override void MoveToTarget()
    {
        if (!IsTargetValid(targetEnemy))
        {
            SetWalking(false);
            return;
        }

        SetWalking(true);

        Collider2D enemyCol = targetEnemy.GetComponentInChildren<Collider2D>();
        Vector2 destination = enemyCol != null && enemyCol.enabled
            ? (Vector2)enemyCol.bounds.center
            : (Vector2)targetEnemy.transform.position;

        transform.position = Vector2.MoveTowards(
            transform.position,
            destination,
            moveSpeed * Time.deltaTime
        );
    }
}
