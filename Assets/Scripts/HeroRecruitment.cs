using System;
using UnityEngine;
using BigInteger = System.Numerics.BigInteger;

[Serializable]
public class HeroPlacement
{
    public string id;
    public const int NotDeployed = -1;
    public int slot = NotDeployed;
    public int upgrades;
    public bool autoSkill;
    public const int MaxLevel = 15;
    public int Level => Math.Clamp(upgrades, 0, MaxLevel - 1) + 1;
    public bool IsMaxLevel => Level == MaxLevel;
    public int UpgradePrice => IsMaxLevel ? 0 : Level <= 5 ? 1_000 : 1_500;
    public int DamageBonusPercent => 8 * (Level - 1);
    // Extra attack speed at levels 5, 10 and 15.
    public int SpeedBonusPercent => Level - 1 + 4 * (Level / 5);
    public string weapon;
    public string charm;

    public float DamageMultiplier => (1f + DamageBonusPercent / 100f) * (weapon == "ember_blade" ? 1.2f : weapon == "iron_blade" ? 1.1f : 1f);
    public float SpeedMultiplier => (1f + SpeedBonusPercent / 100f) * (charm == "storm_ring" ? 1.15f : charm == "wind_ring" ? 1.08f : 1f);
}

public static class HeroMarket
{
    public static int Price(string id) => id switch
    {
        "Hunter" => 320, "Elf" => 360, "Goblin" => 380, "Elizabeth" => 420,
        "IceMage" => 480, "Slinger" => 500, "Druid" => 520, "Poseidon" => 560,
        "FireMage" => 600, "Ice Socceress" => 640, "Bazooka Man" => 680,
        "Ignis" => 240, "Angel 1" => 350, "Golem Master" => 340, "Lisa" => 310, "Tiny Giant" => 360,
        "Alchemist" => 300, "Assasin" => 330, "LightningMage" => 390, "Succubus" => 370,
        "Zeus" => 460, "Rogue" => 210, "Tinker" => 430,
        "Defender" => 180, "Military Band(F)" => 220, "Military Band(M)" => 220,
        "Smith" => 280, "WhiteMage" => 350,
        _ => -1
    };

    public static string Technique(string id) => id switch
    {
        "Hunter" => GameLanguage.Pick("Tăng tốc đánh cho cung thủ trên thành.", "Rally the Town Archers to fire faster."),
        "Archer" => GameLanguage.Pick("Tăng tốc đánh và sát thương mũi tên.", "Rapid Fire increases attack speed and arrow damage."),
        "Elf" => GameLanguage.Pick("Tăng tốc bắn cung.", "Rapid Fire increases bow attack speed."),
        "FireMage" => GameLanguage.Pick("Gọi thiên thạch xuống kẻ địch.", "Call down a meteor on enemies."),
        "IceMage" => GameLanguage.Pick("Đóng băng địch trong vùng gai băng.", "Freeze enemies inside an ice spike field."),
        "Goblin" => GameLanguage.Pick("Ném thuốc nổ vào mục tiêu.", "Throw explosive TNT at the target."),
        "Slinger" => GameLanguage.Pick("Triệu hồi đồng minh phòng thủ.", "Summon allies to support the defense."),
        "Druid" => GameLanguage.Pick("Triệu hồi người cây chiến đấu trước thành.", "Summon an Ent to fight in front of the castle."),
        "Elizabeth" => GameLanguage.Pick("Tăng sát thương chí mạng.", "Increase critical hit damage."),
        "Poseidon" => GameLanguage.Pick("Chém nhiều kẻ địch ở gần bằng sóng nước.", "Strike nearby enemies with Water Slash."),
        "Ice Socceress" => GameLanguage.Pick("Gọi mưa băng.", "Call down a shower of ice."),
        "Bazooka Man" => GameLanguage.Pick("Bắn liên tiếp nhiều quả đạn nổ.", "Fire a barrage of explosive shells."),
        "Ignis" => GameLanguage.Pick("Bắn loạt mũi tên bom nổ thiêu đốt kẻ địch.", "Fire a volley of flaming bomb arrows."),
        "Angel 1" => GameLanguage.Pick("Triệu hồi đội Thiên thần tấn công kẻ địch.", "Summon a squad of Angel Clones to strike enemies."),
        "Golem Master" => GameLanguage.Pick("<b>Người đá hộ vệ</b>\nTriệu hồi Golem vĩnh viễn chiến đấu trước thành.", "<b>Golem Guardian</b>\nSummon a permanent Golem guardian in front of the castle."),
        "Lisa" => GameLanguage.Pick("Triệu hồi đội quân Xương chiến đấu với kẻ địch.", "Summon Skeletons to fight enemies."),
        "Tiny Giant" => GameLanguage.Pick("Triệu hồi Người khổng lồ nghiền nát kẻ địch.", "Summon a Giant to smash enemies."),
        "Alchemist" => GameLanguage.Pick("Biến kẻ địch thành ếch và kích nổ độc diện rộng.", "Transform enemies into frogs and trigger poison explosions."),
        "Assasin" => GameLanguage.Pick("Phóng phi tiêu và giáng sét diện rộng.", "Throw knives and unleash an area lightning slash."),
        "LightningMage" => GameLanguage.Pick("Gọi bão sấm sét giáng xuống vùng chỉ định.", "Call down a thunderstorm over a selected area."),
        "Succubus" => GameLanguage.Pick("Mê hoặc kẻ địch và gây sát thương độc chí mạng.", "Charm enemies and deal poison crit damage."),
        "Zeus" => GameLanguage.Pick("Giáng sét đánh cùng lúc nhiều kẻ địch.", "Strike multiple enemies with chain lightning."),
        "Rogue" => GameLanguage.Pick("Phóng dao và tung Liên hoàn đao diện rộng.", "Throw knives and unleash an area Blade Flurry."),
        "Tinker" => GameLanguage.Pick("Thả loạt bom diện rộng từ trên không.", "Drop a barrage of bombs from above."),
        "Defender" => GameLanguage.Pick("Nội tại: Tăng phòng thủ cho tường thành.", "Passive: Increases Castle Def."),
        "Military Band(F)" => GameLanguage.Pick("Nội tại: Tăng lượng EXP nhận được.", "Passive: Increases EXP earned."),
        "Military Band(M)" => GameLanguage.Pick("Nội tại: Tăng lượng Vàng nhận được.", "Passive: Increases Gold earned."),
        "Smith" => GameLanguage.Pick("Sửa chữa tường thành, hồi phục máu thành.", "Repairs the castle HP."),
        "WhiteMage" => GameLanguage.Pick("Giảm thời gian hồi chiêu cho toàn bộ tướng khác.", "Reduces all other castle heroes' skill cooldowns."),
        _ => ""
    };

    public static readonly string[] Treasures = { "iron_blade", "ember_blade", "wind_ring", "storm_ring" };
    public static string ItemName(string id) => id switch
    {
        "iron_blade" => GameLanguage.Pick("Kiếm sắt (Thường)  +10% sát thương", "Iron Blade (Common)  +10% damage"),
        "ember_blade" => GameLanguage.Pick("Kiếm lửa (Hiếm)  +20% sát thương", "Ember Blade (Rare)  +20% damage"),
        "wind_ring" => GameLanguage.Pick("Nhẫn gió (Thường)  +8% tốc đánh", "Wind Ring (Common)  +8% speed"),
        "storm_ring" => GameLanguage.Pick("Nhẫn bão (Hiếm)  +15% tốc đánh", "Storm Ring (Rare)  +15% speed"),
        _ => ItemCatalog.Name(id) ?? GameLanguage.Pick("Trống", "Empty")
    };
}

public readonly struct WaveResult
{
    public readonly int Wave, Gold, Experience, PreviousLevel, Level;
    // Null means the popup's second reward is EXP. Zero diamonds can occur at the daily cap.
    public readonly int? Diamonds;
    public readonly string Loot;
    public readonly bool Won;
    public readonly int SkippedWaves;

    public WaveResult(int wave, int gold, int experience, int previousLevel, int level, string loot, bool won = true, int? diamonds = null, int skippedWaves = 0)
    {
        Won = won;
        Wave = wave;
        Gold = gold;
        Diamonds = diamonds;
        Experience = experience;
        PreviousLevel = previousLevel;
        Level = level;
        Loot = loot;
        SkippedWaves = skippedWaves;
    }
}

public partial class Player
{
    public int ClearedWaves => data.clearedWaves;
    private int NextUnlockedWave => ClearedWaves == int.MaxValue ? int.MaxValue : ClearedWaves + 1;
    public int BattleWave => data.pendingWave > 0 ? data.pendingWave : NextUnlockedWave;
    public int ReplayWaveNumber => data.pendingWave > 0 ? data.pendingWave : Math.Max(1, ClearedWaves);

    public void MarkWaveStarted(int number)
    {
        if (!IsReady || data.pendingWave == number) return;
        data.pendingWave = number;
        SaveProgress();
    }

    private void RecordWave(int number, bool won, int gold, int experience, string loot, int diamonds = 0)
    {
        data.pendingWave = won ? 0 : number;
        data.recentWaves.Add(new WaveRecord
        {
            wave = number, won = won, gold = gold, diamonds = diamonds, experience = experience, loot = loot
        });
        const int historyLimit = 20;
        if (data.recentWaves.Count > historyLimit)
            data.recentWaves.RemoveRange(0, data.recentWaves.Count - historyLimit);
        FinishItemWave();
        CommitEconomyChange();
    }

    public HeroPlacement AtSlot(int slot) => slot < 0 ? null : data.heroes.Find(h => h.slot == slot);
    public int WonWaves => Math.Max(data.wonWaves, data.clearedWaves);
    public HeroPlacement OwnedHero(string id) => data.heroes.Find(h => h.id == id);

    public bool HireHero(string id)
    {
        int cost = HeroMarket.Price(id);
        if (!IsReady || cost < 0 || Coin < cost || OwnedHero(id) != null) return false;
        data.coin -= cost;
        data.heroes.Add(new HeroPlacement { id = id });
        CommitEconomyChange();
        return true;
    }

    public bool LevelHero(string id)
    {
        if (!IsReady) return false;
        var hero = OwnedHero(id);
        if (hero == null || hero.IsMaxLevel || Coin < hero.UpgradePrice) return false;
        data.coin -= hero.UpgradePrice;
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

    public bool SetHeroEquipped(string id, int slot, bool equip)
    {
        if (!IsReady || slot < 0 || slot >= DefenseProgression.HeroCapacity(CastlePurchases))
            return false;
        var hero = OwnedHero(id);
        if (hero == null) return false;
        if (equip ? AtSlot(slot) != null : hero.slot != slot) return false;
        hero.slot = equip ? slot : HeroPlacement.NotDeployed;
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

    public int PlayerLevel => data.playerLevel;
    public int Experience => data.experience;
    public long NextLevelExperience => 100L + 50L * (PlayerLevel - 1);

    private BigInteger WaveReward(BigInteger amount) =>
        BigInteger.Max(0, amount) * (100L + 10L * (PlayerLevel - 1)) / 100;

    private const int ReplayDiamonds = 1;
    private static bool IsMilestone(int number) => number > 0 && number % 10 == 0;

    public WaveResult? CompleteWave(int number, bool boss, BigInteger gold, BigInteger xp, int advanceClearedTo = 0, int skippedWaves = 0)
    {
        if (!IsReady) return null;
        // Check saved progress before advancing it. A retry after defeat is still a first clear.
        bool milestoneReplay = IsMilestone(number) && number <= ClearedWaves;
        int effectiveCleared = Math.Max(number, advanceClearedTo);
        data.wonWaves = Math.Max(data.wonWaves, data.clearedWaves) + 1;
        data.clearedWaves = Math.Max(effectiveCleared, data.clearedWaves);
        int previousLevel = PlayerLevel;
        BigInteger goldWithBonus = ApplyRewardBonus(PlayerSkill.Gold, WaveReward(gold));
        if (HasEffect("coin-boon")) goldWithBonus *= 2;
        int today = GetToday();
        int earnedGold = CreditCurrency(RewardType.Coin, goldWithBonus, today);
        if (milestoneReplay)
        {
            int diamonds = CreditCurrency(RewardType.Diamond, ReplayDiamonds, today);
            RecordWave(number, true, earnedGold, 0, null, diamonds);
            return new WaveResult(number, earnedGold, 0, previousLevel, PlayerLevel, null, diamonds: diamonds, skippedWaves: skippedWaves);
        }
        int earnedExperience = ApplyWaveExperience(xp, true);
        // Check after XP, since a level-up can open new slots.
        string loot = StoreWaveDrop(number, boss);
        RecordWave(number, true, earnedGold, earnedExperience, loot);
        return new WaveResult(number, earnedGold, earnedExperience, previousLevel, PlayerLevel, loot, skippedWaves: skippedWaves);
    }

    private string StoreWaveDrop(int number, bool boss)
    {
        if (!boss || !IsMilestone(number)) return null;
        var available = Array.FindAll(ItemCatalog.WaveRewards, item => CanStoreItem(item.id, 1));
        if (available.Length == 0) return null;
        string id = available[UnityEngine.Random.Range(0, available.Length)].id;
        return TryStoreItem(id, 1) ? id : null;
    }

#if UNITY_EDITOR
    internal WaveResult TestBossDrop(int number)
    {
        string loot = StoreWaveDrop(number, true);
        if (loot != null) CommitEconomyChange();
        return new WaveResult(number, 0, 0, PlayerLevel, PlayerLevel, loot);
    }
#endif

    public int AwardDefeatExperience(int number, BigInteger xp)
    {
        if (!IsReady) return 0;
        int earned = xp > 0 ? ApplyWaveExperience(xp, false) : 0;
        RecordWave(number, false, 0, earned, null);
        return earned;
    }

    public WaveResult? RecordDefeatWave(int number, BigInteger gold, BigInteger xp)
    {
        if (!IsReady) return null;
        int previousLevel = PlayerLevel;
        int earnedGold = 0;
        if (gold > 0)
        {
            BigInteger goldWithBonus = ApplyRewardBonus(PlayerSkill.Gold, WaveReward(gold));
            if (HasEffect("coin-boon")) goldWithBonus *= 2;
            earnedGold = CreditCurrency(RewardType.Coin, goldWithBonus, GetToday());
        }
        int earnedExperience = xp > 0 ? ApplyWaveExperience(xp, false) : 0;
        RecordWave(number, false, earnedGold, earnedExperience, null);
        return new WaveResult(number, earnedGold, earnedExperience, previousLevel, PlayerLevel, null, won: false);
    }

    private int ApplyWaveExperience(BigInteger xp, bool victory)
    {
        BigInteger reward = ApplyRewardBonus(PlayerSkill.EXP, WaveReward(xp));
        if (!victory) reward = reward * 60 / 100;
        if (HasEffect("sage-book")) reward = reward * 3 / 2;
        int earnedExperience = (int)BigInteger.Min(int.MaxValue, reward);
        long experience = (long)data.experience + earnedExperience;
        while (experience >= NextLevelExperience && data.playerLevel < int.MaxValue)
        {
            experience -= NextLevelExperience;
            data.playerLevel++;
            data.skillPoints++;
        }
        data.experience = (int)Math.Min(int.MaxValue, experience);
        return earnedExperience;
    }
}
