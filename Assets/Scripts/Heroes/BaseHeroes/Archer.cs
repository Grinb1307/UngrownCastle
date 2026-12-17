using UnityEngine;
using System.Collections;

public class Archer : BaseHeroes
{
    public override string SkillDetails => GameLanguage.Vietnamese
            ? GameLanguage.Format($"<b>Bắn nhanh</b>\nTốc đánh ×{attackSpeedMultiplier:0.#} và sát thương ×{attackDamageMultiplier:0.#} trong {skillDuration:0.#} giây.")
            : GameLanguage.Format($"<b>Rapid Fire</b>\n{attackSpeedMultiplier:0.#}× attack speed and {attackDamageMultiplier:0.#}× damage for {skillDuration:0.#} s.");

    [Header("Rapid Fire Skill")]
    [SerializeField] private float attackSpeedMultiplier = 2f;
    [SerializeField] private float attackDamageMultiplier = 5f;
    [SerializeField] private float skillDuration = 5f;

    [SerializeField] private SpriteRenderer townHead;
    private int trainingRank = -1;
    protected override bool IsTownArcher => trainingRank >= 0;

    public int TrainingRank => Mathf.Max(0, trainingRank);
    public float CurrentDamage => BaseAttack;
    public float CurrentAttackSpeed => BaseSpeed;

    public void SetTownTraining(int rank, Sprite head)
    {
        if (trainingRank == rank) return;
        trainingRank = rank;
        if (townHead != null && head != null)
            townHead.sprite = head;
        RecalculateStats();
    }

    private float baseAttackSpeed;
    private float baseDamage;
    private bool isOwnSkillActive;
    private float externalAttackSpeedMultiplier = 1f;

    private Coroutine skillCoroutine;
    private Coroutine externalBuffCoroutine;
    private TownArcherGroup townArcherGroup;

    protected override bool ShouldAutoAttack => townArcherGroup == null;

    protected override void Awake()
    {
        base.Awake();
        baseAttackSpeed = attackSpeed;
        baseDamage = damage;
        townArcherGroup = GetComponentInParent<TownArcherGroup>();
    }

    private void OnTransformParentChanged()
    {
        townArcherGroup = GetComponentInParent<TownArcherGroup>();
    }

    public void FireCoordinatedShot()
    {
        if (!isActiveAndEnabled || !gameObject.activeInHierarchy)
            return;

        FindTarget();
        if (target == null)
            return;

        UpdateAim();
        PerformAttack();
    }

    protected override bool CanUseSkill()
    {
        return skillCoroutine == null;
    }

    public override void UseSkill()
    {
        if (!isActiveAndEnabled || !gameObject.activeInHierarchy)
            return;

        // Không cho kích hoạt chồng skill của chính mình
        if (skillCoroutine != null)
            return;

        skillCoroutine = StartCoroutine(RapidFire());
    }

    private IEnumerator RapidFire()
    {
        Debug.Log($"{gameObject.name} activated Rapid Fire!");

        isOwnSkillActive = true;
        RecalculateStats();

        yield return new WaitForSeconds(skillDuration);

        isOwnSkillActive = false;
        skillCoroutine = null;
        RecalculateStats();
    }

    // Nhận buff tốc đánh từ Hunter (không cộng dồn với skill của Town Archer)
    public void ApplyExternalAttackSpeedBuff(float speedMultiplier, float duration)
    {
        if (!isActiveAndEnabled || !gameObject.activeInHierarchy)
            return;

        if (speedMultiplier <= 1f || duration <= 0f)
            return;

        if (externalBuffCoroutine != null)
        {
            StopCoroutine(externalBuffCoroutine);
        }

        externalBuffCoroutine = StartCoroutine(ExternalAttackSpeedBuffRoutine(speedMultiplier, duration));
    }

    private IEnumerator ExternalAttackSpeedBuffRoutine(float speedMultiplier, float duration)
    {
        externalAttackSpeedMultiplier = speedMultiplier;
        RecalculateStats();

        yield return new WaitForSeconds(duration);

        externalAttackSpeedMultiplier = 1f;
        externalBuffCoroutine = null;
        RecalculateStats();
    }

    private void RecalculateStats()
    {
        float ownSpeedMult = isOwnSkillActive ? attackSpeedMultiplier : 1f;
        // Dùng được cùng lúc nhưng không cộng dồn tốc đánh -> lấy hệ số cao nhất
        float finalSpeedMult = Mathf.Max(ownSpeedMult, externalAttackSpeedMultiplier);

        int rank = Mathf.Max(0, trainingRank);
        attackSpeed = (baseAttackSpeed + DefenseProgression.ArcherAttackSpeedBonus(rank)) * finalSpeedMult;
        damage = (baseDamage + DefenseProgression.ArcherDamageBonus(rank)) * (isOwnSkillActive ? attackDamageMultiplier : 1f);
    }
}
