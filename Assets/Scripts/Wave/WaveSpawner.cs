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

        [Header("Enemy Prefab Library")]
        [SerializeField] private GameObject slimePrefab;
        [SerializeField] private GameObject zombiePrefab;
        [SerializeField] private GameObject koboldPrefab;
        [SerializeField] private GameObject cannibalPrefab;
        [SerializeField] private GameObject orkPrefab;
        [SerializeField] private GameObject trollPrefab;
        [SerializeField] private GameObject harpyPrefab;
        [SerializeField] private GameObject taurenPrefab;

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

        private void Start()
        {
            useDynamicWaves = waves == null || waves.Count == 0;

            if (castle != null && castle.Owner != null)
            {
                currentWaveIndex = useDynamicWaves
                    ? Mathf.Max(0, castle.Owner.ClearedWaves)
                    : Mathf.Clamp(castle.Owner.ClearedWaves, 0, waves.Count);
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

        public int GetEnemyCountForWave(int waveNumber)
        {
            int step = Mathf.Max(0, waveNumber - 1);
            return Mathf.Min(maxWaveEnemies, initialWaveEnemies + step * enemyIncreasePerWave);
        }

        private WaveData GetWaveData(int index)
        {
            int waveNumber = Mathf.Max(1, index + 1);
            if (!useDynamicWaves && waves != null && waves.Count > 0)
            {
                return waves[Mathf.Clamp(index, 0, waves.Count - 1)];
            }

            return BuildDynamicWave(waveNumber);
        }

        private WaveData BuildDynamicWave(int waveNumber)
        {
            int targetTotal = GetEnemyCountForWave(waveNumber);
            bool allowFlying = waveNumber >= flyingUnlockWave;
            bool includeBoss = taurenPrefab != null && waveNumber % 5 == 0;

            WaveData wave = new WaveData
            {
                waveName = $"Wave {waveNumber}"
            };

            float interval = targetTotal > 0 && waveSpawnDuration > 0f
                ? waveSpawnDuration / targetTotal
                : 0.4f;

            int remaining = targetTotal;
            int bossCount = 0;
            if (includeBoss && remaining > 0)
            {
                bossCount = 1;
                remaining -= bossCount;
            }

            int flyingCount = 0;
            if (allowFlying && harpyPrefab != null && remaining > 1)
            {
                float flyingRatio = Mathf.Lerp(0.18f, 0.28f, Mathf.Clamp01((waveNumber - flyingUnlockWave) / 15f));
                flyingCount = Mathf.Clamp(Mathf.RoundToInt(remaining * flyingRatio), 1, remaining - 1);
                remaining -= flyingCount;
            }

            List<(GameObject prefab, float weight)> groundPool = BuildGroundPool(waveNumber);
            if (groundPool.Count == 0)
            {
                AddGroundFallbackPrefabs(groundPool);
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

            if (flyingCount > 0 && harpyPrefab != null)
            {
                wave.spawnItems.Add(new WaveSpawnItem
                {
                    enemyPrefab = harpyPrefab,
                    count = flyingCount,
                    spawnInterval = interval
                });
            }

            if (bossCount > 0 && taurenPrefab != null)
            {
                wave.spawnItems.Add(new WaveSpawnItem
                {
                    enemyPrefab = taurenPrefab,
                    count = bossCount,
                    spawnInterval = interval
                });
            }

            return wave;
        }

        private List<(GameObject prefab, float weight)> BuildGroundPool(int waveNumber)
        {
            var pool = new List<(GameObject prefab, float weight)>();

            if (waveNumber <= 2)
            {
                AddIfGround(pool, slimePrefab, 0.55f);
                AddIfGround(pool, zombiePrefab, 0.45f);
            }
            else if (waveNumber <= 4)
            {
                AddIfGround(pool, slimePrefab, 0.35f);
                AddIfGround(pool, zombiePrefab, 0.35f);
                AddIfGround(pool, koboldPrefab, 0.30f);
            }
            else if (waveNumber <= 6)
            {
                AddIfGround(pool, zombiePrefab, 0.30f);
                AddIfGround(pool, koboldPrefab, 0.35f);
                AddIfGround(pool, cannibalPrefab, 0.35f);
            }
            else if (waveNumber <= 9)
            {
                AddIfGround(pool, koboldPrefab, 0.25f);
                AddIfGround(pool, cannibalPrefab, 0.25f);
                AddIfGround(pool, orkPrefab, 0.30f);
                AddIfGround(pool, trollPrefab, 0.20f);
            }
            else
            {
                AddIfGround(pool, koboldPrefab, 0.18f);
                AddIfGround(pool, cannibalPrefab, 0.20f);
                AddIfGround(pool, orkPrefab, 0.34f);
                AddIfGround(pool, trollPrefab, 0.28f);
            }

            return pool;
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
                ? currentWaveIndex
                : Mathf.Min(currentWaveIndex, waves.Count - 1);
            BeginWave(nextIndex);
        }

        public void ReplayWave()
        {
            if (isWaveRunning) return;
            if (!useDynamicWaves && (waves == null || waves.Count == 0)) return;

            BeginWave(Mathf.Max(0, currentWaveIndex - 1));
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
            CurrentWave = index + 1;
            spawned = 0;
            waveGold = 0;
            waveExperience = 0;
            waveSize = 0;
            foreach (var group in wave.spawnItems)
                if (group.enemyPrefab != null) waveSize += group.count;
            isWaveRunning = true;
            Debug.Log($"=== Starting {wave.waveName} ({waveSize} enemies in {waveSpawnDuration:0.#}s) ===");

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
                    int j = UnityEngine.Random.Range(0, i + 1);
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
                    spawnTimes[i] = UnityEngine.Random.Range(0f, waveSpawnDuration);
                }
                Array.Sort(spawnTimes);

                float elapsed = 0f;
                int nextIndex = 0;
                while (nextIndex < spawnQueue.Count)
                {
                    if (EndDefeatedWave()) yield break;

                    while (nextIndex < spawnQueue.Count && elapsed >= spawnTimes[nextIndex])
                    {
                        SpawnEnemy(spawnQueue[nextIndex]);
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
                        SpawnEnemy(item.enemyPrefab);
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
                result = castle.Owner.CompleteWave(index + 1, wave.spawnItems.Exists(group =>
                    group.enemyPrefab != null && group.enemyPrefab == taurenPrefab), waveGold, waveExperience);
                castle.RestoreMana();
            }
            currentWaveIndex = Mathf.Max(currentWaveIndex, index + 1);
            if (preparationMenu != null) preparationMenu.SetActive(true);

            if (result.HasValue)
            {
                LastLoot = result.Value.Loot;
                WaveCleared?.Invoke(result.Value);
            }

            if (autoStartNextWave && (useDynamicWaves || currentWaveIndex < waves.Count))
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

        private void SpawnEnemy(GameObject prefab)
        {
            float baseX = spawnPoint != null ? spawnPoint.position.x : defaultSpawnX;

            bool isFlying = false;
            Enemy enemyComp = prefab.GetComponent<Enemy>();
            if (enemyComp != null)
            {
                isFlying = enemyComp.IsFlying;
            }

            float spawnY = isFlying ? flyingY : groundY;
            float offsetX = UnityEngine.Random.Range(-0.15f, 0.15f);
            Vector3 pos = new Vector3(baseX + offsetX, spawnY, 0f);

            GameObject enemy = Instantiate(prefab, pos, Quaternion.identity);

            if (enemy.TryGetComponent<Enemy>(out var combatant))
            {
                combatant.ApplyWaveScaling(CurrentWave, enemyStatGrowthPerWave);
                if (castle) combatant.WaveKillReward = CountKillReward;
            }
            spawned++;
            activeEnemies.Add(enemy);
            Debug.Log($"[WaveSpawner] Spawned {prefab.name} at {pos}");
        }
    }
}
