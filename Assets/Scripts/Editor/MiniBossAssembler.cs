using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UngrownCastle.Enemies;

namespace UngrownCastle.Editor
{
    public static class MiniBossAssembler
    {
        private const string MobsSheetPath = "Assets/Resources/Mobs.png";
        private const string ShadowSpritePath = "Assets/GrowCastleSprites/Enemies/Common/Shadow.png";
        private const string PrefabOutputDir = "Assets/Prefabs/Enemies";
        private const string TestScenePath = "Assets/Scenes/TestScene.unity";
        private const string FirstMiniBossPrefabPath = "Assets/Prefabs/Enemies/MiniBoss_OgreKing.prefab";

        private static bool autoAssembleQueued = false;

        [InitializeOnLoadMethod]
        private static void QueueOneTimeAutoAssemble()
        {
            if (autoAssembleQueued || EditorApplication.isPlayingOrWillChangePlaymode)
                return;

            if (File.Exists(FirstMiniBossPrefabPath))
                return;

            autoAssembleQueued = true;
            EditorApplication.delayCall += () =>
            {
                if (!EditorApplication.isPlayingOrWillChangePlaymode && !File.Exists(FirstMiniBossPrefabPath))
                {
                    AssembleAllMiniBossesIntoTestScene();
                }
            };
        }

        [MenuItem("Tools/UngrownCastle/Assemble Mini-Bosses Into TestScene")]
        public static void AssembleAllMiniBossesIntoTestScene()
        {
            Dictionary<string, Sprite> sprites = LoadMobsSprites();
            if (sprites.Count == 0)
            {
                Debug.LogError($"[MiniBossAssembler] Không nạp được sprite nào từ '{MobsSheetPath}'.");
                return;
            }

            if (!Directory.Exists(PrefabOutputDir))
            {
                Directory.CreateDirectory(PrefabOutputDir);
            }

            List<GameObject> savedPrefabs = new List<GameObject>();
            try
            {
                AssetDatabase.StartAssetEditing();

                savedPrefabs.Add(CreateOgreKing(sprites));
                savedPrefabs.Add(CreateVenomBoss(sprites));
                savedPrefabs.Add(CreateGreenGiant(sprites));
                savedPrefabs.Add(CreateBarrelOrc(sprites));
                savedPrefabs.Add(CreateSkeletonBoss(sprites));

                AssetDatabase.SaveAssets();
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }

            AssetDatabase.Refresh();
            PlaceMiniBossesInTestScene(savedPrefabs);
            Debug.Log("[MiniBossAssembler] Đã ghép xong 5 Mini-Boss vào Assets/Prefabs/Enemies và đặt vào TestScene.");
        }

        private static Dictionary<string, Sprite> LoadMobsSprites()
        {
            var dict = new Dictionary<string, Sprite>();
            Object[] assets = AssetDatabase.LoadAllAssetsAtPath(MobsSheetPath);
            if (assets == null) return dict;

            foreach (Object asset in assets)
            {
                if (asset is Sprite sp && !dict.ContainsKey(sp.name))
                {
                    dict[sp.name] = sp;
                }
            }
            return dict;
        }

        private static Sprite GetMobsSprite(Dictionary<string, Sprite> sprites, string spriteName)
        {
            if (sprites.TryGetValue(spriteName, out Sprite sp))
                return sp;

            Debug.LogWarning($"[MiniBossAssembler] Không tìm thấy sprite '{spriteName}' trong {MobsSheetPath}");
            return null;
        }

        private static GameObject CreateRoot(string name, float shadowScale)
        {
            GameObject root = new GameObject(name);

            GameObject shadowObj = new GameObject("Shadow");
            shadowObj.transform.SetParent(root.transform, false);
            shadowObj.transform.localPosition = new Vector3(0f, -0.04f, 0f);
            shadowObj.transform.localScale = new Vector3(shadowScale, shadowScale * 0.65f, 1f);

            SpriteRenderer sr = shadowObj.AddComponent<SpriteRenderer>();
            sr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(ShadowSpritePath);
            sr.color = new Color(0f, 0f, 0f, 0.4f);
            sr.sortingOrder = 0;

            GameObject visual = new GameObject("Visual");
            visual.transform.SetParent(root.transform, false);

            return root;
        }

        private static Transform AddPart(
            Transform parent,
            string partName,
            Sprite sprite,
            Vector3 localPos,
            int sortingOrder,
            Vector3 localScale,
            float rotZ = 0f,
            bool flipX = false,
            bool flipY = false)
        {
            GameObject partObj = new GameObject(partName);
            partObj.transform.SetParent(parent, false);
            partObj.transform.localPosition = localPos;
            partObj.transform.localScale = localScale;
            if (Mathf.Abs(rotZ) > 0.001f)
            {
                partObj.transform.localRotation = Quaternion.Euler(0f, 0f, rotZ);
            }

            SpriteRenderer sr = partObj.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = sortingOrder;
            sr.flipX = flipX;
            sr.flipY = flipY;
            return partObj.transform;
        }

        private static GameObject FinalizeAndSavePrefab(
            GameObject root,
            string prefabName,
            Vector2 colliderOffset,
            Vector2 colliderSize,
            string displayName,
            float hp,
            float speed,
            float damage,
            float range,
            int gold,
            int exp,
            bool facesRight)
        {
            BoxCollider2D col = root.AddComponent<BoxCollider2D>();
            col.offset = colliderOffset;
            col.size = colliderSize;

            Enemy enemy = root.AddComponent<Enemy>();
            enemy.InitializeStats(displayName, hp, speed, damage, range, gold, exp, flying: false, facesRight: facesRight);

            int enemyLayer = LayerMask.NameToLayer("Enemy");
            if (enemyLayer != -1)
            {
                root.layer = enemyLayer;
            }

            string path = $"{PrefabOutputDir}/{prefabName}.prefab";
            GameObject prefabAsset = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefabAsset;
        }

        // 1. OgreKing (Vua Beo Doi Vuong Mien - sprite nhin ve ben phai)
        private static GameObject CreateOgreKing(Dictionary<string, Sprite> sprites)
        {
            GameObject root = CreateRoot("MiniBoss_OgreKing", 0.9f);
            Transform visual = root.transform.Find("Visual");
            Vector3 s = Vector3.one * 0.72f;

            Transform backLeg = AddPart(visual, "BackLeg", GetMobsSprite(sprites, "5woe6f4s6imh1_239"), new Vector3(-0.14f, 0.20f, 0f), 1, s);
            Transform backArm = AddPart(visual, "BackArm", GetMobsSprite(sprites, "5woe6f4s6imh1_109"), new Vector3(-0.30f, 0.56f, 0f), 1, s, 20f);
            AddPart(visual, "Body", GetMobsSprite(sprites, "5woe6f4s6imh1_110"), new Vector3(0f, 0.52f, 0f), 2, s);
            Transform frontLeg = AddPart(visual, "FrontLeg", GetMobsSprite(sprites, "5woe6f4s6imh1_349"), new Vector3(0.14f, 0.22f, 0f), 3, s);
            Transform head = AddPart(visual, "Head", GetMobsSprite(sprites, "5woe6f4s6imh1_166"), new Vector3(0.06f, 1.05f, 0f), 4, s);
            Transform frontArm = AddPart(visual, "FrontArm", GetMobsSprite(sprites, "5woe6f4s6imh1_347"), new Vector3(0.28f, 0.54f, 0f), 5, s, -15f);
            Transform weapon = AddPart(frontArm, "Weapon_Axe", GetMobsSprite(sprites, "5woe6f4s6imh1_171"), new Vector3(0.28f, -0.35f, 0f), 6, Vector3.one * 0.95f, -35f);

            EnemyWalkAnimation anim = root.AddComponent<EnemyWalkAnimation>();
            anim.SetupBiped(visual, head, backLeg, frontLeg, backArm, frontArm, weapon);

            return FinalizeAndSavePrefab(root, "MiniBoss_OgreKing", new Vector2(0f, 0.72f), new Vector2(0.85f, 1.40f),
                "Ogre King", hp: 260f, speed: 1.0f, damage: 14f, range: 0.7f, gold: 80, exp: 40, facesRight: true);
        }

        // 2. VenomBoss (Quai Tim Gai Doc - nhin ve ben trai)
        private static GameObject CreateVenomBoss(Dictionary<string, Sprite> sprites)
        {
            GameObject root = CreateRoot("MiniBoss_VenomBoss", 0.95f);
            Transform visual = root.transform.Find("Visual");
            Vector3 s = Vector3.one * 0.70f;

            AddPart(visual, "BackSpikes", GetMobsSprite(sprites, "5woe6f4s6imh1_241"), new Vector3(0.12f, 0.92f, 0f), 1, s, -20f);
            AddPart(visual, "Body", GetMobsSprite(sprites, "5woe6f4s6imh1_117"), new Vector3(0.06f, 0.56f, 0f), 2, s);
            AddPart(visual, "Head", GetMobsSprite(sprites, "5woe6f4s6imh1_216"), new Vector3(-0.26f, 0.88f, 0f), 4, s);

            EnemyWalkAnimation anim = root.AddComponent<EnemyWalkAnimation>();
            anim.SetupSlime(visual);

            return FinalizeAndSavePrefab(root, "MiniBoss_VenomBoss", new Vector2(0f, 0.65f), new Vector2(1.05f, 1.25f),
                "Venom Boss", hp: 240f, speed: 0.95f, damage: 12f, range: 0.7f, gold: 75, exp: 38, facesRight: false);
        }

        // 3. GreenGiant (Khong Lo Xanh cam giao - nhin ve ben trai)
        private static GameObject CreateGreenGiant(Dictionary<string, Sprite> sprites)
        {
            GameObject root = CreateRoot("MiniBoss_GreenGiant", 0.9f);
            Transform visual = root.transform.Find("Visual");
            Vector3 s = Vector3.one * 0.72f;

            Transform backLeg = AddPart(visual, "BackLeg", GetMobsSprite(sprites, "5woe6f4s6imh1_250"), new Vector3(-0.14f, 0.26f, 0f), 1, s);
            Transform backArm = AddPart(visual, "BackArm", GetMobsSprite(sprites, "5woe6f4s6imh1_365"), new Vector3(-0.28f, 0.56f, 0f), 1, s, 25f);
            AddPart(visual, "Body", GetMobsSprite(sprites, "5woe6f4s6imh1_242"), new Vector3(0f, 0.58f, 0f), 2, s);
            Transform frontLeg = AddPart(visual, "FrontLeg", GetMobsSprite(sprites, "5woe6f4s6imh1_277"), new Vector3(0.14f, 0.26f, 0f), 3, s, 90f);
            Transform head = AddPart(visual, "Head", GetMobsSprite(sprites, "5woe6f4s6imh1_367"), new Vector3(-0.12f, 1.02f, 0f), 4, s);
            Transform frontArm = AddPart(visual, "FrontArm", GetMobsSprite(sprites, "5woe6f4s6imh1_371"), new Vector3(0.22f, 0.58f, 0f), 5, s, 10f);
            Transform weapon = AddPart(frontArm, "Weapon_Spear", GetMobsSprite(sprites, "5woe6f4s6imh1_177"), new Vector3(-0.35f, -0.05f, 0f), 6, Vector3.one * 0.95f, 175f);

            EnemyWalkAnimation anim = root.AddComponent<EnemyWalkAnimation>();
            anim.SetupBiped(visual, head, backLeg, frontLeg, backArm, frontArm, weapon);

            return FinalizeAndSavePrefab(root, "MiniBoss_GreenGiant", new Vector2(0f, 0.72f), new Vector2(0.85f, 1.40f),
                "Green Giant", hp: 250f, speed: 1.05f, damage: 13f, range: 0.7f, gold: 78, exp: 38, facesRight: false);
        }

        // 4. BarrelOrc (Orc Thung Go Mohawk - nhin ve ben trai)
        private static GameObject CreateBarrelOrc(Dictionary<string, Sprite> sprites)
        {
            GameObject root = CreateRoot("MiniBoss_BarrelOrc", 0.85f);
            Transform visual = root.transform.Find("Visual");
            Vector3 s = Vector3.one * 0.72f;

            Transform backLeg = AddPart(visual, "BackLeg", GetMobsSprite(sprites, "5woe6f4s6imh1_330"), new Vector3(-0.14f, 0.22f, 0f), 1, s);
            Transform backArm = AddPart(visual, "BackArm", GetMobsSprite(sprites, "5woe6f4s6imh1_243"), new Vector3(-0.30f, 0.56f, 0f), 1, s, 20f);
            AddPart(visual, "Body", GetMobsSprite(sprites, "5woe6f4s6imh1_332"), new Vector3(0f, 0.56f, 0f), 2, s);
            Transform frontLeg = AddPart(visual, "FrontLeg", GetMobsSprite(sprites, "5woe6f4s6imh1_331"), new Vector3(0.14f, 0.22f, 0f), 3, s);
            Transform head = AddPart(visual, "Head", GetMobsSprite(sprites, "5woe6f4s6imh1_46"), new Vector3(-0.08f, 1.02f, 0f), 4, s);
            Transform frontArm = AddPart(visual, "FrontArm", GetMobsSprite(sprites, "5woe6f4s6imh1_265"), new Vector3(0.28f, 0.52f, 0f), 5, s);
            Transform weapon = AddPart(frontArm, "Weapon_Barrel", GetMobsSprite(sprites, "5woe6f4s6imh1_329"), new Vector3(-0.28f, -0.10f, 0f), 6, Vector3.one * 0.85f);

            EnemyWalkAnimation anim = root.AddComponent<EnemyWalkAnimation>();
            anim.SetupBiped(visual, head, backLeg, frontLeg, backArm, frontArm, weapon);

            return FinalizeAndSavePrefab(root, "MiniBoss_BarrelOrc", new Vector2(0f, 0.70f), new Vector2(0.85f, 1.35f),
                "Barrel Orc", hp: 220f, speed: 1.1f, damage: 11f, range: 0.65f, gold: 70, exp: 35, facesRight: false);
        }

        // 5. SkeletonBoss (Trum Xuong cam chùy xuong - nhin ve ben trai)
        private static GameObject CreateSkeletonBoss(Dictionary<string, Sprite> sprites)
        {
            GameObject root = CreateRoot("MiniBoss_SkeletonBoss", 0.85f);
            Transform visual = root.transform.Find("Visual");
            Vector3 s = Vector3.one * 0.72f;

            Transform backLeg = AddPart(visual, "BackLeg", GetMobsSprite(sprites, "5woe6f4s6imh1_264"), new Vector3(-0.14f, 0.25f, 0f), 1, s);
            Transform backArm = AddPart(visual, "BackArm", GetMobsSprite(sprites, "5woe6f4s6imh1_363"), new Vector3(-0.26f, 0.62f, 0f), 1, s, 25f);
            AddPart(visual, "Body", GetMobsSprite(sprites, "5woe6f4s6imh1_189"), new Vector3(0f, 0.56f, 0f), 2, s);
            Transform frontLeg = AddPart(visual, "FrontLeg", GetMobsSprite(sprites, "5woe6f4s6imh1_264"), new Vector3(0.14f, 0.25f, 0f), 3, s, flipX: true);
            Transform head = AddPart(visual, "Head", GetMobsSprite(sprites, "5woe6f4s6imh1_215"), new Vector3(-0.06f, 1.00f, 0f), 4, s);
            Transform frontArm = AddPart(visual, "FrontArm", GetMobsSprite(sprites, "5woe6f4s6imh1_346"), new Vector3(0.24f, 0.56f, 0f), 5, s, -15f);
            Transform weapon = AddPart(frontArm, "Weapon_BoneClub", GetMobsSprite(sprites, "5woe6f4s6imh1_73"), new Vector3(-0.38f, 0.12f, 0f), 6, Vector3.one * 0.85f, -25f);

            EnemyWalkAnimation anim = root.AddComponent<EnemyWalkAnimation>();
            anim.SetupBiped(visual, head, backLeg, frontLeg, backArm, frontArm, weapon);

            return FinalizeAndSavePrefab(root, "MiniBoss_SkeletonBoss", new Vector2(0f, 0.70f), new Vector2(0.85f, 1.35f),
                "Skeleton Boss", hp: 230f, speed: 1.15f, damage: 13f, range: 0.65f, gold: 72, exp: 36, facesRight: false);
        }

        private static void PlaceMiniBossesInTestScene(List<GameObject> prefabs)
        {
            if (prefabs == null || prefabs.Count == 0) return;

            Scene activeScene = SceneManager.GetActiveScene();
            Scene targetScene = activeScene.path == TestScenePath
                ? activeScene
                : EditorSceneManager.OpenScene(TestScenePath, OpenSceneMode.Single);

            GameObject[] rootObjects = targetScene.GetRootGameObjects();
            foreach (GameObject go in rootObjects)
            {
                if (go != null && go.name.StartsWith("MiniBoss_"))
                {
                    Object.DestroyImmediate(go);
                }
            }

            float startX = 1.0f;
            float spacingX = 1.7f;
            float groundY = -1.5f;

            for (int i = 0; i < prefabs.Count; i++)
            {
                if (prefabs[i] == null) continue;
                GameObject instance = PrefabUtility.InstantiatePrefab(prefabs[i], targetScene) as GameObject;
                if (instance != null)
                {
                    instance.transform.position = new Vector3(startX + i * spacingX, groundY, 0f);
                }
            }

            EditorSceneManager.MarkSceneDirty(targetScene);
            EditorSceneManager.SaveScene(targetScene);
        }
    }
}
