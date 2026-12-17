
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

    public float DamageMultiplier { get; set; } = 1f;
    public float SpeedMultiplier { get; set; } = 1f;
    public bool AutoSkill { get; set; }
    protected virtual bool IsTownArcher => false;
    public float CritChance => Player.CombatBonus(PlayerSkill.CriticalChance, critChance, !IsTownArcher);
    public float CritMultiplier => critMultiplier;
    public float Range => attackRange;
    public virtual string SkillDetails => HeroMarket.Technique(name);
    public virtual string DescribeSkill(float damageMultiplier) => SkillDetails;
    public float BaseAttack => Player.AttackDamage(damage, false, IsTownArcher);
    public float BaseSpeed => Player.CombatBonus(PlayerSkill.AttackSpeed, attackSpeed)
        * (IsTownArcher && Player.HasEffect("wind-feather") ? 1.3f : 1f);
    public float ManaCost => maxMana;
    public float RechargeSeconds => manaRegen > 0 ? Player.CombatBonus(PlayerSkill.Cooldown, maxMana / manaRegen) : 0;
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
    }

    // Kiểm tra Hero đã đầy mana chưa
    public bool IsManaFull()
    {
        return currentMana >= maxMana;
    }

    internal void RestoreMana(float amount) => currentMana = Mathf.Min(maxMana, currentMana + amount);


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
        if (AutoSkill && IsManaFull() && CanUseSkill()) TryActivateSkill();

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

        return BaseSpeed * speedMult * SpeedMultiplier;
    }

    protected float GetEffectiveCooldownMultiplier()
    {
        float multiplier = ElementSynergyManager.Instance != null
            ? ElementSynergyManager.Instance.GetCooldownMultiplier(elements)
            : 1f;
        return IsTownArcher ? multiplier : Player.CombatBonus(PlayerSkill.Cooldown, multiplier);
    }


    // Click chuột vào Hero để sử dụng skill
    private void OnMouseDown()
    {
        if (Round1Settings.BlocksGameplay) return;
        Debug.Log($"{gameObject.name}: Click detected!");

        TryActivateSkill();
    }

    // Kích hoạt skill từ bên ngoài (vd: nhóm TownArcherGroup hoặc nút UI)
    public bool TryActivateSkill()
    {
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

        currentMana = 0f;

        Debug.Log($"{gameObject.name}: Skill activated!");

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

    protected float CalculateDamage(bool isSkill = false)
    {
        return CalculateDamageFromBase(damage, isSkill);
    }

    protected float CalculateDamageFromBase(float baseDamage, bool isSkill = false)
    {
        baseDamage = Player.AttackDamage(baseDamage * DamageMultiplier, isSkill, IsTownArcher);
        if (ElementSynergyManager.Instance != null)
        {
            return ElementSynergyManager.Instance.CalculateDamageWithSynergy(
                baseDamage,
                CritChance,
                critMultiplier,
                elements
            );
        }

        bool critical = Random.value < CritChance;

        return critical
            ? baseDamage * critMultiplier
            : baseDamage;
    }
    protected virtual void UpdateAim()
    {
        // Để lớp con tự xử lý hướng ngắm
    }
    protected abstract void PerformAttack();

    public abstract void UseSkill();
}
