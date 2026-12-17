
using UnityEngine;
using UngrownCastle.Enemies;

public abstract class Heroes : MonoBehaviour, IHeroElement
{
    [Header("Stats & Skill Data (ScriptableObject)")]
    [SerializeField] protected HeroStatsSO statsData;
    [SerializeField] protected HeroSkillSO skillData;

    [Header("Target")]
    [SerializeField] protected LayerMask enemyLayer;

    // Runtime combat/mana values populated from statsData in Awake()
    protected HeroElement elements = HeroElement.None;
    protected float damage = 10f;
    protected float attackSpeed = 1f;
    protected float critChance = 0.2f;
    protected float critMultiplier = 2f;
    protected float maxMana = 100f;
    protected float currentMana = 100f;
    protected float manaRegen = 10f;
    protected float attackRange = 8f;

    protected Transform target;

    private float attackTimer;
    private float targetTimer;
    private float tempDamageBonusMultiplier = 1f;
    private float tempSpeedBonusMultiplier = 1f;
    private float tempDamageBuffEndTime;
    private float tempSpeedBuffEndTime;

    public float DamageMultiplier { get; set; } = 1f;
    public float SpeedMultiplier { get; set; } = 1f;
    public bool AutoSkill { get; set; }
    protected virtual bool IsTownArcher => false;
    public virtual string DescribeSkill(float damageMultiplier) => SkillDetails;
    public virtual float CritChance => Player.CombatBonus(PlayerSkill.CriticalChance, statsData != null ? statsData.critChance : critChance, !IsTownArcher);
    public virtual float CritMultiplier => statsData != null ? statsData.critMultiplier : critMultiplier;
    public virtual float Range => statsData != null ? statsData.attackRange : attackRange;
    public virtual string SkillDetails => HeroMarket.Technique(name);
    public virtual float BaseAttack => Player.AttackDamage(statsData != null && !gameObject.scene.IsValid() ? statsData.damage : damage, false, IsTownArcher);
    public virtual float BaseSpeed => Player.CombatBonus(PlayerSkill.AttackSpeed, statsData != null && !gameObject.scene.IsValid() ? statsData.attackSpeed : attackSpeed)
        * (IsTownArcher && Player.HasEffect("wind-feather") ? 1.3f : 1f);
    public virtual float ManaCost => statsData != null ? statsData.maxMana : maxMana;
    public virtual float CurrentMana => currentMana;
    public virtual float ManaRatio
    {
        get
        {
            float m = ManaCost;
            return m > 0f ? Mathf.Clamp01(currentMana / m) : 0f;
        }
    }
    public virtual float RechargeSeconds
    {
        get
        {
            float m = ManaCost;
            float r = statsData != null ? statsData.manaRegen : manaRegen;
            return r > 0f ? Player.CombatBonus(PlayerSkill.Cooldown, m / r) : 0f;
        }
    }
    public virtual bool HasActiveSkill => true;
    protected virtual bool ShouldAutoAttack => true;
    public bool HasValidTarget => target != null;
    public float EffectiveAttackSpeed => GetEffectiveAttackSpeed();
    protected virtual bool ConsumesCastleMana => true;
    public bool UsesCastleMana => ConsumesCastleMana && GetComponentInParent<TownArcherGroup>() == null;
    public HeroElement Elements => statsData != null && statsData.elements != HeroElement.None ? statsData.elements : elements;
    public HeroStatsSO StatsData => statsData;
    public HeroSkillSO SkillData => skillData;

    public bool HasElement(HeroElement element)
    {
        return Elements.HasElement(element);
    }

    protected virtual HeroElement DefaultElements => HeroElement.None;

    protected virtual void Reset()
    {
        elements = DefaultElements;
    }

    public void ApplyStatsData()
    {
        if (statsData == null) return;

        if (statsData.elements != HeroElement.None)
        {
            elements = statsData.elements;
        }
        damage = statsData.damage;
        attackSpeed = statsData.attackSpeed;
        critChance = statsData.critChance;
        critMultiplier = statsData.critMultiplier;
        maxMana = statsData.maxMana;
        manaRegen = statsData.manaRegen;
        attackRange = statsData.attackRange;
    }

    protected virtual void Awake()
    {
        ApplyStatsData();
        currentMana = maxMana;
        attackTimer = 999f;
        if (enemyLayer.value == 0)
        {
            int mask = LayerMask.GetMask("Enemy");
            enemyLayer = mask != 0 ? (LayerMask)mask : (LayerMask)(~0);
        }
        EnsureClickableCollider();
    }

    protected void EnsureClickableCollider()
    {
        if (GetComponent<Collider2D>() != null) return;
        BoxCollider2D col = gameObject.AddComponent<BoxCollider2D>();
        SpriteRenderer[] renderers = GetComponentsInChildren<SpriteRenderer>(false);
        if (renderers != null && renderers.Length > 0)
        {
            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                if (renderers[i] != null) bounds.Encapsulate(renderers[i].bounds);
            }
            col.offset = transform.InverseTransformPoint(bounds.center);
            Vector3 lossy = transform.lossyScale;
            col.size = new Vector2(
                Mathf.Abs(lossy.x) > 0.0001f ? bounds.size.x / Mathf.Abs(lossy.x) : bounds.size.x,
                Mathf.Abs(lossy.y) > 0.0001f ? bounds.size.y / Mathf.Abs(lossy.y) : bounds.size.y
            );
        }
        else
        {
            col.size = new Vector2(1.5f, 1.5f);
        }
    }

    public void RestoreMana(float amount)
    {
        if (amount <= 0f || maxMana <= 0f) return;
        currentMana = Mathf.Clamp(currentMana + amount, 0f, maxMana);
    }

    public virtual void ReduceCooldown(float seconds)
    {
        if (seconds <= 0f || maxMana <= 0f || manaRegen <= 0f) return;
        float cdMultiplier = Mathf.Max(0.1f, GetEffectiveCooldownMultiplier());
        float effectiveManaRegen = manaRegen / cdMultiplier;
        RestoreMana(effectiveManaRegen * seconds);
    }

    public void ApplyTemporaryBuff(float damageMultiplier, float speedMultiplier, float duration)
    {
        if (duration <= 0f) return;
        if (damageMultiplier > 1f)
        {
            tempDamageBonusMultiplier = Mathf.Max(tempDamageBonusMultiplier, damageMultiplier);
            tempDamageBuffEndTime = Mathf.Max(tempDamageBuffEndTime, Time.time + duration);
        }
        if (speedMultiplier > 1f)
        {
            tempSpeedBonusMultiplier = Mathf.Max(tempSpeedBonusMultiplier, speedMultiplier);
            tempSpeedBuffEndTime = Mathf.Max(tempSpeedBuffEndTime, Time.time + duration);
        }
    }

    protected float ActiveTempDamageMultiplier => Time.time < tempDamageBuffEndTime ? tempDamageBonusMultiplier : 1f;
    protected float ActiveTempSpeedMultiplier => Time.time < tempSpeedBuffEndTime ? tempSpeedBonusMultiplier : 1f;

    // Kiểm tra Hero đã đầy mana chưa
    public bool IsManaFull()
    {
        return currentMana >= maxMana;
    }

    public bool HasEnoughCastleMana()
    {
        if (!UsesCastleMana) return true;
        CastleUpgrades castle = CastleUpgrades.ActiveCastle;
        return castle == null || castle.HasEnoughMana(ManaCost);
    }

    protected void RefundSkillMana()
    {
        currentMana = maxMana;
        if (UsesCastleMana && CastleUpgrades.ActiveCastle != null)
        {
            CastleUpgrades.ActiveCastle.GainMana(ManaCost);
        }
    }

    public virtual void CancelActiveTargeting()
    {
    }


    protected virtual void Update()
    {
        RegenerateMana();

        // Tìm Enemy
        FindTarget();

        float effectiveAttackSpeed = GetEffectiveAttackSpeed();
        float attackCooldown = effectiveAttackSpeed > 0f ? 1f / effectiveAttackSpeed : 0f;

        // Không có Enemy thì giữ sạc sẵn đòn đánh đầu tiên
        if (target == null)
        {
            if (attackCooldown > 0f && attackTimer < attackCooldown)
            {
                attackTimer += Time.deltaTime;
            }
            return;
        }

        // Có Enemy thì xoay hướng tấn công
        UpdateAim();
        if (AutoSkill && IsManaFull() && CanUseSkill() && HasEnoughCastleMana()) TryActivateSkill();

        if (!ShouldAutoAttack || effectiveAttackSpeed <= 0f)
            return;

        attackTimer += Time.deltaTime;

        if (attackTimer >= attackCooldown)
        {
            PerformAttack();
            attackTimer = 0f;
        }
    }

    protected float GetEffectiveAttackSpeed()
    {
        if (attackSpeed <= 0f)
            return 0f;

        float speedMult = ElementSynergyManager.Instance != null
            ? ElementSynergyManager.Instance.GetAttackSpeedMultiplier(elements)
            : 1f;
        float playerSpeedMult = Player.ActivePlayer != null
            ? Player.ActivePlayer.AttackSpeedMultiplier
            : 1f;

<<<<<<< Updated upstream
        // Runtime speed includes training and temporary archer buffs applied after Awake.
        float speed = Player.CombatBonus(PlayerSkill.AttackSpeed, attackSpeed);
        if (IsTownArcher && Player.HasEffect("wind-feather")) speed *= 1.3f;
        return speed * speedMult * SpeedMultiplier * ActiveTempSpeedMultiplier;
=======
        return attackSpeed * speedMult * SpeedMultiplier * ActiveTempSpeedMultiplier * playerSpeedMult;
>>>>>>> Stashed changes
    }

    protected float GetEffectiveCooldownMultiplier()
    {
<<<<<<< Updated upstream
        float multiplier = ElementSynergyManager.Instance != null
            ? ElementSynergyManager.Instance.GetCooldownMultiplier(elements)
            : 1f;
        return IsTownArcher ? multiplier : Player.CombatBonus(PlayerSkill.Cooldown, multiplier);
=======
        float synergyCd = ElementSynergyManager.Instance != null
            ? ElementSynergyManager.Instance.GetCooldownMultiplier(elements)
            : 1f;
        float playerCd = Player.ActivePlayer != null
            ? Player.ActivePlayer.SkillCooldownMultiplier
            : 1f;
        return synergyCd * playerCd;
>>>>>>> Stashed changes
    }


    // Click chuột vào Hero để sử dụng skill
    private void OnMouseDown()
    {
        if (Round1Settings.BlocksGameplay) return;
        if (SkillFreezeController.IsFrozen) return;
        if (CastleLobby.IsLobbyModeActive) return;
        Debug.Log($"{gameObject.name}: Click detected!");

        TryActivateSkill();
    }

    // Kích hoạt skill từ bên ngoài (vd: nhóm TownArcherGroup hoặc nút UI)
    public bool TryActivateSkill()
    {
        if (!HasActiveSkill)
        {
            return false;
        }

        if (!IsManaFull())
        {
            Debug.Log("Mana chưa đầy!");
            return false;
        }

        if (!CanUseSkill())
        {
            Debug.Log("Không đủ điều kiện sử dụng skill!");
            return false;
        }

        CastleUpgrades castle = UsesCastleMana ? CastleUpgrades.ActiveCastle : null;
        if (castle != null && !castle.TrySpendMana(ManaCost))
        {
            Debug.Log($"{gameObject.name}: Không đủ mana tổng ({castle.Mana:0}/{ManaCost:0})!");
            return false;
        }

        currentMana = 0f;

        UseSkill();
        return true;
    }

    // Điều kiện sử dụng skill riêng của từng Hero
    protected virtual bool CanUseSkill()
    {
        return true;
    }

    // Hồi mana (tăng tốc hồi mana tương ứng giảm hồi chiêu từ hệ Điện)
    protected virtual void RegenerateMana()
    {
        float cdMultiplier = Mathf.Max(0.1f, GetEffectiveCooldownMultiplier());
        float effectiveManaRegen = manaRegen / cdMultiplier;

        currentMana += effectiveManaRegen * Time.deltaTime;

        currentMana = Mathf.Clamp(
            currentMana, 0f, maxMana
        );
    }

    protected static bool IsEnemyVisibleOnScreen(Enemy enemy)
    {
        if (enemy == null || !enemy.gameObject.activeInHierarchy || enemy.IsDead)
            return false;

        Camera cam = Camera.main;
        if (cam == null) return true;

        Vector3 worldPos = enemy.transform.position;
        Collider2D col = enemy.GetComponentInChildren<Collider2D>();
        if (col != null && col.enabled)
        {
            worldPos = col.bounds.center;
        }

        Vector3 vp = cam.WorldToViewportPoint(worldPos);
        return vp.z > 0f && vp.x >= -0.02f && vp.x <= 1.02f && vp.y >= -0.05f && vp.y <= 1.05f;
    }

    protected Transform FindNearestOnScreenEnemy(Vector2 origin)
    {
        Enemy[] enemies = FindObjectsByType<Enemy>(FindObjectsSortMode.None);
        Transform nearest = null;
        float minSqrDistance = Mathf.Infinity;

        for (int i = 0; i < enemies.Length; i++)
        {
            Enemy enemy = enemies[i];
            if (!IsEnemyVisibleOnScreen(enemy))
                continue;

            float sqrDist = ((Vector2)enemy.transform.position - origin).sqrMagnitude;
            if (sqrDist < minSqrDistance)
            {
                minSqrDistance = sqrDist;
                nearest = enemy.transform;
            }
        }

        return nearest;
    }

    protected virtual void FindTarget()
    {
        if (target != null)
        {
            Enemy currentEnemy = target.GetComponentInParent<Enemy>();
            if (!IsEnemyVisibleOnScreen(currentEnemy))
            {
                target = null;
            }
        }

        if (target == null)
        {
            target = FindNearestOnScreenEnemy(transform.position);
            targetTimer = 0f;
            return;
        }

        targetTimer += Time.deltaTime;
        if (targetTimer < 0.15f)
            return;

        targetTimer = 0f;
        target = FindNearestOnScreenEnemy(transform.position);
    }

    protected float CalculateDamage(bool isSkill = false)
    {
        return CalculateDamageFromBase(damage, isSkill);
    }

    public float CalculateDamageWithCrit(float baseDamage)
    {
        return CalculateDamageFromBase(baseDamage, true);
    }

    protected float CalculateDamageFromBase(float baseDamage, bool isSkill = false)
    {
<<<<<<< Updated upstream
        baseDamage = Player.AttackDamage(baseDamage * DamageMultiplier * ActiveTempDamageMultiplier, isSkill, IsTownArcher);
=======
        float playerDamageMult = Player.ActivePlayer != null
            ? Player.ActivePlayer.HeroDamageMultiplier
            : 1f;
        float effectiveCritChance = Mathf.Clamp01(
            CritChance + (Player.ActivePlayer != null ? Player.ActivePlayer.CritChanceBonus : 0f)
        );

        baseDamage *= DamageMultiplier * ActiveTempDamageMultiplier * playerDamageMult;
>>>>>>> Stashed changes
        if (ElementSynergyManager.Instance != null)
        {
            return ElementSynergyManager.Instance.CalculateDamageWithSynergy(
                baseDamage,
                effectiveCritChance,
                CritMultiplier,
                elements
            );
        }

        bool critical = Random.value < effectiveCritChance;

        return critical
            ? baseDamage * CritMultiplier
            : baseDamage;
    }
    protected virtual void UpdateAim()
    {
        // Để lớp con tự xử lý hướng ngắm
    }
    protected abstract void PerformAttack();

    public abstract void UseSkill();
}
