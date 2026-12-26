using System;

public static class DefenseProgression
{
    public const int StartingArchers = 8;
    public const int BonusRecruitmentUpgrades = 3;
    public const int RecruitmentUpgrades = 9;
    public const int MaxArchers = 20;
    public const int MaxHeroes = 12;

    public const int HeroTier2CastleLevel = 5;  // 4 purchases -> 6 heroes
    public const int HeroTier3CastleLevel = 25; // 11 purchases -> 9 heroes
    public const int HeroTier4CastleLevel = 50; // 23 purchases -> 12 heroes

    // Per-rank Town Archer stat increments (applied to 1 archer per upgrade after reaching 20 archers).
    public const float ArcherDamagePerRank = 0.5f;
    public const float ArcherAttackSpeedPerRank = 0.075f;

    private static readonly string[] HairTierNames = { "Black", "Green", "Yellow", "Blue", "Red" };

    // Both counters track upgrades purchased since a new game (0-based for save compatibility).
    // Linear arithmetic cost & HP curves modeled on Grow Castle, scaled to UngrownCastle's wave economy.
    public static int CastleLevel(int purchases) => Math.Max(0, purchases) + 1;
    public static int ArcherLevel(int purchases) => Math.Max(0, purchases) + 1;

    public static long CastlePrice(int purchases) => 100L + 25L * Math.Max(0, purchases);
    public static long ArcherPrice(int purchases) => 60L + 15L * Math.Max(0, purchases);
    public static long CastleHealth(int purchases)
    {
        long p = Math.Max(0, purchases);
        long t1 = Math.Min(p, 20L);
        long t2 = Math.Min(Math.Max(0L, p - 20L), 30L);
        long t3 = Math.Min(Math.Max(0L, p - 50L), 100L);
        long t4 = Math.Max(0L, p - 150L);
        return 100L + t1 * 25L + t2 * 45L + t3 * 75L + t4 * 110L;
    }

    public const float StartingCastleMana = 400f;
    public const float CastleManaPerWaveWin = 12f;
    public static float CastleMaxMana(int waveWins) => CastleMaxMana(0, waveWins);
    public static float CastleMaxMana(int castlePurchases, int waveWins)
    {
        int p = Math.Max(0, castlePurchases);
        int w = Math.Max(0, waveWins);
        int t1 = Math.Min(p, 50);
        int t2 = Math.Max(0, p - 50);
        return StartingCastleMana + t1 * 12f + t2 * 18f + w * CastleManaPerWaveWin;
    }

    public static float CastleManaRegen(float maxMana, float baseRegen = 10f) =>
        Math.Max(0f, baseRegen) + Math.Max(0f, maxMana) * 0.015f;

    public static int HeroCapacity(int castlePurchases)
    {
        int level = CastleLevel(castlePurchases);
        if (level >= HeroTier4CastleLevel) return MaxHeroes;
        if (level >= HeroTier3CastleLevel) return 9;
        if (level >= HeroTier2CastleLevel) return 6;
        return 3;
    }

    public static int NextHeroMilestoneLevel(int castlePurchases)
    {
        int level = CastleLevel(castlePurchases);
        if (level < HeroTier2CastleLevel) return HeroTier2CastleLevel;
        if (level < HeroTier3CastleLevel) return HeroTier3CastleLevel;
        if (level < HeroTier4CastleLevel) return HeroTier4CastleLevel;
        return -1;
    }

    // Start at 8 archers; first 3 upgrades add +2 each (10, 12, 14);
    // next 6 upgrades add +1 each up to 20 archers.
    public static int ArcherCount(int purchases)
    {
        int recruitment = Math.Min(Math.Max(0, purchases), RecruitmentUpgrades);
        return StartingArchers + recruitment + Math.Min(recruitment, BonusRecruitmentUpgrades);
    }

    public static int NextRecruitmentGain(int purchases)
    {
        int p = Math.Max(0, purchases);
        if (p < BonusRecruitmentUpgrades) return 2;
        if (p < RecruitmentUpgrades) return 1;
        return 0;
    }

    // After reaching 20 archers, each upgrade promotes exactly 1 archer in round-robin order (#1..#20).
    public static int TrainingRank(int purchases, int slot)
    {
        int trained = Math.Max(0, purchases - RecruitmentUpgrades);
        return trained / MaxArchers + (slot < trained % MaxArchers ? 1 : 0);
    }

    public static int NextTrainedArcherSlot(int purchases)
    {
        int trained = Math.Max(0, purchases - RecruitmentUpgrades);
        return trained % MaxArchers;
    }

    public static int LastTrainedArcherSlot(int purchases)
    {
        int trained = purchases - RecruitmentUpgrades;
        if (trained <= 0) return -1;
        return (trained - 1) % MaxArchers;
    }

    public static int HairTierIndex(int rank)
    {
        return Math.Clamp(rank, 0, HairTierNames.Length - 1);
    }

    public static string HairTierName(int rank)
    {
        return HairTierNames[HairTierIndex(rank)];
    }

    public static float ArcherDamageBonus(int rank)
    {
        return Math.Max(0, rank) * ArcherDamagePerRank;
    }

    public static float ArcherAttackSpeedBonus(int rank)
    {
        return Math.Max(0, rank) * ArcherAttackSpeedPerRank;
    }
}
