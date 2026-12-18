using UnityEngine;
using UngrownCastle.Enemies;

public class Succubus : Heroes
{
    protected override HeroElement DefaultElements => HeroElement.Poison;
    public override string SkillDetails => GameLanguage.Pick(
        "<b>Trái tim mê hoặc</b>\nMê hoặc tối đa 4 kẻ địch và gây sát thương độc (có chí mạng).",
        "<b>Charming Heart</b>\nCharms up to 4 enemies and inflicts poison crit damage.");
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

    [Header("Thông số hiệu ứng nét cào")]
    public float slashDuration = 0.18f;    // Thời gian thực hiện 1 nét cào
    public float slashDistance = 0.6f;     // Quãng đường trượt từ trên-trái xuống dưới-phải
    public float slashAngle = 70f;         // Góc nghiêng chéo bên trái 70 độ

    private Vector3 baseScale;
    private Vector3 startWorldPos;
    private Vector3 endWorldPos;
    private float animTimer = 0f;
    private bool isSlashing = false;
    private bool hasDealtSlashDamage = false;
    private Enemy slashingTarget;
    private SuccubusUltimate ultimateComponent;

    protected override void Awake()
    {
        Application.targetFrameRate = 60;
        elements = HeroElement.Poison;
        base.Awake();
        ultimateComponent = GetComponent<SuccubusUltimate>();
        if (ultimateComponent != null && ultimateComponent.ultimateCooldown > 0f)
        {
            manaRegen = maxMana / ultimateComponent.ultimateCooldown;
        }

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
            float effectiveSlashDuration = slashDuration / Mathf.Max(0.1f, Player.CombatBonus(PlayerSkill.AttackSpeed, speedMult) * SpeedMultiplier * ActiveTempSpeedMultiplier);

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

            if (!hasDealtSlashDamage && progress >= 0.5f)
            {
                hasDealtSlashDamage = true;
                if (slashingTarget != null && !slashingTarget.IsDead)
                {
                    slashingTarget.TakeDamage(CalculateDamageFromBase(damage));
                    ElementSynergyManager.NotifyEnemyHit(slashingTarget, Elements);
                }
            }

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
        target = FindNearestOnScreenEnemy(transform.position);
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

        hasDealtSlashDamage = false;
        animTimer = 0f;
        isSlashing = true;
    }
}
