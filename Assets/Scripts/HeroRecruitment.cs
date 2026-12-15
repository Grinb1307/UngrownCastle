using System;
using UnityEngine;

[Serializable]
public class HeroPlacement
{
    public string id;
    public int slot;
    public int upgrades;
    public bool autoSkill;
    public int Level => upgrades + 1;
    public long UpgradePrice => 100L * Level;
    public string weapon;
    public string charm;

    public float DamageMultiplier => (1f + .12f * upgrades) * (weapon == "ember_blade" ? 1.2f : weapon == "iron_blade" ? 1.1f : 1f);
    public float SpeedMultiplier => charm == "storm_ring" ? 1.15f : charm == "wind_ring" ? 1.08f : 1f;
}

public static class HeroMarket
{
    public static int Price(string id) => id switch
    {
        "Hunter" => 100, "IceMage" => 135, "FireMage" => 165, "Elf" => 195,
        "Goblin" => 225, "Slinger" => 260, "Druid" => 290, "Elizabeth" => 320,
        "Poseidon" => 385, "Ice Socceress" => 415, "Bazooka Man" => 480,
        "Ignis" => 240, "Angel 1" => 350, "Golem Master" => 340, "Lisa" => 310, "Tiny Giant" => 360,
        "Alchemist" => 300, "Assasin" => 330, "LightningMage" => 390, "Succubus" => 370,
        "Zeus" => 460, "Rogue" => 210, "Tinker" => 430,
        "Defender" => 180, "Military Band(F)" => 220, "Military Band(M)" => 220,
        "Smith" => 280, "WhiteMage" => 350,
        _ => -1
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
        "Ignis" => "Fire a volley of flaming bomb arrows.",
        "Angel 1" => "Summon a squad of Angel Clones to strike enemies.",
        "Golem Master" => "Summon a permanent Golem guardian in front of the castle.",
        "Lisa" => "Summon Skeletons to fight enemies.",
        "Tiny Giant" => "Summon a Giant to smash enemies.",
        "Alchemist" => "Transform enemies into frogs and trigger poison explosions.",
        "Assasin" => "Throw knives and unleash an area lightning slash.",
        "LightningMage" => "Call down a thunderstorm over a selected area.",
        "Succubus" => "Charm enemies and deal poison crit damage.",
        "Zeus" => "Strike multiple enemies with chain lightning.",
        "Rogue" => "Throw knives and unleash an area Blade Flurry.",
        "Tinker" => "Drop a barrage of bombs from above.",
        "Defender" => "Repair castle HP and slam nearby enemies.",
        "Military Band(F)" => "Boost attack speed for all heroes on the castle.",
        "Military Band(M)" => "Boost damage for all heroes and grant bonus gold.",
        "Smith" => "Repair castle HP and blast nearby enemies with fire.",
        "WhiteMage" => "Restore mana for all other heroes on the castle.",
        _ => ""
    };

    public static readonly string[] Treasures = { "iron_blade", "ember_blade", "wind_ring", "storm_ring" };
    public static string ItemName(string id) => id switch
    {
        "iron_blade" => "Iron Blade (Common)  +10% damage", "ember_blade" => "Ember Blade (Rare)  +20% damage",
        "wind_ring" => "Wind Ring (Common)  +8% speed", "storm_ring" => "Storm Ring (Rare)  +15% speed", _ => "Empty"
    };
}

public readonly struct WaveResult
{
    public readonly int Wave, Gold, Experience, PreviousLevel, Level;
    public readonly string Loot;

    public WaveResult(int wave, int gold, int experience, int previousLevel, int level, string loot)
    {
        Wave = wave;
        Gold = gold;
        Experience = experience;
        PreviousLevel = previousLevel;
        Level = level;
        Loot = loot;
    }
}

public partial class Player
{
    public int ClearedWaves => data.clearedWaves;
    public int WonWaves => Math.Max(data.wonWaves, data.clearedWaves);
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

    public bool LevelHero(string id)
    {
        var hero = OwnedHero(id);
        if (!IsReady || hero == null || Coin < hero.UpgradePrice) return false;
        data.coin -= (int)hero.UpgradePrice;
        hero.upgrades++;
        CommitEconomyChange();
        return true;
    }

    public void ToggleAutoSkill(string id)
    {
        var hero = OwnedHero(id);
        if (!IsReady || hero == null) return;
        hero.autoSkill = !hero.autoSkill;
        CommitEconomyChange();
    }

    public void MoveHero(string id, int destination)
    {
        var hero = OwnedHero(id);
        if (!IsReady || hero == null || destination < 0 ||
            destination >= DefenseProgression.HeroCapacity(CastlePurchases)) return;
        var other = AtSlot(destination);
        if (other != null) other.slot = hero.slot;
        hero.slot = destination;
        CommitEconomyChange();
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

    public int PlayerLevel => data.playerLevel;
    public int Experience => data.experience;
    public long NextLevelExperience => 100L + 50L * (PlayerLevel - 1);
    // The two stronger versions of the blade and ring share the rare drop pool.
    public int RareDropPercent => (int)Math.Min(75L, 20L + 5L * (PlayerLevel - 1));

    private long WaveReward(int amount) =>
        Math.Min(int.MaxValue, Math.Max(0, (long)amount) * (100L + 10L * (PlayerLevel - 1)) / 100L);

    public WaveResult? CompleteWave(int number, bool boss, int gold, int xp)
    {
        if (!IsReady) return null;
        data.wonWaves = Math.Max(data.wonWaves, data.clearedWaves) + 1;
        data.clearedWaves = Math.Max(number, data.clearedWaves);
        string loot = null;
        if (boss)
        {
            int roll = UnityEngine.Random.Range(0, 100);
            bool rare = roll < RareDropPercent;
            int family = UnityEngine.Random.Range(0, 2);
            loot = HeroMarket.Treasures[family * 2 + (rare ? 1 : 0)];
            InventoryEntry entry = data.inventory.Find(e => e.itemId == loot);
            if (entry == null) data.inventory.Add(new InventoryEntry { itemId = loot, quantity = 1 });
            else if (entry.quantity < int.MaxValue) entry.quantity++;
        }
        int previousLevel = PlayerLevel;
        int earnedGold = (int)Math.Min(int.MaxValue - (long)data.coin, WaveReward(gold));
        int earnedExperience = (int)WaveReward(xp);
        data.coin += earnedGold;
        long experience = (long)data.experience + earnedExperience;
        while (experience >= NextLevelExperience && data.playerLevel < int.MaxValue)
        {
            experience -= NextLevelExperience;
            data.playerLevel++;
        }
        data.experience = (int)Math.Min(int.MaxValue, experience);
        CommitEconomyChange();
        return new WaveResult(number, earnedGold, earnedExperience, previousLevel, PlayerLevel, loot);
    }
}
