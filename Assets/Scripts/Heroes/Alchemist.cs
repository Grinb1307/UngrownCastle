using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UngrownCastle.Enemies;

public class Alchemist : Heroes
{
    protected override HeroElement DefaultElements => HeroElement.Poison;
    public override string SkillDetails => GameLanguage.Vietnamese
        ? GameLanguage.Format($"<b>Giả kim hóa ếch</b>\nBiến tối đa {FrogTargetCount} kẻ địch mặt đất thành ếch trong {FrogDuration:0.#} giây và gây {ExplosionDamage:0.#} sát thương độc.")
        : GameLanguage.Format($"<b>Frog Alchemy</b>\nTransforms up to {FrogTargetCount} ground enemies into frogs for {FrogDuration:0.#} s and deals {ExplosionDamage:0.#} poison damage.");
    public override float BaseAttack => ExplosionDamage;
    public override float BaseSpeed => 0f;
    public override float RechargeSeconds => CooldownTime > 0f ? CooldownTime : base.RechargeSeconds;

    private float ExplosionDamage => skillData != null ? skillData.skillDamage : 20f;
    private float ExplosionHitRadius => skillData != null ? skillData.skillRadius : 4.0f;
    private float CooldownTime => skillData != null ? skillData.cooldownTime : 6f;
    private int FrogTargetCount => skillData != null ? skillData.maxTargets : 2;
    private float FrogDuration => skillData != null && skillData.effectDuration > 0f ? skillData.effectDuration : 15f;

    public Alchemist()
    {
        elements = HeroElement.Poison;
        damage = 20f;
        attackSpeed = 0f;
        critChance = 0.25f;
        critMultiplier = 2.0f;
        attackRange = 10f;
    }

    [Header("Tham chiếu các Object con")]
    public Transform firstExplosion;   // Kéo object 'FirstExplosion' vào đây
    public Transform secondExplosion;  // Kéo object 'SecondExplosion' vào đây
    public Transform frogTemplate;     // Kéo object 'frog' vào đây

    [Header("Cài đặt vị trí xuất hiện")]
    public float spawnOffsetX = 2.0f;  // Khoảng cách theo chiều ngang so với Alchemist
    public float spawnOffsetY = -0.5f; // Thấp hơn một chút so với Alchemist

    [Header("Cài đặt hiệu ứng")]
    public float growDuration = 0.3f;    // Thời gian phình to từ nhỏ lên kích thước chuẩn
    public float holdDuration = 0.5f;    // Thời gian giữ vụ nổ hiển thị
    public float delayBetween = 0.15f;   // Độ trễ giữa 2 vụ nổ
    [SerializeField] private float explosionBottomYOffset = 0f; // Độ lệch Y so với đáy dưới collider Enemy
    [SerializeField] private float explosionRiseHeight = 0.35f; // Quãng đường trồi lên từ đáy dưới collider

    private Vector3 firstTargetScale;
    private Vector3 secondTargetScale;
    private bool isExecuting = false;

    protected override void Awake()
    {
        Application.targetFrameRate = 60;
        elements = HeroElement.Poison;
        base.Awake();
        damage = ExplosionDamage;
        attackSpeed = 0f;
        if (CooldownTime > 0f) manaRegen = maxMana / CooldownTime;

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
    }

    protected override void PerformAttack()
    {
        // Alchemist chuyên dùng bình độc / hóa cóc bằng kỹ năng
    }

    protected override bool CanUseSkill()
    {
        return !isExecuting;
    }

    public override void UseSkill()
    {
        if (isExecuting) return;
        isExecuting = true;
        StartCoroutine(TriggerFrogUltimateSequence());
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
        List<Enemy> targets = PickRandomFrogTargets(FrogTargetCount);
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
            }
            else
            {
                effectPos = new Vector3(
                    basePos.x + spawnOffsetX + i * 0.8f,
                    basePos.y + spawnOffsetY - i * 0.2f + explosionBottomYOffset,
                    basePos.z
                );
            }

            Enemy targetForExplosion = chosenEnemy;
            Vector3 impactPos = effectPos;
            System.Action applyImpact = () =>
            {
                if (targetForExplosion != null && !targetForExplosion.IsDead)
                {
                    targetForExplosion.ApplyFrogTransform(FrogDuration, frogTemplate);
                }
                ApplyExplosionOnHit(impactPos);
            };

            if (explosions[i] != null)
            {
                explosions[i].position = effectPos;
                explosions[i].gameObject.SetActive(true);
                StartCoroutine(ScaleAndFadeExplosion(explosions[i], explosionScales[i], applyImpact));
            }
            else
            {
                applyImpact();
            }
        }

        yield return new WaitForSeconds(growDuration + holdDuration);
        isExecuting = false;
    }

    private void ApplyExplosionOnHit(Vector3 position)
    {
        Collider2D[] hits = Physics2D.OverlapCircleAll(position, ExplosionHitRadius, enemyLayer);
        HashSet<Enemy> affected = new HashSet<Enemy>();

        foreach (Collider2D col in hits)
        {
            Enemy enemy = col.GetComponentInParent<Enemy>();
            if (enemy == null || enemy.IsDead || enemy.IsFlying || !affected.Add(enemy))
                continue;

            float dmg = CalculateDamageFromBase(ExplosionDamage, true);
            enemy.TakeDamage(dmg);
            ElementSynergyManager.NotifyEnemyHit(enemy, Elements);
        }
    }

    IEnumerator ScaleAndFadeExplosion(Transform explosion, Vector3 targetScale, System.Action onImpact = null)
    {
        if (explosion == null) yield break;

        float elapsed = 0f;
        bool impactTriggered = false;
        Vector3 startPos = explosion.position;
        Vector3 targetPos = startPos + new Vector3(0f, explosionRiseHeight, 0f);

        explosion.position = startPos;
        explosion.localScale = Vector3.zero;

        while (elapsed < growDuration)
        {
            if (explosion == null) yield break;
            elapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(elapsed / growDuration);

            explosion.position = Vector3.Lerp(startPos, targetPos, progress);
            explosion.localScale = Vector3.Lerp(Vector3.zero, targetScale, progress);

            if (!impactTriggered && progress >= 0.7f)
            {
                impactTriggered = true;
                onImpact?.Invoke();
            }

            yield return null;
        }

        if (explosion == null) yield break;

        explosion.position = targetPos;
        explosion.localScale = targetScale;

        if (!impactTriggered)
        {
            impactTriggered = true;
            onImpact?.Invoke();
        }

        yield return new WaitForSeconds(holdDuration);
        if (explosion != null) explosion.gameObject.SetActive(false);
    }
}
