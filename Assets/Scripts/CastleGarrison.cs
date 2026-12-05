using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public class CastleGarrison : MonoBehaviour
{
    [SerializeField] private Heroes[] heroRoster;
    [SerializeField] private Archer townArcher;
    [SerializeField] private Sprite[] rankHeads;
    [SerializeField] private Transform archerGroup;

    private readonly List<Archer> archers = new List<Archer>();
    private int heroCount;

    private void Start()
    {
        Camera camera = Camera.main;
        if (camera == null) return;
        Vector3 origin = archerGroup.position;
        float left = camera.ViewportToWorldPoint(new Vector3(0, 0, origin.z - camera.transform.position.z)).x;
        origin.x = Mathf.Max(origin.x, left + 0.32f);
        archerGroup.position = origin;
    }

    public void Deploy(int castlePurchases, int archerPurchases)
    {
        int capacity = DefenseProgression.HeroCapacity(castlePurchases);
        while (heroCount < capacity)
        {
            DeployHero(heroCount);
            heroCount++;
        }

        int count = DefenseProgression.ArcherCount(archerPurchases);
        while (archers.Count < count)
        {
            int slot = archers.Count;
            Archer archer = Instantiate(townArcher, archerGroup);
            archer.name = $"Town Archer {slot + 1}";
            archer.transform.localPosition = new Vector3((slot % 5) * 0.54f, -(slot / 5) * 0.58f);
            archer.transform.localScale = Vector3.one;
            archer.gameObject.AddComponent<SortingGroup>().sortingOrder = 20 + slot;
            archers.Add(archer);
        }

        for (int slot = 0; slot < archers.Count; slot++)
        {
            int rank = DefenseProgression.TrainingRank(archerPurchases, slot);
            archers[slot].SetTownTraining(rank, rankHeads[Mathf.Min(rank, rankHeads.Length - 1)]);
        }
    }

    private void DeployHero(int slot)
    {
        Heroes hero = Instantiate(heroRoster[slot], transform);
        hero.name = heroRoster[slot].name;
        hero.gameObject.AddComponent<SortingGroup>().sortingOrder = 10 + slot;

        // The existing prefabs have different root offsets. Fit their visible sprites
        // to a slot, retaining their colliders, weapons and projectile spawn points.
        SpriteRenderer[] parts = hero.GetComponentsInChildren<SpriteRenderer>();
        Bounds bounds = parts[0].bounds;
        foreach (SpriteRenderer part in parts)
            bounds.Encapsulate(part.bounds);

        float scale = Mathf.Min(0.88f / bounds.size.x, 0.84f / bounds.size.y);
        Vector3 offset = (bounds.center - hero.transform.position) * scale;
        hero.transform.localScale *= scale;
        Vector3 center = new Vector3((slot % 3 - 1) * 0.96f, 0.50f + slot / 3 * 0.76f);
        hero.transform.position = transform.position + center - offset;
    }
}
