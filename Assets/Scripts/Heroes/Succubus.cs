using UnityEngine;
using UngrownCastle.Enemies;

public class Succubus : Heroes
{
    protected override HeroElement DefaultElements => HeroElement.Poison;
    public override string SkillDetails => "<b>Charming Heart</b>\nCharms up to 4 enemies and inflicts poison crit damage.";
    public override float BaseAttack => attackDamage;
    public override float BaseSpeed => attackInterval > 0f ? 1f / attackInterval : base.BaseSpeed;
    public override float RechargeSeconds
    {
        get
        {
            SuccubusUltimate ult = GetComponent<SuccubusUltimate>();
            return ult != null && ult.ultimateCooldown > 0f ? ult.ultimateCooldown : base.RechargeSeconds;
        }
    }

    public Succubus()
    {
        elements = HeroElement.Poison;
        damage = 12f;
        attackSpeed = 0.67f;
        critChance = 0.25f;
        critMultiplier = 2.0f;
        attackRange = 8f;
    }

    [Header("Tham chiếu Object con")]
    public Transform clawTransform;        // Kéo object 'skill' vào đây
    public Transform bodyTransform;        // Kéo object 'body' vào đây

    [Header("Thông số đánh thường")]
    public float attackInterval = 1.5f;    // Thời gian hồi giữa mỗi lần cào
    public float slashDuration = 0.18f;    // Thời gian thực hiện 1 nét cào
    public float slashDistance = 0.6f;     // Quãng đường trượt từ trên-trái xuống dưới-phải
    public float slashAngle = 70f;         // Góc nghiêng chéo bên trái 70 độ
    public float attackHitRadius = 8f;     // Phạm vi tìm Enemy để áp hiệu ứng đòn đánh thường

    [Header("Combat")]
    [SerializeField] private float attackDamage = 12f;

    private Vector3 baseScale;
    private Vector3 startWorldPos;
    private Vector3 endWorldPos;
    private float animTimer = 0f;
    private bool isSlashing = false;
    private Enemy slashingTarget;
    private SuccubusUltimate ultimateComponent;

    protected override void Awake()
    {
        Application.targetFrameRate = 60;
        elements = HeroElement.Poison;
        damage = attackDamage;
        attackSpeed = attackInterval > 0f ? 1f / attackInterval : 1f;
        ultimateComponent = GetComponent<SuccubusUltimate>();
        if (ultimateComponent != null && ultimateComponent.ultimateCooldown > 0f)
        {
            manaRegen = maxMana / ultimateComponent.ultimateCooldown;
        }
        base.Awake();

        if (clawTransform == null) clawTransform = transform.Find("skill");
        if (bodyTransform == null) bodyTransform = transform.Find("body");

        if (clawTransform != null)
        {
            baseScale = clawTransform.localScale;
            SpriteRenderer clawRenderer = clawTransform.GetComponent<SpriteRenderer>();
            if (clawRenderer != null)
            {
                clawRenderer.sortingOrder = Mathf.Max(clawRenderer.sortingOrder, 15);
            }
            clawTransform.gameObject.SetActive(false);
        }
    }

    protected override void Update()
    {
        base.Update();

        if (isSlashing && clawTransform != null)
        {
            float speedMult = ElementSynergyManager.Instance != null
                ? ElementSynergyManager.Instance.GetAttackSpeedMultiplier(elements)
                : 1f;
            float effectiveSlashDuration = slashDuration / Mathf.Max(0.1f, speedMult * SpeedMultiplier);

            animTimer += Time.deltaTime;
            float progress = Mathf.Clamp01(animTimer / Mathf.Max(0.01f, effectiveSlashDuration));

            if (slashingTarget != null && !slashingTarget.IsDead)
            {
                Vector3 centerPos = GetEnemyCenterPosition(slashingTarget);
                centerPos.z = clawTransform.position.z;
                Vector3 slashDirection = -clawTransform.up;
                startWorldPos = centerPos - slashDirection * (slashDistance * 0.5f);
                endWorldPos = centerPos + slashDirection * (slashDistance * 0.5f);
            }

            clawTransform.position = Vector3.Lerp(startWorldPos, endWorldPos, progress);
            float currentScaleY = Mathf.Lerp(baseScale.y, 0f, progress);
            clawTransform.localScale = new Vector3(baseScale.x, currentScaleY, baseScale.z);

            if (progress >= 1f)
            {
                isSlashing = false;
                slashingTarget = null;
                clawTransform.gameObject.SetActive(false);
            }
        }
    }

    private Vector3 GetEnemyCenterPosition(Enemy enemy)
    {
        if (enemy == null) return Vector3.zero;

        Collider2D col = enemy.GetComponentInChildren<Collider2D>();
        if (col != null && col.enabled)
        {
            return col.bounds.center;
        }

        SpriteRenderer[] renderers = enemy.GetComponentsInChildren<SpriteRenderer>(false);
        if (renderers != null && renderers.Length > 0)
        {
            bool hasBounds = false;
            Bounds combined = default;
            foreach (SpriteRenderer sr in renderers)
            {
                if (sr == null || !sr.enabled) continue;
                if (!hasBounds)
                {
                    combined = sr.bounds;
                    hasBounds = true;
                }
                else
                {
                    combined.Encapsulate(sr.bounds);
                }
            }
            if (hasBounds)
            {
                return combined.center;
            }
        }

        return enemy.transform.position;
    }

    protected override void FindTarget()
    {
        if (target != null)
        {
            Enemy currentEnemy = target.GetComponentInParent<Enemy>();
            if (currentEnemy != null && !currentEnemy.IsDead &&
                Vector2.Distance(transform.position, GetEnemyCenterPosition(currentEnemy)) <= attackRange)
            {
                return;
            }
            target = null;
        }

        Collider2D[] enemies = Physics2D.OverlapCircleAll(
            transform.position,
            attackRange,
            enemyLayer
        );

        Transform nearest = null;
        float minDistance = Mathf.Infinity;

        foreach (Collider2D col in enemies)
        {
            if (col == null) continue;
            Enemy enemyComp = col.GetComponentInParent<Enemy>();
            if (enemyComp == null || enemyComp.IsDead) continue;

            float distance = Vector2.Distance(transform.position, GetEnemyCenterPosition(enemyComp));
            if (distance < minDistance)
            {
                minDistance = distance;
                nearest = enemyComp.transform;
            }
        }

        target = nearest;
    }

    protected override void PerformAttack()
    {
        if (isSlashing || clawTransform == null || bodyTransform == null || target == null)
            return;

        PerformClawAttack();
    }

    protected override bool CanUseSkill()
    {
        if (ultimateComponent == null) ultimateComponent = GetComponent<SuccubusUltimate>();
        return ultimateComponent != null && ultimateComponent.CanCastFromOwner();
    }

    public override void UseSkill()
    {
        if (ultimateComponent == null) ultimateComponent = GetComponent<SuccubusUltimate>();
        if (ultimateComponent != null)
        {
            ultimateComponent.TriggerFromOwner(this);
        }
    }

    void PerformClawAttack()
    {
        clawTransform.gameObject.SetActive(true);
        clawTransform.localRotation = Quaternion.Euler(0f, 0f, slashAngle);

        Enemy enemy = target != null ? target.GetComponentInParent<Enemy>() : null;
        slashingTarget = enemy;

        Vector3 centerPos = enemy != null ? GetEnemyCenterPosition(enemy) : bodyTransform.position;
        centerPos.z = clawTransform.position.z;

        Vector3 slashDirection = -clawTransform.up;
        startWorldPos = centerPos - slashDirection * (slashDistance * 0.5f);
        endWorldPos = centerPos + slashDirection * (slashDistance * 0.5f);

        clawTransform.position = startWorldPos;
        clawTransform.localScale = baseScale;

        if (enemy != null && !enemy.IsDead)
        {
            enemy.TakeDamage(CalculateDamageFromBase(attackDamage));
            ElementSynergyManager.NotifyEnemyHit(enemy, Elements);
        }

        animTimer = 0f;
        isSlashing = true;
    }
}
