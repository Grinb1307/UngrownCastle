using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UngrownCastle.Enemies;

public class Rogue : Heroes
{
    protected override HeroElement DefaultElements => HeroElement.None;
    public override string SkillDetails => $"<b>Blade Flurry</b>\nDeals {skillDamageMultiplier:0.#}× crit-capable area damage within {skillRadius:0.#} units.";
    public override float BaseAttack => attackDamage;
    public override float BaseSpeed => attackInterval > 0f ? 1f / attackInterval : base.BaseSpeed;
    public override float RechargeSeconds => cooldownTime > 0f ? cooldownTime : base.RechargeSeconds;

    public Rogue()
    {
        elements = HeroElement.None;
        damage = 12f;
        attackSpeed = 0.83f;
        critChance = 0.30f;
        critMultiplier = 2.0f;
        attackRange = 8f;
    }

    [Header("Tham chiếu Object con")]
    public Transform knifeTransform;

    [Header("Thông số từ Inspector của Knife")]
    public Vector3 idleLocalPos = new Vector3(-0.243f, 0.244f, -0.025948687f);
    public Vector3 idleEulerAngles = new Vector3(0f, 0f, 90.75f);

    public Vector3 readyAttackLocalPos = new Vector3(-0.18f, 0.36f, -0.025948687f);
    public Vector3 readyAttackEulerAngles = new Vector3(0f, 0f, 90f);
    public Vector3 AttackPos = new Vector3(-0.08f, 0.20f, -0.025948687f);

    [Header("Cài đặt cú chém & ném")]
    public float slashEndZ = 41.67f;
    public float slashDuration = 0.15f;
    public float recoverDelay = 0.1f;

    [Header("Combat Stats")]
    [SerializeField] private float attackDamage = 12f;
    [SerializeField] private float attackInterval = 1.2f;

    [Header("Active Skill & Cooldown")]
    [SerializeField] private float cooldownTime = 6f;
    [SerializeField] private float skillDamageMultiplier = 3f;
    [SerializeField] private float skillRadius = 2.5f;

    [Header("Knife Throw")]
    [SerializeField] private GameObject knifeProjectilePrefab;
    [SerializeField] private float knifeHorizontalSpeed = 8f;

    private bool isAttacking = false;
    private Transform autoAttackTemplate;

    protected override void Awake()
    {
        damage = attackDamage;
        attackSpeed = attackInterval > 0f ? 1f / attackInterval : 1f;
        if (cooldownTime > 0f) manaRegen = maxMana / cooldownTime;
        base.Awake();

        if (knifeTransform == null)
        {
            knifeTransform = transform.Find("knife");
        }
        if (knifeTransform != null)
        {
            knifeTransform.localPosition = idleLocalPos;
            knifeTransform.localRotation = Quaternion.Euler(idleEulerAngles);
        }

        autoAttackTemplate = transform.Find("autoattack");
        if (autoAttackTemplate != null)
        {
            autoAttackTemplate.gameObject.SetActive(false);
        }
    }

    protected override void Update()
    {
        base.Update();

        if (!isAttacking && knifeTransform != null)
        {
            if (target != null)
            {
                knifeTransform.localPosition = readyAttackLocalPos;
                knifeTransform.localRotation = Quaternion.Euler(readyAttackEulerAngles);
            }
            else
            {
                knifeTransform.localPosition = idleLocalPos;
                knifeTransform.localRotation = Quaternion.Euler(idleEulerAngles);
            }
        }
    }

    protected override void FindTarget()
    {
        Vector2 searchCenter = knifeTransform != null ? (Vector2)knifeTransform.position : (Vector2)transform.position;

        if (target != null)
        {
            Enemy currentEnemy = target.GetComponentInParent<Enemy>();
            if (currentEnemy != null && !currentEnemy.IsDead &&
                Vector2.Distance(searchCenter, target.position) <= attackRange)
            {
                return;
            }
            target = null;
        }

        Collider2D[] enemies = Physics2D.OverlapCircleAll(
            searchCenter,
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

            float distance = Vector2.Distance(searchCenter, enemyComp.transform.position);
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
        if (target == null || isAttacking) return;
        StartCoroutine(AttackRoutine(false));
    }

    protected override bool CanUseSkill()
    {
        return !isAttacking;
    }

    public override void UseSkill()
    {
        if (isAttacking) return;
        StartCoroutine(AttackRoutine(true));
    }

    private void DealAreaDamage(Vector2 center, float radius, float baseDmg)
    {
        Collider2D[] hits = Physics2D.OverlapCircleAll(center, radius, enemyLayer);
        HashSet<Enemy> affectedEnemies = new HashSet<Enemy>();
        foreach (Collider2D hit in hits)
        {
            if (hit == null) continue;
            Enemy enemy = hit.GetComponentInParent<Enemy>();
            if (enemy == null || enemy.IsDead || affectedEnemies.Contains(enemy)) continue;
            affectedEnemies.Add(enemy);
            enemy.TakeDamage(CalculateDamageFromBase(baseDmg));
            ElementSynergyManager.NotifyEnemyHit(enemy, Elements);
        }
    }

    IEnumerator AttackRoutine(bool isSkill)
    {
        isAttacking = true;

        if (knifeTransform != null)
        {
            knifeTransform.localPosition = readyAttackLocalPos;
            Quaternion startSlashRot = Quaternion.Euler(readyAttackEulerAngles);
            Quaternion endSlashRot = Quaternion.Euler(readyAttackEulerAngles.x, readyAttackEulerAngles.y, slashEndZ);
            knifeTransform.localRotation = startSlashRot;

            float elapsed = 0f;
            while (elapsed < slashDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / Mathf.Max(slashDuration, 0.001f));
                knifeTransform.localPosition = Vector3.Lerp(readyAttackLocalPos, AttackPos, t);
                knifeTransform.localRotation = Quaternion.Slerp(startSlashRot, endSlashRot, t);
                yield return null;
            }
            knifeTransform.localPosition = AttackPos;
            knifeTransform.localRotation = endSlashRot;
        }

        if (isSkill)
        {
            Vector2 hitCenter = target != null ? (Vector2)target.position : (Vector2)transform.position;
            DealAreaDamage(hitCenter, skillRadius, attackDamage * skillDamageMultiplier);
        }
        else
        {
            if (target != null)
            {
                Enemy enemy = target.GetComponentInParent<Enemy>();
                if (enemy != null && !enemy.IsDead)
                {
                    ThrowKnife(enemy.transform, CalculateDamageFromBase(attackDamage));
                }
            }
        }

        yield return new WaitForSeconds(recoverDelay);

        if (knifeTransform != null)
        {
            if (target != null)
            {
                knifeTransform.localPosition = readyAttackLocalPos;
                knifeTransform.localRotation = Quaternion.Euler(readyAttackEulerAngles);
            }
            else
            {
                knifeTransform.localPosition = idleLocalPos;
                knifeTransform.localRotation = Quaternion.Euler(idleEulerAngles);
            }
        }

        isAttacking = false;
    }

    private void ThrowKnife(Transform targetEnemy, float dmg)
    {
        if (targetEnemy == null) return;

        Vector3 rawPos = knifeTransform != null ? knifeTransform.position : transform.position;
        Vector3 spawnPos = new Vector3(rawPos.x, rawPos.y, 0f);
        GameObject knifeObj;

        if (knifeProjectilePrefab != null)
        {
            knifeObj = Instantiate(knifeProjectilePrefab, spawnPos, Quaternion.identity);
        }
        else if (autoAttackTemplate != null)
        {
            knifeObj = Instantiate(autoAttackTemplate.gameObject, spawnPos, Quaternion.identity);
            Vector3 lossy = autoAttackTemplate.lossyScale;
            knifeObj.transform.localScale = new Vector3(Mathf.Abs(lossy.x), Mathf.Abs(lossy.y), 1f);
        }
        else if (knifeTransform != null)
        {
            knifeObj = Instantiate(knifeTransform.gameObject, spawnPos, Quaternion.identity);
            Vector3 lossy = knifeTransform.lossyScale;
            knifeObj.transform.localScale = new Vector3(Mathf.Abs(lossy.x), Mathf.Abs(lossy.y), 1f);
        }
        else
        {
            return;
        }

        knifeObj.SetActive(true);

        SpriteRenderer sr = knifeObj.GetComponentInChildren<SpriteRenderer>(true);
        if (sr != null)
        {
            sr.enabled = true;
            sr.sortingOrder = 5;
        }

        KnifeProjectile proj = knifeObj.GetComponent<KnifeProjectile>();
        if (proj == null) proj = knifeObj.AddComponent<KnifeProjectile>();
        proj.Initialize(targetEnemy, dmg, knifeHorizontalSpeed);
    }
}
