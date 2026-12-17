using System;
using UnityEngine;

public enum PlayerSkillType
{
    BonusGold = 0,
    BonusXp = 1,
    SkillCooldown = 2,
    AttackDamage = 3,
    CritChance = 4,
    CastleDefense = 5,
    AttackSpeed = 6,
    SummonDamage = 7,
    CastleMana = 8
}

public readonly struct PlayerSkillMetadata
{
    public readonly PlayerSkillType Type;
    public readonly string ButtonName;
    public readonly string DisplayName;
    public readonly string ShortEffectUnit;

    public PlayerSkillMetadata(PlayerSkillType type, string buttonName, string displayName, string shortEffectUnit)
    {
        Type = type;
        ButtonName = buttonName;
        DisplayName = displayName;
        ShortEffectUnit = shortEffectUnit;
    }
}

public partial class Player
{
    public const int PlayerSkillCount = 9;
    public const int MaxPlayerSkillLevel = 20;

    public static Player ActivePlayer { get; private set; }

    public static readonly PlayerSkillMetadata[] PlayerSkillsCatalog =
    {
        new PlayerSkillMetadata(PlayerSkillType.BonusGold, "Increase_coin_button", "Thưởng Vàng", "Vàng nhận được"),
        new PlayerSkillMetadata(PlayerSkillType.BonusXp, "Increase_XP_button", "Thưởng Kinh Nghiệm", "XP nhận được"),
        new PlayerSkillMetadata(PlayerSkillType.SkillCooldown, "timer_button", "Giảm Hồi Chiêu", "Giảm hồi chiêu"),
        new PlayerSkillMetadata(PlayerSkillType.AttackDamage, "Increase_damage_button", "Sát Thương", "Sát thương Hero & Archer"),
        new PlayerSkillMetadata(PlayerSkillType.CritChance, "Increase_heart_button", "Tỉ Lệ Chí Mạng", "Tỉ lệ chí mạng"),
        new PlayerSkillMetadata(PlayerSkillType.CastleDefense, "Increase_shield_button", "Phòng Thủ Thành", "Máu & giáp thành"),
        new PlayerSkillMetadata(PlayerSkillType.AttackSpeed, "Increase_speed_attack_button", "Tốc Độ Đánh", "Tốc đánh Hero & Archer"),
        new PlayerSkillMetadata(PlayerSkillType.SummonDamage, "leader_button", "Sức Mạnh Lính", "Sát thương lính triệu hồi"),
        new PlayerSkillMetadata(PlayerSkillType.CastleMana, "summon_object_button", "Mana Thành", "Mana tối đa & hồi Mana")
    };

    private void EnsurePlayerSkillsInitialized()
    {
        if (data == null)
            return;

        if (data.playerSkillLevels == null || data.playerSkillLevels.Length != PlayerSkillCount)
        {
            int[] resized = new int[PlayerSkillCount];
            if (data.playerSkillLevels != null)
            {
                int copyLen = Math.Min(data.playerSkillLevels.Length, PlayerSkillCount);
                Array.Copy(data.playerSkillLevels, resized, copyLen);
            }
            data.playerSkillLevels = resized;
        }

        for (int i = 0; i < data.playerSkillLevels.Length; i++)
        {
            data.playerSkillLevels[i] = Math.Clamp(data.playerSkillLevels[i], 0, MaxPlayerSkillLevel);
        }
    }

    public int TotalEarnedSkillPoints => IsReady ? Math.Max(0, data.playerLevel - 1) : 0;

    public int TotalSpentSkillPoints
    {
        get
        {
            if (!IsReady) return 0;
            EnsurePlayerSkillsInitialized();
            int total = 0;
            for (int i = 0; i < data.playerSkillLevels.Length; i++)
            {
                total += data.playerSkillLevels[i];
            }
            return total;
        }
    }

    public int AvailableSkillPoints => Math.Max(0, TotalEarnedSkillPoints - TotalSpentSkillPoints);

    public int GetSkillLevel(PlayerSkillType skill)
    {
        if (!IsReady) return 0;
        EnsurePlayerSkillsInitialized();
        int idx = (int)skill;
        if (idx < 0 || idx >= data.playerSkillLevels.Length) return 0;
        return data.playerSkillLevels[idx];
    }

    public bool CanUpgradeSkill(PlayerSkillType skill)
    {
        if (!IsReady) return false;
        return AvailableSkillPoints > 0 && GetSkillLevel(skill) < MaxPlayerSkillLevel;
    }

    public bool TryUpgradeSkill(PlayerSkillType skill)
    {
        if (!CanUpgradeSkill(skill))
            return false;

        EnsurePlayerSkillsInitialized();
        data.playerSkillLevels[(int)skill]++;
        CommitEconomyChange();
        return true;
    }

    public float GoldBonusMultiplier => 1f + 0.05f * GetSkillLevel(PlayerSkillType.BonusGold);
    public float XpBonusMultiplier => 1f + 0.05f * GetSkillLevel(PlayerSkillType.BonusXp);
    public float SkillCooldownMultiplier => Mathf.Max(0.4f, 1f - 0.025f * GetSkillLevel(PlayerSkillType.SkillCooldown));
    public float HeroDamageMultiplier => 1f + 0.05f * GetSkillLevel(PlayerSkillType.AttackDamage) + 0.02f * GetSkillLevel(PlayerSkillType.SummonDamage);
    public float CritChanceBonus => 0.02f * GetSkillLevel(PlayerSkillType.CritChance);
    public float CastleHealthMultiplier => 1f + 0.05f * GetSkillLevel(PlayerSkillType.CastleDefense);
    public float CastleDamageReduction => Mathf.Clamp(0.015f * GetSkillLevel(PlayerSkillType.CastleDefense), 0f, 0.45f);
    public float AttackSpeedMultiplier => 1f + 0.04f * GetSkillLevel(PlayerSkillType.AttackSpeed);
    public float SummonDamageMultiplier => 1f + 0.06f * GetSkillLevel(PlayerSkillType.SummonDamage);
    public float CastleManaMultiplier => 1f + 0.05f * GetSkillLevel(PlayerSkillType.CastleMana);

    public static string FormatSkillValue(PlayerSkillType skill, int level)
    {
        int clamped = Math.Clamp(level, 0, MaxPlayerSkillLevel);
        return skill switch
        {
            PlayerSkillType.BonusGold => $"+{clamped * 5}% Vàng",
            PlayerSkillType.BonusXp => $"+{clamped * 5}% XP",
            PlayerSkillType.SkillCooldown => $"-{clamped * 2.5f:0.#}% Hồi chiêu",
            PlayerSkillType.AttackDamage => $"+{clamped * 5}% Sát thương",
            PlayerSkillType.CritChance => $"+{clamped * 2}% Chí mạng",
            PlayerSkillType.CastleDefense => $"+{clamped * 5}% HP / -{clamped * 1.5f:0.#}% DMG",
            PlayerSkillType.AttackSpeed => $"+{clamped * 4}% Tốc đánh",
            PlayerSkillType.SummonDamage => $"+{clamped * 6}% Lính / +{clamped * 2}% Hero",
            PlayerSkillType.CastleMana => $"+{clamped * 5}% Mana & Hồi MP",
            _ => $"+{clamped}"
        };
    }
}
