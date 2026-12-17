using System;
using System.Collections;
using System.Collections.Generic;
using BigInteger = System.Numerics.BigInteger;
using UnityEngine;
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

        private int battleWaveIndex;
        private bool repeatDefaultWaves;
        private bool isWaveRunning = false;
        private bool awaitingContinue;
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
        public event Action<WaveResult> WaveEnded;
        public string LastLoot { get; private set; }
        private int spawned;
        private int waveSize;
        private BigInteger waveGold;
        private BigInteger waveExperience;
        private BigInteger totalWaveExperience;
        public bool IsWaveRunning => isWaveRunning;

        private void Start()
        {
            // Auto configure default waves if list is empty
            if (waves == null || waves.Count == 0)
            {
                SetupDefaultWaves();
                // The campaign reuses its five formations, with Tauren in the last one.
                repeatDefaultWaves = castle && waves.Count == 5 && taurenPrefab;
            }

            if (castle != null && castle.Owner != null && castle.Owner.IsReady)
            {
                int limit = repeatDefaultWaves ? int.MaxValue : Mathf.Max(1, waves.Count);
                battleWaveIndex = Mathf.Min(castle.Owner.BattleWave - 1, limit);
                CurrentWave = Mathf.Min(castle.Owner.ReplayWaveNumber, limit);
            }

            // Auto-start wave 1 if enabled
            if (autoStartNextWave && waves.Count > 0)
            {
                StartNextWave();
            }
        }

        private void SetupDefaultWaves()
        {
            waves = new List<WaveData>();

            // Wave 1: Slimes
            if (slimePrefab != null)
            {
                WaveData w1 = new WaveData { waveName = "Wave 1 - Slime Invasion" };
                w1.spawnItems.Add(new WaveSpawnItem { enemyPrefab = slimePrefab, count = 30, spawnInterval = 1.2f });
                waves.Add(w1);
            }

            // Wave 2: Slimes + Zombies
            if (zombiePrefab != null)
            {
                WaveData w2 = new WaveData { waveName = "Wave 2 - The Walking Dead" };
                if (slimePrefab != null) w2.spawnItems.Add(new WaveSpawnItem { enemyPrefab = slimePrefab, count = 14, spawnInterval = 1.0f });
                w2.spawnItems.Add(new WaveSpawnItem { enemyPrefab = zombiePrefab, count = 18, spawnInterval = 1.2f });
                waves.Add(w2);
            }

            // Wave 3: Zombies + Kobolds
            if (koboldPrefab != null)
            {
                WaveData w3 = new WaveData { waveName = "Wave 3 - Kobold Patrol" };
                if (zombiePrefab != null) w3.spawnItems.Add(new WaveSpawnItem { enemyPrefab = zombiePrefab, count = 18, spawnInterval = 1.0f });
                w3.spawnItems.Add(new WaveSpawnItem { enemyPrefab = koboldPrefab, count = 17, spawnInterval = 1.2f });
                waves.Add(w3);
            }

            // Wave 4: Orks & Trolls
            if (orkPrefab != null)
            {
                WaveData w4 = new WaveData { waveName = "Wave 4 - Ork Vanguard" };
                w4.spawnItems.Add(new WaveSpawnItem { enemyPrefab = orkPrefab, count = 28, spawnInterval = 1.0f });
                if (trollPrefab != null) w4.spawnItems.Add(new WaveSpawnItem { enemyPrefab = trollPrefab, count = 10, spawnInterval = 2.0f });
                waves.Add(w4);
            }

            // Wave 5: Ork escort, flying Harpies and the Tauren boss
            if (taurenPrefab != null)
            {
                WaveData w5 = new WaveData { waveName = "Wave 5 - Tauren Chieftain" };
                if (orkPrefab != null) w5.spawnItems.Add(new WaveSpawnItem { enemyPrefab = orkPrefab, count = 23, spawnInterval = 1.0f });
                if (harpyPrefab != null) w5.spawnItems.Add(new WaveSpawnItem { enemyPrefab = harpyPrefab, count = 16, spawnInterval = 1.5f });
                w5.spawnItems.Add(new WaveSpawnItem { enemyPrefab = taurenPrefab, count = 1, spawnInterval = 1.0f });
                waves.Add(w5);
            }
        }

#if UNITY_EDITOR
        [ContextMenu("Test/Item Drop/Wave 5")]
        private void TestDropWave5() => SimulateBossDrop(5);

        [ContextMenu("Test/Item Drop/Wave 10")]
        private void TestDropWave10() => SimulateBossDrop(10);

        [ContextMenu("Test/Item Drop/Wave 20")]
        private void TestDropWave20() => SimulateBossDrop(20);

        private void SimulateBossDrop(int number)
        {
            if (!Application.isPlaying || IsWaveRunning || awaitingContinue || !castle ||
                !castle.Owner || !castle.Owner.IsReady || !preparationMenu || !preparationMenu.activeInHierarchy)
            {
                Debug.LogWarning("Hãy vào Play Mode, về sảnh và đóng popup kết quả trước khi thử rơi đồ.", this);
                return;
            }

            var player = castle.Owner;
            var result = player.TestBossDrop(number);
            string message = result.Loot != null
                ? $"+1 {WaveDrops.Name(result.Loot)}. Trong túi hiện có {player.GetItemCount(result.Loot)}."
                : number % 10 == 0 ? "Không còn chỗ chứa vật phẩm." : "Không rơi vật phẩm.";
            Debug.Log($"[Test] Wave {number} — {message}", this);
            preparationMenu.SetActive(false);
            PresentResult(result);
        }

        [ContextMenu("Test/Lose Wave")]
        private void TestLoseWave()
        {
            if (!Application.isPlaying || !IsWaveRunning || !castle || !castle.Owner || !castle.Owner.IsReady)
            {
                Debug.LogWarning("Hãy vào Play Mode và bắt đầu trận trước khi thử thua.", this);
                return;
            }

            // Let the running coroutine finish the wave and award EXP exactly once.
            castle.ForceDefeatForTest();
        }
#endif

        [ContextMenu("Start Next Wave")]
        public void StartNextWave()
        {
            if (isWaveRunning || awaitingContinue || waves.Count == 0) return;
            if (!repeatDefaultWaves && battleWaveIndex >= waves.Count && preparationMenu == null) return;
            BeginWave(Mathf.Min(battleWaveIndex, repeatDefaultWaves ? int.MaxValue - 1 : waves.Count - 1));
        }

        public void ReplayWave()
        {
            if (isWaveRunning || awaitingContinue || waves.Count == 0) return;
            BeginWave(CurrentWave - 1);
        }

        private void SetWaveRunning(bool running)
        {
            isWaveRunning = running;
            if (GameManager._i) GameManager._i.SetBattleSpeedControl(running);
        }

        private void BeginWave(int index)
        {
            // Both buttons retry this wave until a victory advances Battle.
            battleWaveIndex = index;
            CurrentWave = index + 1;
            if (castle && castle.Owner) castle.Owner.MarkWaveStarted(CurrentWave);
            if (castle != null) castle.RestoreHealth();
            if (preparationMenu != null) preparationMenu.SetActive(false);
            StartCoroutine(SpawnWaveRoutine(index));
        }

        private float frostEnd, nextManaPulse;

        private void Update()
        {
            if (!isWaveRunning || !castle || Time.time < nextManaPulse) return;
            nextManaPulse += 5f;
            if (Player.HasEffect("mana-crystal") && castle.Garrison)
                castle.Garrison.RestoreHeroMana();
        }

        private IEnumerator SpawnWaveRoutine(int index)
        {
            WaveData wave = waves[index % waves.Count];
            LastLoot = null;
            spawned = 0;
            waveGold = 0;
            waveExperience = 0;
            totalWaveExperience = 0;
            waveSize = 0;

            foreach (var group in wave.spawnItems)
            {
                if (group.enemyPrefab == null)
                    continue;

                waveSize += group.count;

                if (group.enemyPrefab.TryGetComponent<Enemy>(out var enemy))
                {
                    totalWaveExperience += (BigInteger)enemy.ExpReward * group.count;
                }
            }

            SetWaveRunning(true);
            nextManaPulse = Time.time + 5f;
            frostEnd = Player.HasEffect("frost-seal") ? Time.time + 6f : 0f;
            Debug.Log($"=== Starting wave {CurrentWave} ===");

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

            // The last enemy can disappear in the same frame the castle falls.
            if (EndDefeatedWave()) yield break;
            Debug.Log($"=== Wave {CurrentWave} CLEARED! ===");
            SetWaveRunning(false);
            WaveResult? result = null;
            if (castle != null && castle.Owner != null)
                result = castle.Owner.CompleteWave(index + 1, wave.spawnItems.Exists(group =>
                    group.enemyPrefab != null && group.enemyPrefab == taurenPrefab), waveGold, waveExperience);
            battleWaveIndex = index + 1;
            LastLoot = result?.Loot;
            PresentResult(result);

            if (autoStartNextWave && (repeatDefaultWaves || battleWaveIndex < waves.Count))
            {
                while (awaitingContinue) yield return null;
                yield return new WaitForSeconds(wave.delayBeforeNextWave);
                StartNextWave();
            }
        }

        private void PresentResult(WaveResult? result)
        {
            // Standalone test scenes may have no player or result panel.
            if (!result.HasValue || WaveEnded == null)
            {
                if (preparationMenu) preparationMenu.SetActive(true);
                return;
            }

            awaitingContinue = true;
            WaveEnded.Invoke(result.Value);
        }

        public void ContinueAfterResult()
        {
            if (!awaitingContinue) return;
            awaitingContinue = false;
            if (preparationMenu) preparationMenu.SetActive(true);
        }

        private bool EndDefeatedWave()
        {
            if (castle == null || castle.Health > 0) return false;
            foreach (GameObject enemy in activeEnemies)
                if (enemy != null) Destroy(enemy);
            activeEnemies.Clear();
            SetWaveRunning(false);
            WaveResult? result = null;
            if (castle.Owner != null)
            {
                int previousLevel = castle.Owner.PlayerLevel;
                int earned = castle.Owner.AwardDefeatExperience(CurrentWave, totalWaveExperience);
                result = new WaveResult(CurrentWave, 0, earned, previousLevel,
                    castle.Owner.PlayerLevel, null, won: false);
                Debug.Log($"Wave defeated. +{earned} EXP");
            }
            PresentResult(result);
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
            {
                combatant.WaveKillReward = CountKillReward;
                if (Time.time < frostEnd)
                    combatant.ApplySlow(prefab == taurenPrefab ? .8f : .6f, frostEnd - Time.time);
            }
            spawned++;
            activeEnemies.Add(enemy);
            Debug.Log($"[WaveSpawner] Spawned {prefab.name} at {pos}");
        }
    }
}
