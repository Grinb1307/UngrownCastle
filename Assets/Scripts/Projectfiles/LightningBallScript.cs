using UnityEngine;
using UngrownCastle.Enemies;

public class LightningBallScript : MonoBehaviour
{
    public float speed = 5f;
    public float angle = 135f;
    public float lifetime = 5f;
    public float start = 0f;

    public Transform SpawnPoint;
    public Vector2 diagonalDirection = new Vector2(1f, -1f);
    [SerializeField] private float rotationOffset = 0f;

    private Vector2 direction;
    private float damage = 15f;
    private Transform targetEnemy;
    private Vector2 lastKnownTargetPos;
    private bool isClone = false;
    private bool hasHit = false;

    void Start()
    {
        if (SpawnPoint != null && !isClone)
        {
            transform.position = SpawnPoint.position;
        }
    }

    private Vector2 GetTargetAimPoint(Transform t)
    {
        if (t == null) return lastKnownTargetPos;

        Collider2D col = t.GetComponentInChildren<Collider2D>();
        if (col != null && col.enabled)
        {
            return col.bounds.center;
        }
        return t.position;
    }

    private void AlignToDirection(Vector2 dir)
    {
        if (dir.sqrMagnitude < 0.00001f)
            return;

        float rotZ = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg + rotationOffset;
        transform.rotation = Quaternion.Euler(0f, 0f, rotZ);
    }

    public void Initialize(Transform target, Vector3 spawnPos, float attackDamage)
    {
        isClone = true;
        targetEnemy = target;
        damage = attackDamage;
        transform.position = new Vector3(spawnPos.x, spawnPos.y, 0f);
        start = 0f;
        hasHit = false;

        SpriteRenderer sr = GetComponentInChildren<SpriteRenderer>(true);
        if (sr != null)
        {
            sr.enabled = true;
            if (sr.sortingOrder < 5) sr.sortingOrder = 5;
        }

        lastKnownTargetPos = targetEnemy != null
            ? GetTargetAimPoint(targetEnemy)
            : (Vector2)transform.position + Vector2.right * 4f;

        diagonalDirection = (lastKnownTargetPos - (Vector2)transform.position).normalized;
        AlignToDirection(diagonalDirection);
    }

    private void Update()
    {
        Attack();
    }

    void Attack()
    {
        start += Time.deltaTime;
        if (start > lifetime)
        {
            if (isClone)
            {
                Destroy(gameObject);
                return;
            }
            gameObject.SetActive(false);
            start = 0f;
        }

        if (!isClone)
        {
            Vector3 moveDir = new Vector2(diagonalDirection.x, diagonalDirection.y).normalized;
            gameObject.transform.position += moveDir * speed * Time.deltaTime;
            return;
        }

        if (hasHit)
            return;

        if (targetEnemy != null)
        {
            Enemy e = targetEnemy.GetComponentInParent<Enemy>();
            if (e != null && !e.IsDead)
            {
                lastKnownTargetPos = GetTargetAimPoint(targetEnemy);
            }
        }

        Vector2 currentPos = transform.position;
        Vector2 dir = lastKnownTargetPos - currentPos;
        if (dir.sqrMagnitude > 0.00001f)
        {
            diagonalDirection = dir.normalized;
            AlignToDirection(diagonalDirection);
        }

        Vector2 nextPos = Vector2.MoveTowards(currentPos, lastKnownTargetPos, speed * Time.deltaTime);
        transform.position = new Vector3(nextPos.x, nextPos.y, 0f);

        if (ProjectileGroundHelper.HasReachedGround(nextPos, nextPos - currentPos))
        {
            hasHit = true;
            Destroy(gameObject);
            return;
        }

        if (Vector2.Distance(nextPos, lastKnownTargetPos) <= 0.15f)
        {
            HitTargetAndDestroy();
        }
    }

    private void HitTargetAndDestroy()
    {
        if (hasHit) return;
        hasHit = true;

        if (targetEnemy != null)
        {
            Enemy enemy = targetEnemy.GetComponentInParent<Enemy>();
            if (enemy != null && !enemy.IsDead)
            {
                enemy.TakeDamage(damage);
            }
            else
            {
                DummyTarget dummy = targetEnemy.GetComponentInParent<DummyTarget>();
                if (dummy != null) dummy.TakeDamage(damage);
            }
        }

        Destroy(gameObject);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!isClone || hasHit || other == null) return;

        if (ProjectileGroundHelper.IsGroundCollider(other))
        {
            hasHit = true;
            Destroy(gameObject);
            return;
        }

        if (targetEnemy != null)
        {
            Transform hitT = other.transform;
            bool isLockedTarget =
                hitT == targetEnemy ||
                hitT.IsChildOf(targetEnemy) ||
                targetEnemy.IsChildOf(hitT);

            if (!isLockedTarget)
                return;

            HitTargetAndDestroy();
            return;
        }

        Enemy enemy = other.GetComponentInParent<Enemy>();
        if (enemy != null && !enemy.IsDead)
        {
            hasHit = true;
            enemy.TakeDamage(damage);
            Destroy(gameObject);
        }
    }
}
