using UnityEngine;

public class TinyGiant : SummonHeroes
{
    public override string SkillDetails => GameLanguage.Vietnamese
        ? GameLanguage.Format($"<b>Triệu hồi Khổng lồ</b>\nGọi Người khổng lồ gây sát thương ×{giantDamageMultiplier:0.#} trong {giantDuration:0.#} giây.")
        : GameLanguage.Format($"<b>Colossal Summon</b>\nSummons a Giant dealing {giantDamageMultiplier:0.#}× damage for {giantDuration:0.#} s.");

    [Header("Tiny Giant Skill")]
    [SerializeField] private float giantDamageMultiplier = 6f;
    [SerializeField] private float giantDuration = 15f;

    private GiantAI giant;

    protected override void Start()
    {
        // Tiny Giant không đánh thường và chỉ triệu hồi Giant khi đủ mana & người chơi click
        attackSpeed = 0f;
    }

    protected override bool CanUseSkill()
    {
        return summonPrefab != null;
    }

    public override void UseSkill()
    {
        Summon();
    }

    protected override void Summon()
    {
        base.Summon();

        if (spawnedUnits.Count == 0)
            return;

        float giantDamage = damage * giantDamageMultiplier * DamageMultiplier * ActiveTempDamageMultiplier;
        float effectiveDuration = GetSummonDuration(giantDuration);

        foreach (GameObject unit in spawnedUnits)
        {
            if (unit == null)
                continue;

            GiantAI unitGiant = unit.GetComponent<GiantAI>();
            if (unitGiant != null)
            {
                giant = unitGiant;
                unitGiant.Initialize(giantDamage, effectiveDuration);
                unitGiant.SetOwnerCombatInfo(Elements, critChance, critMultiplier);
            }
        }

        Debug.Log($"Tiny Giant summoned {spawnedUnits.Count} Giant(s)! Damage: {giantDamage}, Duration: {effectiveDuration:F1}s");
    }
}
