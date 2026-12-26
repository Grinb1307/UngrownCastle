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
    public Player Owner { get; set; }
    public IReadOnlyList<Heroes> Roster => heroRoster;
    public Vector3 SlotCenter(int slot) => transform.position +
        new Vector3((slot % 3 - 1) * 0.92f, 0.32f + (slot / 3) * 0.92f, 0f);

    private readonly Heroes[] occupants = new Heroes[DefenseProgression.MaxHeroes];
    private float lastCameraAspect = -1f;

    public int HeroCount => deployedHeroes.Count;
    internal void RestoreHeroMana()
    {
        foreach (var hero in deployedHeroes)
            if (hero) hero.RestoreMana(5f);
    }
    internal void RestoreAllHeroManaFull()
    {
        foreach (var hero in deployedHeroes)
            if (hero) hero.RestoreFullMana();
    }
    internal void ScheduleWaveStartAutoSkills(float baseDelay = 1.5f, float staggerStep = 0.35f)
    {
        int casterIndex = 0;
        for (int slot = 0; slot < occupants.Length; slot++)
        {
            Heroes hero = occupants[slot];
            if (hero == null || !hero.HasActiveSkill) continue;
            hero.SetAutoSkillDelay(baseDelay + casterIndex * staggerStep);
            if (hero.AutoSkill) casterIndex++;
        }
    }
    public int ArcherCount => archers.Count;
    public IReadOnlyList<Archer> Archers => archers;
    public IReadOnlyList<Heroes> DeployedHeroes => deployedHeroes;
    public Heroes GetOccupant(int slot) => slot >= 0 && slot < occupants.Length ? occupants[slot] : null;

    private void LateUpdate()
    {
        UpdateArcherGroupPosition(false);
    }

    public void Deploy(int castlePurchases, int archerPurchases, bool highlightChanges = false)
    {
        UpdateArcherGroupPosition(true);

        int capacity = DefenseProgression.HeroCapacity(castlePurchases);
        // Move the live units with their saved slots, preserving summons and cooldowns.
        bool rosterChanged = false;
        for (int i = deployedHeroes.Count - 1; i >= 0; i--)
        {
            var hero = deployedHeroes[i];
            var placement = Owner.OwnedHero(hero.name);
            if (placement == null || placement.slot < 0 || placement.slot >= capacity)
            {
                deployedHeroes.RemoveAt(i);
                if (hero is SummonHeroes summoner) summoner.DismissUnits();
                hero.gameObject.SetActive(false);
                Destroy(hero.gameObject);
                rosterChanged = true;
                continue;
            }
            int oldSlot = System.Array.IndexOf(occupants, hero);
            if (oldSlot >= 0 && placement.slot != oldSlot)
            {
                hero.transform.position += SlotCenter(placement.slot) - SlotCenter(oldSlot);
                hero.GetComponent<SortingGroup>().sortingOrder = 10 + placement.slot;
            }
        }
        System.Array.Clear(occupants, 0, occupants.Length);
        foreach (var hero in deployedHeroes)
        {
            var placement = Owner.OwnedHero(hero.name);
            if (placement != null && placement.slot >= 0 && placement.slot < occupants.Length)
                occupants[placement.slot] = hero;
        }
        for (int slot = 0; Owner != null && slot < capacity; slot++)
        {
            HeroPlacement placement = Owner.AtSlot(slot);
            if (placement == null) continue;
            if (occupants[slot] == null)
            {
                Heroes prefab = System.Array.Find(heroRoster, h => h != null && h.name == placement.id);
                if (prefab == null) continue;
                occupants[slot] = DeployHero(slot, prefab);
                deployedHeroes.Add(occupants[slot]);
                rosterChanged = true;
                if (highlightChanges) StartCoroutine(PulseTransform(occupants[slot].transform));
            }
            occupants[slot].DamageMultiplier = placement.DamageMultiplier;
            occupants[slot].AutoSkill = placement.autoSkill;
            occupants[slot].SpeedMultiplier = placement.SpeedMultiplier;
        }

        if (rosterChanged && HeroElementCounter.Instance != null)
            HeroElementCounter.Instance.RefreshNow();

        int count = DefenseProgression.ArcherCount(archerPurchases);
        while (archers.Count < count && townArcher != null && archerGroup != null)
        {
            int slot = archers.Count;
            Archer archer = Instantiate(townArcher, archerGroup);
            archer.name = $"Town Archer {slot + 1}";
            archer.transform.localScale = Vector3.one;
            SortingGroup sorting = archer.GetComponent<SortingGroup>();
            if (sorting == null) sorting = archer.gameObject.AddComponent<SortingGroup>();
            sorting.sortingOrder = 20 + slot;
            archers.Add(archer);
            if (highlightChanges)
                StartCoroutine(PulseTransform(archer.transform));
        }

        for (int slot = 0; slot < archers.Count; slot++)
        {
            int rows = (count + ArcherColumns - 1) / ArcherColumns;
            int columns = (count + rows - 1) / rows;
            int row = slot / columns;
            int rowSize = Mathf.Min(columns, count - row * columns);
            archers[slot].transform.localPosition = new Vector3(
                (slot % columns + (ArcherColumns - rowSize) * 0.5f) * ArcherColumnSpacing,
                -row * ArcherRowSpacing, 0f);
            int rank = DefenseProgression.TrainingRank(archerPurchases, slot);
            Sprite head = rankHeads != null && rankHeads.Length > 0
                ? rankHeads[Mathf.Min(rank, rankHeads.Length - 1)]
                : null;
            bool promoted = rank > archers[slot].TrainingRank;
            archers[slot].SetTownTraining(rank, head);

            if (highlightChanges && promoted)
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

    private Heroes DeployHero(int slot, Heroes prefab)
    {
        Heroes hero = Instantiate(prefab, transform);
        hero.name = prefab.name;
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
            hero.transform.position = SlotCenter(slot) - offset;
        }

        FitSlotCollider(hero, slot);
        return hero;
    }

    private void FitSlotCollider(Heroes hero, int slot)
    {
        if (hero == null) return;
        BoxCollider2D box = hero.GetComponent<BoxCollider2D>();
        if (box == null && hero.GetComponent<Collider2D>() == null)
        {
            box = hero.gameObject.AddComponent<BoxCollider2D>();
        }
        if (box == null) return;

        box.enabled = true;
        Vector3 localCenter = hero.transform.InverseTransformPoint(SlotCenter(slot));
        Vector3 lossy = hero.transform.lossyScale;
        float scaleX = Mathf.Max(0.001f, Mathf.Abs(lossy.x));
        float scaleY = Mathf.Max(0.001f, Mathf.Abs(lossy.y));
        box.offset = new Vector2(localCenter.x, localCenter.y);
        box.size = new Vector2(0.84f / scaleX, 0.84f / scaleY);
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
