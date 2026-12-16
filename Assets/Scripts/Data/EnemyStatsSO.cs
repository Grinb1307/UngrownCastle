using UnityEngine;

namespace UngrownCastle.Enemies
{
    /// <summary>
    /// Shared stats and ranged-attack configuration asset for an Enemy prefab.
    /// </summary>
    [CreateAssetMenu(fileName = "EnemyStats_New", menuName = "UngrownCastle/Data/Enemy Stats")]
    public class EnemyStatsSO : ScriptableObject
    {
        [Header("Enemy Info")]
        public string enemyName = "Monster";
        [Min(1f)] public float maxHp = 10f;
        [Min(0f)] public float moveSpeed = 1f;
        [Min(0f)] public float attackDamage = 5f;
        [Min(0f)] public float attackRange = 0.6f;
        [Min(0.05f)] public float attackSpeed = 1f;
        [Min(0)] public int goldReward = 10;
        [Min(0)] public int expReward = 10;
        public bool isFlying = false;
        [Tooltip("Spawn/flight Y height used when Is Flying is enabled.")]
        public float flyY = 1.5f;

        [Header("Target & Movement")]
        public bool spriteFacesRight = false;

        [Header("Ranged Attack")]
        public bool isRangedAttacker = false;
        [Min(0.5f)] public float rangedStopDistance = 4.5f;
        [Min(0.5f)] public float projectileSpeed = 7.5f;
        [Min(0.1f)] public float projectileArcHeight = 0.85f;
        [Min(0.01f)] public float muzzleFlashDuration = 0.14f;
        public Sprite muzzleFlashSprite;
        public Sprite cannonballSprite;
        public Vector2[] muzzleLocalOffsets = new Vector2[]
        {
            new Vector2(-0.42f, 0.23f),
            new Vector2(0.06f, 0.21f)
        };
    }
}
