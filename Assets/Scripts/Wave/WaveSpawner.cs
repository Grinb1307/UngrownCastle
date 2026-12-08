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
            // Auto configure default waves if list is empty
            if (waves == null || waves.Count == 0)
            {
                SetupDefaultWaves();
            }

            if (castle != null && castle.Owner != null)
                currentWaveIndex = Mathf.Clamp(castle.Owner.ClearedWaves, 0, waves.Count);

            BindBattleButtonIfUnwired();

            // Auto-start wave 1 if enabled
            if (autoStartNextWave && waves.Count > 0)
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

        private void SetupDefaultWaves()
        {
            waves = new List<WaveData>();

            // Wave 1: Slimes
            if (slimePrefab != null)
            {
                WaveData w1 = new WaveData { waveName = "Wave 1 - Slime Invasion" };
                w1.spawnItems.Add(new WaveSpawnItem { enemyPrefab = slimePrefab, count = 10, spawnInterval = 1.2f });
                waves.Add(w1);
            }

            // Wave 2: Slimes + Zombies
            if (zombiePrefab != null)
            {
                WaveData w2 = new WaveData { waveName = "Wave 2 - The Walking Dead" };
                if (slimePrefab != null) w2.spawnItems.Add(new WaveSpawnItem { enemyPrefab = slimePrefab, count = 6, spawnInterval = 1.0f });
                w2.spawnItems.Add(new WaveSpawnItem { enemyPrefab = zombiePrefab, count = 7, spawnInterval = 1.2f });
                waves.Add(w2);
            }

            // Wave 3: Zombies + Kobolds
            if (koboldPrefab != null)
            {
                WaveData w3 = new WaveData { waveName = "Wave 3 - Kobold Patrol" };
                if (zombiePrefab != null) w3.spawnItems.Add(new WaveSpawnItem { enemyPrefab = zombiePrefab, count = 8, spawnInterval = 1.0f });
                w3.spawnItems.Add(new WaveSpawnItem { enemyPrefab = koboldPrefab, count = 7, spawnInterval = 1.2f });
                waves.Add(w3);
            }

            // Wave 4: Orks & Trolls
            if (orkPrefab != null)
            {
                WaveData w4 = new WaveData { waveName = "Wave 4 - Ork Vanguard" };
                w4.spawnItems.Add(new WaveSpawnItem { enemyPrefab = orkPrefab, count = 13, spawnInterval = 1.0f });
                if (trollPrefab != null) w4.spawnItems.Add(new WaveSpawnItem { enemyPrefab = trollPrefab, count = 4, spawnInterval = 2.0f });
                waves.Add(w4);
            }

            // Wave 5: Ork escort, flying Harpies and the Tauren boss
            if (taurenPrefab != null)
            {
                WaveData w5 = new WaveData { waveName = "Wave 5 - Tauren Chieftain" };
                if (orkPrefab != null) w5.spawnItems.Add(new WaveSpawnItem { enemyPrefab = orkPrefab, count = 10, spawnInterval = 1.0f });
                if (harpyPrefab != null) w5.spawnItems.Add(new WaveSpawnItem { enemyPrefab = harpyPrefab, count = 8, spawnInterval = 1.5f });
                w5.spawnItems.Add(new WaveSpawnItem { enemyPrefab = taurenPrefab, count = 1, spawnInterval = 1.0f });
                waves.Add(w5);
            }
        }

        [ContextMenu("Start Next Wave")]
        public void StartNextWave()
        {
            if (isWaveRunning || waves.Count == 0) return;
            BeginWave(Mathf.Min(currentWaveIndex, waves.Count - 1));
        }

        public void ReplayWave()
        {
            if (isWaveRunning || waves.Count == 0) return;
            BeginWave(Mathf.Max(0, currentWaveIndex - 1));
        }

        private void BeginWave(int index)
        {
            if (castle != null) castle.RestoreHealth();
            if (preparationMenu != null) preparationMenu.SetActive(false);
            StartCoroutine(SpawnWaveRoutine(index));
        }

        private IEnumerator SpawnWaveRoutine(int index)
        {
            WaveData wave = waves[index];
            LastLoot = null;
            CurrentWave = index + 1;
            spawned = 0;
            waveGold = 0;
            waveExperience = 0;
            waveSize = 0;
            foreach (var group in wave.spawnItems)
                if (group.enemyPrefab != null) waveSize += group.count;
            isWaveRunning = true;
            Debug.Log($"=== Starting {wave.waveName} ===");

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

            // Wait until all enemies in wave are killed
            while (activeEnemies.Count > 0)
            {
                if (EndDefeatedWave()) yield break;
                activeEnemies.RemoveAll(e => e == null);
                yield return new WaitForSeconds(0.5f);
            }

            Debug.Log($"=== {wave.waveName} CLEARED! ===");
            isWaveRunning = false;
            WaveResult? result = null;
            if (castle != null && castle.Owner != null)
                result = castle.Owner.CompleteWave(index + 1, wave.spawnItems.Exists(group =>
                    group.enemyPrefab != null && group.enemyPrefab == taurenPrefab), waveGold, waveExperience);
            currentWaveIndex = Mathf.Max(currentWaveIndex, index + 1);
            if (preparationMenu != null) preparationMenu.SetActive(true);

            if (result.HasValue)
            {
                LastLoot = result.Value.Loot;
                WaveCleared?.Invoke(result.Value);
            }

            if (autoStartNextWave && currentWaveIndex < waves.Count)
            {
                yield return new WaitForSeconds(wave.delayBeforeNextWave);
                StartNextWave();
            }
        }

        private bool EndDefeatedWave()
        {
            if (castle == null || castle.Health > 0) return false;
            foreach (GameObject enemy in activeEnemies)
                if (enemy != null) Destroy(enemy);
            activeEnemies.Clear();
            isWaveRunning = false;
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
            // Base X from spawnPoint (or defaultSpawnX fallback)
            float baseX = spawnPoint != null ? spawnPoint.position.x : defaultSpawnX;

            // Check if flying enemy
            bool isFlying = false;
            Enemy enemyComp = prefab.GetComponent<Enemy>();
            if (enemyComp != null)
            {
                isFlying = enemyComp.IsFlying;
            }

            // Y: flying enemies go higher, ground enemies use groundY
            float spawnY = isFlying ? flyingY : groundY;

            // Slight X variation so enemies don't all stack at same X
            float offsetX = UnityEngine.Random.Range(-0.15f, 0.15f);

            Vector3 pos = new Vector3(baseX + offsetX, spawnY, 0f);

            GameObject enemy = Instantiate(prefab, pos, Quaternion.identity);

            if (castle && enemy.TryGetComponent<Enemy>(out var combatant))
                combatant.WaveKillReward = CountKillReward;
            spawned++;
            activeEnemies.Add(enemy);
            Debug.Log($"[WaveSpawner] Spawned {prefab.name} at {pos}");
        }
    }
}
