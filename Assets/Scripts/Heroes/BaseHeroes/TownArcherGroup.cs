using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class TownArcherGroup : MonoBehaviour
{
    [Header("Staggered Volley")]
    [SerializeField] private int archersPerTurn = 2;
    [SerializeField] private float turnDelay = 0.2f;
    [SerializeField, Range(0.1f, 0.95f)] private float maxVolleyDurationFraction = 0.9f;

    private readonly List<Archer> activeArchers = new List<Archer>();
    private float volleyTimer = 999f;
    private Coroutine volleyCoroutine;

    private void OnDisable()
    {
        if (volleyCoroutine != null)
        {
            StopCoroutine(volleyCoroutine);
            volleyCoroutine = null;
        }
    }

    private void Update()
    {
        if (!gameObject.scene.IsValid() || !gameObject.activeInHierarchy)
            return;

        CollectActiveArchers(activeArchers);
        if (activeArchers.Count == 0)
            return;

        float totalSpeed = 0f;
        int validSpeedCount = 0;
        bool hasTarget = false;

        for (int i = 0; i < activeArchers.Count; i++)
        {
            Archer archer = activeArchers[i];
            float speed = archer.EffectiveAttackSpeed;
            if (speed > 0f)
            {
                totalSpeed += speed;
                validSpeedCount++;
            }

            if (archer.HasValidTarget)
            {
                hasTarget = true;
            }
        }

        if (validSpeedCount == 0)
            return;

        float groupAttackSpeed = totalSpeed / validSpeedCount;
        float volleyCooldown = 1f / groupAttackSpeed;

        if (!hasTarget)
        {
            if (volleyTimer < volleyCooldown)
            {
                volleyTimer = Mathf.Min(volleyTimer + Time.deltaTime, volleyCooldown);
            }
            return;
        }

        volleyTimer += Time.deltaTime;

        if (volleyCoroutine == null && volleyTimer >= volleyCooldown)
        {
            volleyTimer = 0f;
            volleyCoroutine = StartCoroutine(FireVolleyRoutine(volleyCooldown));
        }
    }

    private IEnumerator FireVolleyRoutine(float volleyCooldown)
    {
        List<Archer> orderedArchers = new List<Archer>();
        CollectActiveArchers(orderedArchers);

        if (orderedArchers.Count == 0)
        {
            volleyCoroutine = null;
            yield break;
        }

        // Sắp xếp từ phải sang trái; cùng cột (chênh lệch X nhỏ) ưu tiên từ trên xuống dưới
        orderedArchers.Sort((a, b) =>
        {
            Vector3 posA = a.transform.localPosition;
            Vector3 posB = b.transform.localPosition;
            float dx = posB.x - posA.x;
            if (Mathf.Abs(dx) > 0.05f)
            {
                return dx > 0f ? 1 : -1;
            }

            return posB.y.CompareTo(posA.y);
        });

        int batchSize = Mathf.Max(1, archersPerTurn);
        int turnCount = (orderedArchers.Count + batchSize - 1) / batchSize;
        float effectiveDelay = turnDelay;
        if (turnCount > 1 && volleyCooldown > 0f)
        {
            effectiveDelay = Mathf.Min(turnDelay, (volleyCooldown * maxVolleyDurationFraction) / (turnCount - 1));
        }

        for (int i = 0; i < orderedArchers.Count; i += batchSize)
        {
            bool firedAny = false;
            for (int j = 0; j < batchSize && i + j < orderedArchers.Count; j++)
            {
                Archer archer = orderedArchers[i + j];
                if (archer != null && archer.isActiveAndEnabled && archer.gameObject.activeInHierarchy)
                {
                    archer.FireCoordinatedShot();
                    firedAny = true;
                }
            }

            if (firedAny && i + batchSize < orderedArchers.Count && effectiveDelay > 0.001f)
            {
                yield return new WaitForSeconds(effectiveDelay);
            }
        }

        volleyCoroutine = null;
    }

    private void CollectActiveArchers(List<Archer> results)
    {
        results.Clear();
        Archer[] archers = GetComponentsInChildren<Archer>(false);
        for (int i = 0; i < archers.Length; i++)
        {
            Archer archer = archers[i];
            if (archer != null && archer.isActiveAndEnabled && archer.gameObject.activeInHierarchy)
            {
                results.Add(archer);
            }
        }
    }

    private void OnMouseDown()
    {
        if (Round1Settings.BlocksGameplay)
            return;

        ActivateAllSkills();
    }

    public void ActivateAllSkills()
    {
        if (!gameObject.scene.IsValid() || !gameObject.activeInHierarchy)
            return;

        Archer[] archers = GetComponentsInChildren<Archer>(false);
        int activatedCount = 0;

        foreach (Archer archer in archers)
        {
            if (archer != null &&
                archer.isActiveAndEnabled &&
                archer.gameObject.activeInHierarchy &&
                archer.TryActivateSkill())
            {
                activatedCount++;
            }
        }

        if (activatedCount > 0)
        {
            Debug.Log($"TownArcherGroup: {activatedCount} Town Archers activated skill!");
        }
    }

    public int ApplyAttackSpeedBuff(float speedMultiplier, float duration)
    {
        if (!gameObject.scene.IsValid() || !gameObject.activeInHierarchy)
            return 0;

        Archer[] archers = GetComponentsInChildren<Archer>(false);
        int buffedCount = 0;

        foreach (Archer archer in archers)
        {
            if (archer != null &&
                archer.isActiveAndEnabled &&
                archer.gameObject.activeInHierarchy)
            {
                archer.ApplyExternalAttackSpeedBuff(speedMultiplier, duration);
                buffedCount++;
            }
        }

        return buffedCount;
    }
}
