using UnityEngine;

public class WhiteMage : Heroes
{
    protected override HeroElement DefaultElements => HeroElement.None;
    public override string SkillDetails => GameLanguage.Vietnamese
        ? GameLanguage.Format($"<b>Phúc lành bí thuật</b>\nGiảm {cooldownReductionSeconds:0.#} giây hồi chiêu cho toàn bộ tướng khác trên thành.")
        : GameLanguage.Format($"<b>Arcane Blessing</b>\nReduces all other castle heroes' skill cooldowns by {cooldownReductionSeconds:0.#} sec.");

    [Header("White Mage Support Skill")]
    [SerializeField] private float cooldownReductionSeconds = 3.5f;

    public WhiteMage()
    {
        elements = HeroElement.None;
        damage = 0f;
        attackSpeed = 0f;
        critChance = 0f;
        critMultiplier = 1f;
        maxMana = 100f;
        manaRegen = 12f;
        attackRange = 0f;
    }

    protected override void PerformAttack()
    {
        // Support hero does not perform basic attacks
    }

    protected override bool CanUseSkill()
    {
        Heroes[] allHeroes = FindObjectsByType<Heroes>(FindObjectsSortMode.None);
        for (int i = 0; i < allHeroes.Length; i++)
        {
            Heroes hero = allHeroes[i];
            if (hero == null || hero == this || !hero.gameObject.activeInHierarchy) continue;
            if (hero.HasActiveSkill && !hero.IsManaFull()) return true;
        }
        return false;
    }

    public override void UseSkill()
    {
        Heroes[] allHeroes = FindObjectsByType<Heroes>(FindObjectsSortMode.None);
        for (int i = 0; i < allHeroes.Length; i++)
        {
            Heroes hero = allHeroes[i];
            if (hero == null || hero == this || !hero.gameObject.activeInHierarchy) continue;
            hero.ReduceCooldown(cooldownReductionSeconds);
        }
    }
}
