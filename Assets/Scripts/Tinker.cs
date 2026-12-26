using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UngrownCastle.Enemies;

public class Tinker : Heroes
{
    protected override HeroElement DefaultElements => HeroElement.Fire;
    public override string SkillDetails => GameLanguage.Vietnamese
        ? GameLanguage.Format($"<b>Oanh tạc không kích</b>\nThả {maxBombs} quả bom, mỗi quả gây {bombDamage:0.#} sát thương vùng (có chí mạng).")
        : GameLanguage.Format($"<b>Airship Bombardment</b>\nDrops {maxBombs} bombs dealing {bombDamage:0.#} crit-capable area damage each.");
    public override float BaseAttack => bombDamage;
    public override float BaseSpeed => 0f;
    public override float RechargeSeconds => cooldownTime > 0f ? cooldownTime : base.RechargeSeconds;

    public Tinker()
    {
        elements = HeroElement.Fire;
        damage = 25f;
        attackSpeed = 0f;
        critChance = 0.25f;
        critMultiplier = 2.0f;
        attackRange = 10f;
    }

    [Header("Cài đặt vị trí xuất hiện trên cao")]
    public float spawnOffsetX = 4.0f;
    public float spawnOffsetY = 3.5f;
    public float fallSpeed = 8.0f;
    public float groundLevelY = -1.5f;

    [Header("Hồi chiêu")]
    public float cooldownTime = 8.0f;

    [Header("Damage & Bombs")]
    [SerializeField] private float bombDamage = 18f;
    [SerializeField] private float bombExplosionRadius = 1.5f;
    [SerializeField] private int maxBombs = 6;
    [SerializeField] private float bombDropInterval = 0.08f;

    [Header("Bay trên không trung")]
    [SerializeField] private float hoverDuration = 0.25f;
    [SerializeField] private bool rotateTowardTarget = false;
    [SerializeField] private float bombSpriteAngleOffset = 90f;

    private Transform[] bombs;
    private Vector3[] initialLocalPositions;
    private Quaternion[] initialLocalRotations;
    private Vector3[] formationOffsets;
    private Transform castleTransform;
    private bool isFalling = false;

    protected override void Awake()
    {
        Application.targetFrameRate = 60;
        elements = HeroElement.Fire;
        damage = bombDamage;
        attackSpeed = 0f;
        if (cooldownTime > 0f) manaRegen = maxMana / cooldownTime;
        base.Awake();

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
    }

    protected override void PerformAttack()
    {
        // Tinker chỉ sử dụng kỹ năng thả bom
    }

    protected override bool CanUseSkill()
    {
        return !isFalling && bombs != null && bombs.Length > 0;
    }

    public override void UseSkill()
    {
        if (isFalling) return;
        isFalling = true;
        StartCoroutine(TriggerBombSkillSequence());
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

    private void DealAreaDamage(Vector2 center, float radius, float baseDmg, Enemy directHitEnemy = null)
    {
        HashSet<Enemy> affectedEnemies = new HashSet<Enemy>();

        if (directHitEnemy != null && !directHitEnemy.IsDead)
        {
            affectedEnemies.Add(directHitEnemy);
            directHitEnemy.TakeDamage(CalculateDamageFromBase(baseDmg, true));
            ElementSynergyManager.NotifyEnemyHit(directHitEnemy, Elements);
        }

        Collider2D[] hits = Physics2D.OverlapCircleAll(center, radius, enemyLayer);
        foreach (Collider2D hit in hits)
        {
            if (hit == null) continue;
            Enemy enemy = hit.GetComponentInParent<Enemy>();
            if (enemy == null || enemy.IsDead || affectedEnemies.Contains(enemy)) continue;
            affectedEnemies.Add(enemy);
            enemy.TakeDamage(CalculateDamageFromBase(baseDmg, true));
            ElementSynergyManager.NotifyEnemyHit(enemy, Elements);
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
        DealAreaDamage(impactPos, bombExplosionRadius, bombDamage, assignedEnemy);
        bomb.localRotation = restLocalRot;
        bomb.gameObject.SetActive(false);

        onComplete?.Invoke();
    }
}
