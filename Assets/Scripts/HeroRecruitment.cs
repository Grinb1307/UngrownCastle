using System;
using UnityEngine;

[Serializable]
public class HeroPlacement
{
    public string id;
    public int slot;
    public string weapon;
    public string charm;

    public float DamageMultiplier => weapon == "ember_blade" ? 1.2f : weapon == "iron_blade" ? 1.1f : 1f;
    public float SpeedMultiplier => charm == "storm_ring" ? 1.15f : charm == "wind_ring" ? 1.08f : 1f;
}

public static class HeroMarket
{
    public static int Price(string id) => id switch
    {
        "Hunter" => 60, "IceMage" => 85, "FireMage" => 100, "Elf" => 120,
        "Goblin" => 140, "Slinger" => 160, "Druid" => 180, "Elizabeth" => 200,
        "Poseidon" => 240, "Ice Socceress" => 260, "Bazooka Man" => 300, _ => -1
    };

    public static string Technique(string id) => id switch
    {
        "Hunter" => "Rally the Town Archers to fire faster.",
        "Archer" => "Rapid Fire increases attack speed and arrow damage.",
        "Elf" => "Rapid Fire increases bow attack speed.",
        "FireMage" => "Call down a meteor on enemies.",
        "IceMage" => "Freeze enemies inside an ice spike field.",
        "Goblin" => "Throw explosive TNT at the target.",
        "Slinger" => "Summon allies to support the defense.",
        "Druid" => "Summon an Ent to fight in front of the castle.",
        "Elizabeth" => "Increase critical hit damage.",
        "Poseidon" => "Strike nearby enemies with Water Slash.",
        "Ice Socceress" => "Call down a shower of ice.",
        "Bazooka Man" => "Fire a barrage of explosive shells.",
        _ => ""
    };

    public static readonly string[] Treasures = { "iron_blade", "ember_blade", "wind_ring", "storm_ring" };
    public static string ItemName(string id) => id switch
    {
        "iron_blade" => "Iron Blade  +10% damage", "ember_blade" => "Ember Blade  +20% damage",
        "wind_ring" => "Wind Ring  +8% speed", "storm_ring" => "Storm Ring  +15% speed", _ => "Empty"
    };
}

public partial class Player
{
    public int ClearedWaves => data.clearedWaves;
    public HeroPlacement AtSlot(int slot) => data.heroes.Find(h => h.slot == slot);
    public HeroPlacement OwnedHero(string id) => data.heroes.Find(h => h.id == id);

    public bool Recruit(string id, int slot)
    {
        int cost = HeroMarket.Price(id);
        if (!IsReady || slot < 0 || slot >= DefenseProgression.HeroCapacity(CastlePurchases) ||
            cost < 0 || Coin < cost || AtSlot(slot) != null || OwnedHero(id) != null) return false;
        data.coin -= cost;
        data.heroes.Add(new HeroPlacement { id = id, slot = slot });
        CommitEconomyChange();
        return true;
    }

    public int Available(string id)
    {
        int count = GetItemCount(id);
        foreach (var hero in data.heroes)
            if (hero.weapon == id || hero.charm == id) count--;
        return count;
    }

    public bool Equip(string hero, bool weapon, string id)
    {
        HeroPlacement placement = OwnedHero(hero);
        if (!IsReady || placement == null) return false;
        int index = Array.IndexOf(HeroMarket.Treasures, id);
        if (id != null && (index < 0 || (index < 2) != weapon || Available(id) <= 0)) return false;
        if (weapon) placement.weapon = id;
        else placement.charm = id;
        CommitEconomyChange();
        return true;
    }

    public string CompleteWave(int number, bool boss)
    {
        if (!IsReady) return null;
        data.clearedWaves = Math.Max(number, data.clearedWaves);
        string loot = null;
        if (boss)
        {
            int roll = UnityEngine.Random.Range(0, 100);
            loot = HeroMarket.Treasures[roll < 40 ? 0 : roll < 50 ? 1 : roll < 90 ? 2 : 3];
            InventoryEntry entry = data.inventory.Find(e => e.itemId == loot);
            if (entry == null) data.inventory.Add(new InventoryEntry { itemId = loot, quantity = 1 });
            else if (entry.quantity < int.MaxValue) entry.quantity++;
        }
        CommitEconomyChange();
        return loot;
    }
}
