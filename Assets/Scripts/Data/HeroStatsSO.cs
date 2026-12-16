using UnityEngine;

/// <summary>
/// Shared combat, mana, and targeting stats asset for a Hero prefab.
/// </summary>
[CreateAssetMenu(fileName = "HeroStats_New", menuName = "UngrownCastle/Data/Hero Stats")]
public class HeroStatsSO : ScriptableObject
{
    [Header("Hero Info")]
    public string heroName = "Hero";
    public HeroElement elements = HeroElement.None;

    [Header("Combat Stats")]
    [Min(0f)] public float damage = 10f;
    [Min(0.05f)] public float attackSpeed = 1f;
    [Range(0f, 1f)] public float critChance = 0.2f;
    [Min(1f)] public float critMultiplier = 2f;

    [Header("Mana")]
    [Min(0f)] public float maxMana = 100f;
    [Min(0f)] public float manaRegen = 10f;

    [Header("Target")]
    [Min(0f)] public float attackRange = 8f;
}
