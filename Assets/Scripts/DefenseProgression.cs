using System;

public static class DefenseProgression
{
    public const int MaxArchers = 20;
    public const int RecruitmentUpgrades = 9;
    public const int MaxHeroes = 12;

    // Both counters are purchases since a new game. A legacy save therefore starts at zero.
    public static long CastlePrice(int purchases) => 100L + 25L * purchases;
    public static long ArcherPrice(int purchases) => 60L + 15L * purchases;
    public static long CastleHealth(int purchases) => 100L + 20L * purchases;

    public static int HeroCapacity(int castlePurchases)
    {
        if (castlePurchases >= 23) return MaxHeroes;
        if (castlePurchases >= 11) return 9;
        if (castlePurchases >= 4) return 6;
        return 3;
    }

    public static int ArcherCount(int purchases)
    {
        int recruitment = Math.Min(purchases, RecruitmentUpgrades);
        return 8 + recruitment + Math.Min(recruitment, 3);
    }

    public static int TrainingRank(int purchases, int slot)
    {
        int trained = Math.Max(0, purchases - RecruitmentUpgrades);
        return trained / MaxArchers + (slot < trained % MaxArchers ? 1 : 0);
    }
}
