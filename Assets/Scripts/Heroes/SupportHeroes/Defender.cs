using UnityEngine;

public class Defender : Heroes
{
    protected override HeroElement DefaultElements => HeroElement.None;
    public override bool HasActiveSkill => false;
    protected override bool ConsumesCastleMana => false;
    public override string SkillDetails => GameLanguage.Vietnamese
        ? GameLanguage.Format($"<b>Pháo đài kiên cố</b>\nNội tại: Tăng {castleDefensePercent:P0} phòng thủ cho tường thành.")
        : GameLanguage.Format($"<b>Fortress Guard</b>\nPassive: Increases Castle Def by {castleDefensePercent:P0}.");

    [Header("Defender Support")]
    [SerializeField] private float castleDefensePercent = 0.10f;

    public Defender()
    {
        elements = HeroElement.None;
        damage = 0f;
        attackSpeed = 0f;
        critChance = 0f;
        critMultiplier = 1f;
        maxMana = 100f;
        manaRegen = 0f;
        attackRange = 0f;
    }

    public static float GetTotalDamageReduction()
    {
        Defender[] defenders = FindObjectsByType<Defender>(FindObjectsSortMode.None);
        float totalReduction = 0f;
        for (int i = 0; i < defenders.Length; i++)
        {
            Defender defender = defenders[i];
            if (defender != null && defender.gameObject.activeInHierarchy)
            {
                totalReduction += Mathf.Max(0f, defender.castleDefensePercent);
            }
        }
        return Mathf.Clamp(totalReduction, 0f, 0.85f);
    }

    protected override void PerformAttack()
    {
        // Support hero does not perform basic attacks
    }

    public override void UseSkill()
    {
        // Passive support only
    }
}
