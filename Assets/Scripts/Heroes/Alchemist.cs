using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UngrownCastle.Enemies;

public class Alchemist : MonoBehaviour, IHeroElement
{
    [Header("Element")]
    [SerializeField] private HeroElement elements = HeroElement.Poison;

    public HeroElement Elements => elements;
    public bool HasElement(HeroElement element) => elements.HasElement(element);

    [Header("Tham chiếu các Object con")]
    public Transform firstExplosion;   // Kéo object 'FirstExplosion' vào đây
    public Transform secondExplosion;  // Kéo object 'SecondExplosion' vào đây
    public Transform frogTemplate;     // Kéo object 'frog' vào đây

    [Header("Cài đặt vị trí xuất hiện")]
    public float spawnOffsetX = 2.0f;  // Khoảng cách theo chiều ngang so với Alchemist
    public float spawnOffsetY = -0.5f; // Thấp hơn một chút so với Alchemist
    public float explosionHitRadius = 4.0f; // Phạm vi áp hiệu ứng độc của vụ nổ

    [Header("Cài đặt hiệu ứng & Hồi chiêu")]
    public float growDuration = 0.3f;    // Thời gian phình to từ nhỏ lên kích thước chuẩn
    public float holdDuration = 0.5f;    // Thời gian giữ vụ nổ hiển thị
    public float delayBetween = 0.15f;   // Độ trễ giữa 2 vụ nổ
    public float cooldownTime = 6f;      // Thời gian hồi chiêu (6 giây)
    [SerializeField] private float explosionBottomYOffset = 0f; // Độ lệch Y so với đáy dưới collider Enemy
    [SerializeField] private float explosionRiseHeight = 0.35f; // Quãng đường trồi lên từ đáy dưới collider

    [Header("Target & Damage")]
    [SerializeField] protected float attackRange = 10f;
    [SerializeField] protected LayerMask enemyLayer;

    [Header("Ultimate Frog Transform")]
    [SerializeField] private int frogTargetCount = 2;
    [SerializeField] private float frogDuration = 15f;

    protected Transform target;
    private float targetTimer;

    private Vector3 firstTargetScale;
    private Vector3 secondTargetScale;

    private bool isReadyToUse = true;    // Mặc định ban đầu vừa vào game là bấm xài được luôn
    private bool isExecuting = false;
    private Collider2D selfCollider;

    void Awake()
    {
        Application.targetFrameRate = 60;
        if (firstExplosion == null) firstExplosion = transform.Find("FirstExplosion");
        if (secondExplosion == null) secondExplosion = transform.Find("SecondExplosion");
        if (frogTemplate == null) frogTemplate = transform.Find("frog");

        if (firstExplosion != null)
        {
            firstTargetScale = firstExplosion.localScale;
            SpriteRenderer sr = firstExplosion.GetComponent<SpriteRenderer>();
            if (sr != null) sr.sortingOrder = Mathf.Max(sr.sortingOrder, 15);
            firstExplosion.gameObject.SetActive(false);
        }

        if (secondExplosion != null)
        {
            secondTargetScale = secondExplosion.localScale;
            SpriteRenderer sr = secondExplosion.GetComponent<SpriteRenderer>();
            if (sr != null) sr.sortingOrder = Mathf.Max(sr.sortingOrder, 15);
            secondExplosion.gameObject.SetActive(false);
        }

        if (frogTemplate != null)
        {
            frogTemplate.gameObject.SetActive(false);
        }

        if (enemyLayer.value == 0)
        {
            int mask = LayerMask.GetMask("Enemy");
            enemyLayer = mask != 0 ? (LayerMask)mask : (LayerMask)(~0);
        }

        EnsureBoxCollider2D();
        selfCollider = GetComponent<Collider2D>();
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

    void Update()
    {
        FindTarget();

        if (isReadyToUse && !isExecuting && Input.GetMouseButtonDown(0) && Camera.main != null)
        {
            if (selfCollider == null) selfCollider = GetComponent<Collider2D>();
            Vector2 worldPos = Camera.main.ScreenToWorldPoint(Input.mousePosition);
            if (selfCollider != null && selfCollider.OverlapPoint(worldPos))
            {
                TriggerUltimate();
            }
        }
    }

    // ==========================================
    // SỰ KIỆN KHI NGƯỜI CHƠI NHẤN VÀO ALCHEMIST
    // ==========================================
    void OnMouseDown()
    {
        TriggerUltimate();
    }

    private void TriggerUltimate()
    {
        // Nếu skill chưa hồi xong (đang cooldown) hoặc đang chạy hiệu ứng thì không làm gì cả
        if (!isReadyToUse || isExecuting) return;

        isReadyToUse = false; // Đánh dấu là skill đang trong trạng thái chờ hồi chiêu
        isExecuting = true;
        StartCoroutine(CooldownRoutine());
        StartCoroutine(TriggerFrogUltimateSequence());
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

    private Vector3 GetEnemyBottomPosition(Enemy enemy)
    {
        if (enemy == null) return Vector3.zero;

        Collider2D col = enemy.GetComponentInChildren<Collider2D>();
        if (col != null && col.enabled)
        {
            return new Vector3(col.bounds.center.x, col.bounds.min.y, transform.position.z);
        }

        Vector3 pos = enemy.transform.position;
        pos.z = transform.position.z;
        return pos;
    }

    private static void ShuffleList<T>(List<T> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = UnityEngine.Random.Range(0, i + 1);
            T temp = list[i];
            list[i] = list[j];
            list[j] = temp;
        }
    }

    private List<Enemy> PickRandomFrogTargets(int maxTargets)
    {
        Enemy[] allEnemies = FindObjectsByType<Enemy>(FindObjectsSortMode.None);
        List<Enemy> nonFrogCandidates = new List<Enemy>();
        List<Enemy> alreadyFrogCandidates = new List<Enemy>();

        foreach (Enemy e in allEnemies)
        {
            if (e == null || !e.gameObject.activeInHierarchy || e.IsDead || e.IsTrainingDummy || e.IsFlying)
                continue;

            if (e.IsFrog)
                alreadyFrogCandidates.Add(e);
            else
                nonFrogCandidates.Add(e);
        }

        ShuffleList(nonFrogCandidates);
        ShuffleList(alreadyFrogCandidates);

        List<Enemy> selected = new List<Enemy>(maxTargets);
        for (int i = 0; i < nonFrogCandidates.Count && selected.Count < maxTargets; i++)
        {
            selected.Add(nonFrogCandidates[i]);
        }
        for (int i = 0; i < alreadyFrogCandidates.Count && selected.Count < maxTargets; i++)
        {
            selected.Add(alreadyFrogCandidates[i]);
        }

        return selected;
    }

    IEnumerator TriggerFrogUltimateSequence()
    {
        List<Enemy> targets = PickRandomFrogTargets(frogTargetCount);
        Transform[] explosions = { firstExplosion, secondExplosion };
        Vector3[] explosionScales = { firstTargetScale, secondTargetScale };

        Vector3 basePos = transform.position;

        for (int i = 0; i < explosions.Length; i++)
        {
            if (i > 0 && delayBetween > 0f)
            {
                yield return new WaitForSeconds(delayBetween);
            }

            Enemy chosenEnemy = i < targets.Count ? targets[i] : null;
            Vector3 effectPos;
            if (chosenEnemy != null && !chosenEnemy.IsDead)
            {
                effectPos = GetEnemyBottomPosition(chosenEnemy);
                effectPos.y += explosionBottomYOffset;
                chosenEnemy.ApplyFrogTransform(frogDuration, frogTemplate);
            }
            else
            {
                effectPos = new Vector3(
                    basePos.x + spawnOffsetX + i * 0.8f,
                    basePos.y + spawnOffsetY - i * 0.2f + explosionBottomYOffset,
                    basePos.z
                );
            }

            if (explosions[i] != null)
            {
                explosions[i].position = effectPos;
                explosions[i].gameObject.SetActive(true);
                StartCoroutine(ScaleAndFadeExplosion(explosions[i], explosionScales[i]));
            }
        }

        // Chờ cho hiệu ứng nổ chạy xong hoàn toàn
        yield return new WaitForSeconds(growDuration + holdDuration);
        isExecuting = false;
    }

    private IEnumerator CooldownRoutine()
    {
        yield return new WaitForSeconds(Player.CombatBonus(PlayerSkill.Cooldown, cooldownTime));
        isReadyToUse = true;
    }

    private void ApplyExplosionOnHit(Vector3 position)
    {
        Collider2D[] hits = Physics2D.OverlapCircleAll(position, explosionHitRadius);
        HashSet<Enemy> affected = new HashSet<Enemy>();

        foreach (Collider2D col in hits)
        {
            Enemy enemy = col.GetComponentInParent<Enemy>();
            if (enemy == null || enemy.IsDead || enemy.IsFlying || !affected.Add(enemy))
                continue;

            ElementSynergyManager.NotifyEnemyHit(enemy, elements);
        }
    }

    IEnumerator ScaleAndFadeExplosion(Transform explosion, Vector3 targetScale)
    {
        if (explosion == null) yield break;

        float elapsed = 0f;

        // 1. Lấy vị trí đặt ban đầu (ngay đáy dưới collider của Enemy) làm điểm xuất phát trồi lên
        Vector3 startPos = explosion.position;
        Vector3 targetPos = startPos + new Vector3(0f, explosionRiseHeight, 0f);

        explosion.position = startPos;
        explosion.localScale = Vector3.zero; // Bắt đầu với kích thước nhỏ nhất

        while (elapsed < growDuration)
        {
            if (explosion == null) yield break;
            elapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(elapsed / growDuration);

            // Vừa dịch chuyển từ dưới trồi lên, vừa phình to kích thước
            explosion.position = Vector3.Lerp(startPos, targetPos, progress);
            explosion.localScale = Vector3.Lerp(Vector3.zero, targetScale, progress);

            yield return null;
        }

        if (explosion == null) yield break;

        // Đảm bảo khi kết thúc khớp chính xác 100% vị trí và scale gốc
        explosion.position = targetPos;
        explosion.localScale = targetScale;

        // Giữ hiển thị trong chốc lát rồi tắt đi
        yield return new WaitForSeconds(holdDuration);
        if (explosion != null) explosion.gameObject.SetActive(false);
    }
}
