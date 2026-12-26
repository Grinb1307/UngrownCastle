using System.Collections.Generic;
using UnityEngine;

namespace UngrownCastle.Wave
{
    /// <summary>
    /// Shared wave, auto-round, prefab library, and enemy roster configuration asset.
    /// </summary>
    [CreateAssetMenu(fileName = "WaveConfig_Default", menuName = "UngrownCastle/Data/Wave Config")]
    public class WaveConfigSO : ScriptableObject
    {
        [Header("Wave Templates (lặp lại tới Max Rounds)")]
        public List<WaveData> waves = new List<WaveData>();
        public bool randomizeSpawnOrder = true;
        public float waveSpawnDuration = 20f;

        [Header("Auto Round 1-1000 Scaling")]
        public bool useAutoRounds = true;
        public int maxRounds = 1000;
        public bool loopAfterMaxRound = false;
        [Min(0f)] public float enemyCountGrowthPerCycle = 0.25f;
        [Min(1f)] public float maxEnemyCountMultiplier = 3.5f;
        [Min(0f)] public float enemyStatGrowthPerWave = 0.06f;
        [Min(1)] public int baseEnemiesWave1 = 18;
        [Min(10)] public int maxEnemiesPerWave = 400;
        [Min(0.02f)] public float baseSpawnInterval = 0.42f;
        [Min(0.02f)] public float minSpawnInterval = 0.05f;
        [Min(0f)] public float spawnIntervalDecayPerWave = 0.038f;

        [Header("D1 Retention Onboarding (Easy Early Waves)")]
        [Min(1)] public int onboardingRounds = 5;
        [Range(0.25f, 1f)] public float onboardingStartHpMultiplier = 0.60f;
        [Range(0.25f, 1f)] public float onboardingStartDamageMultiplier = 0.65f;
        [Range(1f, 2f)] public float onboardingStartRewardMultiplier = 1.35f;

        [Header("Enemy Prefab Library")]
        public GameObject slimePrefab;
        public GameObject zombiePrefab;
        public GameObject koboldPrefab;
        public GameObject cannibalPrefab;
        public GameObject orkPrefab;
        public GameObject trollPrefab;
        public GameObject harpyPrefab;
        public GameObject slimeKingPrefab;
        public GameObject zombieKingPrefab;
        public GameObject giantKingPrefab;
        public GameObject sexySlimePrefab;
        public GameObject orcZeppelinPrefab;

        [Header("Enemy Roster & Stat Overrides")]
        public List<EnemySpawnOption> enemyRoster = new List<EnemySpawnOption>();
    }
}
