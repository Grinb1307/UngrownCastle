using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UngrownCastle.Enemies;

namespace UngrownCastle.Wave
{
    [Serializable]
    public class WaveSpawnItem
    {
        public GameObject enemyPrefab;
        public int count = 5;
        public float spawnInterval = 1.2f;
    }

    [Serializable]
    public class WaveData
    {
        public string waveName = "Wave 1";
        public List<WaveSpawnItem> spawnItems = new List<WaveSpawnItem>();
        public float delayBeforeNextWave = 5f;
    }

    [Serializable]
    public class EnemySpawnOption
    {
        public string label = "Enemy";
        public bool enabled = true;
        public GameObject prefab;
        [Min(1)] public int unlockRound = 1;
        [Min(0.01f)] public float spawnWeight = 1f;
        public bool isBoss = false;

        [Header("Stat Overrides (0 = giữ mặc định)")]
        public bool overrideStats = false;
        [Min(0.01f)] public float hpMultiplier = 1f;
        [Min(0.01f)] public float damageMultiplier = 1f;
        [Min(0.01f)] public float speedMultiplier = 1f;
        [Min(0f)] public float flatMaxHp = 0f;
        [Min(0f)] public float flatAttackDamage = 0f;
        [Min(0f)] public float flatMoveSpeed = 0f;
        [Min(0)] public int flatGoldReward = 0;
        [Min(0)] public int flatExpReward = 0;
    }

    public class WaveSpawner : MonoBehaviour
    {
        [Header("Spawn Settings")]
        [SerializeField] private Transform spawnPoint;
        [SerializeField] private float defaultSpawnX = 10f;
        [SerializeField] private float groundY = 0f;
        [SerializeField] private float flyingY = 1.5f;

        [Header("Waves Configuration")]
        [SerializeField] private List<WaveData> waves = new List<WaveData>();
        [SerializeField] private bool autoStartNextWave = false;
        [SerializeField] private bool randomizeSpawnOrder = true;
        [SerializeField] private float waveSpawnDuration = 20f;
        [SerializeField] private int initialWaveEnemies = 10;
        [SerializeField] private int enemyIncreasePerWave = 5;
        [SerializeField] private int maxWaveEnemies = 50;
        [SerializeField] private int flyingUnlockWave = 10;
        [SerializeField] private float enemyStatGrowthPerWave = 0.025f;

        [Header("Auto Round 1-100 Settings")]
        [SerializeField] private bool useAutoRounds = true;
        [SerializeField] private int maxRounds = 100;
        [SerializeField] private int cycleLength = 10;
        [SerializeField] private bool deterministicSeedPerRound = true;
        [SerializeField] private int deterministicSeedBase = 1337;
        [SerializeField] private bool loopAfterMaxRound = true;

        [Header("Enemy Prefab Library")]
        [SerializeField] private GameObject slimePrefab;
        [SerializeField] private GameObject zombiePrefab;
        [SerializeField] private GameObject koboldPrefab;
        [SerializeField] private GameObject cannibalPrefab;
        [SerializeField] private GameObject orkPrefab;
        [SerializeField] private GameObject trollPrefab;
        [SerializeField] private GameObject harpyPrefab;
        [SerializeField] private GameObject taurenPrefab;
        [SerializeField] private GameObject slimeKingPrefab;
        [SerializeField] private GameObject zombieKingPrefab;
        [SerializeField] private GameObject giantKingPrefab;
        [SerializeField] private GameObject sexySlimePrefab;
        [SerializeField] private GameObject orcZeppelinPrefab;

        [Header("Enemy Roster & Stat Overrides")]
        [SerializeField] private List<EnemySpawnOption> enemyRoster = new List<EnemySpawnOption>();

        [Header("Debug / Test Overrides")]
        [SerializeField] private bool overrideStartRound = false;
        [SerializeField, Range(1, 100)] private int testStartRound = 1;
        [SerializeField, Min(0.01f)] private float globalHpMultiplier = 1f;
        [SerializeField, Min(0.01f)] private float globalDamageMultiplier = 1f;
        [SerializeField, Min(0.01f)] private float globalSpeedMultiplier = 1f;
        [SerializeField, Min(0.01f)] private float globalRewardMultiplier = 1f;

        [Header("Round upgrade board")]
        [SerializeField] private CastleUpgrades castle;
        [SerializeField] private GameObject preparationMenu;

        private int currentWaveIndex = 0;
        private bool isWaveRunning = false;
        private bool useDynamicWaves = false;
        private Coroutine activeWaveCoroutine;
        private List<GameObject> activeEnemies = new List<GameObject>();

        public int CurrentWave { get; private set; } = 1;
        public float Progress
        {
            get
            {
                int cleared = spawned - activeEnemies.Count;
                foreach (var enemy in activeEnemies)
                    if (!enemy) cleared++;
                return waveSize > 0 ? Mathf.Clamp01(cleared / (float)waveSize) : 0;
            }
        }
        public event Action<WaveResult> WaveCleared;
        public string LastLoot { get; private set; }
        private int spawned;
        private int waveSize;
        private int waveGold;
        private int waveExperience;
        public bool IsWaveRunning => isWaveRunning;
        public int MaxRounds => Mathf.Max(1, maxRounds);
        public int NextRoundNumber => GetRoundNumberForIndex(currentWaveIndex);

        private void OnValidate()
        {
            PopulateDefaultRosterIfEmpty();
            SyncLibraryToRoster();
        }

        [ContextMenu("Populate Default Enemy Roster")]
        public void PopulateDefaultRosterIfEmpty()
        {
            if (enemyRoster == null) enemyRoster = new List<EnemySpawnOption>();
            if (enemyRoster.Count > 0) return;

            bool hasAnyPrefab = slimePrefab != null || zombiePrefab != null || koboldPrefab != null ||
                                cannibalPrefab != null || orkPrefab != null || trollPrefab != null ||
                                harpyPrefab != null || taurenPrefab != null ||
                                slimeKingPrefab != null || zombieKingPrefab != null ||
                                giantKingPrefab != null || sexySlimePrefab != null ||
                                orcZeppelinPrefab != null;
            if (!hasAnyPrefab) return;

            TryAddRosterEntry("Slime", slimePrefab, 1, 1f, false);
            TryAddRosterEntry("Zombie", zombiePrefab, 1, 1f, false);
            TryAddRosterEntry("Kobold", koboldPrefab, 3, 1f, false);
            TryAddRosterEntry("Cannibal", cannibalPrefab, 5, 1f, false);
            TryAddRosterEntry("Ork", orkPrefab, 7, 1f, false);
            TryAddRosterEntry("Troll", trollPrefab, 8, 1f, false);
            TryAddRosterEntry("Harpy (Flying)", harpyPrefab, Mathf.Max(1, flyingUnlockWave), 1f, false);
            TryAddRosterEntry("Tauren (Boss)", taurenPrefab, 5, 1f, true);
            TryAddRosterEntry("SlimeKing (Mini-Boss)", slimeKingPrefab, 5, 1f, true);
            TryAddRosterEntry("SexySlime (Mini-Boss)", sexySlimePrefab, 10, 1f, true);
            TryAddRosterEntry("ZombieKing (Mini-Boss)", zombieKingPrefab, 15, 1f, true);
            TryAddRosterEntry("GiantKing (Mini-Boss)", giantKingPrefab, 20, 1f, true);
            TryAddRosterEntry("OrcZeppelin (Mini-Boss)", orcZeppelinPrefab, 25, 1f, true);
        }

        [ContextMenu("Sync Missing Mini-Bosses Into Roster")]
        public void SyncLibraryToRoster()
        {
            if (enemyRoster == null) enemyRoster = new List<EnemySpawnOption>();

            TrySyncMissingRosterEntry("SlimeKing (Mini-Boss)", slimeKingPrefab, 5, 1f, true);
            TrySyncMissingRosterEntry("SexySlime (Mini-Boss)", sexySlimePrefab, 10, 1f, true);
            TrySyncMissingRosterEntry("ZombieKing (Mini-Boss)", zombieKingPrefab, 15, 1f, true);
            TrySyncMissingRosterEntry("GiantKing (Mini-Boss)", giantKingPrefab, 20, 1f, true);
            TrySyncMissingRosterEntry("OrcZeppelin (Mini-Boss)", orcZeppelinPrefab, 25, 1f, true);
        }

        private void TrySyncMissingRosterEntry(string label, GameObject prefab, int unlockRound, float weight, bool isBoss)
        {
            if (prefab == null || FindRosterOption(prefab) != null) return;
            TryAddRosterEntry(label, prefab, unlockRound, weight, isBoss);
        }

        private void TryAddRosterEntry(string label, GameObject prefab, int unlockRound, float weight, bool isBoss)
        {
            if (prefab == null) return;
            enemyRoster.Add(new EnemySpawnOption
            {
                label = label,
                enabled = true,
                prefab = prefab,
                unlockRound = unlockRound,
                spawnWeight = weight,
                isBoss = isBoss
            });
        }

        private void Start()
        {
            PopulateDefaultRosterIfEmpty();
            SyncLibraryToRoster();
            useDynamicWaves = useAutoRounds || waves == null || waves.Count == 0;

            if (overrideStartRound)
            {
                currentWaveIndex = Mathf.Clamp(testStartRound, 1, MaxRounds) - 1;
            }
            else if (castle != null && castle.Owner != null)
            {
                if (useDynamicWaves)
                {
                    int cleared = Mathf.Max(0, castle.Owner.ClearedWaves);
                    currentWaveIndex = loopAfterMaxRound
                        ? (cleared % MaxRounds)
                        : Mathf.Clamp(cleared, 0, MaxRounds - 1);
                }
                else
                {
                    currentWaveIndex = Mathf.Clamp(castle.Owner.ClearedWaves, 0, waves.Count);
                }
            }

            BindBattleButtonIfUnwired();

            if (autoStartNextWave && (useDynamicWaves || waves.Count > 0))
            {
                StartNextWave();
            }
        }

        private void BindBattleButtonIfUnwired()
        {
            GameObject battleBtnObj = GameObject.Find("Battle_btn");
            if (battleBtnObj == null) battleBtnObj = GameObject.Find("battle_btn");
            if (battleBtnObj == null) return;

            Button btn = battleBtnObj.GetComponent<Button>();
            if (btn == null) return;

            int persistentCount = btn.onClick.GetPersistentEventCount();
            for (int i = 0; i < persistentCount; i++)
            {
                if (btn.onClick.GetPersistentTarget(i) is WaveSpawner &&
                    btn.onClick.GetPersistentMethodName(i) == nameof(StartNextWave))
                {
                    return;
                }
            }

            btn.onClick.AddListener(StartNextWave);
        }

        public int GetRoundNumberForIndex(int index)
        {
            int cap = MaxRounds;
            if (loopAfterMaxRound)
            {
                int normalized = ((index % cap) + cap) % cap;
                return normalized + 1;
            }
            return Mathf.Clamp(index, 0, cap - 1) + 1;
        }

        public int GetEnemyCountForWave(int waveNumber)
        {
            int step = Mathf.Max(0, waveNumber - 1);
            return Mathf.Min(maxWaveEnemies, initialWaveEnemies + step * enemyIncreasePerWave);
        }

        private WaveData GetWaveData(int index)
        {
            int roundNumber = GetRoundNumberForIndex(index);
            if (!useDynamicWaves && waves != null && waves.Count > 0)
            {
                return waves[Mathf.Clamp(index, 0, waves.Count - 1)];
            }

            return BuildDynamicWave(roundNumber);
        }

        private EnemySpawnOption FindRosterOption(GameObject prefab)
        {
            if (prefab == null || enemyRoster == null) return null;
            for (int i = 0; i < enemyRoster.Count; i++)
            {
                if (enemyRoster[i] != null && enemyRoster[i].prefab == prefab)
                    return enemyRoster[i];
            }
            return null;
        }

        private static bool IsRosterEntryAllowed(EnemySpawnOption opt, int roundNumber)
        {
            return opt != null && opt.enabled && opt.prefab != null && roundNumber >= Mathf.Max(1, opt.unlockRound);
        }

        private static bool IsFlyingPrefab(GameObject prefab)
        {
            if (prefab == null) return false;
            Enemy enemyComp = prefab.GetComponent<Enemy>();
            return enemyComp != null && enemyComp.IsFlying;
        }

        private bool HasConfiguredRoster()
        {
            return enemyRoster != null && enemyRoster.Count > 0;
        }

        private bool IsBossPrefab(GameObject prefab)
        {
            if (prefab == null) return false;
            EnemySpawnOption opt = FindRosterOption(prefab);
            if (opt != null) return opt.isBoss;
            return prefab == taurenPrefab ||
                   prefab == slimeKingPrefab ||
                   prefab == zombieKingPrefab ||
                   prefab == giantKingPrefab ||
                   prefab == sexySlimePrefab ||
                   prefab == orcZeppelinPrefab;
        }

        private List<EnemySpawnOption> GetAllowedFlyingOptions(int roundNumber)
        {
            var list = new List<EnemySpawnOption>();
            if (!HasConfiguredRoster())
            {
                if (harpyPrefab != null && roundNumber >= flyingUnlockWave)
                {
                    list.Add(new EnemySpawnOption { prefab = harpyPrefab, spawnWeight = 1f });
                }
                return list;
            }

            for (int i = 0; i < enemyRoster.Count; i++)
            {
                EnemySpawnOption opt = enemyRoster[i];
                if (IsRosterEntryAllowed(opt, roundNumber) && !opt.isBoss && IsFlyingPrefab(opt.prefab))
                {
                    list.Add(opt);
                }
            }
            return list;
        }

        private List<EnemySpawnOption> GetAllowedBossOptions(int roundNumber)
        {
            var list = new List<EnemySpawnOption>();
            if (!HasConfiguredRoster())
            {
                if (taurenPrefab != null)
                {
                    list.Add(new EnemySpawnOption { prefab = taurenPrefab, spawnWeight = 1f, isBoss = true });
                }
                if (slimeKingPrefab != null && roundNumber >= 5)
                {
                    list.Add(new EnemySpawnOption { prefab = slimeKingPrefab, spawnWeight = 1f, isBoss = true });
                }
                if (sexySlimePrefab != null && roundNumber >= 10)
                {
                    list.Add(new EnemySpawnOption { prefab = sexySlimePrefab, spawnWeight = 1f, isBoss = true });
                }
                if (zombieKingPrefab != null && roundNumber >= 15)
                {
                    list.Add(new EnemySpawnOption { prefab = zombieKingPrefab, spawnWeight = 1f, isBoss = true });
                }
                if (giantKingPrefab != null && roundNumber >= 20)
                {
                    list.Add(new EnemySpawnOption { prefab = giantKingPrefab, spawnWeight = 1f, isBoss = true });
                }
                if (orcZeppelinPrefab != null && roundNumber >= 25)
                {
                    list.Add(new EnemySpawnOption { prefab = orcZeppelinPrefab, spawnWeight = 1f, isBoss = true });
                }
                return list;
            }

            for (int i = 0; i < enemyRoster.Count; i++)
            {
                EnemySpawnOption opt = enemyRoster[i];
                if (IsRosterEntryAllowed(opt, roundNumber) && opt.isBoss)
                {
                    list.Add(opt);
                }
            }
            return list;
        }

        private WaveData BuildDynamicWave(int waveNumber)
        {
            int cap = MaxRounds;
            int roundNumber = Mathf.Clamp(waveNumber, 1, cap);
            int safeCycle = Mathf.Max(5, cycleLength);
            int tier = (roundNumber - 1) / safeCycle;
            int stepInCycle = ((roundNumber - 1) % safeCycle) + 1;

            int targetTotal = GetEnemyCountForWave(roundNumber);
            List<EnemySpawnOption> allowedBosses = GetAllowedBossOptions(roundNumber);
            List<EnemySpawnOption> allowedFlying = GetAllowedFlyingOptions(roundNumber);

            bool isHalfCycleBoss = stepInCycle == 5;
            bool isCycleBoss = stepInCycle == safeCycle;
            bool includeBoss = allowedBosses.Count > 0 && (roundNumber % 5 == 0 || isHalfCycleBoss || isCycleBoss);

            string waveTitle;
            if (roundNumber >= cap && includeBoss)
                waveTitle = $"Round {roundNumber} - Final Boss";
            else if (isCycleBoss && includeBoss)
                waveTitle = $"Round {roundNumber} - Boss Wave (Tier {tier + 1})";
            else if (includeBoss)
                waveTitle = $"Round {roundNumber} - Mini Boss (Tier {tier + 1})";
            else
                waveTitle = $"Round {roundNumber} - Tier {tier + 1}";

            WaveData wave = new WaveData
            {
                waveName = waveTitle
            };

            float interval = targetTotal > 0 && waveSpawnDuration > 0f
                ? waveSpawnDuration / targetTotal
                : 0.4f;

            int remaining = targetTotal;
            int bossCount = 0;
            if (includeBoss && remaining > 0)
            {
                if (roundNumber >= cap) bossCount = 3;
                else if (isCycleBoss && tier >= 5) bossCount = 2;
                else bossCount = 1;

                bossCount = Mathf.Min(bossCount, remaining);
                remaining -= bossCount;
            }

            List<(GameObject prefab, float weight)> groundPool = BuildGroundPool(roundNumber);
            if (groundPool.Count == 0 && !HasConfiguredRoster())
            {
                AddGroundFallbackPrefabs(groundPool);
            }

            int flyingCount = 0;
            if (allowedFlying.Count > 0 && remaining > 0)
            {
                if (groundPool.Count == 0)
                {
                    flyingCount = remaining;
                }
                else if (remaining > 1)
                {
                    float unlockSpan = Mathf.Max(1f, cap - flyingUnlockWave);
                    float flyingRatio = Mathf.Lerp(0.18f, 0.30f, Mathf.Clamp01((roundNumber - flyingUnlockWave) / unlockSpan));
                    flyingCount = Mathf.Clamp(Mathf.RoundToInt(remaining * flyingRatio), 1, remaining - 1);
                }
                remaining -= flyingCount;
            }

            if (groundPool.Count == 0 && flyingCount == 0 && remaining > 0 && HasConfiguredRoster())
            {
                // Fallback if user disabled all ground/flying enemies except bosses or future-round enemies
                for (int i = 0; i < enemyRoster.Count; i++)
                {
                    EnemySpawnOption opt = enemyRoster[i];
                    if (opt != null && opt.enabled && opt.prefab != null)
                    {
                        groundPool.Add((opt.prefab, Mathf.Max(0.01f, opt.spawnWeight)));
                    }
                }
            }

            int assignedGround = 0;
            if (groundPool.Count > 0 && remaining > 0)
            {
                float totalWeight = 0f;
                for (int i = 0; i < groundPool.Count; i++)
                {
                    totalWeight += groundPool[i].weight;
                }

                for (int i = 0; i < groundPool.Count; i++)
                {
                    int count = i == groundPool.Count - 1
                        ? Mathf.Max(0, remaining - assignedGround)
                        : Mathf.FloorToInt(remaining * (groundPool[i].weight / Mathf.Max(0.001f, totalWeight)));

                    if (count <= 0) continue;
                    wave.spawnItems.Add(new WaveSpawnItem
                    {
                        enemyPrefab = groundPool[i].prefab,
                        count = count,
                        spawnInterval = interval
                    });
                    assignedGround += count;
                }

                int leftover = remaining - assignedGround;
                if (leftover > 0 && wave.spawnItems.Count > 0)
                {
                    wave.spawnItems[0].count += leftover;
                }
                else if (leftover > 0)
                {
                    wave.spawnItems.Add(new WaveSpawnItem
                    {
                        enemyPrefab = groundPool[0].prefab,
                        count = leftover,
                        spawnInterval = interval
                    });
                }
            }

            if (flyingCount > 0 && allowedFlying.Count > 0)
            {
                AddWeightedSpawnGroup(wave.spawnItems, allowedFlying, flyingCount, interval);
            }

            if (bossCount > 0 && allowedBosses.Count > 0)
            {
                if (bossCount == 1 && allowedBosses.Count > 1)
                {
                    int bossIdx = Mathf.Max(0, (roundNumber / 5) - 1) % allowedBosses.Count;
                    wave.spawnItems.Add(new WaveSpawnItem
                    {
                        enemyPrefab = allowedBosses[bossIdx].prefab,
                        count = 1,
                        spawnInterval = interval
                    });
                }
                else
                {
                    AddWeightedSpawnGroup(wave.spawnItems, allowedBosses, bossCount, interval);
                }
            }

            return wave;
        }

        private static void AddWeightedSpawnGroup(List<WaveSpawnItem> items, List<EnemySpawnOption> options, int totalCount, float interval)
        {
            if (options == null || options.Count == 0 || totalCount <= 0) return;

            float totalWeight = 0f;
            for (int i = 0; i < options.Count; i++)
            {
                totalWeight += Mathf.Max(0.01f, options[i].spawnWeight);
            }

            int assigned = 0;
            for (int i = 0; i < options.Count; i++)
            {
                int count = i == options.Count - 1
                    ? Mathf.Max(0, totalCount - assigned)
                    : Mathf.FloorToInt(totalCount * (Mathf.Max(0.01f, options[i].spawnWeight) / Mathf.Max(0.001f, totalWeight)));

                if (count <= 0) continue;
                items.Add(new WaveSpawnItem
                {
                    enemyPrefab = options[i].prefab,
                    count = count,
                    spawnInterval = interval
                });
                assigned += count;
            }
        }

        private List<(GameObject prefab, float weight)> BuildGroundPool(int waveNumber)
        {
            var pool = new List<(GameObject prefab, float weight)>();
            int safeCycle = Mathf.Max(5, cycleLength);
            int tier = (Mathf.Max(1, waveNumber) - 1) / safeCycle;
            int stepInCycle = ((Mathf.Max(1, waveNumber) - 1) % safeCycle) + 1;

            if (tier == 0)
            {
                if (waveNumber <= 2)
                {
                    AddIfGroundAllowed(pool, slimePrefab, 0.55f, waveNumber);
                    AddIfGroundAllowed(pool, zombiePrefab, 0.45f, waveNumber);
                }
                else if (waveNumber <= 4)
                {
                    AddIfGroundAllowed(pool, slimePrefab, 0.35f, waveNumber);
                    AddIfGroundAllowed(pool, zombiePrefab, 0.35f, waveNumber);
                    AddIfGroundAllowed(pool, koboldPrefab, 0.30f, waveNumber);
                }
                else if (waveNumber <= 6)
                {
                    AddIfGroundAllowed(pool, zombiePrefab, 0.30f, waveNumber);
                    AddIfGroundAllowed(pool, koboldPrefab, 0.35f, waveNumber);
                    AddIfGroundAllowed(pool, cannibalPrefab, 0.35f, waveNumber);
                }
                else if (waveNumber <= 9)
                {
                    AddIfGroundAllowed(pool, koboldPrefab, 0.25f, waveNumber);
                    AddIfGroundAllowed(pool, cannibalPrefab, 0.25f, waveNumber);
                    AddIfGroundAllowed(pool, orkPrefab, 0.30f, waveNumber);
                    AddIfGroundAllowed(pool, trollPrefab, 0.20f, waveNumber);
                }
                else
                {
                    AddIfGroundAllowed(pool, koboldPrefab, 0.18f, waveNumber);
                    AddIfGroundAllowed(pool, cannibalPrefab, 0.20f, waveNumber);
                    AddIfGroundAllowed(pool, orkPrefab, 0.34f, waveNumber);
                    AddIfGroundAllowed(pool, trollPrefab, 0.28f, waveNumber);
                }
            }
            else
            {
                // Cyclic progression across Tiers 1..9 (Rounds 11..100), smoothly shifting toward elite enemies
                float tierProgress = Mathf.Clamp01(tier / 9f);
                if (stepInCycle <= 3)
                {
                    AddIfGroundAllowed(pool, slimePrefab, Mathf.Lerp(0.18f, 0.04f, tierProgress), waveNumber);
                    AddIfGroundAllowed(pool, zombiePrefab, Mathf.Lerp(0.32f, 0.14f, tierProgress), waveNumber);
                    AddIfGroundAllowed(pool, koboldPrefab, Mathf.Lerp(0.35f, 0.32f, tierProgress), waveNumber);
                    AddIfGroundAllowed(pool, orkPrefab, Mathf.Lerp(0.15f, 0.30f, tierProgress), waveNumber);
                    AddIfGroundAllowed(pool, cannibalPrefab, Mathf.Lerp(0.0f, 0.20f, tierProgress), waveNumber);
                }
                else if (stepInCycle <= 6)
                {
                    AddIfGroundAllowed(pool, zombiePrefab, Mathf.Lerp(0.20f, 0.06f, tierProgress), waveNumber);
                    AddIfGroundAllowed(pool, koboldPrefab, Mathf.Lerp(0.28f, 0.20f, tierProgress), waveNumber);
                    AddIfGroundAllowed(pool, cannibalPrefab, Mathf.Lerp(0.27f, 0.30f, tierProgress), waveNumber);
                    AddIfGroundAllowed(pool, orkPrefab, Mathf.Lerp(0.20f, 0.28f, tierProgress), waveNumber);
                    AddIfGroundAllowed(pool, trollPrefab, Mathf.Lerp(0.05f, 0.16f, tierProgress), waveNumber);
                }
                else if (stepInCycle <= 9)
                {
                    AddIfGroundAllowed(pool, koboldPrefab, Mathf.Lerp(0.18f, 0.10f, tierProgress), waveNumber);
                    AddIfGroundAllowed(pool, cannibalPrefab, Mathf.Lerp(0.24f, 0.22f, tierProgress), waveNumber);
                    AddIfGroundAllowed(pool, orkPrefab, Mathf.Lerp(0.34f, 0.36f, tierProgress), waveNumber);
                    AddIfGroundAllowed(pool, trollPrefab, Mathf.Lerp(0.24f, 0.32f, tierProgress), waveNumber);
                }
                else
                {
                    AddIfGroundAllowed(pool, cannibalPrefab, Mathf.Lerp(0.20f, 0.18f, tierProgress), waveNumber);
                    AddIfGroundAllowed(pool, orkPrefab, Mathf.Lerp(0.45f, 0.38f, tierProgress), waveNumber);
                    AddIfGroundAllowed(pool, trollPrefab, Mathf.Lerp(0.35f, 0.44f, tierProgress), waveNumber);
                }
            }

            if (HasConfiguredRoster())
            {
                // Ensure custom or newly unlocked ground roster entries also participate (and act as fallback if tier filtered everything out)
                for (int i = 0; i < enemyRoster.Count; i++)
                {
                    EnemySpawnOption opt = enemyRoster[i];
                    if (!IsRosterEntryAllowed(opt, waveNumber) || opt.isBoss || IsFlyingPrefab(opt.prefab))
                        continue;

                    bool alreadyInPool = pool.Exists(item => item.prefab == opt.prefab);
                    if (!alreadyInPool && (pool.Count == 0 || !IsStandardGroundLibraryPrefab(opt.prefab)))
                    {
                        pool.Add((opt.prefab, Mathf.Max(0.01f, opt.spawnWeight)));
                    }
                }
            }

            return pool;
        }

        private bool IsStandardGroundLibraryPrefab(GameObject prefab)
        {
            return prefab == slimePrefab || prefab == zombiePrefab || prefab == koboldPrefab ||
                   prefab == cannibalPrefab || prefab == orkPrefab || prefab == trollPrefab;
        }

        private void AddIfGroundAllowed(List<(GameObject prefab, float weight)> pool, GameObject prefab, float weight, int roundNumber)
        {
            if (prefab == null || weight <= 0f) return;

            if (HasConfiguredRoster())
            {
                EnemySpawnOption opt = FindRosterOption(prefab);
                if (!IsRosterEntryAllowed(opt, roundNumber) || opt.isBoss || IsFlyingPrefab(prefab))
                    return;

                weight *= Mathf.Max(0.01f, opt.spawnWeight);
            }

            AddIfGround(pool, prefab, weight);
        }

        private void AddGroundFallbackPrefabs(List<(GameObject prefab, float weight)> pool)
        {
            AddIfGround(pool, slimePrefab, 1f);
            AddIfGround(pool, zombiePrefab, 1f);
            AddIfGround(pool, koboldPrefab, 1f);
            AddIfGround(pool, cannibalPrefab, 1f);
            AddIfGround(pool, orkPrefab, 1f);
            AddIfGround(pool, trollPrefab, 1f);
        }

        private static void AddIfGround(List<(GameObject prefab, float weight)> pool, GameObject prefab, float weight)
        {
            if (prefab == null || weight <= 0f) return;
            Enemy enemyComp = prefab.GetComponent<Enemy>();
            if (enemyComp != null && enemyComp.IsFlying) return;
            pool.Add((prefab, weight));
        }

        [ContextMenu("Start Next Wave")]
        public void StartNextWave()
        {
            if (isWaveRunning) return;
            if (!useDynamicWaves && (waves == null || waves.Count == 0)) return;

            int nextIndex = useDynamicWaves
                ? (loopAfterMaxRound ? (currentWaveIndex % MaxRounds) : Mathf.Clamp(currentWaveIndex, 0, MaxRounds - 1))
                : Mathf.Clamp(currentWaveIndex, 0, waves.Count - 1);
            BeginWave(nextIndex);
        }

        public void ReplayWave()
        {
            if (isWaveRunning) return;
            if (!useDynamicWaves && (waves == null || waves.Count == 0)) return;

            int prevIndex = useDynamicWaves
                ? (currentWaveIndex > 0 ? currentWaveIndex - 1 : (loopAfterMaxRound ? MaxRounds - 1 : 0))
                : Mathf.Max(0, currentWaveIndex - 1);
            BeginWave(prevIndex);
        }

        public void ExitCombat()
        {
            if (activeWaveCoroutine != null)
            {
                StopCoroutine(activeWaveCoroutine);
                activeWaveCoroutine = null;
            }

            ClearAllCombatEnemies();

            Heroes[] heroes = FindObjectsByType<Heroes>(FindObjectsSortMode.None);
            foreach (Heroes hero in heroes)
            {
                if (hero != null)
                {
                    hero.CancelActiveTargeting();
                }
            }

            isWaveRunning = false;
            spawned = 0;
            waveSize = 0;
            waveGold = 0;
            waveExperience = 0;
            LastLoot = null;

            if (castle != null)
            {
                castle.RestoreHealth();
                castle.RestoreMana();
            }

            if (preparationMenu != null)
            {
                preparationMenu.SetActive(true);
            }
        }

        private void ClearAllCombatEnemies()
        {
            foreach (GameObject enemyObj in activeEnemies)
            {
                if (enemyObj != null) Destroy(enemyObj);
            }
            activeEnemies.Clear();

            Enemy[] strayEnemies = FindObjectsByType<Enemy>(FindObjectsSortMode.None);
            foreach (Enemy enemy in strayEnemies)
            {
                if (enemy == null || enemy.IsTrainingDummy) continue;
                Destroy(enemy.gameObject);
            }
        }

        private void BeginWave(int index)
        {
            if (castle != null)
            {
                castle.RestoreHealth();
                castle.RestoreMana();
            }
            if (preparationMenu != null) preparationMenu.SetActive(false);
            activeWaveCoroutine = StartCoroutine(SpawnWaveRoutine(index));
        }

        private IEnumerator SpawnWaveRoutine(int index)
        {
            WaveData wave = GetWaveData(index);
            LastLoot = null;
            CurrentWave = useDynamicWaves ? GetRoundNumberForIndex(index) : index + 1;
            spawned = 0;
            waveGold = 0;
            waveExperience = 0;
            waveSize = 0;
            foreach (var group in wave.spawnItems)
                if (group.enemyPrefab != null) waveSize += group.count;
            isWaveRunning = true;
            Debug.Log($"=== Starting {wave.waveName} ({waveSize} enemies in {waveSpawnDuration:0.#}s) ===");

            System.Random roundRng = deterministicSeedPerRound
                ? new System.Random(unchecked(deterministicSeedBase + CurrentWave * 7919))
                : null;

            List<GameObject> spawnQueue = new List<GameObject>(waveSize);
            foreach (var item in wave.spawnItems)
            {
                if (item.enemyPrefab == null) continue;
                for (int i = 0; i < item.count; i++)
                {
                    spawnQueue.Add(item.enemyPrefab);
                }
            }

            if (randomizeSpawnOrder && spawnQueue.Count > 1)
            {
                for (int i = spawnQueue.Count - 1; i > 0; i--)
                {
                    int j = roundRng != null ? roundRng.Next(0, i + 1) : UnityEngine.Random.Range(0, i + 1);
                    GameObject temp = spawnQueue[i];
                    spawnQueue[i] = spawnQueue[j];
                    spawnQueue[j] = temp;
                }
            }

            if (waveSpawnDuration > 0f && spawnQueue.Count > 0)
            {
                float[] spawnTimes = new float[spawnQueue.Count];
                spawnTimes[0] = 0f;
                for (int i = 1; i < spawnTimes.Length; i++)
                {
                    spawnTimes[i] = roundRng != null
                        ? (float)(roundRng.NextDouble() * waveSpawnDuration)
                        : UnityEngine.Random.Range(0f, waveSpawnDuration);
                }
                Array.Sort(spawnTimes);

                float elapsed = 0f;
                int nextIndex = 0;
                while (nextIndex < spawnQueue.Count)
                {
                    if (EndDefeatedWave()) yield break;

                    while (nextIndex < spawnQueue.Count && elapsed >= spawnTimes[nextIndex])
                    {
                        float offsetX = NextSpawnOffsetX(roundRng);
                        SpawnEnemy(spawnQueue[nextIndex], offsetX);
                        nextIndex++;
                    }

                    elapsed += Time.deltaTime;
                    yield return null;
                }
            }
            else
            {
                foreach (var item in wave.spawnItems)
                {
                    if (item.enemyPrefab == null) continue;

                    for (int i = 0; i < item.count; i++)
                    {
                        if (EndDefeatedWave()) yield break;
                        float offsetX = NextSpawnOffsetX(roundRng);
                        SpawnEnemy(item.enemyPrefab, offsetX);
                        yield return new WaitForSeconds(item.spawnInterval);
                    }
                }
            }

            // Wait until all enemies in wave are killed
            while (activeEnemies.Count > 0)
            {
                if (EndDefeatedWave()) yield break;
                activeEnemies.RemoveAll(e => e == null);
                yield return new WaitForSeconds(0.5f);
            }

            Debug.Log($"=== {wave.waveName} CLEARED! ===");
            isWaveRunning = false;
            activeWaveCoroutine = null;
            WaveResult? result = null;
            if (castle != null && castle.Owner != null)
            {
                result = castle.Owner.CompleteWave(CurrentWave, wave.spawnItems.Exists(group =>
                    group.enemyPrefab != null && IsBossPrefab(group.enemyPrefab)), waveGold, waveExperience);
                castle.RestoreMana();
            }

            if (useDynamicWaves)
            {
                int nextWaveIdx = index + 1;
                currentWaveIndex = loopAfterMaxRound
                    ? (nextWaveIdx % MaxRounds)
                    : Mathf.Min(nextWaveIdx, MaxRounds - 1);
            }
            else
            {
                currentWaveIndex = Mathf.Max(currentWaveIndex, index + 1);
            }

            if (preparationMenu != null) preparationMenu.SetActive(true);

            if (result.HasValue)
            {
                LastLoot = result.Value.Loot;
                WaveCleared?.Invoke(result.Value);
            }

            if (autoStartNextWave && (useDynamicWaves ? (loopAfterMaxRound || index + 1 < MaxRounds) : currentWaveIndex < waves.Count))
            {
                yield return new WaitForSeconds(wave.delayBeforeNextWave);
                StartNextWave();
            }
        }

        private bool EndDefeatedWave()
        {
            if (castle == null || castle.Health > 0) return false;
            ClearAllCombatEnemies();
            isWaveRunning = false;
            activeWaveCoroutine = null;
            castle.RestoreMana();
            if (preparationMenu != null) preparationMenu.SetActive(true);
            return true;
        }

        private void CountKillReward(int gold, int xp)
        {
            waveGold += gold;
            waveExperience += xp;
        }

        private static float NextSpawnOffsetX(System.Random roundRng)
        {
            return roundRng != null
                ? (float)(roundRng.NextDouble() * 0.30 - 0.15)
                : UnityEngine.Random.Range(-0.15f, 0.15f);
        }

        private void SpawnEnemy(GameObject prefab, float offsetX)
        {
            float baseX = spawnPoint != null ? spawnPoint.position.x : defaultSpawnX;

            bool isFlying = false;
            Enemy enemyComp = prefab.GetComponent<Enemy>();
            if (enemyComp != null)
            {
                isFlying = enemyComp.IsFlying;
            }

            float spawnY = isFlying ? flyingY : groundY;
            Vector3 pos = new Vector3(baseX + offsetX, spawnY, 0f);

            GameObject enemy = Instantiate(prefab, pos, Quaternion.identity);

            if (enemy.TryGetComponent<Enemy>(out var combatant))
            {
                combatant.ApplyWaveScaling(CurrentWave, enemyStatGrowthPerWave);

                EnemySpawnOption opt = FindRosterOption(prefab);
                bool hasPerEnemyOverride = opt != null && opt.overrideStats;
                bool hasGlobalOverride =
                    !Mathf.Approximately(globalHpMultiplier, 1f) ||
                    !Mathf.Approximately(globalDamageMultiplier, 1f) ||
                    !Mathf.Approximately(globalSpeedMultiplier, 1f) ||
                    !Mathf.Approximately(globalRewardMultiplier, 1f);

                if (hasPerEnemyOverride || hasGlobalOverride)
                {
                    float hpMult = Mathf.Max(0.01f, globalHpMultiplier) * (hasPerEnemyOverride ? Mathf.Max(0.01f, opt.hpMultiplier) : 1f);
                    float dmgMult = Mathf.Max(0.01f, globalDamageMultiplier) * (hasPerEnemyOverride ? Mathf.Max(0.01f, opt.damageMultiplier) : 1f);
                    float spdMult = Mathf.Max(0.01f, globalSpeedMultiplier) * (hasPerEnemyOverride ? Mathf.Max(0.01f, opt.speedMultiplier) : 1f);
                    float rwdMult = Mathf.Max(0.01f, globalRewardMultiplier);

                    combatant.ApplyRuntimeStatOverrides(
                        hpMult,
                        dmgMult,
                        spdMult,
                        rwdMult,
                        hasPerEnemyOverride ? opt.flatMaxHp : 0f,
                        hasPerEnemyOverride ? opt.flatAttackDamage : 0f,
                        hasPerEnemyOverride ? opt.flatMoveSpeed : 0f,
                        hasPerEnemyOverride ? opt.flatGoldReward : 0,
                        hasPerEnemyOverride ? opt.flatExpReward : 0
                    );
                }

                if (castle) combatant.WaveKillReward = CountKillReward;
            }
            spawned++;
            activeEnemies.Add(enemy);
            Debug.Log($"[WaveSpawner] Spawned {prefab.name} at {pos}");
        }
    }
}
