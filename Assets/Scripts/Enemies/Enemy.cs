using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace UngrownCastle.Enemies
{
    public enum EnemyState
    {
        Moving,
        Attacking,
        Dead
    }

    [SelectionBase]
    public class Enemy : MonoBehaviour
    {
        public EnemyDataSO data;
        [Header("Stats Data (ScriptableObject)")]
        [SerializeField] private EnemyStatsSO statsData;

        [Header("Target & Movement")]
        [SerializeField] public float castleStopX = -3.77f; // Position where castle stands
        [SerializeField] public Transform targetCastle;

        [Header("Components")]
        [SerializeField] private EnemyWalkAnimation walkAnimation;
        [SerializeField] private SpriteRenderer[] renderersToFlash;
        [SerializeField] private SortingGroup sortingGroup;
        private Color[] originalRendererColors;

        // Runtime stats populated from statsData in Awake()
        private string enemyName = "Monster";
        private float maxHp = 50f;
        private float moveSpeed = 1f;
        private float attackDamage = 5f;
        private float attackRange = 0.6f;
        private float attackSpeed = 1f;
        private int goldReward = 10;
        private int expReward = 10;
        private bool isFlying = false;
        private float flyY = 1.5f;
        private bool spriteFacesRight = false;
        private bool isRangedAttacker = false;
        private float rangedStopDistance = 4.5f;
        private float projectileSpeed = 7.5f;
        private float projectileArcHeight = 0.85f;
        private float muzzleFlashDuration = 0.14f;
        private Sprite muzzleFlashSprite;
        private Sprite cannonballSprite;
        private Vector2[] muzzleLocalOffsets = new Vector2[]
        {
            new Vector2(-0.42f, 0.23f),
            new Vector2(0.06f, 0.21f)
        };

        [Header("Ice Effects")]
        private float slowMultiplier = 1f;
        private Coroutine slowCoroutine;
        private Coroutine freezeCoroutine;

        [Header("Charm Effects")]
        private bool isCharmed;
        private Coroutine charmCoroutine;
        private GameObject charmHeartInstance;
        private const float charmHeartYOffset = 0.35f;

        [Header("Frog Polymorph")]
        private bool isFrog;
        private Coroutine frogCoroutine;
        private GameObject frogVisualRoot;
        private bool[] savedRendererStates;
        private float frogHopOriginX;
        private float frogBaseY;
        private float frogHopDir = 1f;
        private float frogHopTimer = 0f;
        private const float frogHopRange = 1.2f;
        private const float frogHopSpeed = 1.6f;
        private const float frogHopArcHeight = 0.45f;
        private const float frogHopFrequency = 6f;

        private bool isFrozen;
        private bool isFlashing;

        [Header("Fire Burn Effects")]
        private bool isBurning;
        private float burnRemainingTime;
        private float burnPercentPerTick;
        private float burnTickInterval = 0.5f;
        private Coroutine burnCoroutine;

        [Header("Poison Effects")]
        private bool isPoisoned;
        private int poisonStacks;
        private float poisonRemainingTime;
        private float poisonMaxHpPercentPerStack;
        private float poisonTotalDuration = 2f;
        private const float poisonTickInterval = 0.5f;
        private Coroutine poisonCoroutine;

        private bool lastGlobalIceChillState;

        private readonly Color frozenColor = new Color(
            0.1f, 0.3f, 0.75f, 1f
        );
        private readonly Color slowedColor = Color.cyan;
        private readonly Color burningColor = new Color(
            1f, 0.45f, 0.05f, 1f
        );
        private readonly Color poisonedColor = new Color(
            0.25f, 0.88f, 0.32f, 1f
        );

        public bool IsBurning => isBurning;
        public bool IsPoisoned => isPoisoned;
        public int PoisonStacks => poisonStacks;
        public float EffectiveAttackDamage => attackDamage * GetGlobalEnemyDamageMultiplier();


        // Current runtime stats
        private CastleUpgrades castleDefense;
        internal System.Action<int, int> WaveKillReward { get; set; }
        private Player rewardOwner;
        private float currentHp;
        private bool waveScalingApplied;
        private EnemyState state = EnemyState.Moving;
        private float nextAttackTime;
        private Collider2D enemyCollider;
        private Collider2D castleCollider;
        private Coroutine flashCoroutine;
        private bool isTouchingCastle = false;
        private float baseScaleX = 1f;

        public string EnemyName => statsData != null && !string.IsNullOrEmpty(statsData.enemyName) ? statsData.enemyName : enemyName;
        public float CurrentHp => currentHp;
        public int ExpReward => isTrainingDummy ? 0 : expReward;
        public float MaxHp => maxHp;
        public float MoveSpeed => moveSpeed * 1.4f;
        public EnemyState State => state;
        public bool IsDead => state == EnemyState.Dead;
        public EnemyStatsSO StatsData => statsData;
        public bool IsFlying => statsData != null ? statsData.isFlying : isFlying;
        public float FlyY => statsData != null ? statsData.flyY : flyY;
        public bool IsCharmed => isCharmed;
        public bool IsFrog => isFrog;
        public bool IsTrainingDummy => isTrainingDummy;
        [Header("Training Dummy")]
        [SerializeField] private bool isTrainingDummy = false;

        public void ApplyStatsData()
        {
            if (statsData == null) return;

            if (!string.IsNullOrEmpty(statsData.enemyName))
            {
                enemyName = statsData.enemyName;
            }
            maxHp = statsData.maxHp;
            moveSpeed = statsData.moveSpeed;
            attackDamage = statsData.attackDamage;
            attackRange = statsData.attackRange;
            attackSpeed = statsData.attackSpeed;
            goldReward = statsData.goldReward;
            expReward = statsData.expReward;
            isFlying = statsData.isFlying;
            flyY = statsData.flyY;
            spriteFacesRight = statsData.spriteFacesRight;
            isRangedAttacker = statsData.isRangedAttacker;
            rangedStopDistance = statsData.rangedStopDistance;
            projectileSpeed = statsData.projectileSpeed;
            projectileArcHeight = statsData.projectileArcHeight;
            muzzleFlashDuration = statsData.muzzleFlashDuration;
            muzzleFlashSprite = statsData.muzzleFlashSprite;
            cannonballSprite = statsData.cannonballSprite;
            if (statsData.muzzleLocalOffsets != null && statsData.muzzleLocalOffsets.Length > 0)
            {
                muzzleLocalOffsets = (Vector2[])statsData.muzzleLocalOffsets.Clone();
            }
        }

        private void Awake()
        {
            ApplyStatsData();
            currentHp = maxHp;
            enemyCollider = GetComponent<Collider2D>();
            if (enemyCollider == null)
            {
                enemyCollider = GetComponentInChildren<Collider2D>();
            }
            baseScaleX = Mathf.Abs(transform.localScale.x);
            if (baseScaleX < 0.0001f) baseScaleX = 1f;

            // Auto-find EnemyWalkAnimation anywhere on this prefab
            if (walkAnimation == null)
            {
                walkAnimation = GetComponentInChildren<EnemyWalkAnimation>(true);
            }
            if (walkAnimation == null)
            {
                walkAnimation = GetComponent<EnemyWalkAnimation>();
            }

            // Auto-collect all SpriteRenderers in children for flash effect (excluding Shadow)
            if (renderersToFlash == null || renderersToFlash.Length == 0)
            {
                SpriteRenderer[] allRenderers = GetComponentsInChildren<SpriteRenderer>(true);
                var filtered = new System.Collections.Generic.List<SpriteRenderer>(allRenderers.Length);
                foreach (SpriteRenderer sr in allRenderers)
                {
                    if (sr == null || sr.gameObject.name.Equals("Shadow", StringComparison.OrdinalIgnoreCase))
                        continue;
                    filtered.Add(sr);
                }
                renderersToFlash = filtered.ToArray();
            }

            if (renderersToFlash != null && renderersToFlash.Length > 0)
            {
                originalRendererColors = new Color[renderersToFlash.Length];
                for (int i = 0; i < renderersToFlash.Length; i++)
                {
                    originalRendererColors[i] = renderersToFlash[i] != null ? renderersToFlash[i].color : Color.white;
                }
            }

            // Ensure Enemy layer is set so Heroes (OverlapCircleAll with enemyLayer) detect this Enemy
            int enemyLayerIndex = LayerMask.NameToLayer("Enemy");
            if (enemyLayerIndex != -1 && gameObject.layer == 0)
            {
                gameObject.layer = enemyLayerIndex;
            }

            FindCastle();
        }

        private void FindCastle()
        {
            if (castleDefense == null)
            {
                castleDefense = targetCastle != null
                    ? targetCastle.GetComponentInParent<CastleUpgrades>()
                    : FindFirstObjectByType<CastleUpgrades>();
            }

            if (targetCastle == null)
            {
                if (castleDefense != null)
                {
                    targetCastle = castleDefense.transform;
                }
                else
                {
                    GameObject castleObj = GameObject.Find("Castle");
                    if (castleObj != null)
                    {
                        targetCastle = castleObj.transform;
                    }
                    else
                    {
                        Debug.LogWarning($"[{enemyName}] No GameObject named 'Castle' found. Using castleStopX={castleStopX} as target.");
                    }
                }
            }

            if (targetCastle != null && castleCollider == null)
            {
                // Only inspect the castle object itself so we never bind to Garrison/Archer/Hero child colliders.
                castleCollider = targetCastle.GetComponent<Collider2D>();
            }
        }

        private void UpdateFacingDirection(float moveDir)
        {
            bool shouldFlipX = (moveDir < 0f && spriteFacesRight) || (moveDir > 0f && !spriteFacesRight);
            Vector3 s = transform.localScale;
            s.x = shouldFlipX ? -baseScaleX : baseScaleX;
            transform.localScale = s;
        }

        private void Start()
        {
            RefreshGlobalIceVisualState();

            if (isTrainingDummy)
                return;

            FindCastle();
            rewardOwner = FindFirstObjectByType<Player>();

            float targetX = targetCastle != null ? targetCastle.position.x : castleStopX;
            float dx = targetX - transform.position.x;
            UpdateFacingDirection(dx >= 0f ? 1f : -1f);

            // Start in Moving state with walk animation active
            state = EnemyState.Moving;
            if (walkAnimation != null)
            {
                walkAnimation.SetAttacking(false);
            }
        }

        private void Update()
        {
            RefreshGlobalIceVisualState();

            if (state == EnemyState.Dead || isTrainingDummy || isFrozen)
                return;

            if (isFrog)
            {
                UpdateFrogBehavior();
                return;
            }

            if (isCharmed)
            {
                UpdateCharmedBehavior();
                return;
            }

            float targetX = targetCastle != null ? targetCastle.position.x : castleStopX;
            float dx = targetX - transform.position.x;
            UpdateFacingDirection(dx >= 0f ? 1f : -1f);

            bool canAttack = isRangedAttacker
                ? (IsInRangedAttackDistance() || IsCollidingWithCastle())
                : IsCollidingWithCastle();

            if (canAttack)
            {
                // Reached Castle (or ranged firing distance) - switch to attack
                if (state != EnemyState.Attacking)
                {
                    state = EnemyState.Attacking;
                    if (walkAnimation != null)
                    {
                        walkAnimation.SetAttacking(true);
                    }
                }

                if (Time.time >= nextAttackTime)
                {
                    PerformAttack();
                    nextAttackTime = Time.time + attackSpeed;
                }
            }
            else
            {
                // Strike passing summons without blocking the march to the castle.
                if (Time.time >= nextAttackTime && attackRange > 0f)
                {
                    var summon = SummonHealth.NearestInRange(transform, attackRange);
                    if (summon != null)
                    {
                        summon.TakeDamage(EffectiveAttackDamage);
                        nextAttackTime = Time.time + attackSpeed;
                        if (walkAnimation != null) walkAnimation.TriggerAttackSwing();
                    }
                }

                // Move towards castle
                if (state != EnemyState.Moving)
                {
                    state = EnemyState.Moving;
                    if (walkAnimation != null)
                    {
                        walkAnimation.SetAttacking(false);
                    }
                }

                float globalSlowMultiplier = GetGlobalEnemyMoveSpeedMultiplier();
                float effectiveSlow = Mathf.Min(slowMultiplier, globalSlowMultiplier);
                float currentSpeed = MoveSpeed * effectiveSlow;
                float moveDir = dx >= 0f ? 1f : -1f;

                transform.position += new Vector3(moveDir, 0f, 0f) *
                    (currentSpeed * Time.deltaTime);
            }
        }

        private bool IsInRangedAttackDistance()
        {
            if (!isRangedAttacker) return false;
            float edgeX = castleCollider != null
                ? castleCollider.bounds.max.x
                : (targetCastle != null ? targetCastle.position.x : castleStopX);
            return transform.position.x <= edgeX + Mathf.Max(0.5f, rangedStopDistance);
        }

        private void PerformAttack()
        {
            float finalDamage = EffectiveAttackDamage;

            if (!isRangedAttacker)
            {
                if (walkAnimation != null)
                {
                    walkAnimation.TriggerAttackSwing();
                }

                if (castleDefense == null) return;
                castleDefense.TakeDamage(finalDamage);
                return;
            }

            StartCoroutine(FireRangedVolleyRoutine(finalDamage));
        }

        private IEnumerator FireRangedVolleyRoutine(float totalDamage)
        {
            int shotCount = muzzleLocalOffsets != null && muzzleLocalOffsets.Length > 0
                ? muzzleLocalOffsets.Length
                : 1;
            float damagePerShot = totalDamage / shotCount;
            Sprite flashSprite = muzzleFlashSprite != null
                ? muzzleFlashSprite
                : Resources.Load<Sprite>("Extracted/FireBlast");

            for (int i = 0; i < shotCount; i++)
            {
                if (state == EnemyState.Dead || isFrozen || isCharmed || isFrog)
                    yield break;

                if (walkAnimation != null)
                {
                    walkAnimation.TriggerAttackSwing();
                }

                Vector2 localOffset = muzzleLocalOffsets != null && muzzleLocalOffsets.Length > 0
                    ? muzzleLocalOffsets[i]
                    : new Vector2(-0.35f, 0.22f);
                Vector3 muzzleWorld = transform.TransformPoint(new Vector3(localOffset.x, localOffset.y, 0f));

                if (flashSprite != null)
                {
                    StartCoroutine(SpawnMuzzleFlashRoutine(muzzleWorld, flashSprite));
                }

                Vector3 impactTarget = GetCastleImpactTargetPosition(i);
                GameObject ballObj = new GameObject($"{enemyName}_Cannonball");
                EnemyCannonball ball = ballObj.AddComponent<EnemyCannonball>();
                ball.Launch(muzzleWorld, impactTarget, projectileSpeed, projectileArcHeight, damagePerShot, castleDefense, cannonballSprite, castleCollider);

                if (i < shotCount - 1)
                {
                    yield return new WaitForSeconds(0.12f);
                }
            }
        }

        private Vector3 GetCastleImpactTargetPosition(int shotIndex)
        {
            float yOffset = shotIndex % 2 == 0 ? 0.35f : -0.15f;

            if (castleCollider != null)
            {
                Bounds b = castleCollider.bounds;
                float baseY = targetCastle != null ? targetCastle.position.y : b.center.y;
                float impactY = Mathf.Clamp(baseY + yOffset, b.min.y + 0.1f, b.max.y - 0.1f);
                return new Vector3(b.center.x, impactY, 0f);
            }

            float targetX = targetCastle != null ? targetCastle.position.x : castleStopX;
            float targetY = targetCastle != null ? targetCastle.position.y + 0.5f : 0.5f;
            return new Vector3(targetX, targetY, 0f);
        }

        private IEnumerator SpawnMuzzleFlashRoutine(Vector3 pos, Sprite flashSprite)
        {
            GameObject flashObj = new GameObject($"{enemyName}_MuzzleFlash");
            flashObj.transform.position = pos + new Vector3(-0.18f, 0f, 0f);
            flashObj.transform.localScale = new Vector3(-0.35f, 0.35f, 1f);

            SpriteRenderer sr = flashObj.AddComponent<SpriteRenderer>();
            sr.sprite = flashSprite;
            sr.sortingOrder = 10;

            float duration = Mathf.Max(0.05f, muzzleFlashDuration);
            float e = 0f;
            while (e < duration)
            {
                e += Time.deltaTime;
                float t = Mathf.Clamp01(e / duration);
                Color c = sr.color;
                c.a = Mathf.Lerp(1f, 0f, t);
                sr.color = c;
                yield return null;
            }

            Destroy(flashObj);
        }

        private static float GetGlobalEnemyMoveSpeedMultiplier()
        {
            return ElementSynergyManager.Instance != null
                ? ElementSynergyManager.Instance.GetGlobalEnemyMoveSpeedMultiplier()
                : 1f;
        }

        private static float GetGlobalEnemyDamageMultiplier()
        {
            return ElementSynergyManager.Instance != null
                ? ElementSynergyManager.Instance.GetGlobalEnemyDamageMultiplier()
                : 1f;
        }

        private static bool IsGlobalIceChillActive()
        {
            return ElementSynergyManager.Instance != null
                && ElementSynergyManager.Instance.IsIceTier5Active;
        }

        private void RefreshGlobalIceVisualState()
        {
            bool globalChill = IsGlobalIceChillActive();
            if (globalChill != lastGlobalIceChillState)
            {
                lastGlobalIceChillState = globalChill;
                UpdateEnemyColor();
            }
        }

        public void TakeDamage(float damage)
        {
            TakeDamage(damage, true);
        }

        public void TakeDamage(float damage, bool triggerFlash)
        {
            if (state == EnemyState.Dead) return;

            currentHp -= damage;

            // Flash visual effect & hurt recoil
            if (triggerFlash)
            {
                if (flashCoroutine != null)
                {
                    StopCoroutine(flashCoroutine);
                }
                flashCoroutine = StartCoroutine(FlashRoutine());

                if (currentHp > 0f && walkAnimation != null)
                {
                    walkAnimation.OnHurt();
                }
            }

            if (currentHp <= 0f)
            {
                Die();
            }
        }

        private void LateUpdate()
        {
            if (charmHeartInstance != null && state != EnemyState.Dead)
            {
                charmHeartInstance.transform.position = GetHeartWorldPosition();
            }
        }

        private void Die()
        {
            ClearCharm();
            ClearFrogTransform();
            state = EnemyState.Dead;

            if (burnCoroutine != null)
            {
                StopCoroutine(burnCoroutine);
                burnCoroutine = null;
            }
            isBurning = false;
            burnRemainingTime = 0f;

            if (poisonCoroutine != null)
            {
                StopCoroutine(poisonCoroutine);
                poisonCoroutine = null;
            }
            isPoisoned = false;
            poisonStacks = 0;
            poisonRemainingTime = 0f;

            if (enemyCollider != null)
            {
                enemyCollider.enabled = false;
            }

            if (walkAnimation != null)
            {
                walkAnimation.OnDeath();
            }

            int finalGoldReward = goldReward > 0
                ? Mathf.Max(1, Mathf.RoundToInt(goldReward * MilitaryBandM.GetTotalBonusGoldMultiplier()))
                : 0;
            int finalExpReward = expReward > 0
                ? Mathf.Max(1, Mathf.RoundToInt(expReward * MilitaryBandF.GetTotalBonusExpMultiplier()))
                : 0;

            if (!isTrainingDummy)
            {
                if (WaveKillReward != null) WaveKillReward(finalGoldReward, finalExpReward);
                else if (rewardOwner != null) rewardOwner.AwardGold(finalGoldReward);
            }
            StartCoroutine(FadeAndDestroyRoutine());
        }

        private IEnumerator FlashRoutine()
        {
            isFlashing = true;
            UpdateEnemyColor();

            yield return new WaitForSeconds(0.20f);

            isFlashing = false;
            flashCoroutine = null;

            UpdateEnemyColor();
        }

        private IEnumerator FadeAndDestroyRoutine()
        {
            float elapsed = 0f;
            float duration = 0.5f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float alpha = Mathf.Lerp(1f, 0f, elapsed / duration);

                if (renderersToFlash != null)
                {
                    foreach (var sr in renderersToFlash)
                    {
                        if (sr != null)
                        {
                            Color c = sr.color;
                            c.a = alpha;
                            sr.color = c;
                        }
                    }
                }

                yield return null;
            }

            Destroy(gameObject);
        }

        public void InitializeStats(string name, float hp, float speed, float damage, float range, int gold, int exp, bool flying = false, bool facesRight = false)
        {
            enemyName = name;
            maxHp = hp;
            currentHp = hp;
            moveSpeed = speed;
            attackDamage = damage;
            attackRange = range;
            goldReward = gold;
            expReward = exp;
            isFlying = flying;
            spriteFacesRight = facesRight;
        }

        public readonly struct WaveScalingMultipliers
        {
            public readonly float Hp;
            public readonly float Damage;
            public readonly float Reward;
            public readonly float Speed;

            public WaveScalingMultipliers(float hp, float damage, float reward, float speed)
            {
                Hp = hp;
                Damage = damage;
                Reward = reward;
                Speed = speed;
            }
        }

        public static WaveScalingMultipliers ComputeWaveMultipliers(
            int waveNumber,
            float statGrowthPerWave = 0.06f,
            int onboardingRounds = 5,
            float onboardingStartHp = 0.60f,
            float onboardingStartDamage = 0.65f,
            float onboardingStartReward = 1.35f)
        {
            int w = Mathf.Max(1, waveNumber);
            int w0 = Mathf.Max(1, onboardingRounds);
            float startHp = Mathf.Clamp(onboardingStartHp, 0.25f, 1f);
            float startDmg = Mathf.Clamp(onboardingStartDamage, 0.25f, 1f);
            float startRew = Mathf.Clamp(onboardingStartReward, 1f, 2f);
            float s = statGrowthPerWave <= 0f ? 0f : statGrowthPerWave / 0.06f;

            // Phase 1: D1 Onboarding (Rounds 1..w0) - easy, forgiving, generous rewards
            if (w <= w0)
            {
                float t = w0 <= 1 ? 1f : (w - 1f) / (w0 - 1f);
                float hp = startHp + (1.10f - startHp) * Mathf.Pow(t, 1.2f);
                float dmg = startDmg + (1.10f - startDmg) * t;
                float rew = startRew - (startRew - 1.20f) * t;
                float spd = 0.94f + 0.08f * t;
                return new WaveScalingMultipliers(hp, dmg, rew, spd);
            }

            // Phase 2: Economy Online (Rounds w0+1..30)
            float d1Max = Mathf.Max(0, 30 - w0);
            if (w <= 30)
            {
                float d1 = w - w0;
                float hp = 1.10f + s * (0.14f * d1 + 0.0042f * d1 * d1);
                float dmg = 1.10f + s * (0.08f * d1 + 0.0009f * d1 * d1);
                float rew = 1.20f + s * 0.055f * d1;
                float spd = Mathf.Min(1.12f, 1.02f + 0.0028f * d1);
                return new WaveScalingMultipliers(hp, dmg, rew, spd);
            }

            float hp30 = 1.10f + s * (0.14f * d1Max + 0.0042f * d1Max * d1Max);
            float dmg30 = 1.10f + s * (0.08f * d1Max + 0.0009f * d1Max * d1Max);
            float rew30 = 1.20f + s * 0.055f * d1Max;
            float spd30 = Mathf.Min(1.12f, 1.02f + 0.0028f * d1Max);

            // Phase 3: Mid-to-Late Progression (Rounds 31..100)
            if (w <= 100)
            {
                float d2 = w - 30;
                float hp = hp30 + s * (0.25f * d2 + 0.0022f * d2 * d2);
                float dmg = dmg30 + s * (0.095f * d2 + 0.0006f * d2 * d2);
                float rew = rew30 + s * 0.045f * d2;
                float spd = Mathf.Min(1.22f, spd30 + 0.0014f * d2);
                return new WaveScalingMultipliers(hp, dmg, rew, spd);
            }

            // Phase 4: Endgame Mastery (Rounds 101..1000)
            float d2Max = 70f;
            float hp100 = hp30 + s * (0.25f * d2Max + 0.0022f * d2Max * d2Max);
            float dmg100 = dmg30 + s * (0.095f * d2Max + 0.0006f * d2Max * d2Max);
            float rew100 = rew30 + s * 0.045f * d2Max;
            float spd100 = Mathf.Min(1.22f, spd30 + 0.0014f * d2Max);

            float d3 = w - 100;
            float hpEnd = hp100 + s * (0.42f * d3 + 0.00075f * d3 * d3);
            float dmgEnd = dmg100 + s * (0.14f * d3 + 0.00018f * d3 * d3);
            float rewEnd = rew100 + s * 0.035f * d3;
            float spdEnd = Mathf.Min(1.26f, spd100 + 0.0004f * d3);
            return new WaveScalingMultipliers(hpEnd, dmgEnd, rewEnd, spdEnd);
        }

        public void ApplyWaveScaling(
            int waveNumber,
            float statGrowthPerWave = 0.06f,
            int onboardingRounds = 5,
            float onboardingStartHp = 0.60f,
            float onboardingStartDamage = 0.65f,
            float onboardingStartReward = 1.35f)
        {
            if (waveScalingApplied || isTrainingDummy)
                return;

            waveScalingApplied = true;
            WaveScalingMultipliers m = ComputeWaveMultipliers(
                waveNumber,
                statGrowthPerWave,
                onboardingRounds,
                onboardingStartHp,
                onboardingStartDamage,
                onboardingStartReward);

            maxHp *= m.Hp;
            currentHp = maxHp;
            attackDamage *= m.Damage;
            moveSpeed *= m.Speed;

            if (goldReward > 0)
                goldReward = Mathf.Max(1, Mathf.RoundToInt(goldReward * m.Reward));
            if (expReward > 0)
                expReward = Mathf.Max(1, Mathf.RoundToInt(expReward * m.Reward));
        }

        public void ApplyRuntimeStatOverrides(
            float hpMultiplier = 1f,
            float damageMultiplier = 1f,
            float speedMultiplier = 1f,
            float rewardMultiplier = 1f,
            float flatMaxHp = 0f,
            float flatAttackDamage = 0f,
            float flatMoveSpeed = 0f,
            int flatGoldReward = 0,
            int flatExpReward = 0)
        {
            if (isTrainingDummy)
                return;

            if (flatMaxHp > 0f) maxHp = flatMaxHp;
            if (flatAttackDamage > 0f) attackDamage = flatAttackDamage;
            if (flatMoveSpeed > 0f) moveSpeed = flatMoveSpeed;
            if (flatGoldReward > 0) goldReward = flatGoldReward;
            if (flatExpReward > 0) expReward = flatExpReward;

            maxHp *= Mathf.Max(0.01f, hpMultiplier);
            currentHp = maxHp;
            attackDamage *= Mathf.Max(0.01f, damageMultiplier);
            moveSpeed *= Mathf.Max(0.01f, speedMultiplier);

            float clampedRewardMult = Mathf.Max(0.01f, rewardMultiplier);
            if (goldReward > 0)
                goldReward = Mathf.Max(1, Mathf.RoundToInt(goldReward * clampedRewardMult));
            if (expReward > 0)
                expReward = Mathf.Max(1, Mathf.RoundToInt(expReward * clampedRewardMult));
        }

        public void ApplySkipWaveBoost(float hpMultiplier, float damageMultiplier, float rewardMultiplier)
        {
            if (isTrainingDummy)
                return;

            float hpMult = Mathf.Max(0.01f, hpMultiplier);
            float dmgMult = Mathf.Max(0.01f, damageMultiplier);
            float rewMult = Mathf.Max(0.01f, rewardMultiplier);

            maxHp *= hpMult;
            currentHp = Mathf.Min(maxHp, currentHp * hpMult);
            attackDamage *= dmgMult;

            if (goldReward > 0)
                goldReward = Mathf.Max(1, Mathf.RoundToInt(goldReward * rewMult));
            if (expReward > 0)
                expReward = Mathf.Max(1, Mathf.RoundToInt(expReward * rewMult));
        }
        public void ApplyCharm(float duration, Sprite heartSprite, Quaternion heartRotation, Vector3 heartScale, Material heartMaterial = null, Color? heartColor = null)
        {
            if (state == EnemyState.Dead || isTrainingDummy)
                return;

            if (charmCoroutine != null)
                StopCoroutine(charmCoroutine);

            if (charmHeartInstance == null)
            {
                charmHeartInstance = new GameObject($"{name}_CharmHeart");
            }

            SpriteRenderer sr = charmHeartInstance.GetComponent<SpriteRenderer>();
            if (sr == null)
            {
                sr = charmHeartInstance.AddComponent<SpriteRenderer>();
            }

            if (heartSprite != null)
                sr.sprite = heartSprite;
            if (heartMaterial != null)
                sr.sharedMaterial = heartMaterial;

            sr.color = heartColor ?? Color.white;
            sr.sortingOrder = 20;

            charmHeartInstance.transform.position = GetHeartWorldPosition();
            charmHeartInstance.transform.rotation = heartRotation;
            charmHeartInstance.transform.localScale = heartScale;
            charmHeartInstance.SetActive(true);

            charmCoroutine = StartCoroutine(CharmRoutine(duration));
        }

        private IEnumerator CharmRoutine(float duration)
        {
            isCharmed = true;
            yield return new WaitForSeconds(duration);
            ClearCharm();
        }

        private void ClearCharm()
        {
            if (charmCoroutine != null)
            {
                StopCoroutine(charmCoroutine);
                charmCoroutine = null;
            }

            isCharmed = false;

            if (charmHeartInstance != null)
            {
                Destroy(charmHeartInstance);
                charmHeartInstance = null;
            }

            if (walkAnimation != null)
            {
                walkAnimation.SetIdle(false);
                walkAnimation.SetAttacking(false);
            }
        }

        private void UpdateCharmedBehavior()
        {
            float targetX = targetCastle != null ? targetCastle.position.x : castleStopX;
            float castleDir = (targetX - transform.position.x) >= 0f ? 1f : -1f;
            Enemy allyTarget = FindNearestTeammate();

            if (allyTarget == null)
            {
                UpdateFacingDirection(-castleDir);
                state = EnemyState.Moving;
                if (walkAnimation != null)
                {
                    walkAnimation.SetAttacking(false);
                    walkAnimation.SetIdle(true);
                }
                return;
            }

            if (walkAnimation != null)
            {
                walkAnimation.SetIdle(false);
            }

            float allyDx = allyTarget.transform.position.x - transform.position.x;
            if (Mathf.Abs(allyDx) > 0.01f)
            {
                UpdateFacingDirection(allyDx >= 0f ? 1f : -1f);
            }
            else
            {
                UpdateFacingDirection(-castleDir);
            }

            float charmAttackRange = Mathf.Max(attackRange, 0.8f);
            if (Mathf.Abs(allyDx) <= charmAttackRange)
            {
                if (state != EnemyState.Attacking)
                {
                    state = EnemyState.Attacking;
                    if (walkAnimation != null)
                    {
                        walkAnimation.SetAttacking(true);
                    }
                }

                if (Time.time >= nextAttackTime)
                {
                    if (walkAnimation != null)
                    {
                        walkAnimation.TriggerAttackSwing();
                    }
                    allyTarget.TakeDamage(attackDamage);
                    nextAttackTime = Time.time + attackSpeed;
                }
            }
            else
            {
                if (state != EnemyState.Moving)
                {
                    state = EnemyState.Moving;
                    if (walkAnimation != null)
                    {
                        walkAnimation.SetAttacking(false);
                    }
                }

                float moveDir = allyDx >= 0f ? 1f : -1f;
                transform.position += new Vector3(moveDir, 0f, 0f) * (MoveSpeed * slowMultiplier * Time.deltaTime);
            }
        }

        private Enemy FindNearestTeammate()
        {
            Enemy[] allEnemies = FindObjectsByType<Enemy>(FindObjectsSortMode.None);
            Enemy nearest = null;
            float minDist = Mathf.Infinity;

            foreach (Enemy other in allEnemies)
            {
                if (other == null || other == this || !other.gameObject.activeInHierarchy || other.IsDead || other.isTrainingDummy)
                    continue;

                float dist = Vector2.Distance(transform.position, other.transform.position);
                if (dist < minDist)
                {
                    minDist = dist;
                    nearest = other;
                }
            }

            return nearest;
        }

        private Vector3 GetHeartWorldPosition()
        {
            if (enemyCollider != null && enemyCollider.enabled)
            {
                Bounds b = enemyCollider.bounds;
                return new Vector3(b.center.x, b.max.y + charmHeartYOffset, 0f);
            }

            if (renderersToFlash != null && renderersToFlash.Length > 0)
            {
                bool hasBounds = false;
                Bounds combined = default;
                foreach (SpriteRenderer sr in renderersToFlash)
                {
                    if (sr == null || !sr.enabled) continue;
                    if (!hasBounds)
                    {
                        combined = sr.bounds;
                        hasBounds = true;
                    }
                    else
                    {
                        combined.Encapsulate(sr.bounds);
                    }
                }

                if (hasBounds)
                {
                    return new Vector3(combined.center.x, combined.max.y + charmHeartYOffset, 0f);
                }
            }

            return new Vector3(transform.position.x, transform.position.y + 0.8f + charmHeartYOffset, 0f);
        }

        public void ApplyFrogTransform(float duration, Transform frogTemplate)
        {
            if (state == EnemyState.Dead || isTrainingDummy)
                return;

            if (isCharmed)
                ClearCharm();

            if (frogCoroutine != null)
                StopCoroutine(frogCoroutine);

            if (!isFrog)
            {
                if (renderersToFlash != null && renderersToFlash.Length > 0)
                {
                    savedRendererStates = new bool[renderersToFlash.Length];
                    for (int i = 0; i < renderersToFlash.Length; i++)
                    {
                        if (renderersToFlash[i] != null)
                        {
                            savedRendererStates[i] = renderersToFlash[i].enabled;
                            renderersToFlash[i].enabled = false;
                        }
                    }
                }

                if (walkAnimation != null)
                {
                    walkAnimation.SetAttacking(false);
                    walkAnimation.SetIdle(true);
                }

                frogHopOriginX = transform.position.x;
                frogBaseY = transform.position.y;
                frogHopDir = UnityEngine.Random.value < 0.5f ? -1f : 1f;
                frogHopTimer = 0f;

                if (frogVisualRoot == null)
                {
                    frogVisualRoot = new GameObject($"{name}_FrogVisual");
                    frogVisualRoot.transform.position = new Vector3(transform.position.x, frogBaseY, transform.position.z);

                    if (frogTemplate != null)
                    {
                        SpriteRenderer templateSr = frogTemplate.GetComponent<SpriteRenderer>();
                        if (templateSr != null)
                        {
                            GameObject spriteChild = new GameObject("FrogSprite");
                            spriteChild.transform.SetParent(frogVisualRoot.transform, false);
                            spriteChild.transform.localPosition = Vector3.zero;
                            spriteChild.transform.localRotation = frogTemplate.localRotation;
                            spriteChild.transform.localScale = frogTemplate.localScale;

                            SpriteRenderer sr = spriteChild.AddComponent<SpriteRenderer>();
                            sr.sprite = templateSr.sprite;
                            sr.sharedMaterial = templateSr.sharedMaterial;
                            sr.color = templateSr.color;
                            sr.flipX = templateSr.flipX;
                            sr.flipY = templateSr.flipY;
                            sr.sortingLayerID = templateSr.sortingLayerID;
                            sr.sortingOrder = Mathf.Max(templateSr.sortingOrder, 10);
                        }
                    }
                }
            }

            frogCoroutine = StartCoroutine(FrogTransformRoutine(duration));
        }

        private IEnumerator FrogTransformRoutine(float duration)
        {
            isFrog = true;
            yield return new WaitForSeconds(duration);
            ClearFrogTransform();
        }

        private void UpdateFrogBehavior()
        {
            frogHopTimer += Time.deltaTime;

            float newX = transform.position.x + frogHopDir * frogHopSpeed * slowMultiplier * Time.deltaTime;
            if (newX >= frogHopOriginX + frogHopRange)
            {
                newX = frogHopOriginX + frogHopRange;
                frogHopDir = -1f;
            }
            else if (newX <= frogHopOriginX - frogHopRange)
            {
                newX = frogHopOriginX - frogHopRange;
                frogHopDir = 1f;
            }

            transform.position = new Vector3(newX, frogBaseY, transform.position.z);

            if (frogVisualRoot != null)
            {
                float hopY = Mathf.Abs(Mathf.Sin(frogHopTimer * frogHopFrequency)) * frogHopArcHeight;
                frogVisualRoot.transform.position = new Vector3(newX, frogBaseY + hopY, transform.position.z);
                frogVisualRoot.transform.localScale = new Vector3(frogHopDir >= 0f ? 1f : -1f, 1f, 1f);
            }
        }

        private void ClearFrogTransform()
        {
            bool wasFrog = isFrog;

            if (frogCoroutine != null)
            {
                StopCoroutine(frogCoroutine);
                frogCoroutine = null;
            }

            isFrog = false;

            if (frogVisualRoot != null)
            {
                Destroy(frogVisualRoot);
                frogVisualRoot = null;
            }

            if (!wasFrog)
                return;

            if (renderersToFlash != null && savedRendererStates != null)
            {
                int count = Mathf.Min(renderersToFlash.Length, savedRendererStates.Length);
                for (int i = 0; i < count; i++)
                {
                    if (renderersToFlash[i] != null)
                    {
                        renderersToFlash[i].enabled = savedRendererStates[i];
                    }
                }
                UpdateEnemyColor();
            }
            savedRendererStates = null;

            transform.position = new Vector3(transform.position.x, frogBaseY, transform.position.z);

            if (walkAnimation != null)
            {
                walkAnimation.SetIdle(false);
                walkAnimation.SetAttacking(false);
            }
        }

        private void OnDestroy()
        {
            if (charmHeartInstance != null)
            {
                Destroy(charmHeartInstance);
                charmHeartInstance = null;
            }

            if (frogVisualRoot != null)
            {
                Destroy(frogVisualRoot);
                frogVisualRoot = null;
            }
        }

        // Áp dụng hiệu ứng làm chậm
        // Chỉ làm chậm, không đóng băng hoàn toàn
        public void ApplySlow(float multiplier, float duration)
        {
            if (state == EnemyState.Dead)
                return;

            if (slowCoroutine != null)
                StopCoroutine(slowCoroutine);

            slowCoroutine = StartCoroutine(
                SlowRoutine(multiplier, duration)
            );
        }
        // Đóng băng Enemy hoàn toàn
        public void Freeze(float duration)
        {
            if (state == EnemyState.Dead)
                return;

            if (freezeCoroutine != null)
                StopCoroutine(freezeCoroutine);

            freezeCoroutine = StartCoroutine(
                FreezeRoutine(duration)
            );
        }

        private IEnumerator FreezeRoutine(float duration)
        {
            isFrozen = true;

            UpdateEnemyColor();

            yield return new WaitForSeconds(duration);

            isFrozen = false;

            freezeCoroutine = null;

            UpdateEnemyColor();
        }

        // Coroutine làm chậm
        private IEnumerator SlowRoutine(float multiplier, float duration)
        {
            slowMultiplier = Mathf.Clamp(multiplier, 0f, 1f);

            UpdateEnemyColor();

            yield return new WaitForSeconds(duration);

            slowMultiplier = 1f;
            slowCoroutine = null;

            UpdateEnemyColor();
        }

        // Áp dụng hiệu ứng thiêu đốt (Fire mốc 5: % máu tối đa mỗi tick trong duration)
        public void ApplyBurn(float maxHpPercentPerTick, float tickInterval, float duration)
        {
            if (state == EnemyState.Dead || !isActiveAndEnabled || !gameObject.activeInHierarchy)
                return;

            if (maxHpPercentPerTick <= 0f || tickInterval <= 0f || duration <= 0f)
                return;

            burnPercentPerTick = Mathf.Max(burnPercentPerTick, maxHpPercentPerTick);
            burnTickInterval = tickInterval;
            burnRemainingTime = Mathf.Max(burnRemainingTime, duration);

            if (!isBurning)
            {
                isBurning = true;
                UpdateEnemyColor();
            }

            if (burnCoroutine == null)
            {
                burnCoroutine = StartCoroutine(BurnRoutine());
            }
        }

        private IEnumerator BurnRoutine()
        {
            float tickAccumulator = 0f;

            while (state != EnemyState.Dead && burnRemainingTime > 0f)
            {
                float dt = Time.deltaTime;
                burnRemainingTime -= dt;
                tickAccumulator += dt;

                while (tickAccumulator + 0.0001f >= burnTickInterval && state != EnemyState.Dead)
                {
                    tickAccumulator = Mathf.Max(0f, tickAccumulator - burnTickInterval);
                    float burnDamage = maxHp * burnPercentPerTick;
                    TakeDamage(burnDamage, false);
                }

                yield return null;
            }

            isBurning = false;
            burnRemainingTime = 0f;
            burnPercentPerTick = 0f;
            burnCoroutine = null;
            UpdateEnemyColor();
        }

        // Áp dụng hiệu ứng độc (Poison mốc 3: max 30 stack, 0.2% MaxHP/2s; mốc 5: max 50 stack, 0.5% MaxHP/4s)
        public void ApplyPoison(
            int stacksToAdd,
            int maxStacks,
            float maxHpPercentPerStackOverDuration,
            float duration)
        {
            if (state == EnemyState.Dead || !isActiveAndEnabled || !gameObject.activeInHierarchy)
                return;

            if (stacksToAdd <= 0 || maxStacks <= 0 || maxHpPercentPerStackOverDuration <= 0f || duration <= 0f)
                return;

            poisonStacks = Mathf.Clamp(poisonStacks + stacksToAdd, 0, maxStacks);
            poisonMaxHpPercentPerStack = maxHpPercentPerStackOverDuration;
            poisonTotalDuration = duration;
            poisonRemainingTime = Mathf.Max(poisonRemainingTime, duration);

            if (!isPoisoned)
            {
                isPoisoned = true;
                UpdateEnemyColor();
            }

            if (poisonCoroutine == null)
            {
                poisonCoroutine = StartCoroutine(PoisonRoutine());
            }
        }

        private IEnumerator PoisonRoutine()
        {
            float tickAccumulator = 0f;

            while (state != EnemyState.Dead && poisonRemainingTime > 0f && poisonStacks > 0)
            {
                float dt = Time.deltaTime;
                poisonRemainingTime -= dt;
                tickAccumulator += dt;

                while (tickAccumulator + 0.0001f >= poisonTickInterval && state != EnemyState.Dead)
                {
                    tickAccumulator = Mathf.Max(0f, tickAccumulator - poisonTickInterval);

                    float percentPerSecondPerStack = poisonMaxHpPercentPerStack / Mathf.Max(0.1f, poisonTotalDuration);
                    float poisonDamage = maxHp * percentPerSecondPerStack * poisonTickInterval * poisonStacks;

                    TakeDamage(poisonDamage, false);
                }

                yield return null;
            }

            isPoisoned = false;
            poisonStacks = 0;
            poisonRemainingTime = 0f;
            poisonMaxHpPercentPerStack = 0f;
            poisonCoroutine = null;
            UpdateEnemyColor();
        }

        // Cập nhật màu Enemy
        private void UpdateEnemyColor()
        {
            if (renderersToFlash == null)
                return;

            bool useStatusOrFlashColor = true;
            Color currentColor = Color.white;

            if (isFlashing)
                currentColor = new Color(1f, 0.22f, 0.22f, 1f);
            else if (isFrozen)
                currentColor = frozenColor;
            else if (isBurning)
                currentColor = burningColor;
            else if (isPoisoned)
                currentColor = poisonedColor;
            else if (slowMultiplier < 1f || IsGlobalIceChillActive())
                currentColor = slowedColor;
            else
                useStatusOrFlashColor = false;

            for (int i = 0; i < renderersToFlash.Length; i++)
            {
                SpriteRenderer sr = renderersToFlash[i];
                if (sr != null)
                {
                    Color targetColor = useStatusOrFlashColor
                        ? currentColor
                        : (originalRendererColors != null && i < originalRendererColors.Length
                            ? originalRendererColors[i]
                            : Color.white);
                    targetColor.a = sr.color.a;
                    sr.color = targetColor;
                }
            }
        }

        private bool IsCollidingWithCastle()
        {
            if (castleCollider == null && targetCastle == null)
            {
                FindCastle();
            }

            if (isTouchingCastle)
            {
                return true;
            }

            if (enemyCollider != null && enemyCollider.enabled && castleCollider != null && castleCollider.enabled)
            {
                ColliderDistance2D colDist = Physics2D.Distance(enemyCollider, castleCollider);
                return colDist.isValid && (colDist.isOverlapped || colDist.distance <= 0.02f);
            }

            // Fallback when the Castle has no Collider2D: stop at the front wall of the Castle.
            float frontX = (targetCastle != null ? targetCastle.position.x : castleStopX) + 0.85f;
            return transform.position.x - frontX <= attackRange;
        }

        private bool IsCastleCollider(Collider2D other)
        {
            if (other == null) return false;
            return (castleCollider != null && other == castleCollider) ||
                   other.gameObject.name == "Castle";
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (IsCastleCollider(other))
            {
                isTouchingCastle = true;
            }
        }

        private void OnTriggerExit2D(Collider2D other)
        {
            if (IsCastleCollider(other))
            {
                isTouchingCastle = false;
            }
        }

        private void OnCollisionEnter2D(Collision2D collision)
        {
            if (collision != null && IsCastleCollider(collision.collider))
            {
                isTouchingCastle = true;
            }
        }

        private void OnCollisionExit2D(Collision2D collision)
        {
            if (collision != null && IsCastleCollider(collision.collider))
            {
                isTouchingCastle = false;
            }
        }
    }
}
