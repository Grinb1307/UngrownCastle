using BigInteger = System.Numerics.BigInteger;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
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
        private int maxRounds = 1000;
        private bool loopAfterMaxRound = false;
        private float enemyCountGrowthPerCycle = 0.25f;
        private float maxEnemyCountMultiplier = 3.5f;
        private float enemyStatGrowthPerWave = 0.06f;
        private int baseEnemiesWave1 = 18;
        private int maxEnemiesPerWave = 400;
        private float baseSpawnInterval = 0.42f;
        private float minSpawnInterval = 0.05f;
        private float spawnIntervalDecayPerWave = 0.038f;
        private int onboardingRounds = 5;
        private float onboardingStartHpMultiplier = 0.60f;
        private float onboardingStartDamageMultiplier = 0.65f;
        private float onboardingStartRewardMultiplier = 1.35f;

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

        public static float ActiveGroundY { get; private set; } = -1.5f;

        private float EffectiveGroundY => spawnPoint != null ? spawnPoint.position.y : groundY;
        public float GroundY => EffectiveGroundY;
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
        private bool awaitingContinue;
        public bool AutoAdvancePending { get; private set; }
        public event Action<WaveResult> WaveEnded;
        public string LastLoot { get; private set; }
        private int spawned;
        private int waveSize;
        private BigInteger waveGold, totalWaveExperience;
        private BigInteger waveExperience;
        public bool IsWaveRunning => isWaveRunning;
        public const int SkipWaveCostPerTen = 10;
        public const float SkipEnemyHpBonusPerTen = 0.30f;
        public const float SkipEnemyDamageBonusPerTen = 0.30f;
        public const float SkipRewardBonusPerTen = 0.50f;

        private int activeSkipWaves;
        private float activeSkipHpBonus;
        private float activeSkipDamageBonus;
        private float activeSkipRewardBonus;

        public int ActiveSkipWaves => activeSkipWaves;
        public bool IsSkipWaveActive => activeSkipWaves > 0;
        public bool IsAwaitingContinue => awaitingContinue;
        public event Action<int> WaveStarted;
        public event Action<int, float, float, float> SkipWaveStarted;

        public int MaxRounds => Mathf.Max(1, waveConfig != null ? waveConfig.maxRounds : maxRounds);
        public int NextRoundNumber => GetRoundNumberForIndex(currentWaveIndex);

        private void ApplySkipWaveTier(int skipCount)
        {
            activeSkipWaves = skipCount;
            int tier = Mathf.Max(1, skipCount / 10);
            activeSkipHpBonus = SkipEnemyHpBonusPerTen * tier;
            activeSkipDamageBonus = SkipEnemyDamageBonusPerTen * tier;
            activeSkipRewardBonus = SkipRewardBonusPerTen * tier;
        }

        private void ResetSkipWaveState()
        {
            activeSkipWaves = 0;
            activeSkipHpBonus = 0f;
            activeSkipDamageBonus = 0f;
            activeSkipRewardBonus = 0f;
            pendingSkipWaves = 0;
        }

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
            maxEnemyCountMultiplier = waveConfig.maxEnemyCountMultiplier;
            enemyStatGrowthPerWave = waveConfig.enemyStatGrowthPerWave;
            if (waveConfig.baseEnemiesWave1 > 0) baseEnemiesWave1 = waveConfig.baseEnemiesWave1;
            if (waveConfig.maxEnemiesPerWave > 0) maxEnemiesPerWave = waveConfig.maxEnemiesPerWave;
            if (waveConfig.baseSpawnInterval > 0f) baseSpawnInterval = waveConfig.baseSpawnInterval;
            if (waveConfig.minSpawnInterval > 0f) minSpawnInterval = waveConfig.minSpawnInterval;
            if (waveConfig.spawnIntervalDecayPerWave >= 0f) spawnIntervalDecayPerWave = waveConfig.spawnIntervalDecayPerWave;
            onboardingRounds = waveConfig.onboardingRounds;
            onboardingStartHpMultiplier = waveConfig.onboardingStartHpMultiplier;
            onboardingStartDamageMultiplier = waveConfig.onboardingStartDamageMultiplier;
            onboardingStartRewardMultiplier = waveConfig.onboardingStartRewardMultiplier;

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

        private void Awake()
        {
            ActiveGroundY = EffectiveGroundY;
        }

        private void OnEnable()
        {
            ActiveGroundY = EffectiveGroundY;
            if (castle) castle.Defeated += OnCastleDefeated;
        }

        private void OnDisable()
        {
            if (castle) castle.Defeated -= OnCastleDefeated;
        }

        private const string Forest = "Round1_ForestScene";
        private const string Winter = "Scene_Round2_winter";
        private const string Desert = "scene_Round3_desert";
        private bool changingMap;
        // A direct battle request (e.g. replay 14 from winter) must survive scene loading.
        private static int requestedWave;
        private static int pendingSkipWaves;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetMapRequest()
        {
            requestedWave = 0;
            pendingSkipWaves = 0;
        }

        public static string SceneForWave(int wave)
        {
            int biome = (Mathf.Max(0, wave) / 15) % 3;
            if (biome == 0) return Forest;
            if (biome == 1) return Winter;
            return Desert;
        }

        private bool ChangeMapIfNeeded(int wave, bool startBattle = false)
        {
            if (changingMap) return true;
            string current = gameObject.scene.name;
            if (current != Forest && current != Winter && current != Desert) return false;
            string target = SceneForWave(wave);
            if (current == target) return false;

            changingMap = true;
            requestedWave = startBattle ? wave : 0;
            pendingSkipWaves = startBattle ? activeSkipWaves : 0;
            SceneManager.LoadScene(target, LoadSceneMode.Single);
            return true;
        }

        private void Start()
        {
            ActiveGroundY = EffectiveGroundY;
            ApplyWaveConfig();
            PopulateDefaultRosterIfEmpty();
            SyncLibraryToRoster();
            useDynamicWaves = useAutoRounds || waves == null || waves.Count == 0;

            if (castle && castle.Owner && castle.Owner.IsReady)
            {
                int limit = useDynamicWaves ? (loopAfterMaxRound ? int.MaxValue : MaxRounds) : waves.Count;
                currentWaveIndex = Mathf.Min(castle.Owner.BattleWave, limit) - 1;
                CurrentWave = Mathf.Min(castle.Owner.ReplayWaveNumber, limit);
            }

            BindBattleButtonIfUnwired();

            if (requestedWave > 0 && gameObject.scene.name == SceneForWave(requestedWave))
            {
                int wave = requestedWave;
                requestedWave = 0;
                if (pendingSkipWaves > 0)
                {
                    ApplySkipWaveTier(pendingSkipWaves);
                    pendingSkipWaves = 0;
                }
                BeginWave(wave - 1);
                return;
            }
            if (ChangeMapIfNeeded(currentWaveIndex + 1)) return;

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

        private int ComputeTargetRegularCount(int roundNumber)
        {
            int w = Mathf.Max(1, roundNumber);
            int baseCount = Mathf.Max(1, baseEnemiesWave1);
            int cap = Mathf.Max(baseCount, maxEnemiesPerWave);
            float c;
            if (w <= 30)
            {
                c = baseCount + (w - 1) * 2.4f;
            }
            else if (w <= 100)
            {
                float c30 = baseCount + 29f * 2.4f;
                c = c30 + (w - 30) * 1.85f;
            }
            else
            {
                float c100 = baseCount + 29f * 2.4f + 70f * 1.85f;
                float remain = Mathf.Max(0f, cap - c100);
                float logRatio = Mathf.Log(1f + (w - 100) / 80f) / Mathf.Log(1f + 900f / 80f);
                c = c100 + remain * Mathf.Clamp01(logRatio);
            }
            return Mathf.Clamp(Mathf.RoundToInt(c), baseCount, cap);
        }

        private float ComputeSpawnIntervalForRound(int roundNumber)
        {
            int w = Mathf.Max(1, roundNumber);
            float baseIv = Mathf.Max(0.02f, baseSpawnInterval);
            float minIv = Mathf.Clamp(minSpawnInterval, 0.02f, baseIv);
            float decay = Mathf.Max(0f, spawnIntervalDecayPerWave);
            return Mathf.Max(minIv, baseIv / (1f + decay * (w - 1)));
        }

        private WaveData BuildDynamicWave(int waveNumber)
        {
            int roundNumber = Mathf.Clamp(waveNumber, 1, MaxRounds);

            if (waves == null || waves.Count == 0)
            {
                return BuildFallbackWaveFromRoster(roundNumber);
            }

            int templateCount = waves.Count;
            int templateIndex = (roundNumber - 1) % templateCount;
            WaveData template = waves[templateIndex];
            int targetRegular = ComputeTargetRegularCount(roundNumber);
            float roundInterval = ComputeSpawnIntervalForRound(roundNumber);
            bool isBossRound = (roundNumber % 5) == 0;
            int bossCount = roundNumber >= 150 ? 4 : roundNumber >= 70 ? 3 : roundNumber >= 30 ? 2 : 1;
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
            var regularItems = new List<WaveSpawnItem>();
            int templateRegularTotal = 0;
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
                            count = bossCount,
                            spawnInterval = bossInterval
                        });
                        addedBoss = true;
                        continue;
                    }

                    EnemySpawnOption opt = FindRosterOption(item.enemyPrefab);
                    if (opt != null && !opt.enabled)
                        continue;

                    regularItems.Add(item);
                    templateRegularTotal += item.count;
                }
            }

            if (regularItems.Count > 0 && templateRegularTotal > 0)
            {
                int n = regularItems.Count;
                float[] exact = new float[n];
                int[] alloc = new int[n];
                int allocated = 0;
                for (int i = 0; i < n; i++)
                {
                    exact[i] = targetRegular * (regularItems[i].count / (float)templateRegularTotal);
                    alloc[i] = targetRegular >= n ? Mathf.Max(1, Mathf.FloorToInt(exact[i])) : Mathf.FloorToInt(exact[i]);
                    allocated += alloc[i];
                }

                while (allocated < targetRegular)
                {
                    int bestIdx = 0;
                    float bestRem = exact[0] - alloc[0];
                    for (int i = 1; i < n; i++)
                    {
                        float rem = exact[i] - alloc[i];
                        if (rem > bestRem)
                        {
                            bestRem = rem;
                            bestIdx = i;
                        }
                    }
                    alloc[bestIdx]++;
                    allocated++;
                }

                while (allocated > targetRegular)
                {
                    int bestIdx = -1;
                    float worstRem = float.MaxValue;
                    for (int i = 0; i < n; i++)
                    {
                        if (alloc[i] <= 1) continue;
                        float rem = exact[i] - alloc[i];
                        if (rem < worstRem)
                        {
                            worstRem = rem;
                            bestIdx = i;
                        }
                    }
                    if (bestIdx < 0) break;
                    alloc[bestIdx]--;
                    allocated--;
                }

                for (int i = 0; i < n; i++)
                {
                    if (alloc[i] <= 0) continue;
                    wave.spawnItems.Add(new WaveSpawnItem
                    {
                        enemyPrefab = regularItems[i].enemyPrefab,
                        count = alloc[i],
                        spawnInterval = roundInterval
                    });
                }
            }

            if (isBossRound && !addedBoss && enabledBosses != null && enabledBosses.Count > 0)
            {
                GameObject rotatingBoss = enabledBosses[((roundNumber / 5) - 1) % enabledBosses.Count];
                wave.spawnItems.Add(new WaveSpawnItem
                {
                    enemyPrefab = rotatingBoss,
                    count = bossCount,
                    spawnInterval = 1f
                });
            }

            if (activeSkipWaves > 0)
            {
                if (enabledBosses == null) enabledBosses = GetEnabledBossPrefabs();
                if (enabledBosses != null && enabledBosses.Count > 0)
                {
                    int bossIdx = isBossRound
                        ? (roundNumber / 5) % enabledBosses.Count
                        : (roundNumber - 1) % enabledBosses.Count;
                    wave.spawnItems.Add(new WaveSpawnItem
                    {
                        enemyPrefab = enabledBosses[bossIdx],
                        count = 1,
                        spawnInterval = 1f
                    });
                }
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
                int targetRegular = ComputeTargetRegularCount(roundNumber);
                float interval = ComputeSpawnIntervalForRound(roundNumber);
                int n = candidates.Count;
                int basePer = targetRegular / n;
                int remainder = targetRegular % n;

                for (int i = 0; i < n; i++)
                {
                    int c = basePer + (i < remainder ? 1 : 0);
                    if (c <= 0) continue;
                    wave.spawnItems.Add(new WaveSpawnItem
                    {
                        enemyPrefab = candidates[i],
                        count = c,
                        spawnInterval = interval
                    });
                }
            }

            return wave;
        }

        [ContextMenu("Start Next Wave")]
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

            castle.ForceDefeatForTest();
        }
#endif

        public void StartNextWave()
        {
            if (isWaveRunning || awaitingContinue) return;
            if (!useDynamicWaves && (waves == null || waves.Count == 0)) return;
            int limit = useDynamicWaves ? (loopAfterMaxRound ? int.MaxValue : MaxRounds) : waves.Count;
            BeginWave(Mathf.Clamp(currentWaveIndex, 0, limit - 1));
        }

        public bool StartSkipWave(int skipCount)
        {
            if (!isWaveRunning || awaitingContinue || activeSkipWaves > 0) return false;
            if (skipCount <= 0 || skipCount % 10 != 0) return false;
            if (castle == null || castle.Owner == null || !castle.Owner.IsReady) return false;
            if (CurrentWave >= MaxRounds) return false;

            int cost = (skipCount / 10) * SkipWaveCostPerTen;
            if (!castle.Owner.TrySpendDiamonds(cost)) return false;

            ApplySkipWaveTier(skipCount);

            // Boost all currently alive enemies (preserving their remaining HP ratio)
            activeEnemies.RemoveAll(e => e == null);
            for (int i = 0; i < activeEnemies.Count; i++)
            {
                if (activeEnemies[i] != null && activeEnemies[i].TryGetComponent<Enemy>(out var liveEnemy))
                {
                    liveEnemy.ApplySkipWaveBoost(
                        1f + activeSkipHpBonus,
                        1f + activeSkipDamageBonus,
                        1f + activeSkipRewardBonus);
                }
            }

            // Spawn 1 extra rotating Mini-Boss immediately
            var bosses = GetEnabledBossPrefabs();
            if (bosses != null && bosses.Count > 0)
            {
                bool isBossRound = (CurrentWave % 5) == 0;
                int bossIdx = isBossRound
                    ? (CurrentWave / 5) % bosses.Count
                    : (CurrentWave - 1) % bosses.Count;
                waveSize++;
                SpawnEnemy(bosses[bossIdx], 0f);
            }

            int rewardFactorPct = 100 + Mathf.RoundToInt(activeSkipRewardBonus * 100f);
            totalWaveExperience = totalWaveExperience * rewardFactorPct / 100;

            SkipWaveStarted?.Invoke(activeSkipWaves, activeSkipHpBonus, activeSkipDamageBonus, activeSkipRewardBonus);
            return true;
        }

        public void ReplayWave()
        {
            if (isWaveRunning || awaitingContinue) return;
            if (!useDynamicWaves && (waves == null || waves.Count == 0)) return;
            BeginWave(CurrentWave - 1);
        }

        private void SetWaveRunning(bool running)
        {
            isWaveRunning = running;
            if (GameManager._i) GameManager._i.SetBattleSpeedControl(running);
        }

        private void StopCombat()
        {
            if (activeWaveCoroutine != null)
            {
                StopCoroutine(activeWaveCoroutine);
                activeWaveCoroutine = null;
            }

            ClearAllCombatEnemies();
            ClearEnemyProjectiles();

            Heroes[] heroes = FindObjectsByType<Heroes>(FindObjectsSortMode.None);
            foreach (Heroes hero in heroes)
            {
                if (hero != null)
                {
                    hero.CancelActiveTargeting();
                }
            }

            SkillFreezeController.CancelAllFreezes();
            SetWaveRunning(false);
        }

        public void ExitCombat()
        {
            StopCombat();
            ResetSkipWaveState();
            AutoAdvancePending = false;
            awaitingContinue = false;
            spawned = 0;
            waveSize = 0;
            waveGold = 0;
            waveExperience = 0;
            LastLoot = null;

            ShowLobby();
        }

        private void ClearEnemyProjectiles()
        {
            foreach (var projectile in FindObjectsByType<EnemyCannonball>(FindObjectsSortMode.None))
            {
                projectile.enabled = false;
                Destroy(projectile.gameObject);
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
            if (ChangeMapIfNeeded(index + 1, startBattle: true)) return;
            if (castle != null)
            {
                castle.RestoreHealth();
                castle.RestoreMana();
            }
            if (preparationMenu != null) preparationMenu.SetActive(false);
            activeWaveCoroutine = StartCoroutine(SpawnWaveRoutine(index));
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
            WaveData wave = GetWaveData(index);
            LastLoot = null;
            // Loop the configured formations, but keep the saved campaign number increasing.
            currentWaveIndex = index;
            CurrentWave = index + 1;
            if (castle && castle.Owner) castle.Owner.MarkWaveStarted(CurrentWave);
            spawned = 0;
            waveGold = 0;
            waveExperience = 0;
            waveSize = 0;
            totalWaveExperience = 0;
            foreach (var group in wave.spawnItems)
            {
                if (!group.enemyPrefab) continue;
                waveSize += group.count;
                if (!group.enemyPrefab.TryGetComponent<Enemy>(out var enemy)) continue;
                var opt = FindRosterOption(group.enemyPrefab);
                int xp = enemy.StatsData ? enemy.StatsData.expReward : enemy.ExpReward;
                if (xp > 0)
                {
                    float rewardMult = Enemy.ComputeWaveMultipliers(
                        CurrentWave,
                        enemyStatGrowthPerWave,
                        onboardingRounds,
                        onboardingStartHpMultiplier,
                        onboardingStartDamageMultiplier,
                        onboardingStartRewardMultiplier).Reward;
                    if (activeSkipWaves > 0)
                        rewardMult *= 1f + activeSkipRewardBonus;
                    xp = Mathf.Max(1, Mathf.RoundToInt(xp * rewardMult));
                }
                if (opt != null && opt.overrideStats && opt.flatExpReward > 0) xp = opt.flatExpReward;
                totalWaveExperience += (BigInteger)xp * group.count;
            }
            SetWaveRunning(true);
            if (castle != null)
            {
                castle.RestoreHealth();
                castle.RestoreMana();
                if (castle.Garrison != null)
                    castle.Garrison.ScheduleWaveStartAutoSkills();
            }
            WaveStarted?.Invoke(CurrentWave);
            if (activeSkipWaves > 0)
                SkipWaveStarted?.Invoke(activeSkipWaves, activeSkipHpBonus, activeSkipDamageBonus, activeSkipRewardBonus);
            nextManaPulse = Time.time + 5f;
            frostEnd = Player.HasEffect("frost-seal") ? Time.time + 6f : 0f;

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

            float roundInterval = ComputeSpawnIntervalForRound(CurrentWave);
            float effectiveInterval = waveSpawnDuration > 0f && spawnQueue.Count > 1
                ? Mathf.Min(roundInterval, waveSpawnDuration / Mathf.Max(1, spawnQueue.Count - 1))
                : roundInterval;

            if (spawnQueue.Count > 0)
            {
                float[] spawnTimes = new float[spawnQueue.Count];
                spawnTimes[0] = 0f;
                for (int i = 1; i < spawnTimes.Length; i++)
                {
                    float jitter = roundRng != null
                        ? (float)((roundRng.NextDouble() * 2.0 - 1.0) * 0.20 * effectiveInterval)
                        : UnityEngine.Random.Range(-0.20f, 0.20f) * effectiveInterval;
                    float planned = i * effectiveInterval + jitter;
                    spawnTimes[i] = Mathf.Max(spawnTimes[i - 1], planned);
                }

                float elapsed = 0f;
                int nextIndex = 0;
                while (nextIndex < spawnQueue.Count)
                {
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
                        float offsetX = NextSpawnOffsetX(roundRng);
                        SpawnEnemy(item.enemyPrefab, offsetX);
                        yield return new WaitForSeconds(item.spawnInterval);
                    }
                }
            }

            // Wait until all enemies in wave are killed
            while (activeEnemies.Count > 0)
            {
                activeEnemies.RemoveAll(e => e == null);
                yield return new WaitForSeconds(0.5f);
            }

            if (!isWaveRunning) yield break;
            SetWaveRunning(false);
            ClearEnemyProjectiles();
            activeWaveCoroutine = null;
            int skipped = activeSkipWaves;
            ResetSkipWaveState();
            int targetCleared = skipped > 0
                ? (CurrentWave + skipped > MaxRounds ? MaxRounds : CurrentWave + skipped - 1)
                : CurrentWave;
            WaveResult? result = null;
            if (castle != null && castle.Owner != null)
            {
                result = castle.Owner.CompleteWave(CurrentWave, wave.spawnItems.Exists(group =>
                    group.enemyPrefab != null && IsBossPrefab(group.enemyPrefab)), waveGold, waveExperience,
                    advanceClearedTo: targetCleared, skippedWaves: skipped);
                castle.RestoreMana();
            }

            currentWaveIndex = skipped > 0 ? Mathf.Min(MaxRounds, targetCleared) : index + 1;
            LastLoot = result?.Loot;
            bool hasNext = useDynamicWaves ? loopAfterMaxRound || currentWaveIndex < MaxRounds : currentWaveIndex < waves.Count;
            AutoAdvancePending = result.HasValue && hasNext && !autoStartNextWave && Player.HasEffect(ItemCatalog.AutoBattle);
            PresentResult(result);

            if (autoStartNextWave && hasNext)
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
                AutoAdvancePending = false;
                ReturnToPreparation();
                return;
            }

            awaitingContinue = true;
            WaveEnded.Invoke(result.Value);
        }

        public void ContinueAfterResult(bool advance = false)
        {
            if (!awaitingContinue) return;
            awaitingContinue = false;
            bool start = advance && AutoAdvancePending && Player.HasEffect(ItemCatalog.AutoBattle);
            AutoAdvancePending = false;
            if (start) StartNextWave();
            else ReturnToPreparation();
        }

        private void ReturnToPreparation()
        {
            if (ChangeMapIfNeeded(NextRoundNumber)) return;
            ShowLobby();
        }

        private void ShowLobby()
        {
            if (castle)
            {
                castle.RestoreHealth();
                castle.RestoreMana();
            }
            if (preparationMenu) preparationMenu.SetActive(true);
        }

        private void OnCastleDefeated()
        {
            if (!isWaveRunning) return;
            StopCombat();
            ResetSkipWaveState();
            castle.RestoreMana();
            WaveResult? result = null;
            if (castle.Owner != null)
            {
                result = castle.Owner.RecordDefeatWave(CurrentWave, waveGold, totalWaveExperience);
            }
            PresentResult(result);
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
            float currentGroundY = EffectiveGroundY;
            ActiveGroundY = currentGroundY;

            Enemy enemyComp = prefab.GetComponent<Enemy>();
            bool isFlying = enemyComp != null && enemyComp.IsFlying;
            float spawnY = isFlying
                ? (enemyComp.StatsData != null ? enemyComp.FlyY : flyingY)
                : currentGroundY;

            Vector3 pos = new Vector3(baseX + offsetX, spawnY, 0f);

            GameObject enemy = Instantiate(prefab, pos, Quaternion.identity);

            if (enemy.TryGetComponent<Enemy>(out var combatant))
            {
                combatant.ApplyWaveScaling(
                    CurrentWave,
                    enemyStatGrowthPerWave,
                    onboardingRounds,
                    onboardingStartHpMultiplier,
                    onboardingStartDamageMultiplier,
                    onboardingStartRewardMultiplier);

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

                if (activeSkipWaves > 0)
                {
                    combatant.ApplyRuntimeStatOverrides(
                        1f + activeSkipHpBonus,
                        1f + activeSkipDamageBonus,
                        1f,
                        1f + activeSkipRewardBonus);
                }

                if (castle) combatant.WaveKillReward = CountKillReward;
                if (Time.time < frostEnd)
                    combatant.ApplySlow(IsBossPrefab(prefab) ? .8f : .6f, frostEnd - Time.time);
            }
            spawned++;
            activeEnemies.Add(enemy);
        }
    }
}
