using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UngrownCastle.Enemies;

public class Tinker : MonoBehaviour
{
    [Header("Cài đặt vị trí xuất hiện trên cao")]
    public float spawnOffsetX = 4.0f;      // Khoảng cách ngang so với Tinker để bom xuất hiện
    public float spawnOffsetY = 3.5f;      // Độ cao xuất hiện ở trên trời so với Tinker
    public float fallSpeed = 8.0f;         // Tốc độ rơi của bom theo trục Y mỗi giây
    public float groundLevelY = -1.5f;     // Độ cao mặt đất (khi rơi đến đây bom sẽ biến mất)

    [Header("Hồi chiêu")]
    public float cooldownTime = 6.0f;      // Thời gian hồi chiêu (6 giây)

    [Header("Target & Damage")]
    [SerializeField] protected float attackRange = 10f;
    [SerializeField] protected LayerMask enemyLayer;
    [SerializeField] private float bombDamage = 25f;
    [SerializeField] private float bombExplosionRadius = 1.5f;
    [SerializeField] private int maxBombs = 7;
    [SerializeField] private float bombDropInterval = 0.08f;

    [Header("Bay trên không trung")]
    [SerializeField] private float hoverDuration = 0.25f;
    [SerializeField] private bool rotateTowardTarget = false;
    [SerializeField] private float bombSpriteAngleOffset = 90f;

    protected Transform target;
    private float targetTimer;

    private Transform[] bombs;                 // Mảng chứa 7 quả bom
    private Vector3[] initialLocalPositions;   // Lưu vị trí gốc của các quả bom
    private Quaternion[] initialLocalRotations;
    private Vector3[] formationOffsets;        // Độ lệch từng quả bom quanh tâm cụm gốc trong prefab
    private Transform castleTransform;
    private bool isReadyToUse = true;          // Mặc định ban đầu vào game xài được luôn
    private bool isFalling = false;
    private Collider2D selfCollider;

    void Awake()
    {
        Application.targetFrameRate = 60;
        // Tự động tìm tất cả các object con có chứa chữ "skill" trong tên để gom thành 7 quả bom
        List<Transform> bombList = new List<Transform>();

        foreach (Transform child in transform)
        {
            if (child.name.Contains("skill"))
            {
                bombList.Add(child);
            }
        }

        bombs = bombList.ToArray();
        initialLocalPositions = new Vector3[bombs.Length];
        initialLocalRotations = new Quaternion[bombs.Length];
        formationOffsets = new Vector3[bombs.Length];

        Vector3 formationCenter = Vector3.zero;

        // Lưu vị trí/góc gốc và ẩn tất cả bom đi lúc đầu (SetActive(false))
        for (int i = 0; i < bombs.Length; i++)
        {
            initialLocalPositions[i] = bombs[i].localPosition;
            initialLocalRotations[i] = bombs[i].localRotation;
            formationCenter += initialLocalPositions[i];

            SpriteRenderer sr = bombs[i].GetComponent<SpriteRenderer>();
            if (sr != null)
            {
                sr.sortingOrder = Mathf.Max(sr.sortingOrder, 15);
            }
            bombs[i].gameObject.SetActive(false);
        }

        if (bombs.Length > 0)
        {
            formationCenter /= bombs.Length;
            for (int i = 0; i < bombs.Length; i++)
            {
                formationOffsets[i] = initialLocalPositions[i] - formationCenter;
            }
        }

        GameObject castleObj = GameObject.Find("Castle");
        if (castleObj != null)
        {
            castleTransform = castleObj.transform;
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

        if (isReadyToUse && !isFalling && Input.GetMouseButtonDown(0) && Camera.main != null)
        {
            if (selfCollider == null) selfCollider = GetComponent<Collider2D>();
            Vector2 worldPos = Camera.main.ScreenToWorldPoint(Input.mousePosition);
            if (selfCollider != null && selfCollider.OverlapPoint(worldPos))
            {
                TriggerBombSkill();
            }
        }
    }

    // Sự kiện khi người chơi nhấn chuột vào Tinker
    void OnMouseDown()
    {
        // Nếu chưa hồi xong hoặc bom đang rơi thì không nhận click
        if (!isReadyToUse || isFalling) return;

        TriggerBombSkill();
    }

    private void TriggerBombSkill()
    {
        if (!isReadyToUse || isFalling) return;

        isReadyToUse = false; // Khóa skill, bắt đầu đếm hồi chiêu 6s ngay khi kích hoạt
        isFalling = true;
        StartCoroutine(CooldownRoutine());
        StartCoroutine(TriggerBombSkillSequence());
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

    private Vector3 GetEnemyCenterPosition(Enemy enemy)
    {
        if (enemy == null) return Vector3.zero;

        Collider2D col = enemy.GetComponentInChildren<Collider2D>();
        if (col != null && col.enabled)
        {
            return col.bounds.center;
        }
        return enemy.transform.position;
    }

    private List<Enemy> GetNearestAliveEnemies()
    {
        Enemy[] allEnemies = FindObjectsByType<Enemy>(FindObjectsSortMode.None);
        List<Enemy> alive = new List<Enemy>();

        foreach (Enemy e in allEnemies)
        {
            if (e == null || !e.gameObject.activeInHierarchy || e.IsDead || e.IsTrainingDummy)
                continue;
            alive.Add(e);
        }

        alive.Sort((a, b) =>
        {
            float distA = Vector2.Distance(transform.position, GetEnemyCenterPosition(a));
            float distB = Vector2.Distance(transform.position, GetEnemyCenterPosition(b));
            return distA.CompareTo(distB);
        });

        return alive;
    }

    private void DealAreaDamage(Vector2 center, float radius, float dmg, Enemy directHitEnemy = null)
    {
        HashSet<Enemy> affectedEnemies = new HashSet<Enemy>();

        if (directHitEnemy != null && !directHitEnemy.IsDead)
        {
            affectedEnemies.Add(directHitEnemy);
            directHitEnemy.TakeDamage(dmg);
        }

        Collider2D[] hits = Physics2D.OverlapCircleAll(center, radius, enemyLayer);
        foreach (Collider2D hit in hits)
        {
            if (hit == null) continue;
            Enemy enemy = hit.GetComponentInParent<Enemy>();
            if (enemy == null || enemy.IsDead || affectedEnemies.Contains(enemy)) continue;
            affectedEnemies.Add(enemy);
            enemy.TakeDamage(dmg);
        }
    }

    private void OrientBombToward(Transform bomb, Vector3 fromPos, Vector3 toPos)
    {
        if (!rotateTowardTarget) return;

        Vector2 dir = toPos - fromPos;
        if (dir.sqrMagnitude > 0.0001f)
        {
            float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg + bombSpriteAngleOffset;
            bomb.rotation = Quaternion.Euler(0f, 0f, angle);
        }
    }

    IEnumerator TriggerBombSkillSequence()
    {
        if (bombs == null || bombs.Length == 0)
        {
            isFalling = false;
            yield break;
        }

        if (castleTransform == null)
        {
            GameObject castleObj = GameObject.Find("Castle");
            if (castleObj != null) castleTransform = castleObj.transform;
        }

        List<Enemy> nearestEnemies = GetNearestAliveEnemies();
        int bombCount = Mathf.Min(maxBombs, bombs.Length);

        Vector3 anchorPos = castleTransform != null ? castleTransform.position : transform.position;
        Vector3 clusterCenter = new Vector3(anchorPos.x + spawnOffsetX, anchorPos.y + spawnOffsetY, transform.position.z);

        int activeBombsRemaining = 0;

        for (int i = 0; i < bombCount; i++)
        {
            if (bombs[i] == null) continue;

            Vector3 offset = (formationOffsets != null && i < formationOffsets.Length) ? formationOffsets[i] : Vector3.zero;
            Vector3 airSpawnPos = clusterCenter + new Vector3(offset.x, offset.y, 0f);

            Enemy assignedEnemy = nearestEnemies.Count > 0 ? nearestEnemies[i % nearestEnemies.Count] : null;
            Vector3 fallbackPos = new Vector3(
                anchorPos.x + spawnOffsetX + offset.x,
                groundLevelY,
                transform.position.z
            );

            Vector3 initialTargetPos = fallbackPos;
            if (assignedEnemy != null && !assignedEnemy.IsDead && assignedEnemy.gameObject.activeInHierarchy)
            {
                initialTargetPos = GetEnemyCenterPosition(assignedEnemy);
                initialTargetPos.z = transform.position.z;
            }

            bombs[i].position = airSpawnPos;
            bombs[i].localRotation = (initialLocalRotations != null && i < initialLocalRotations.Length)
                ? initialLocalRotations[i]
                : Quaternion.identity;
            OrientBombToward(bombs[i], airSpawnPos, initialTargetPos);
            bombs[i].gameObject.SetActive(true);

            activeBombsRemaining++;
            float launchDelay = hoverDuration + i * bombDropInterval;
            StartCoroutine(DropSingleBombRoutine(
                bombs[i],
                assignedEnemy,
                initialTargetPos,
                launchDelay,
                bombs[i].localRotation,
                () => activeBombsRemaining--
            ));
        }

        while (activeBombsRemaining > 0)
        {
            yield return null;
        }

        isFalling = false;
    }

    private IEnumerator DropSingleBombRoutine(Transform bomb, Enemy assignedEnemy, Vector3 targetPos, float launchDelay, Quaternion restLocalRot, System.Action onComplete)
    {
        float waitElapsed = 0f;
        while (waitElapsed < launchDelay)
        {
            if (assignedEnemy != null && !assignedEnemy.IsDead && assignedEnemy.gameObject.activeInHierarchy)
            {
                targetPos = GetEnemyCenterPosition(assignedEnemy);
                targetPos.z = transform.position.z;
            }
            OrientBombToward(bomb, bomb.position, targetPos);
            waitElapsed += Time.deltaTime;
            yield return null;
        }

        Vector3 currentPos = bomb.position;
        while (Vector2.Distance(currentPos, targetPos) > 0.12f)
        {
            if (assignedEnemy != null && !assignedEnemy.IsDead && assignedEnemy.gameObject.activeInHierarchy)
            {
                targetPos = GetEnemyCenterPosition(assignedEnemy);
                targetPos.z = transform.position.z;
            }

            currentPos = Vector3.MoveTowards(currentPos, targetPos, fallSpeed * Time.deltaTime);
            bomb.position = currentPos;
            OrientBombToward(bomb, currentPos, targetPos);
            yield return null;
        }

        Vector2 impactPos = new Vector2(targetPos.x, targetPos.y);
        DealAreaDamage(impactPos, bombExplosionRadius, Player.CombatBonus(PlayerSkill.HeroDamage, bombDamage), assignedEnemy);
        bomb.localRotation = restLocalRot;
        bomb.gameObject.SetActive(false);

        onComplete?.Invoke();
    }

    private IEnumerator CooldownRoutine()
    {
        yield return new WaitForSeconds(Player.CombatBonus(PlayerSkill.Cooldown, cooldownTime));
        isReadyToUse = true;
    }
}
