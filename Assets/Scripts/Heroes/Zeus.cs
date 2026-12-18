using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UngrownCastle.Enemies;

public class Zeus : Heroes
{
    protected override HeroElement DefaultElements => HeroElement.Lightning;
    public override string SkillDetails => GameLanguage.Vietnamese
        ? GameLanguage.Format($"<b>Thịnh nộ sấm sét</b>\nGiáng sét trúng tối đa {SkillMaxTargets} kẻ địch, gây {SkillDamage:0.#} sát thương (có chí mạng).")
        : GameLanguage.Format($"<b>Thunder Wrath</b>\nStrikes up to {SkillMaxTargets} enemies with lightning dealing {SkillDamage:0.#} crit-capable damage.");
    public override float RechargeSeconds => CooldownTime > 0f ? CooldownTime : base.RechargeSeconds;

    private float SkillDamage => skillData != null ? skillData.skillDamage : 35f;
    private int SkillMaxTargets => skillData != null ? skillData.maxTargets : 4;
    private float CooldownTime => skillData != null ? skillData.cooldownTime : 6f;

    public Zeus()
    {
        elements = HeroElement.Lightning;
        damage = 15f;
        attackSpeed = 0.67f;
        critChance = 0.25f;
        critMultiplier = 2.2f;
        attackRange = 8f;
    }

    private bool isAttacking = false;

    public Transform Hammer;

    private Vector3 idleLocalPos = new Vector3(-1.44f, 0.121f, -0.002693f);
    private Vector3 idleEulerAngles = new Vector3(0f, 0f, -60f);
    private Vector3 isAttackingPos = new Vector3(-1.159f, 0.012f, -0.002693f);
    private Vector3 isAttackingEulerAngles = new Vector3(0f, 0f, -100f);

    public GameObject Skill;

    public float HammerEndZ = 160f;
    public float HammerDuration = 0.15f;
    public float recoverDelay = 0.1f;

    public float count_timer = 0f;

    [Header("Target Options")]
    [SerializeField] private bool targetAllEnemiesInWave = false;

    [Header("Combat Options")]
    [SerializeField] private int autoAttackMaxTargets = 4;

    protected override void Awake()
    {
        elements = HeroElement.Lightning;
        base.Awake();
        if (CooldownTime > 0f) manaRegen = maxMana / CooldownTime;
    }

    void Start()
    {
        Application.targetFrameRate = 60;
        if (Hammer == null) Hammer = transform.Find("Hammer");
        if (Hammer != null)
        {
            Hammer.localPosition = idleLocalPos;
            Hammer.localRotation = Quaternion.Euler(idleEulerAngles);
        }
    }

    private Vector2 GetEnemyAimPosition(Enemy enemy)
    {
        if (enemy == null) return Vector2.zero;

        Collider2D col = enemy.GetComponentInChildren<Collider2D>();
        if (col != null && col.enabled)
        {
            return col.bounds.center;
        }
        return enemy.transform.position;
    }

    private List<Enemy> GetAliveWaveEnemies()
    {
        Enemy[] allEnemies = FindObjectsByType<Enemy>(FindObjectsSortMode.None);
        List<Enemy> alive = new List<Enemy>();

        foreach (Enemy e in allEnemies)
        {
            if (e == null || !e.gameObject.activeInHierarchy || e.IsDead) continue;

            if (!targetAllEnemiesInWave && !IsEnemyVisibleOnScreen(e))
            {
                continue;
            }

            alive.Add(e);
        }

        alive.Sort((a, b) =>
        {
            float distA = Vector2.Distance(transform.position, GetEnemyAimPosition(a));
            float distB = Vector2.Distance(transform.position, GetEnemyAimPosition(b));
            return distA.CompareTo(distB);
        });

        return alive;
    }

    protected override void FindTarget()
    {
        if (target != null)
        {
            Enemy currentEnemy = target.GetComponentInParent<Enemy>();
            if (currentEnemy != null && currentEnemy.gameObject.activeInHierarchy && !currentEnemy.IsDead &&
                (targetAllEnemiesInWave || IsEnemyVisibleOnScreen(currentEnemy)))
            {
                return;
            }
            target = null;
        }

        List<Enemy> aliveEnemies = GetAliveWaveEnemies();
        target = aliveEnemies.Count > 0 ? aliveEnemies[0].transform : null;
    }

    private List<Transform> FindNearestEnemies(int maxCount)
    {
        List<Enemy> candidates = GetAliveWaveEnemies();
        List<Transform> result = new List<Transform>();

        if (target != null)
        {
            Enemy locked = target.GetComponentInParent<Enemy>();
            if (locked != null && !locked.IsDead && candidates.Contains(locked))
            {
                result.Add(locked.transform);
                candidates.Remove(locked);
            }
        }

        for (int i = 0; i < candidates.Count && result.Count < maxCount; i++)
        {
            result.Add(candidates[i].transform);
        }

        return result;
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

    IEnumerator AttackRoutine(bool isSkill)
    {
        isAttacking = true;

        if (Hammer != null)
        {
            Hammer.localPosition = isAttackingPos;
            Quaternion startSlashRot = Quaternion.Euler(isAttackingEulerAngles);
            Quaternion endSlashRot = Quaternion.Euler(isAttackingEulerAngles.x, isAttackingEulerAngles.y, HammerEndZ);
            Hammer.localRotation = startSlashRot;

            float elapsed = 0f;
            while (elapsed < HammerDuration)
            {
                elapsed += Time.deltaTime;
                Hammer.localRotation = Quaternion.Slerp(startSlashRot, endSlashRot, elapsed / HammerDuration);
                yield return null;
            }
            Hammer.localRotation = endSlashRot;
        }

        if (isSkill)
        {
            List<Transform> targets = FindNearestEnemies(SkillMaxTargets);
            ZeusSkill controller = Skill != null ? Skill.GetComponent<ZeusSkill>() : null;

            if (targets.Count > 0)
            {
                if (controller != null)
                {
                    controller.TriggerSkillOnTargets(targets);
                }

                float impactDelay = controller != null ? Mathf.Max(0f, controller.duration) : 0f;
                if (impactDelay > 0f)
                {
                    yield return new WaitForSeconds(impactDelay);
                }

                foreach (Transform t in targets)
                {
                    if (t == null) continue;
                    Enemy e = t.GetComponentInParent<Enemy>();
                    if (e != null && !e.IsDead)
                    {
                        e.TakeDamage(CalculateDamageFromBase(SkillDamage, true));
                        ElementSynergyManager.NotifyEnemyHit(e, Elements);
                    }
                }
            }
            else if (controller != null)
            {
                controller.TriggerSkill();
            }
        }
        else
        {
            List<Transform> targets = FindNearestEnemies(autoAttackMaxTargets);
            if (targets.Count > 0)
            {
                ZeusSkill controller = Skill != null ? Skill.GetComponent<ZeusSkill>() : null;
                if (controller != null)
                {
                    controller.TriggerSkillOnTargets(targets);
                }

                float impactDelay = controller != null ? Mathf.Max(0f, controller.duration) : 0f;
                if (impactDelay > 0f)
                {
                    yield return new WaitForSeconds(impactDelay);
                }

                foreach (Transform t in targets)
                {
                    if (t == null) continue;
                    Enemy enemy = t.GetComponentInParent<Enemy>();
                    if (enemy != null && !enemy.IsDead)
                    {
                        enemy.TakeDamage(CalculateDamageFromBase(damage));
                        ElementSynergyManager.NotifyEnemyHit(enemy, Elements);
                    }
                }
            }
        }

        count_timer = 0f;
        float speedMult = ElementSynergyManager.Instance != null
            ? ElementSynergyManager.Instance.GetAttackSpeedMultiplier(elements)
            : 1f;
        float effectiveRecoverDelay = recoverDelay / Mathf.Max(0.1f, Player.CombatBonus(PlayerSkill.AttackSpeed, speedMult) * SpeedMultiplier * ActiveTempSpeedMultiplier);
        yield return new WaitForSeconds(effectiveRecoverDelay);

        if (Hammer != null)
        {
            Hammer.localPosition = idleLocalPos;
            Hammer.localRotation = Quaternion.Euler(idleEulerAngles);
        }
        isAttacking = false;
    }
}
