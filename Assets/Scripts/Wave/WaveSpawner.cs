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
        [Header("Wave Config (ScriptableObject)")]
        [SerializeField] private WaveConfigSO waveConfig;

        [Header("Spawn Settings")]
        [SerializeField] private Transform spawnPoint;
        [SerializeField] private float defaultSpawnX = 10f;
        [SerializeField] private float groundY = 0f;
        [SerializeField] private bool autoStartNextWave = false;

        [Header("Round upgrade board")]
        [SerializeField] private CastleUpgrades castle;
        [SerializeField] private GameObject preparationMenu;

        // Runtime config populated from waveConfig
        private float flyingY = 1.5f;
        private List<WaveData> waves = new List<WaveData>();
        private bool randomizeSpawnOrder = true;
        private float waveSpawnDuration = 20f;
        private bool useAutoRounds = true;
        private int maxRounds = 100;
        private bool loopAfterMaxRound = true;
        private float enemyCountGrowthPerCycle = 0.25f;
        private float enemyStatGrowthPerWave = 0.025f;

        private GameObject slimePrefab;
        private GameObject zombiePrefab;
        private GameObject koboldPrefab;
        private GameObject cannibalPrefab;
        private GameObject orkPrefab;
        private GameObject trollPrefab;
        private GameObject harpyPrefab;
        private GameObject slimeKingPrefab;
        private GameObject zombieKingPrefab;
        private GameObject giantKingPrefab;
        private GameObject sexySlimePrefab;
        private GameObject orcZeppelinPrefab;

        private List<EnemySpawnOption> enemyRoster = new List<EnemySpawnOption>();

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
        public int MaxRounds => Mathf.Max(1, waveConfig != null ? waveConfig.maxRounds : maxRounds);
        public int NextRoundNumber => GetRoundNumberForIndex(currentWaveIndex);

        private void OnValidate()
        {
            ApplyWaveConfig();
            PopulateDefaultRosterIfEmpty();
            SyncLibraryToRoster();
        }

        public void ApplyWaveConfig()
        {
            if (waveConfig == null) return;

            if (waveConfig.waves != null && waveConfig.waves.Count > 0)
            {
                waves = waveConfig.waves;
            }

            randomizeSpawnOrder = waveConfig.randomizeSpawnOrder;
            waveSpawnDuration = waveConfig.waveSpawnDuration;
            useAutoRounds = waveConfig.useAutoRounds;
            maxRounds = waveConfig.maxRounds;
            loopAfterMaxRound = waveConfig.loopAfterMaxRound;
            enemyCountGrowthPerCycle = waveConfig.enemyCountGrowthPerCycle;
            enemyStatGrowthPerWave = waveConfig.enemyStatGrowthPerWave;

            slimePrefab = waveConfig.slimePrefab;
            zombiePrefab = waveConfig.zombiePrefab;
            koboldPrefab = waveConfig.koboldPrefab;
            cannibalPrefab = waveConfig.cannibalPrefab;
            orkPrefab = waveConfig.orkPrefab;
            trollPrefab = waveConfig.trollPrefab;
            harpyPrefab = waveConfig.harpyPrefab;
            slimeKingPrefab = waveConfig.slimeKingPrefab;
            zombieKingPrefab = waveConfig.zombieKingPrefab;
            giantKingPrefab = waveConfig.giantKingPrefab;
            sexySlimePrefab = waveConfig.sexySlimePrefab;
            orcZeppelinPrefab = waveConfig.orcZeppelinPrefab;

            if (waveConfig.enemyRoster != null && waveConfig.enemyRoster.Count > 0)
            {
                enemyRoster = waveConfig.enemyRoster;
            }
        }

        [ContextMenu("Populate Default Enemy Roster")]
        public void PopulateDefaultRosterIfEmpty()
        {
            if (enemyRoster == null) enemyRoster = new List<EnemySpawnOption>();
            if (enemyRoster.Count > 0) return;

            bool hasAnyPrefab = slimePrefab != null || zombiePrefab != null || koboldPrefab != null ||
                                cannibalPrefab != null || orkPrefab != null || trollPrefab != null ||
                                harpyPrefab != null ||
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
            TryAddRosterEntry("Harpy (Flying)", harpyPrefab, 10, 1f, false);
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
            ApplyWaveConfig();
            PopulateDefaultRosterIfEmpty();
            SyncLibraryToRoster();
            useDynamicWaves = useAutoRounds || waves == null || waves.Count == 0;

            if (castle != null && castle.Owner != null)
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

        private bool HasConfiguredRoster()
        {
            return enemyRoster != null && enemyRoster.Count > 0;
        }

        private bool IsBossPrefab(GameObject prefab)
        {
            if (prefab == null) return false;
            EnemySpawnOption opt = FindRosterOption(prefab);
            if (opt != null) return opt.isBoss;
            return prefab == slimeKingPrefab ||
                   prefab == zombieKingPrefab ||
                   prefab == giantKingPrefab ||
                   prefab == sexySlimePrefab ||
                   prefab == orcZeppelinPrefab;
        }

        private List<GameObject> GetEnabledBossPrefabs()
        {
            var bosses = new List<GameObject>();
            if (HasConfiguredRoster())
            {
                for (int i = 0; i < enemyRoster.Count; i++)
                {
                    EnemySpawnOption opt = enemyRoster[i];
                    if (opt != null && opt.enabled && opt.isBoss && opt.prefab != null && !bosses.Contains(opt.prefab))
                    {
                        bosses.Add(opt.prefab);
                    }
                }
            }
            else
            {
                GameObject[] fallbacks = { slimeKingPrefab, sexySlimePrefab, zombieKingPrefab, giantKingPrefab, orcZeppelinPrefab };
                for (int i = 0; i < fallbacks.Length; i++)
                {
                    if (fallbacks[i] != null && !bosses.Contains(fallbacks[i]))
                    {
                        bosses.Add(fallbacks[i]);
                    }
                }
            }
            return bosses;
        }

        private WaveData BuildDynamicWave(int waveNumber)
        {
            int roundNumber = Mathf.Clamp(waveNumber, 1, MaxRounds);

            if (waves == null || waves.Count == 0)
            {
                return BuildFallbackWaveFromRoster(roundNumber);
            }

            int templateCount = waves.Count;
            int cycleIndex = (roundNumber - 1) / templateCount;
            int templateIndex = (roundNumber - 1) % templateCount;
            WaveData template = waves[templateIndex];
            float countMultiplier = 1f + cycleIndex * Mathf.Max(0f, enemyCountGrowthPerCycle);
            bool isBossRound = (roundNumber % 5) == 0;
            List<GameObject> enabledBosses = isBossRound ? GetEnabledBossPrefabs() : null;

            string templateTitle = template != null && !string.IsNullOrEmpty(template.waveName)
                ? template.waveName
                : $"Wave {templateIndex + 1}";

            WaveData wave = new WaveData
            {
                waveName = $"Round {roundNumber} - {templateTitle}",
                delayBeforeNextWave = template != null ? template.delayBeforeNextWave : 5f
            };

            bool addedBoss = false;
            if (template != null && template.spawnItems != null)
            {
                for (int i = 0; i < template.spawnItems.Count; i++)
                {
                    WaveSpawnItem item = template.spawnItems[i];
                    if (item == null || item.enemyPrefab == null || item.count <= 0)
                        continue;

                    if (IsBossPrefab(item.enemyPrefab))
                    {
                        if (!isBossRound || addedBoss || enabledBosses == null || enabledBosses.Count == 0)
                            continue;

                        GameObject rotatingBoss = enabledBosses[((roundNumber / 5) - 1) % enabledBosses.Count];
                        float bossInterval = item.spawnInterval > 0f ? item.spawnInterval : 1f;
                        wave.spawnItems.Add(new WaveSpawnItem
                        {
                            enemyPrefab = rotatingBoss,
                            count = 1,
                            spawnInterval = bossInterval
                        });
                        addedBoss = true;
                        continue;
                    }

                    EnemySpawnOption opt = FindRosterOption(item.enemyPrefab);
                    if (opt != null && !opt.enabled)
                        continue;

                    int scaledCount = Mathf.Max(1, Mathf.RoundToInt(item.count * countMultiplier));
                    float interval = item.spawnInterval > 0f
                        ? item.spawnInterval
                        : (waveSpawnDuration > 0f ? waveSpawnDuration / Mathf.Max(1, scaledCount) : 0.4f);

                    wave.spawnItems.Add(new WaveSpawnItem
                    {
                        enemyPrefab = item.enemyPrefab,
                        count = scaledCount,
                        spawnInterval = interval
                    });
                }
            }

            if (isBossRound && !addedBoss && enabledBosses != null && enabledBosses.Count > 0)
            {
                GameObject rotatingBoss = enabledBosses[((roundNumber / 5) - 1) % enabledBosses.Count];
                wave.spawnItems.Add(new WaveSpawnItem
                {
                    enemyPrefab = rotatingBoss,
                    count = 1,
                    spawnInterval = 1f
                });
            }

            return wave;
        }

        private WaveData BuildFallbackWaveFromRoster(int roundNumber)
        {
            WaveData wave = new WaveData
            {
                waveName = $"Round {roundNumber}"
            };

            var candidates = new List<GameObject>();
            if (HasConfiguredRoster())
            {
                for (int i = 0; i < enemyRoster.Count; i++)
                {
                    EnemySpawnOption opt = enemyRoster[i];
                    if (IsRosterEntryAllowed(opt, roundNumber) && !opt.isBoss)
                    {
                        candidates.Add(opt.prefab);
                    }
                }
            }

            if (candidates.Count == 0)
            {
                GameObject[] fallbacks = { slimePrefab, zombiePrefab, koboldPrefab, cannibalPrefab, orkPrefab, trollPrefab };
                for (int i = 0; i < fallbacks.Length; i++)
                {
                    if (fallbacks[i] != null) candidates.Add(fallbacks[i]);
                }
            }

            if (candidates.Count > 0)
            {
                int perType = Mathf.Max(2, 6 / candidates.Count + (roundNumber - 1));
                float interval = waveSpawnDuration > 0f
                    ? waveSpawnDuration / Mathf.Max(1, perType * candidates.Count)
                    : 0.4f;

                for (int i = 0; i < candidates.Count; i++)
                {
                    wave.spawnItems.Add(new WaveSpawnItem
                    {
                        enemyPrefab = candidates[i],
                        count = perType,
                        spawnInterval = interval
                    });
                }
            }

            return wave;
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

            System.Random roundRng = new System.Random(unchecked(1337 + CurrentWave * 7919));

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

            Enemy enemyComp = prefab.GetComponent<Enemy>();
            bool isFlying = enemyComp != null && enemyComp.IsFlying;
            float spawnY = isFlying
                ? (enemyComp.StatsData != null ? enemyComp.FlyY : flyingY)
                : groundY;

            Vector3 pos = new Vector3(baseX + offsetX, spawnY, 0f);

            GameObject enemy = Instantiate(prefab, pos, Quaternion.identity);

            if (enemy.TryGetComponent<Enemy>(out var combatant))
            {
                combatant.ApplyWaveScaling(CurrentWave, enemyStatGrowthPerWave);

                EnemySpawnOption opt = FindRosterOption(prefab);
                if (opt != null && opt.overrideStats)
                {
                    combatant.ApplyRuntimeStatOverrides(
                        Mathf.Max(0.01f, opt.hpMultiplier),
                        Mathf.Max(0.01f, opt.damageMultiplier),
                        Mathf.Max(0.01f, opt.speedMultiplier),
                        1f,
                        opt.flatMaxHp,
                        opt.flatAttackDamage,
                        opt.flatMoveSpeed,
                        opt.flatGoldReward,
                        opt.flatExpReward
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
