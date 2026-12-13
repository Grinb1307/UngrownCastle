using System.Collections;
using UnityEngine;
using UngrownCastle.Enemies;

public class AssassinKnifeAttack : Heroes
{
    protected override HeroElement DefaultElements => HeroElement.Lightning;
    public override string SkillDetails => "<b>Lightning Slash</b>\nStrikes enemies with a lightning bolt dealing area crit damage.";
    public override float BaseAttack => attackDamage;
    public override float BaseSpeed => attackInterval > 0f ? 1f / attackInterval : base.BaseSpeed;
    public override float RechargeSeconds
    {
        get
        {
            AssassinLightningSkill skill = GetComponent<AssassinLightningSkill>();
            return skill != null && skill.CooldownTime > 0f ? skill.CooldownTime : base.RechargeSeconds;
        }
    }

    public AssassinKnifeAttack()
    {
        elements = HeroElement.Lightning;
        damage = 15f;
        attackSpeed = 0.83f;
        critChance = 0.30f;
        critMultiplier = 2.2f;
        attackRange = 8f;
    }

    private Transform knife;
    private AssassinLightningSkill lightningSkill;

    [Header("Thông số từ Inspector của Knife")]
    public Vector3 idleLocalPos = new Vector3(-2.864f, 2.235f, 9.994007f);
    public Vector3 idleEulerAngles = new Vector3(0f, 0f, -180f);

    public Vector3 readyAttackLocalPos = new Vector3(-2.76f, 2.522f, 9.994007f);
    public Vector3 readyAttackEulerAngles = new Vector3(0f, -180f, -200f);

    [Header("Cài đặt cú chém & ném")]
    public float slashEndZ = -200f;     // Góc Z cuối cùng khi vung dao
    public float slashDuration = 0.15f; // Thời gian vung dao (giây)
    public float recoverDelay = 0.1f;   // Thời gian dừng nhẹ sau khi ném trước khi thu tay
    [SerializeField] private Vector3 throwForwardOffset = new Vector3(0.35f, -0.15f, 0f);

    [Header("Combat")]
    [SerializeField] private float attackInterval = 1.2f;
    [SerializeField] private float attackDamage = 15f;

    [Header("Knife Throw")]
    [SerializeField] private GameObject knifeProjectilePrefab;
    [SerializeField] private float knifeHorizontalSpeed = 8f;

    private bool isAttacking = false;

    protected override void Awake()
    {
        elements = HeroElement.Lightning;
        damage = attackDamage;
        attackSpeed = attackInterval > 0f ? 1f / attackInterval : 1f;
        lightningSkill = GetComponent<AssassinLightningSkill>();
        if (lightningSkill != null && lightningSkill.CooldownTime > 0f)
        {
            manaRegen = maxMana / lightningSkill.CooldownTime;
        }
        base.Awake();
    }

    void Start()
    {
        Application.targetFrameRate = 60;
        knife = transform.Find("Knife");
        if (knife != null)
        {
            knife.localPosition = idleLocalPos;
            SpriteRenderer sr = knife.GetComponent<SpriteRenderer>();
            if (sr != null) sr.flipX = false;
            knife.localRotation = Quaternion.Euler(idleEulerAngles);
        }

        Transform autoAttackObj = transform.Find("autoattack");
        if (autoAttackObj != null)
        {
            autoAttackObj.gameObject.SetActive(false);
        }
    }

    protected override void FindTarget()
    {
        Vector2 searchCenter = knife != null ? (Vector2)knife.position : (Vector2)transform.position;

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
        if (target == null || isAttacking || knife == null) return;
        StartCoroutine(AttackRoutine());
    }

    protected override bool CanUseSkill()
    {
        if (lightningSkill == null) lightningSkill = GetComponent<AssassinLightningSkill>();
        return lightningSkill != null && lightningSkill.CanCastFromOwner();
    }

    public override void UseSkill()
    {
        if (lightningSkill == null) lightningSkill = GetComponent<AssassinLightningSkill>();
        if (lightningSkill != null)
        {
            lightningSkill.CastFromOwner(this, target);
        }
    }

    IEnumerator AttackRoutine()
    {
        isAttacking = true;

        Quaternion idleRot = Quaternion.Euler(idleEulerAngles);
        Quaternion startSlashRot = Quaternion.Euler(readyAttackEulerAngles);
        Quaternion endSlashRot = Quaternion.Euler(readyAttackEulerAngles.x, readyAttackEulerAngles.y, slashEndZ);
        Vector3 throwEndLocalPos = readyAttackLocalPos + throwForwardOffset;
        SpriteRenderer knifeSr = knife != null ? knife.GetComponent<SpriteRenderer>() : null;
        if (knifeSr != null) knifeSr.flipX = false;

        if (knife != null)
        {
            float windupTime = Mathf.Max(slashDuration * 0.4f, 0.02f);
            float elapsed = 0f;
            while (elapsed < windupTime)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / windupTime);
                knife.localPosition = Vector3.Lerp(idleLocalPos, readyAttackLocalPos, t);
                knife.localRotation = Quaternion.Slerp(idleRot, startSlashRot, t);
                yield return null;
            }
            knife.localPosition = readyAttackLocalPos;
            knife.localRotation = startSlashRot;

            float throwTime = Mathf.Max(slashDuration * 0.6f, 0.02f);
            elapsed = 0f;

            while (elapsed < throwTime)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / throwTime);
                knife.localPosition = Vector3.Lerp(readyAttackLocalPos, throwEndLocalPos, t);
                knife.localRotation = Quaternion.Slerp(startSlashRot, endSlashRot, t);
                yield return null;
            }
            knife.localPosition = throwEndLocalPos;
            knife.localRotation = endSlashRot;
        }

        if (target != null)
        {
            Enemy enemy = target.GetComponentInParent<Enemy>();
            if (enemy != null && !enemy.IsDead)
            {
                ThrowKnife(enemy.transform, CalculateDamageFromBase(attackDamage));
            }
        }

        yield return new WaitForSeconds(recoverDelay);

        if (knife != null)
        {
            float returnTime = Mathf.Max(slashDuration * 0.5f, 0.02f);
            float elapsed = 0f;
            Vector3 currentLocalPos = knife.localPosition;
            Quaternion currentLocalRot = knife.localRotation;
            while (elapsed < returnTime)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / returnTime);
                knife.localPosition = Vector3.Lerp(currentLocalPos, idleLocalPos, t);
                knife.localRotation = Quaternion.Slerp(currentLocalRot, idleRot, t);
                yield return null;
            }
            knife.localPosition = idleLocalPos;
            knife.localRotation = idleRot;
        }

        isAttacking = false;
    }

    private void ThrowKnife(Transform targetEnemy, float dmg)
    {
        if (targetEnemy == null) return;

        Vector3 rawPos = knife != null ? knife.position : transform.position;
        Vector3 spawnPos = new Vector3(rawPos.x, rawPos.y, 0f);
        GameObject knifeObj;

        if (knifeProjectilePrefab != null)
        {
            knifeObj = Instantiate(knifeProjectilePrefab, spawnPos, Quaternion.identity);
        }
        else if (knife != null)
        {
            knifeObj = Instantiate(knife.gameObject, spawnPos, Quaternion.identity);
            Vector3 lossy = knife.lossyScale;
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
