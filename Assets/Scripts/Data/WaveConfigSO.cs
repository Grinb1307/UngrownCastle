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

        [Header("Auto Round 1-100 Scaling")]
        public bool useAutoRounds = true;
        public int maxRounds = 100;
        public bool loopAfterMaxRound = true;
        [Min(0f)] public float enemyCountGrowthPerCycle = 0.25f;
        [Min(0f)] public float enemyStatGrowthPerWave = 0.025f;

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
