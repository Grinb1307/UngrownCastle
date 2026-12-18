using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UngrownCastle.Enemies;

public class SuccubusUltimate : MonoBehaviour
{
    [Header("Tham chiếu các Object con")]
    public Transform ultimateTransform;  // Kéo object 'Ultimate' vào đây
    public Transform heartTransform;     // Kéo object 'Heart' vào đây
    public Transform bodyTransform;      // Kéo object 'body' vào đây (để lấy chuẩn vị trí)

    [Header("Cài đặt thời gian và hiệu ứng")]
    public float ultimateCooldown = 6f;  // Thời gian hồi chiêu (6 giây)
    public float ultimateDuration = 0.3f;// Thời gian Ultimate mọc dài từ dưới lên
    public float heartDuration = 0.25f;  // Thời gian Heart bung to ra
    public float holdDuration = 0.5f;    // Thời gian giữ cả 2 hiển thị trước khi tắt hoàn toàn
    public float dropOffset = 1.0f;      // Khoảng cách thụt xuống bên dưới body để mọc lên
    public float skillHitRadius = 8f;    // Phạm vi áp hiệu ứng độc khi kích hoạt Ultimate

    [Header("Target & Damage")]
    [SerializeField] protected float attackRange = 8f;
    [SerializeField] protected LayerMask enemyLayer;

    [Header("Ultimate Charm")]
    [SerializeField] private int charmTargetCount = 4;
    [SerializeField] private float charmDuration = 3f;
    [SerializeField] private float enemyHeartScaleMultiplier = 0.7f;
    [SerializeField] private float skillDamage = 20f;

    protected Transform target;
    private float targetTimer;

    private Vector3 ultimateTargetPos;
    private Vector3 ultimateTargetScale;
    private Vector3 heartTargetScale;
    private Quaternion heartTargetRotation = Quaternion.identity;
    private SpriteRenderer heartRenderer;
    private IHeroElement ownerElement;
    private bool isReadyToUse = true;
    private bool isExecuting = false;

    void Awake()
    {
        Application.targetFrameRate = 60;
        ownerElement = GetComponent<IHeroElement>();
        if (ultimateTransform == null) ultimateTransform = transform.Find("Ultimate");
        if (heartTransform == null) heartTransform = transform.Find("Heart");
        if (bodyTransform == null) bodyTransform = transform.Find("body");

        if (ultimateTransform != null)
        {
            ultimateTargetPos = ultimateTransform.localPosition;
            ultimateTargetScale = ultimateTransform.localScale;
            ultimateTransform.gameObject.SetActive(false);
        }

        if (heartTransform != null)
        {
            heartTargetScale = heartTransform.localScale;
            heartTargetRotation = heartTransform.localRotation;
            heartRenderer = heartTransform.GetComponent<SpriteRenderer>();
            heartTransform.gameObject.SetActive(false);
        }

        if (enemyLayer.value == 0)
        {
            int mask = LayerMask.GetMask("Enemy");
            enemyLayer = mask != 0 ? (LayerMask)mask : (LayerMask)(~0);
        }

        EnsureBoxCollider2D();
    }

    private void EnsureBoxCollider2D()
    {
        if (GetComponent<Collider2D>() != null) return;
        BoxCollider2D col = gameObject.AddComponent<BoxCollider2D>();
        SpriteRenderer[] renderers = GetComponentsInChildren<SpriteRenderer>(false);
        if (renderers != null && renderers.Length > 0)
        {
            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                if (renderers[i] != null) bounds.Encapsulate(renderers[i].bounds);
            }
            col.offset = transform.InverseTransformPoint(bounds.center);
            Vector3 lossy = transform.lossyScale;
            col.size = new Vector2(
                Mathf.Abs(lossy.x) > 0.0001f ? bounds.size.x / Mathf.Abs(lossy.x) : bounds.size.x,
                Mathf.Abs(lossy.y) > 0.0001f ? bounds.size.y / Mathf.Abs(lossy.y) : bounds.size.y
            );
        }
        else
        {
            col.size = new Vector2(1.5f, 1.5f);
        }
    }

    public bool CanCastFromOwner() => !isExecuting;

    public void TriggerFromOwner(Heroes owner)
    {
        if (isExecuting) return;
        isExecuting = true;
        StopAllCoroutines();
        StartCoroutine(RunUltimateAnimation(owner));
    }

    void Update()
    {
        if (GetComponent<Heroes>() != null) return;
        FindTarget();

        if (isReadyToUse && !isExecuting && Input.GetMouseButtonDown(0) && Camera.main != null)
        {
            Vector2 worldPos = Camera.main.ScreenToWorldPoint(Input.mousePosition);
            Collider2D selfCol = GetComponent<Collider2D>();
            if (selfCol != null && selfCol.OverlapPoint(worldPos))
            {
                TriggerUltimateSequence();
            }
        }
    }

    void OnMouseDown()
    {
        if (GetComponent<Heroes>() != null) return;
        if (!isReadyToUse || isExecuting) return;

        TriggerUltimateSequence();
    }

    protected void FindTarget()
    {
        if (target != null)
        {
            Enemy currentEnemy = target.GetComponentInParent<Enemy>();
            if (currentEnemy == null || currentEnemy.IsDead ||
                Vector2.Distance(transform.position, target.position) > attackRange)
            {
                target = null;
            }
        }

        targetTimer += Time.deltaTime;
        if (targetTimer < 0.25f) return;
        targetTimer = 0f;

        Collider2D[] enemies = Physics2D.OverlapCircleAll(
            transform.position,
            attackRange,
            enemyLayer
        );

        Transform nearest = null;
        float minDistance = Mathf.Infinity;

        foreach (Collider2D col in enemies)
        {
            if (col == null) continue;
            Enemy enemyComp = col.GetComponentInParent<Enemy>();
            if (enemyComp == null || enemyComp.IsDead) continue;

            float distance = Vector2.Distance(transform.position, enemyComp.transform.position);
            if (distance < minDistance)
            {
                minDistance = distance;
                nearest = enemyComp.transform;
            }
        }

        target = nearest;
    }

    private void CharmRandomEnemies(int maxTargets, float duration)
    {
        Enemy[] allEnemies = FindObjectsByType<Enemy>(FindObjectsSortMode.None);
        List<Enemy> candidates = new List<Enemy>();

        foreach (Enemy enemy in allEnemies)
        {
            if (enemy == null || !enemy.gameObject.activeInHierarchy || enemy.IsDead || enemy.IsTrainingDummy)
                continue;
            candidates.Add(enemy);
        }

        if (candidates.Count == 0) return;

        // Fisher-Yates shuffle to pick random enemies without duplicates
        for (int i = candidates.Count - 1; i > 0; i--)
        {
            int j = UnityEngine.Random.Range(0, i + 1);
            Enemy temp = candidates[i];
            candidates[i] = candidates[j];
            candidates[j] = temp;
        }

        Sprite heartSprite = heartRenderer != null ? heartRenderer.sprite : null;
        Material heartMat = heartRenderer != null ? heartRenderer.sharedMaterial : null;
        Color heartColor = heartRenderer != null ? heartRenderer.color : Color.white;
        Vector3 enemyHeartScale = heartTargetScale * enemyHeartScaleMultiplier;

        int count = Mathf.Min(maxTargets, candidates.Count);
        for (int i = 0; i < count; i++)
        {
            candidates[i].ApplyCharm(duration, heartSprite, heartTargetRotation, enemyHeartScale, heartMat, heartColor);
        }
    }

    void TriggerUltimateSequence()
    {
        isReadyToUse = false;
        isExecuting = true;
        StopAllCoroutines();
        StartCoroutine(RunUltimateAnimation(null));
    }

    private void ApplyUltimateOnHit(Heroes owner)
    {
        HeroElement elem = owner != null ? owner.Elements : (ownerElement != null ? ownerElement.Elements : HeroElement.Poison);
        Vector2 origin = ultimateTransform != null ? (Vector2)ultimateTransform.position : (Vector2)transform.position;
        Collider2D[] hits = Physics2D.OverlapCircleAll(origin, skillHitRadius, enemyLayer);
        HashSet<Enemy> affected = new HashSet<Enemy>();

        foreach (Collider2D col in hits)
        {
            Enemy enemy = col.GetComponentInParent<Enemy>();
            if (enemy == null || enemy.IsDead || !affected.Add(enemy))
                continue;

            if (skillDamage > 0f)
            {
                float dmg = owner != null ? owner.CalculateDamageWithCrit(skillDamage) : skillDamage;
                enemy.TakeDamage(dmg);
            }
            ElementSynergyManager.NotifyEnemyHit(enemy, elem);
        }
    }

    IEnumerator RunUltimateAnimation(Heroes owner = null)
    {
        // ==========================================
        // BƯỚC 1: ULTIMATE MỌC TỪ DƯỚI LÊN
        // ==========================================
        if (ultimateTransform != null)
        {
            ultimateTransform.gameObject.SetActive(true);

            // Đặt vị trí xuất phát thấp hơn bên dưới (tạo cảm giác từ phía sau/dưới trồi lên)
            Vector3 startPos = ultimateTargetPos;
            startPos.y -= dropOffset;
            ultimateTransform.localPosition = startPos;

            // Scale Y ban đầu bằng 0
            ultimateTransform.localScale = new Vector3(ultimateTargetScale.x, 0f, ultimateTargetScale.z);

            float elapsed = 0f;
            while (elapsed < ultimateDuration)
            {
                elapsed += Time.deltaTime;
                float progress = Mathf.Clamp01(elapsed / ultimateDuration);

                // Nội suy vị trí trồi lên và kéo dài trục Y
                ultimateTransform.localPosition = Vector3.Lerp(startPos, ultimateTargetPos, progress);
                float currentY = Mathf.Lerp(0f, ultimateTargetScale.y, progress);
                ultimateTransform.localScale = new Vector3(ultimateTargetScale.x, currentY, ultimateTargetScale.z);

                yield return null;
            }

            // Đảm bảo khớp chuẩn 100% khi kết thúc bước 1
            ultimateTransform.localPosition = ultimateTargetPos;
            ultimateTransform.localScale = ultimateTargetScale;
        }

        // Gây sát thương & mê hoặc tối đa 4 Enemy ngẫu nhiên trên sân trong 3 giây (đồng bộ sau khi Ultimate trồi lên)
        ApplyUltimateOnHit(owner);
        CharmRandomEnemies(charmTargetCount, charmDuration);

        // ==========================================
        // BƯỚC 2: HEART BUNG TO DẦN TẠI VỊ TRÍ ĐÓ
        // ==========================================
        if (heartTransform != null)
        {
            heartTransform.gameObject.SetActive(true);

            // Đặt Heart nằm đúng vị trí của Ultimate và scale ban đầu bằng 0 (biến mất)
            if (ultimateTransform != null)
            {
                heartTransform.position = ultimateTransform.position;
            }
            heartTransform.localScale = Vector3.zero;

            float elapsed = 0f;
            while (elapsed < heartDuration)
            {
                elapsed += Time.deltaTime;
                float progress = Mathf.Clamp01(elapsed / heartDuration);

                // Phóng to dần Heart từ 0 đến kích thước chuẩn
                heartTransform.localScale = Vector3.Lerp(Vector3.zero, heartTargetScale, progress);

                yield return null;
            }

            heartTransform.localScale = heartTargetScale;
        }

        // ==========================================
        // BƯỚC 3: GIỮ HIỆN THỊ TRONG CHỐC LÁT RỒI TẮT
        // ==========================================
        yield return new WaitForSeconds(holdDuration);

        if (ultimateTransform != null) ultimateTransform.gameObject.SetActive(false);
        if (heartTransform != null) heartTransform.gameObject.SetActive(false);

        isExecuting = false;

        // Hồi chiêu
        float timer = 0f;
        while (timer < Player.CombatBonus(PlayerSkill.Cooldown, ultimateCooldown))
        {
            timer += Time.deltaTime;
            yield return null;
        }

        isReadyToUse = true;
    }
}
