using System;
using System.Collections.Generic;
using UnityEngine;
using UngrownCastle.Enemies;

public class ElementSynergyManager : MonoBehaviour
{
    public static ElementSynergyManager Instance { get; private set; }

    [Header("Fire Synergy (Hỏa)")]
    [SerializeField] private int fireTier1Required = 3;
    [SerializeField] private float fireTier1DamageBonus = 0.25f;          // +25% damage
    [SerializeField] private float fireTier1CritChanceBonus = 0.25f;      // +25% crit chance
    [SerializeField] private float fireTier1CritMultiplierBonus = 0.50f;  // +50% crit damage

    [SerializeField] private int fireTier2Required = 5;
    [SerializeField] private float fireTier2BurnMaxHpPercent = 0.10f;     // 10% max HP per tick
    [SerializeField] private float fireTier2BurnTickInterval = 0.5f;      // every 0.5s
    [SerializeField] private float fireTier2BurnDuration = 2.5f;          // for 2.5s

    [Header("Ice Synergy (Băng)")]
    [SerializeField] private int iceTier1Required = 3;
    [SerializeField] private float iceTier1SkillDurationBonus = 0.30f;    // +30% skill duration
    [SerializeField] private float iceTier1SkillDamageBonus = 0.30f;      // +30% skill damage

    [SerializeField] private int iceTier2Required = 5;
    [SerializeField] private float iceTier2EnemySlowPercent = 0.50f;      // -50% enemy move speed (cyan)
    [SerializeField] private float iceTier2EnemyDamageReduction = 0.25f;  // -25% enemy attack damage

    [Header("Electric Synergy (Điện)")]
    [SerializeField] private int electricTier1Required = 3;
    [SerializeField] private float electricTier1AttackSpeedBonus = 0.50f;     // +50% attack speed
    [SerializeField] private float electricTier1CooldownReduction = 0.15f;    // -15% cooldown

    [SerializeField] private int electricTier2Required = 5;
    [SerializeField] private float electricTier2AttackSpeedBonus = 1.00f;     // +100% attack speed (Electric)
    [SerializeField] private float electricTier2CooldownReduction = 0.30f;    // -30% cooldown (Electric)
    [SerializeField] private float electricTier2OtherAttackSpeedBonus = 0.50f;// +50% attack speed (other heroes)

    [Header("Poison Synergy (Độc)")]
    [SerializeField] private int poisonTier1Required = 3;
    [SerializeField] private int poisonTier1MaxStacks = 30;
    [SerializeField] private float poisonTier1MaxHpPercentPerStack = 0.002f;  // 0.2% max HP over 2s
    [SerializeField] private float poisonTier1Duration = 2f;

    [SerializeField] private int poisonTier2Required = 5;
    [SerializeField] private int poisonTier2MaxStacks = 50;
    [SerializeField] private float poisonTier2MaxHpPercentPerStack = 0.005f;  // 0.5% max HP over 4s
    [SerializeField] private float poisonTier2Duration = 4f;

    [Header("Summon Synergy (Triệu hồi)")]
    [SerializeField] private int summonTier1Required = 3;
    [SerializeField] private float summonTier1DamageBonus = 0.20f;        // +20% summon damage
    [SerializeField] private float summonTier1DurationBonus = 0.20f;      // +20% summon lifetime

    [SerializeField] private int summonTier2Required = 5;
    [SerializeField] private int summonTier2CountMultiplier = 2;          // x2 summon count

    [Header("Active Synergy Tiers (Read Only)")]
    [SerializeField] private int activeFireTier;
    [SerializeField] private int activeIceTier;
    [SerializeField] private int activeElectricTier;
    [SerializeField] private int activePoisonTier;
    [SerializeField] private int activeSummonTier;

    public event Action OnSynergiesUpdated;

    private HeroElementCounter boundCounter;
    private bool hasCalculatedOnce;

    // Fire
    public int ActiveFireTier => activeFireTier;
    public bool IsFireTier3Active => activeFireTier >= fireTier1Required;
    public bool IsFireTier5Active => activeFireTier >= fireTier2Required;

    // Ice
    public int ActiveIceTier => activeIceTier;
    public bool IsIceTier3Active => activeIceTier >= iceTier1Required;
    public bool IsIceTier5Active => activeIceTier >= iceTier2Required;

    // Electric
    public int ActiveElectricTier => activeElectricTier;
    public bool IsElectricTier3Active => activeElectricTier >= electricTier1Required;
    public bool IsElectricTier5Active => activeElectricTier >= electricTier2Required;

    // Poison
    public int ActivePoisonTier => activePoisonTier;
    public bool IsPoisonTier3Active => activePoisonTier >= poisonTier1Required;
    public bool IsPoisonTier5Active => activePoisonTier >= poisonTier2Required;

    // Summon
    public int ActiveSummonTier => activeSummonTier;
    public bool IsSummonTier3Active => activeSummonTier >= summonTier1Required;
    public bool IsSummonTier5Active => activeSummonTier >= summonTier2Required;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoEnsureInstance()
    {
        if (Instance != null)
            return;

        ElementSynergyManager existing = FindFirstObjectByType<ElementSynergyManager>();
        if (existing != null)
            return;

        GameObject managerObject = new GameObject("ElementSynergyManager");
        managerObject.AddComponent<ElementSynergyManager>();
        DontDestroyOnLoad(managerObject);
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
    }

    private void Start()
    {
        TryBindCounter();
        RecalculateSynergies();
    }

    private void Update()
    {
        if (boundCounter == null)
        {
            TryBindCounter();
        }
    }

    private void OnDestroy()
    {
        UnbindCounter();

        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void TryBindCounter()
    {
        HeroElementCounter counter = HeroElementCounter.Instance;
        if (counter == null)
        {
            counter = FindFirstObjectByType<HeroElementCounter>();
        }

        if (counter == null || counter == boundCounter)
            return;

        UnbindCounter();
        boundCounter = counter;
        boundCounter.OnElementCountsChanged += HandleElementCountsChanged;
        RecalculateSynergies();
    }

    private void UnbindCounter()
    {
        if (boundCounter != null)
        {
            boundCounter.OnElementCountsChanged -= HandleElementCountsChanged;
            boundCounter = null;
        }
    }

    private void HandleElementCountsChanged(IReadOnlyDictionary<HeroElement, int> counts)
    {
        RecalculateSynergies();
    }

    public void EnsureReady()
    {
        if (boundCounter == null)
        {
            TryBindCounter();
        }

        if (boundCounter != null && !hasCalculatedOnce)
        {
            boundCounter.RefreshNow();
            RecalculateSynergies();
        }
    }

    private static int ResolveTier(int count, int tier1Required, int tier2Required)
    {
        if (count >= tier2Required)
            return tier2Required;
        if (count >= tier1Required)
            return tier1Required;
        return 0;
    }

    public void RecalculateSynergies()
    {
        if (boundCounter == null)
        {
            TryBindCounter();
        }

        int fireCount = GetElementCount(HeroElement.Fire);
        int iceCount = GetElementCount(HeroElement.Ice);
        int electricCount = GetElementCount(HeroElement.Lightning);
        int poisonCount = GetElementCount(HeroElement.Poison);
        int summonCount = GetElementCount(HeroElement.Summon);

        int newFireTier = ResolveTier(fireCount, fireTier1Required, fireTier2Required);
        int newIceTier = ResolveTier(iceCount, iceTier1Required, iceTier2Required);
        int newElectricTier = ResolveTier(electricCount, electricTier1Required, electricTier2Required);
        int newPoisonTier = ResolveTier(poisonCount, poisonTier1Required, poisonTier2Required);
        int newSummonTier = ResolveTier(summonCount, summonTier1Required, summonTier2Required);

        bool changed =
            !hasCalculatedOnce ||
            newFireTier != activeFireTier ||
            newIceTier != activeIceTier ||
            newElectricTier != activeElectricTier ||
            newPoisonTier != activePoisonTier ||
            newSummonTier != activeSummonTier;

        activeFireTier = newFireTier;
        activeIceTier = newIceTier;
        activeElectricTier = newElectricTier;
        activePoisonTier = newPoisonTier;
        activeSummonTier = newSummonTier;
        hasCalculatedOnce = true;

        if (changed)
        {
            Debug.Log(
                $"[ElementSynergy] Hỏa: Mốc {activeFireTier} | Băng: Mốc {activeIceTier} | Điện: Mốc {activeElectricTier} | Độc: Mốc {activePoisonTier} | Triệu hồi: Mốc {activeSummonTier}"
            );
            OnSynergiesUpdated?.Invoke();
        }
    }

    public int GetElementCount(HeroElement element)
    {
        if (boundCounter == null)
        {
            TryBindCounter();
        }

        return boundCounter != null ? boundCounter.GetCount(element) : 0;
    }

    public int GetActiveTier(HeroElement element)
    {
        switch (element)
        {
            case HeroElement.Fire:
                return activeFireTier;
            case HeroElement.Ice:
                return activeIceTier;
            case HeroElement.Lightning:
                return activeElectricTier;
            case HeroElement.Poison:
                return activePoisonTier;
            case HeroElement.Summon:
                return activeSummonTier;
            default:
                return 0;
        }
    }

    // ==================== FIRE (HỎA) ====================

    public float GetDamageMultiplier(HeroElement attackerElements)
    {
        float multiplier = 1f;

        if (IsFireTier3Active && (attackerElements & HeroElement.Fire) != 0)
        {
            multiplier += fireTier1DamageBonus;
        }

        return multiplier;
    }

    public float GetBonusCritChance(HeroElement attackerElements)
    {
        float bonus = 0f;

        if (IsFireTier3Active && (attackerElements & HeroElement.Fire) != 0)
        {
            bonus += fireTier1CritChanceBonus;
        }

        return bonus;
    }

    public float GetBonusCritMultiplier(HeroElement attackerElements)
    {
        float bonus = 0f;

        if (IsFireTier3Active && (attackerElements & HeroElement.Fire) != 0)
        {
            bonus += fireTier1CritMultiplierBonus;
        }

        return bonus;
    }

    public float CalculateDamageWithSynergy(
        float baseDamage,
        float baseCritChance,
        float baseCritMultiplier,
        HeroElement attackerElements)
    {
        float finalDamage = baseDamage * GetDamageMultiplier(attackerElements);
        float finalCritChance = Mathf.Clamp01(baseCritChance + GetBonusCritChance(attackerElements));
        float finalCritMultiplier = Mathf.Max(1f, baseCritMultiplier + GetBonusCritMultiplier(attackerElements));

        bool isCritical = UnityEngine.Random.value < finalCritChance;
        return isCritical ? finalDamage * finalCritMultiplier : finalDamage;
    }

    // ==================== ICE (BĂNG) ====================

    public float GetSkillDurationMultiplier(HeroElement heroElements)
    {
        if (IsIceTier3Active && (heroElements & HeroElement.Ice) != 0)
        {
            return 1f + iceTier1SkillDurationBonus;
        }

        return 1f;
    }

    public float GetSkillDamageMultiplier(HeroElement heroElements)
    {
        if (IsIceTier3Active && (heroElements & HeroElement.Ice) != 0)
        {
            return 1f + iceTier1SkillDamageBonus;
        }

        return 1f;
    }

    public float GetGlobalEnemyMoveSpeedMultiplier()
    {
        return IsIceTier5Active
            ? Mathf.Clamp01(1f - iceTier2EnemySlowPercent)
            : 1f;
    }

    public float GetGlobalEnemyDamageMultiplier()
    {
        return IsIceTier5Active
            ? Mathf.Clamp01(1f - iceTier2EnemyDamageReduction)
            : 1f;
    }

    // ==================== ELECTRIC (ĐIỆN) ====================

    public float GetAttackSpeedMultiplier(HeroElement heroElements)
    {
        bool isElectricHero = (heroElements & HeroElement.Lightning) != 0;

        if (isElectricHero)
        {
            if (IsElectricTier5Active)
                return 1f + electricTier2AttackSpeedBonus; // +100% -> x2.0
            if (IsElectricTier3Active)
                return 1f + electricTier1AttackSpeedBonus; // +50% -> x1.5
        }
        else if (IsElectricTier5Active)
        {
            // Mốc 5 Điện: các heroes còn lại tăng 50% tốc đánh
            return 1f + electricTier2OtherAttackSpeedBonus; // +50% -> x1.5
        }

        return 1f;
    }

    // Hệ số thời gian hồi chiêu (vd: giảm 15% -> trả về 0.85; giảm 30% -> trả về 0.70)
    public float GetCooldownMultiplier(HeroElement heroElements)
    {
        if ((heroElements & HeroElement.Lightning) == 0)
            return 1f;

        if (IsElectricTier5Active)
            return Mathf.Clamp(1f - electricTier2CooldownReduction, 0.1f, 1f);

        if (IsElectricTier3Active)
            return Mathf.Clamp(1f - electricTier1CooldownReduction, 0.1f, 1f);

        return 1f;
    }

    // ==================== SUMMON (TRIỆU HỒI) ====================

    public float GetSummonDamageMultiplier()
    {
        EnsureReady();
        return IsSummonTier3Active ? 1f + summonTier1DamageBonus : 1f;
    }

    public float GetSummonDurationMultiplier()
    {
        EnsureReady();
        return IsSummonTier3Active ? 1f + summonTier1DurationBonus : 1f;
    }

    public int GetSummonCountMultiplier()
    {
        EnsureReady();
        return IsSummonTier5Active ? Mathf.Max(1, summonTier2CountMultiplier) : 1;
    }

    // ==================== ON-HIT STATUS EFFECTS (FIRE 5 & POISON 3/5) ====================

    public void ApplyOnHitEffects(Enemy enemy, HeroElement attackerElements)
    {
        if (enemy == null || enemy.IsDead)
            return;

        // Fire Tier 5: Thiêu đốt 10% máu tối đa mỗi 0.5s trong 2.5s (màu cam)
        if (IsFireTier5Active && (attackerElements & HeroElement.Fire) != 0)
        {
            enemy.ApplyBurn(
                fireTier2BurnMaxHpPercent,
                fireTier2BurnTickInterval,
                fireTier2BurnDuration
            );
        }

        // Poison Tier 3 & 5: Độc tích stack (màu xanh lục)
        if ((attackerElements & HeroElement.Poison) != 0)
        {
            if (IsPoisonTier5Active)
            {
                enemy.ApplyPoison(
                    1,
                    poisonTier2MaxStacks,
                    poisonTier2MaxHpPercentPerStack,
                    poisonTier2Duration
                );
            }
            else if (IsPoisonTier3Active)
            {
                enemy.ApplyPoison(
                    1,
                    poisonTier1MaxStacks,
                    poisonTier1MaxHpPercentPerStack,
                    poisonTier1Duration
                );
            }
        }
    }

    public static void NotifyEnemyHit(Enemy enemy, HeroElement attackerElements)
    {
        if (Instance != null)
        {
            Instance.ApplyOnHitEffects(enemy, attackerElements);
        }
    }

    public List<string> GetActiveSynergyDescriptions()
    {
        List<string> descriptions = new List<string>();

        if (IsFireTier3Active)
        {
            descriptions.Add(GameLanguage.Pick("Hỏa (3)  +25% sát thương, +25% chí mạng, +50% sát thương chí mạng", "Fire (3)  +25% damage, +25% critical chance, +50% critical damage"));
        }
        if (IsFireTier5Active)
        {
            descriptions.Add(GameLanguage.Pick("Hỏa (5)  Thiêu đốt 10% máu tối đa mỗi 0,5 giây trong 2,5 giây", "Fire (5)  Burn 10% max HP every 0.5s for 2.5s"));
        }

        if (IsIceTier3Active)
        {
            descriptions.Add(GameLanguage.Pick("Băng (3)  +30% thời gian và sát thương kỹ năng", "Ice (3)  +30% skill duration and damage"));
        }
        if (IsIceTier5Active)
        {
            descriptions.Add(GameLanguage.Pick("Băng (5)  Địch giảm 50% tốc chạy và 25% sát thương", "Ice (5)  Enemies lose 50% movement speed and 25% damage"));
        }

        if (IsElectricTier5Active)
        {
            descriptions.Add(GameLanguage.Pick("Điện (5)  +100% tốc đánh, −30% hồi chiêu. Hệ khác +50% tốc đánh", "Lightning (5)  +100% attack speed, −30% cooldown. Others gain 50% attack speed"));
        }
        else if (IsElectricTier3Active)
        {
            descriptions.Add(GameLanguage.Pick("Điện (3)  +50% tốc đánh, −15% hồi chiêu", "Lightning (3)  +50% attack speed, −15% cooldown"));
        }

        if (IsPoisonTier5Active)
        {
            descriptions.Add(GameLanguage.Pick("Độc (5)  Tối đa 50 cộng dồn, 0,5% máu tối đa / 4 giây", "Poison (5)  Up to 50 stacks, 0.5% max HP / 4s"));
        }
        else if (IsPoisonTier3Active)
        {
            descriptions.Add(GameLanguage.Pick("Độc (3)  Tối đa 30 cộng dồn, 0,2% máu tối đa / 2 giây", "Poison (3)  Up to 30 stacks, 0.2% max HP / 2s"));
        }

        if (IsSummonTier3Active)
        {
            descriptions.Add(GameLanguage.Pick("Triệu hồi (3)  +20% sát thương và thời gian tồn tại", "Summon (3)  +20% summon damage and duration"));
        }
        if (IsSummonTier5Active)
        {
            descriptions.Add(GameLanguage.Pick("Triệu hồi (5)  Gấp đôi số lính triệu hồi", "Summon (5)  Double the number of summons"));
        }

        return descriptions;
    }
}
