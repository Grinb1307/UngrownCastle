using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public class CastleGarrison : MonoBehaviour
{
    private const int ArcherColumns = 5;
    private const float ArcherColumnSpacing = 0.50f;
    private const float ArcherRowSpacing = 0.52f;
    private const float ArcherRightOffsetFromCastle = 2.15f;
    private const float ArcherTopOffsetFromCastle = -0.15f;
    private const float ViewportLeftPadding = 0.42f;

    [SerializeField] private Heroes[] heroRoster;
    [SerializeField] private Archer townArcher;
    [SerializeField] private Sprite[] rankHeads;
    [SerializeField] private Transform archerGroup;

    private readonly List<Archer> archers = new List<Archer>();
    private readonly List<Heroes> deployedHeroes = new List<Heroes>();
    private float lastCameraAspect = -1f;

    public int HeroCount => deployedHeroes.Count;
    public int ArcherCount => archers.Count;
    public IReadOnlyList<Archer> Archers => archers;

    private void LateUpdate()
    {
        UpdateArcherGroupPosition(false);
    }

    public void Deploy(int castlePurchases, int archerPurchases, bool highlightChanges = false)
    {
        UpdateArcherGroupPosition(true);

        int capacity = DefenseProgression.HeroCapacity(castlePurchases);
        int rosterLimit = heroRoster != null ? heroRoster.Length : 0;
        int targetHeroes = Mathf.Min(capacity, rosterLimit);
        bool spawnedHero = false;
        while (deployedHeroes.Count < targetHeroes)
        {
            Heroes hero = DeployHero(deployedHeroes.Count);
            if (hero != null)
            {
                deployedHeroes.Add(hero);
                spawnedHero = true;
                if (highlightChanges)
                    StartCoroutine(PulseTransform(hero.transform));
            }
            else
            {
                break;
            }
        }

        if (spawnedHero && HeroElementCounter.Instance != null)
            HeroElementCounter.Instance.RefreshNow();

        int count = DefenseProgression.ArcherCount(archerPurchases);
        int previousArcherCount = archers.Count;
        while (archers.Count < count && townArcher != null && archerGroup != null)
        {
            int slot = archers.Count;
            Archer archer = Instantiate(townArcher, archerGroup);
            archer.name = $"Town Archer {slot + 1}";
            archer.transform.localPosition = new Vector3(
                (slot % ArcherColumns) * ArcherColumnSpacing,
                -(slot / ArcherColumns) * ArcherRowSpacing,
                0f
            );
            archer.transform.localScale = Vector3.one;
            SortingGroup sorting = archer.GetComponent<SortingGroup>();
            if (sorting == null) sorting = archer.gameObject.AddComponent<SortingGroup>();
            sorting.sortingOrder = 20 + slot;
            archers.Add(archer);
            if (highlightChanges)
                StartCoroutine(PulseTransform(archer.transform));
        }

        int lastTrainedSlot = highlightChanges && previousArcherCount == archers.Count
            ? DefenseProgression.LastTrainedArcherSlot(archerPurchases)
            : -1;

        for (int slot = 0; slot < archers.Count; slot++)
        {
            int rank = DefenseProgression.TrainingRank(archerPurchases, slot);
            Sprite head = rankHeads != null && rankHeads.Length > 0
                ? rankHeads[Mathf.Min(rank, rankHeads.Length - 1)]
                : null;
            archers[slot].SetTownTraining(rank, head);

            if (slot == lastTrainedSlot)
                StartCoroutine(PulseTransform(archers[slot].transform));
        }

        SyncArcherCollider();
    }

    private void UpdateArcherGroupPosition(bool force)
    {
        if (archerGroup == null) return;
        Camera cam = Camera.main;
        float aspect = cam != null ? cam.aspect : -1f;
        if (!force && Mathf.Approximately(aspect, lastCameraAspect)) return;
        lastCameraAspect = aspect;

        float gridWidth = (ArcherColumns - 1) * ArcherColumnSpacing;
        float desiredLeftX = transform.position.x - ArcherRightOffsetFromCastle - gridWidth;
        float targetY = transform.position.y + ArcherTopOffsetFromCastle;
        float targetZ = transform.position.z;

        if (cam != null)
        {
            float leftEdge = cam.ViewportToWorldPoint(new Vector3(0f, 0f, targetZ - cam.transform.position.z)).x;
            desiredLeftX = Mathf.Max(desiredLeftX, leftEdge + ViewportLeftPadding);
        }

        archerGroup.position = new Vector3(desiredLeftX, targetY, targetZ);
    }

    private void SyncArcherCollider()
    {
        if (archerGroup == null) return;
        BoxCollider2D box = archerGroup.GetComponent<BoxCollider2D>();
        if (box == null) return;
        float gridWidth = (ArcherColumns - 1) * ArcherColumnSpacing;
        float gridHeight = 3f * ArcherRowSpacing;
        box.offset = new Vector2(gridWidth * 0.5f, -gridHeight * 0.5f);
        box.size = new Vector2(gridWidth + 0.65f, gridHeight + 0.70f);
    }

    private Heroes DeployHero(int slot)
    {
        if (heroRoster == null || slot < 0 || slot >= heroRoster.Length || heroRoster[slot] == null)
            return null;

        Heroes hero = Instantiate(heroRoster[slot], transform);
        hero.name = heroRoster[slot].name;
        SortingGroup sorting = hero.GetComponent<SortingGroup>();
        if (sorting == null) sorting = hero.gameObject.AddComponent<SortingGroup>();
        sorting.sortingOrder = 10 + slot;

        // The existing prefabs have different root offsets. Fit their visible sprites
        // to a slot, retaining their colliders, weapons and projectile spawn points.
        SpriteRenderer[] parts = hero.GetComponentsInChildren<SpriteRenderer>();
        if (parts.Length > 0)
        {
            Bounds bounds = parts[0].bounds;
            for (int i = 1; i < parts.Length; i++)
                bounds.Encapsulate(parts[i].bounds);

            float sizeX = Mathf.Max(0.01f, bounds.size.x);
            float sizeY = Mathf.Max(0.01f, bounds.size.y);
            float scale = Mathf.Min(0.84f / sizeX, 0.80f / sizeY);
            Vector3 offset = (bounds.center - hero.transform.position) * scale;
            hero.transform.localScale *= scale;
            Vector3 center = new Vector3((slot % 3 - 1) * 0.92f, 0.32f + (slot / 3) * 0.68f, 0f);
            hero.transform.position = transform.position + center - offset;
        }

        return hero;
    }

    private static IEnumerator PulseTransform(Transform target)
    {
        if (target == null) yield break;
        Vector3 baseScale = target.localScale;
        Vector3 peakScale = baseScale * 1.22f;
        const float halfDuration = 0.09f;

        float t = 0f;
        while (t < halfDuration && target != null)
        {
            t += Time.unscaledDeltaTime;
            target.localScale = Vector3.Lerp(baseScale, peakScale, t / halfDuration);
            yield return null;
        }

        t = 0f;
        while (t < halfDuration && target != null)
        {
            t += Time.unscaledDeltaTime;
            target.localScale = Vector3.Lerp(peakScale, baseScale, t / halfDuration);
            yield return null;
        }

        if (target != null)
            target.localScale = baseScale;
    }
}
