using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UngrownCastle.Enemies;
using UngrownCastle.Wave;

namespace UngrownCastle.Editor
{
    /// <summary>
    /// Generates EnemyStatsSO, HeroStatsSO, and WaveConfigSO assets from existing prefabs/scene
    /// and binds them automatically without overwriting manually tuned numbers.
    /// </summary>
    public static class ScriptableObjectGenerator
    {
        private const string EnemyPrefabsDir = "Assets/Prefabs/Enemies";
        private const string HeroPrefabsDir = "Assets/Prefabs/Heroes";
        private const string EnemyDataDir = "Assets/Data/Enemies";
        private const string HeroDataDir = "Assets/Data/Heroes";
        private const string SkillDataDir = "Assets/Data/Skills";
        private const string WaveDataDir = "Assets/Data/Waves";
        private const string WaveConfigAssetPath = "Assets/Data/Waves/WaveConfig_Default.asset";

        [MenuItem("Tools/UngrownCastle/Generate & Assign Stats ScriptableObjects")]
        public static void GenerateAndAssignAll()
        {
            EnsureFolder("Assets/Data");
            EnsureFolder(EnemyDataDir);
            EnsureFolder(HeroDataDir);
            EnsureFolder(SkillDataDir);
            EnsureFolder(WaveDataDir);

            int enemyCount = 0;
            int heroCount = 0;
            int skillCount = 0;
            int spawnerCount = 0;

            try
            {
                AssetDatabase.StartAssetEditing();
                enemyCount = GenerateEnemyStatsAssets();
                heroCount = GenerateHeroStatsAssets();
                skillCount = GenerateHeroSkillAssets();
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }

            WaveConfigSO waveConfig = GetOrCreateWaveConfigAsset();
            spawnerCount = AssignWaveConfigToOpenScenes(waveConfig);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[ScriptableObjectGenerator] Done! Enemies: {enemyCount}, Heroes: {heroCount}, Skills: {skillCount}, WaveSpawners updated: {spawnerCount}.");
        }

        private static int GenerateEnemyStatsAssets()
        {
            if (!AssetDatabase.IsValidFolder(EnemyPrefabsDir)) return 0;

            string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { EnemyPrefabsDir });
            int count = 0;

            foreach (string guid in guids)
            {
                string prefabPath = AssetDatabase.GUIDToAssetPath(guid);
                string prefabName = Path.GetFileNameWithoutExtension(prefabPath);
                string assetPath = $"{EnemyDataDir}/EnemyStats_{prefabName}.asset";

                GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
                try
                {
                    Enemy enemy = root.GetComponent<Enemy>();
                    if (enemy == null) enemy = root.GetComponentInChildren<Enemy>(true);
                    if (enemy == null) continue;

                    EnemyStatsSO so = AssetDatabase.LoadAssetAtPath<EnemyStatsSO>(assetPath);
                    if (so == null)
                    {
                        so = ScriptableObject.CreateInstance<EnemyStatsSO>();
                        CopySerializedFields(enemy, so, new[]
                        {
                            "enemyName", "maxHp", "moveSpeed", "attackDamage", "attackRange",
                            "attackSpeed", "goldReward", "expReward", "isFlying",
                            "spriteFacesRight", "isRangedAttacker", "rangedStopDistance",
                            "projectileSpeed", "projectileArcHeight", "muzzleFlashDuration",
                            "muzzleFlashSprite", "cannonballSprite", "muzzleLocalOffsets"
                        });
                        if (string.IsNullOrEmpty(so.enemyName)) so.enemyName = prefabName;
                        AssetDatabase.CreateAsset(so, assetPath);
                    }

                    SerializedObject enemySo = new SerializedObject(enemy);
                    SerializedProperty prop = enemySo.FindProperty("statsData");
                    if (prop != null && prop.objectReferenceValue != so)
                    {
                        prop.objectReferenceValue = so;
                        enemySo.ApplyModifiedPropertiesWithoutUndo();
                        PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                    }
                    count++;
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }

            return count;
        }

        private static int GenerateHeroStatsAssets()
        {
            if (!AssetDatabase.IsValidFolder(HeroPrefabsDir)) return 0;

            string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { HeroPrefabsDir });
            int count = 0;

            foreach (string guid in guids)
            {
                string prefabPath = AssetDatabase.GUIDToAssetPath(guid);
                string prefabName = Path.GetFileNameWithoutExtension(prefabPath);
                string assetPath = $"{HeroDataDir}/HeroStats_{prefabName}.asset";

                GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
                try
                {
                    Heroes hero = root.GetComponent<Heroes>();
                    if (hero == null) hero = root.GetComponentInChildren<Heroes>(true);
                    if (hero == null) continue;

                    HeroStatsSO so = AssetDatabase.LoadAssetAtPath<HeroStatsSO>(assetPath);
                    if (so == null)
                    {
                        so = ScriptableObject.CreateInstance<HeroStatsSO>();
                        CopySerializedFields(hero, so, new[]
                        {
                            "elements", "damage", "attackSpeed", "critChance",
                            "critMultiplier", "maxMana", "manaRegen", "attackRange"
                        });
                        so.heroName = prefabName;
                        AssetDatabase.CreateAsset(so, assetPath);
                    }

                    SerializedObject heroSo = new SerializedObject(hero);
                    SerializedProperty prop = heroSo.FindProperty("statsData");
                    if (prop != null && prop.objectReferenceValue != so)
                    {
                        prop.objectReferenceValue = so;
                        heroSo.ApplyModifiedPropertiesWithoutUndo();
                        PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                    }
                    count++;
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }

            return count;
        }

        private static int GenerateHeroSkillAssets()
        {
            if (!AssetDatabase.IsValidFolder(HeroPrefabsDir)) return 0;

            int count = 0;
            count += CreateAndAssignHeroSkillAsset("Zeus", "Thunder Wrath", "Strikes multiple enemies with lightning.", 35f, 6f, 0f, 4, 0f);
            count += CreateAndAssignHeroSkillAsset("LightningMage", "Thunderstorm", "Calls down lightning in a targeted area.", 40f, 6f, 3f, 4, 0f);
            count += CreateAndAssignHeroSkillAsset("Alchemist", "Frog Alchemy", "Transforms enemies into frogs and triggers poison explosions.", 20f, 6f, 4f, 2, 15f);
            count += CreateAndAssignHeroSkillAsset("Succubus", "Charm", "Charms enemies into fighting their allies.", 0f, 6f, 0f, 4, 3f);
            return count;
        }

        private static int CreateAndAssignHeroSkillAsset(
            string heroName,
            string skillName,
            string description,
            float damage,
            float cooldown,
            float radius,
            int maxTargets,
            float effectDuration)
        {
            string prefabPath = $"{HeroPrefabsDir}/{heroName}.prefab";
            if (!File.Exists(prefabPath)) return 0;

            string assetPath = $"{SkillDataDir}/HeroSkill_{heroName}.asset";
            HeroSkillSO so = AssetDatabase.LoadAssetAtPath<HeroSkillSO>(assetPath);
            if (so == null)
            {
                so = ScriptableObject.CreateInstance<HeroSkillSO>();
                so.skillName = skillName;
                so.description = description;
                so.skillDamage = damage;
                so.cooldownTime = cooldown;
                so.skillRadius = radius;
                so.maxTargets = maxTargets;
                so.effectDuration = effectDuration;
                AssetDatabase.CreateAsset(so, assetPath);
            }

            GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                Heroes hero = root.GetComponent<Heroes>();
                if (hero == null) hero = root.GetComponentInChildren<Heroes>(true);
                if (hero == null) return 0;

                SerializedObject heroSo = new SerializedObject(hero);
                SerializedProperty prop = heroSo.FindProperty("skillData");
                if (prop != null && prop.objectReferenceValue != so)
                {
                    prop.objectReferenceValue = so;
                    heroSo.ApplyModifiedPropertiesWithoutUndo();
                    PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            return 1;
        }

        private static WaveConfigSO GetOrCreateWaveConfigAsset()
        {
            WaveConfigSO existing = AssetDatabase.LoadAssetAtPath<WaveConfigSO>(WaveConfigAssetPath);
            if (existing != null) return existing;

            WaveConfigSO config = ScriptableObject.CreateInstance<WaveConfigSO>();
            WaveSpawner spawner = Object.FindFirstObjectByType<WaveSpawner>(FindObjectsInactive.Include);
            if (spawner != null)
            {
                CopySerializedFields(spawner, config, new[]
                {
                    "waves", "randomizeSpawnOrder", "waveSpawnDuration",
                    "useAutoRounds", "maxRounds", "loopAfterMaxRound",
                    "enemyCountGrowthPerCycle", "enemyStatGrowthPerWave",
                    "slimePrefab", "zombiePrefab", "koboldPrefab", "cannibalPrefab",
                    "orkPrefab", "trollPrefab", "harpyPrefab",
                    "slimeKingPrefab", "zombieKingPrefab", "giantKingPrefab",
                    "sexySlimePrefab", "orcZeppelinPrefab",
                    "enemyRoster"
                });
            }

            AssetDatabase.CreateAsset(config, WaveConfigAssetPath);
            return config;
        }

        private static int AssignWaveConfigToOpenScenes(WaveConfigSO waveConfig)
        {
            if (waveConfig == null) return 0;

            WaveSpawner[] spawners = Object.FindObjectsByType<WaveSpawner>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            int updated = 0;

            foreach (WaveSpawner spawner in spawners)
            {
                if (spawner == null) continue;
                SerializedObject so = new SerializedObject(spawner);
                SerializedProperty prop = so.FindProperty("waveConfig");
                if (prop != null && prop.objectReferenceValue != waveConfig)
                {
                    prop.objectReferenceValue = waveConfig;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(spawner);
                    EditorSceneManager.MarkSceneDirty(spawner.gameObject.scene);
                    updated++;
                }
            }

            return updated;
        }

        private static void CopySerializedFields(Object source, Object destination, string[] fieldNames)
        {
            SerializedObject srcSo = new SerializedObject(source);
            SerializedObject dstSo = new SerializedObject(destination);

            foreach (string field in fieldNames)
            {
                SerializedProperty srcProp = srcSo.FindProperty(field);
                SerializedProperty dstProp = dstSo.FindProperty(field);
                if (srcProp != null && dstProp != null)
                {
                    dstSo.CopyFromSerializedProperty(srcProp);
                }
            }

            dstSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(destination);
        }

        private static void EnsureFolder(string folderPath)
        {
            if (AssetDatabase.IsValidFolder(folderPath)) return;

            string parent = Path.GetDirectoryName(folderPath)?.Replace('\\', '/');
            string folderName = Path.GetFileName(folderPath);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
            {
                EnsureFolder(parent);
            }
            AssetDatabase.CreateFolder(parent, folderName);
        }
    }
}
