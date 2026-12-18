
using System.Collections.Generic;
using UnityEngine;

public abstract class SummonHeroes : Heroes
{
    protected override HeroElement DefaultElements => HeroElement.Summon;

    protected SummonHeroes()
    {
        elements = HeroElement.Summon;
    }

    [Header("Summon Settings")]
    [SerializeField] protected GameObject summonPrefab;
    [SerializeField] protected Transform summonPoint;
    [SerializeField] protected float multiSummonSpacing = 0.6f;

    protected GameObject summonedUnit;
    protected readonly List<GameObject> spawnedUnits = new List<GameObject>();
    protected virtual bool MaintainPermanentSummonCount => false;

    internal void DismissUnits()
    {
        foreach (var unit in spawnedUnits)
        {
            if (!unit) continue;
            unit.SetActive(false);
            Destroy(unit);
        }
        spawnedUnits.Clear();
    }

    protected virtual void OnDisable()
    {
        DismissUnits();
    }

    protected virtual void OnDestroy()
    {
        DismissUnits();
    }

    protected int GetSummonCount(int baseCount)
    {
        int safeBase = Mathf.Max(1, baseCount);
        int multiplier = ElementSynergyManager.Instance != null
            ? ElementSynergyManager.Instance.GetSummonCountMultiplier()
            : 1;
        return safeBase * Mathf.Max(1, multiplier) + (Player.HasEffect("summon-horn") ? 1 : 0);
    }

    protected float GetSummonDuration(float baseDuration)
    {
        if (baseDuration <= 0f)
            return baseDuration;

        float multiplier = ElementSynergyManager.Instance != null
            ? ElementSynergyManager.Instance.GetSummonDurationMultiplier()
            : 1f;
        return baseDuration * multiplier;
    }

    protected virtual void Start()
    {
        // Summon Heroes không có đánh thường
        attackSpeed = 0f;

        // Triệu hồi ngay khi bắt đầu
        Summon();
    }

    protected virtual void Summon()
    {
        if (summonPrefab == null)
        {
            Debug.LogWarning($"{gameObject.name}: Missing Summon Prefab!");
            return;
        }

        Vector3 basePosition = summonPoint != null
            ? summonPoint.position
            : transform.position;

        int count = GetSummonCount(1);
        spawnedUnits.Clear();

        for (int i = 0; i < count; i++)
        {
            float yOffset = count > 1 ? (i - (count - 1) * 0.5f) * multiSummonSpacing : 0f;
            Vector3 spawnPosition = new Vector3(basePosition.x, basePosition.y + yOffset, basePosition.z);

            summonedUnit = Instantiate(
                summonPrefab,
                spawnPosition,
                Quaternion.identity
            );

            SummonedUnitAI unitAI = summonedUnit.GetComponent<SummonedUnitAI>();
            if (unitAI != null)
            {
                unitAI.Summoner = this;
                unitAI.SetOwnerCombatInfo(Elements, critChance, critMultiplier);
            }

            spawnedUnits.Add(summonedUnit);
        }
    }

    protected override void Update()
    {
        base.Update();

        if (MaintainPermanentSummonCount && summonPrefab != null)
        {
            EnsurePermanentSummonCount();
        }
    }

    private void EnsurePermanentSummonCount()
    {
        spawnedUnits.RemoveAll(u => u == null);
        int desiredCount = GetSummonCount(1);

        while (spawnedUnits.Count > desiredCount)
        {
            int last = spawnedUnits.Count - 1;
            Destroy(spawnedUnits[last]);
            spawnedUnits.RemoveAt(last);
            summonedUnit = spawnedUnits[last - 1];
        }

        if (spawnedUnits.Count >= desiredCount)
            return;

        Vector3 basePosition = summonPoint != null
            ? summonPoint.position
            : transform.position;

        while (spawnedUnits.Count < desiredCount)
        {
            int index = spawnedUnits.Count;
            float yOffset = (index - (desiredCount - 1) * 0.5f) * multiSummonSpacing;
            Vector3 spawnPosition = new Vector3(basePosition.x, basePosition.y + yOffset, basePosition.z);

            GameObject extraUnit = Instantiate(
                summonPrefab,
                spawnPosition,
                Quaternion.identity
            );

            SummonedUnitAI unitAI = extraUnit.GetComponent<SummonedUnitAI>();
            if (unitAI != null)
            {
                unitAI.Summoner = this;
                unitAI.SetOwnerCombatInfo(Elements, critChance, critMultiplier);
            }

            summonedUnit = extraUnit;
            spawnedUnits.Add(extraUnit);
        }
    }

    // Mặc định Summon Heroes không đánh thường (lớp con như Slinger có thể override)
    protected override void PerformAttack()
    {
    }
}
