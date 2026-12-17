using UnityEngine;

/// <summary>
/// Shared skill configuration asset (damage, cooldown, radius, target count, duration) for Heroes.
/// </summary>
[CreateAssetMenu(fileName = "HeroSkill_New", menuName = "UngrownCastle/Data/Hero Skill")]
public class HeroSkillSO : ScriptableObject
{
    [Header("Skill Info")]
    public string skillName = "Skill";
    [TextArea(2, 4)] public string description = "";

    [Header("Skill Parameters")]
    [Min(0f)] public float skillDamage = 35f;
    [Min(0.1f)] public float cooldownTime = 6f;
    [Min(0f)] public float skillRadius = 3f;
    [Min(1)] public int maxTargets = 4;
    [Min(0f)] public float effectDuration = 0f;
}
