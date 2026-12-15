
using UnityEngine;

public abstract class Heroes : MonoBehaviour, IHeroElement
{
    [Header("Element")]
    [SerializeField] protected HeroElement elements = HeroElement.None;

    [Header("Combat Stats")]
    [SerializeField] protected float damage = 10f;
    [SerializeField] protected float attackSpeed = 1f;
    [SerializeField] protected float critChance = 0.2f;
    [SerializeField] protected float critMultiplier = 2f;

    [Header("Mana")]
    [SerializeField] protected float maxMana = 100f;
    [SerializeField] protected float currentMana = 100f;
    [SerializeField] protected float manaRegen = 10f;

    [Header("Target")]
    [SerializeField] protected float attackRange = 8f;
    [SerializeField] protected LayerMask enemyLayer;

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
    public virtual float CritChance => critChance;
    public virtual float CritMultiplier => critMultiplier;
    public virtual float Range => attackRange;
    public virtual string SkillDetails => HeroMarket.Technique(name);
    public virtual float BaseAttack => damage;
    public virtual float BaseSpeed => attackSpeed;
    public virtual float ManaCost => maxMana;
    public virtual float CurrentMana => currentMana;
    public virtual float ManaRatio => maxMana > 0f ? Mathf.Clamp01(currentMana / maxMana) : 0f;
    public virtual float RechargeSeconds => manaRegen > 0f ? maxMana / manaRegen : 0f;
    public virtual bool HasActiveSkill => true;
    protected virtual bool ConsumesCastleMana => true;
    public bool UsesCastleMana => ConsumesCastleMana && GetComponentInParent<TownArcherGroup>() == null;
    public HeroElement Elements => elements;

    public bool HasElement(HeroElement element)
    {
        return elements.HasElement(element);
    }

    protected virtual HeroElement DefaultElements => HeroElement.None;

    protected virtual void Reset()
    {
        elements = DefaultElements;
    }

    protected virtual void Awake()
    {
        currentMana = maxMana;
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

        // Không có Enemy thì không làm gì
        if (target == null)
        {
            attackTimer = 0f;
            return;
        }

        // Có Enemy thì xoay hướng tấn công
        UpdateAim();
        if (AutoSkill && IsManaFull() && CanUseSkill() && HasEnoughCastleMana()) TryActivateSkill();

        float effectiveAttackSpeed = GetEffectiveAttackSpeed();
        if (effectiveAttackSpeed <= 0f)
            return;

        attackTimer += Time.deltaTime;

        if (attackTimer >= 1f / effectiveAttackSpeed)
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

        return attackSpeed * speedMult * SpeedMultiplier * ActiveTempSpeedMultiplier;
    }

    protected float GetEffectiveCooldownMultiplier()
    {
        return ElementSynergyManager.Instance != null
            ? ElementSynergyManager.Instance.GetCooldownMultiplier(elements)
            : 1f;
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

    protected virtual void FindTarget()
    {
        targetTimer += Time.deltaTime;

        if (targetTimer < 0.25f)
            return;

        targetTimer = 0f;

        Collider2D[] enemies =
            Physics2D.OverlapCircleAll(
                transform.position,
                attackRange,
                enemyLayer
            );

        Transform nearest = null;
        float minDistance = Mathf.Infinity;

        foreach (Collider2D enemy in enemies)
        {
            float distance = Vector2.Distance(
                transform.position,
                enemy.transform.position
            );

            if (distance < minDistance)
            {
                minDistance = distance;
                nearest = enemy.transform;
            }
        }

        target = nearest;

    }

    protected float CalculateDamage()
    {
        return CalculateDamageFromBase(damage);
    }

    public float CalculateDamageWithCrit(float baseDamage)
    {
        return CalculateDamageFromBase(baseDamage);
    }

    protected float CalculateDamageFromBase(float baseDamage)
    {
        baseDamage *= DamageMultiplier * ActiveTempDamageMultiplier;
        if (ElementSynergyManager.Instance != null)
        {
            return ElementSynergyManager.Instance.CalculateDamageWithSynergy(
                baseDamage,
                CritChance,
                CritMultiplier,
                elements
            );
        }

        bool critical = Random.value < CritChance;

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
