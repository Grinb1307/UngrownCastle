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
        [Header("Enemy Info")]
        [SerializeField] private string enemyName = "Monster";
        [SerializeField] private float maxHp = 10f;
        [SerializeField] private float moveSpeed = 1f;
        [SerializeField] private float attackDamage = 5f;
        [SerializeField] private float attackRange = 0.6f;
        [SerializeField] private float attackSpeed = 1f; // seconds per attack
        [SerializeField] private int goldReward = 10;
        [SerializeField] private int expReward = 10;
        [SerializeField] private bool isFlying = false;

        [Header("Target & Movement")]
        [SerializeField] public float castleStopX = -3.77f; // Position where castle stands
        [SerializeField] public Transform targetCastle;

        [Header("Components")]
        [SerializeField] private EnemyWalkAnimation walkAnimation;
        [SerializeField] private SpriteRenderer[] renderersToFlash;
        [SerializeField] private SortingGroup sortingGroup;

        [Header("Depth Sorting")]
        [SerializeField] private int sortingOrderBase = 1000;
        [SerializeField] private int sortingPrecision = 100;
        [SerializeField] private float sortingYOffset = 0f;
        [Header("Ice Effects")]
        private float slowMultiplier = 1f;
        private Coroutine slowCoroutine;
        private Coroutine freezeCoroutine;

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
        private float currentHp;
        private EnemyState state = EnemyState.Moving;
        private float nextAttackTime;
        private Collider2D enemyCollider;
        private Coroutine flashCoroutine;

        public string EnemyName => enemyName;
        public float CurrentHp => currentHp;
        public float MaxHp => maxHp;
        public float MoveSpeed => moveSpeed;
        public EnemyState State => state;
        public bool IsDead => state == EnemyState.Dead;
        public bool IsFlying => isFlying;
        [Header("Training Dummy")]
        [SerializeField] private bool isTrainingDummy = false;

        private void Awake()
        {
            currentHp = maxHp;
            enemyCollider = GetComponent<Collider2D>();

            // Auto-find EnemyWalkAnimation anywhere on this prefab
            if (walkAnimation == null)
            {
                walkAnimation = GetComponentInChildren<EnemyWalkAnimation>(true);
            }
            if (walkAnimation == null)
            {
                walkAnimation = GetComponent<EnemyWalkAnimation>();
            }

            // Auto-collect all SpriteRenderers in children for flash effect
            if (renderersToFlash == null || renderersToFlash.Length == 0)
            {
                renderersToFlash = GetComponentsInChildren<SpriteRenderer>(true);
            }

            if (sortingGroup == null)
            {
                sortingGroup = GetComponent<SortingGroup>();
                if (sortingGroup == null)
                {
                    sortingGroup = gameObject.AddComponent<SortingGroup>();
                }
            }

            UpdateSortingOrder();
        }

        private void LateUpdate()
        {
            UpdateSortingOrder();
        }

        private void UpdateSortingOrder()
        {
            if (sortingGroup == null)
                return;

            float footY = transform.position.y + sortingYOffset;
            sortingGroup.sortingOrder = sortingOrderBase - Mathf.RoundToInt(footY * sortingPrecision);
        }

        private void Start()
        {
            RefreshGlobalIceVisualState();

            if (isTrainingDummy)
                return;
            // If target castle is not explicitly assigned, find by tag or default to X = 0
            if (targetCastle == null)
            {
                GameObject castleObj = GameObject.FindGameObjectWithTag("Castle");
                if (castleObj != null)
                {
                    targetCastle = castleObj.transform;
                }
                else
                {
                    Debug.LogWarning($"[{enemyName}] No GameObject with tag 'Castle' found. Using castleStopX={castleStopX} as target.");
                }
            }
            // NOTE: Facing direction is handled by WaveSpawner on Instantiate
        }

        private void Update()
        {
            RefreshGlobalIceVisualState();

            if (state == EnemyState.Dead || isTrainingDummy || isFrozen)
                return;

            float targetX = targetCastle != null ? targetCastle.position.x : castleStopX;
            float distanceToCastle = transform.position.x - targetX;

            if (distanceToCastle <= attackRange)
            {
                // Reached Castle - switch to attack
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
                // Move towards castle (leftwards)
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
                float currentSpeed = moveSpeed * effectiveSlow;

                transform.position += Vector3.left *
                    (currentSpeed * Time.deltaTime);
            }
        }

        private void PerformAttack()
        {
            if (walkAnimation != null)
            {
                walkAnimation.TriggerAttackSwing();
            }

            float finalDamage = EffectiveAttackDamage;

            // In GrowCastle, monsters hit the Castle
            // You can call Castle.Instance.TakeDamage(finalDamage);
            Debug.Log($"[{enemyName}] attacks Castle for {finalDamage:F1} damage!");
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

            // Flash visual effect
            if (triggerFlash)
            {
                if (flashCoroutine != null)
                {
                    StopCoroutine(flashCoroutine);
                }
                flashCoroutine = StartCoroutine(FlashRoutine());
            }

            if (currentHp <= 0f)
            {
                Die();
            }
        }

        private void Die()
        {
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

            Debug.Log($"[{enemyName}] died! +{goldReward} Gold, +{expReward} Exp");
            StartCoroutine(FadeAndDestroyRoutine());
        }

        private IEnumerator FlashRoutine()
        {
            isFlashing = true;
            UpdateEnemyColor();

            yield return new WaitForSeconds(0.1f);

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

        public void InitializeStats(string name, float hp, float speed, float damage, float range, int gold, int exp, bool flying = false)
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
                    Debug.Log($"[{enemyName}] bị thiêu đốt gây {burnDamage:F1} sát thương ({burnPercentPerTick * 100f:F0}% MaxHP)!");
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
                    Debug.Log(
                        $"[{enemyName}] trúng độc ({poisonStacks} stack) gây {poisonDamage:F2} sát thương!"
                    );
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

            Color currentColor;

            if (isFlashing)
                currentColor = Color.red;
            else if (isFrozen)
                currentColor = frozenColor;
            else if (isBurning)
                currentColor = burningColor;
            else if (isPoisoned)
                currentColor = poisonedColor;
            else if (slowMultiplier < 1f || IsGlobalIceChillActive())
                currentColor = slowedColor;
            else
                currentColor = Color.white;

            foreach (SpriteRenderer sr in renderersToFlash)
            {
                if (sr != null)
                {
                    currentColor.a = sr.color.a;
                    sr.color = currentColor;
                }
            }
        }
    }
}
