using System;
using System.Collections.Generic;
using BigInteger = System.Numerics.BigInteger;
using TMPro;
using UnityEngine;

public enum PlayerSkill
{
    Gold = 0,
    EXP = 1,
    Cooldown = 2,
    NormalDamage = 3,
    CriticalChance = 4,
    CastleDamageTaken = 5,
    AttackSpeed = 6,
    HeroDamage = 7,
    SummonDamageTaken  = 8
}

[Serializable]
public class InventoryEntry
{
    public string itemId;
    public int quantity;
}

// Missing in older saves, so zero keeps existing players in the lobby.
public enum WelcomeState { Existing = 0, Choose = 1, Tutorial = 2, Beginner = 3, Veteran = 4 }

[Serializable]
public class PlayerSaveData
{
    public WelcomeState welcome;
    public int coin;
    public string coinDigits; // Đọc save cũ từng lưu vàng dưới dạng chuỗi.
    public int diamond;
    public int incomeDay;
    public int coinsReceivedToday;
    public int diamondsReceivedToday;
    public int castlePurchases;
    public int archerPurchases;
    public List<HeroPlacement> heroes = new List<HeroPlacement>();
    public int clearedWaves;
    public int pendingWave; // Zero after victory, otherwise retry this wave.
    public List<WaveRecord> recentWaves = new List<WaveRecord>();
    public int wonWaves;
    public int playerLevel = 1;
    public int experience;
<<<<<<< Updated upstream
    public int[] skillLevels = new int[9];
    public int skillPoints;
=======
    public int[] playerSkillLevels = new int[Player.PlayerSkillCount];
>>>>>>> Stashed changes

    public List<InventoryEntry> inventory =
        new List<InventoryEntry>();
    public List<ActiveItem> effects = new List<ActiveItem>();

    // Số ô đã nhận trong chu kỳ: 0 đến 6.
    public int claimedDays;

    // Ví dụ: 20261127.
    public int lastClaimDay;
}

public partial class Player : MonoBehaviour
{
    public const int CycleLength = 6;
    public const int MaxSkillLevel = 10;
    public const int DailyCoinLimit = 30_000;
    public const int DailyDiamondLimit = 100;
    public const int MaxCurrencyBalance = 999_999;
    private static readonly float[] skillBonusPerLevel =
    {
        3f,     // 0 - Tăng vàng
        3f,     // 1 - Tăng EXP
        -1f,    // 2 - Giảm hồi chiêu Hero
        2f,     // 3 - Tăng sát thương đánh thường
        1f,     // 4 - Tăng tỷ lệ chí mạng
        -1.5f,  // 5 - Giảm sát thương thành nhận vào
        1.5f,   // 6 - Tăng tốc độ đánh
        1f,     // 7 - Tăng sát thương Hero
        -2f     // 8 - Giảm sát thương lính triệu hồi nhận vào
    };

    [Header("Currency UI")]
    [SerializeField] private TMP_Text coinText;
    [SerializeField] private TMP_Text diamondText;

    [Header("Inventory UI")]
    [SerializeField] private RectTransform inventoryBoard;
    private InventoryGrid inventoryGrid;

    private static PlayerSaveData session;
    private PlayerSaveData data;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void BeginSession() => session = null;

    public bool IsReady { get; private set; }

    public event Action EconomyChanged;
    public int CastlePurchases => data.castlePurchases;
    public int ArcherPurchases => data.archerPurchases;
    public int Coin => data.coin;
    public int Diamond => data.diamond;
    public int LastClaimDay => data.lastClaimDay;
    public int SkillPoints => data.skillPoints;
    public WelcomeState Welcome => data.welcome;
    public bool NeedsWelcome => IsReady && Welcome is WelcomeState.Choose or WelcomeState.Tutorial;

    public void SetWelcome(WelcomeState next)
    {
        if (!NeedsWelcome) return;
        data.welcome = next;
        SaveProgress();
    }

    private void Awake()
    {
        ActivePlayer = this;
        if (session != null)
        {
            data = session;
            EnsurePlayerSkillsInitialized();
            IsReady = true;
            return;
        }

        if (!SaveManager.TryLoad(out data)) return;

        data.clearedWaves = Math.Max(0, data.clearedWaves);
        data.pendingWave = Math.Clamp(data.pendingWave, 0, NextUnlockedWave);
        data.recentWaves ??= new List<WaveRecord>();
        if (data.skillLevels == null || data.skillLevels.Length != skillBonusPerLevel.Length)
            Array.Resize(ref data.skillLevels, skillBonusPerLevel.Length);
        data.coin = Math.Clamp(data.coin, 0, MaxCurrencyBalance);
        data.diamond = Math.Clamp(data.diamond, 0, MaxCurrencyBalance);
        data.coinsReceivedToday = Math.Clamp(data.coinsReceivedToday, 0, DailyCoinLimit);
        data.diamondsReceivedToday = Math.Clamp(data.diamondsReceivedToday, 0, DailyDiamondLimit);

        data.effects ??= new List<ActiveItem>();
        data.effects.RemoveAll(e => e == null || e.Expired || WaveDrops.Name(e.id) == null);
        if (data.inventory == null)
            data.inventory = new List<InventoryEntry>();
        data.inventory.RemoveAll(item => item == null || item.quantity <= 0 || string.IsNullOrWhiteSpace(item.itemId));

        data.castlePurchases = Math.Max(0, data.castlePurchases);
        data.archerPurchases = Math.Max(0, data.archerPurchases);
        if (data.heroes == null) data.heroes = new List<HeroPlacement>();
        data.heroes.RemoveAll(hero => hero == null);
        foreach (var hero in data.heroes)
            hero.upgrades = Math.Clamp(hero.upgrades, 0, HeroPlacement.MaxLevel - 1);
        if (data.heroes.Count == 0)
            data.heroes.Add(new HeroPlacement { id = "Archer", slot = 1 });
        data.playerLevel = Math.Max(1, data.playerLevel);
        data.experience = Math.Max(0, data.experience);
        EnsurePlayerSkillsInitialized();
        session = data;
        IsReady = true;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        Debug.Log($"[Save] Lv {PlayerLevel}, {Coin} G, {Diamond} diamonds, Battle wave {BattleWave}", this);
#endif
    }

<<<<<<< Updated upstream
    private void OnDestroy() => GameLanguage.Changed -= RefreshUI;
=======
    private void OnDestroy()
    {
        if (ActivePlayer == this)
        {
            ActivePlayer = null;
        }
    }
>>>>>>> Stashed changes

    private void Start()
    {
        GameLanguage.Changed += RefreshUI;
        if (IsReady)
            RefreshUI();
    }

    public static int GetToday(int dayOffset = 0)
    {
        DateTime date = DateTime.UtcNow.AddHours(7).AddDays(dayOffset);
        return date.Year * 10000 + date.Month * 100 + date.Day;
    }

    private int RemainingCapacity(RewardType type, int today)
    {
        bool newDay = today > data.incomeDay;
        if (type == RewardType.Coin)
        {
            int received = newDay ? 0 : data.coinsReceivedToday;
            return Math.Min(DailyCoinLimit - received, MaxCurrencyBalance - Coin);
        }
        if (type == RewardType.Diamond)
        {
            int received = newDay ? 0 : data.diamondsReceivedToday;
            return Math.Min(DailyDiamondLimit - received, MaxCurrencyBalance - Diamond);
        }
        return 0;
    }

    // Bên gọi lưu cùng tiến độ Wave hoặc điểm danh sau khi cộng tiền.
    private int CreditCurrency(RewardType type, BigInteger amount, int today)
    {
        if (amount <= 0) return 0;
        int credited = (int)BigInteger.Min(amount, RemainingCapacity(type, today));
        if (credited <= 0) return 0;

        if (today > data.incomeDay)
        {
            data.incomeDay = today;
            data.coinsReceivedToday = 0;
            data.diamondsReceivedToday = 0;
        }

        if (type == RewardType.Coin)
        {
            data.coin += credited;
            data.coinsReceivedToday += credited;
        }
        else
        {
            data.diamond += credited;
            data.diamondsReceivedToday += credited;
        }
        return credited;
    }

    // Số seal cần hiển thị trong ngày hiện tại.
    public int GetClaimedDays(int today)
    {
        bool completedCycle =
            data.claimedDays >= CycleLength;

        bool reachedNewDay =
            today > data.lastClaimDay;

        if (completedCycle && reachedNewDay)
            return 0;

        return data.claimedDays;
    }

    public bool CanClaimDay(int dayIndex, int today, RewardType type = RewardType.Item)
    {
        if (!IsReady)
            return false;

        if (dayIndex < 0 || dayIndex >= CycleLength)
            return false;

        // Chặn nhận lại cùng ngày và khi đồng hồ quay lùi.
        if (today <= data.lastClaimDay)
            return false;

        return dayIndex == GetClaimedDays(today) &&
            (type == RewardType.Item || RemainingCapacity(type, today) > 0);
    }

    public int GetItemCount(string itemId)
    {
        InventoryEntry entry = data.inventory.Find(
            item => item.itemId == itemId
        );

        return entry == null ? 0 : entry.quantity;
    }

    public bool TryClaimDailyReward(
        int dayIndex,
        int today,
        DailyRewardDefinition reward)
    {
        if (!CanClaimDay(dayIndex, today))
            return false;

        if (reward == null || reward.amount <= 0)
            return false;

        switch (reward.type)
        {
            case RewardType.Coin:
            case RewardType.Diamond:
                if (CreditCurrency(reward.type, reward.amount, today) == 0)
                    return false;
                break;

            case RewardType.Item:
                if (!TryStoreItem(reward.itemId, reward.amount))
                    return false;
                break;

            default:
                return false;
        }

        // Chỉ ghi nhận tiến độ sau khi cộng thưởng thành công.
        data.claimedDays = dayIndex + 1;
        data.lastClaimDay = today;

        CommitEconomyChange();

        return true;
    }

    public bool TryUpgradeCastle() =>
        TryBuyUpgrade(ref data.castlePurchases, DefenseProgression.CastlePrice(data.castlePurchases));

    public bool TryUpgradeArchers() =>
        TryBuyUpgrade(ref data.archerPurchases, DefenseProgression.ArcherPrice(data.archerPurchases));

    public int GetSkillLevel(int index) => IsReady ? ReadSkillLevel(data, index) : 0;

    private static int ReadSkillLevel(PlayerSaveData save, int index)
    {
        var levels = save?.skillLevels;
        if (levels == null || index < 0 || index >= levels.Length) return 0;
        return Mathf.Clamp(levels[index], 0, MaxSkillLevel);
    }

    public float GetSkillBonus(int index) => IsReady ? ReadSkillBonus(data, index) : 0f;

    private static float ReadSkillBonus(PlayerSaveData save, int index)
    {
        if (index < 0 || index >= skillBonusPerLevel.Length) return 0f;
        return ReadSkillLevel(save, index) * skillBonusPerLevel[index];
    }

    public float ApplySkillBonus(PlayerSkill skill, float baseValue)
    {
        return ApplyBonus(skill, baseValue, GetSkillBonus((int)skill));
    }

    // Combatants share the current save, including upgrades made between waves.
    internal static float CombatBonus(PlayerSkill skill, float value, bool includeHeroItems = true)
    {
        float result = ApplyBonus(skill, value, ReadSkillBonus(session, (int)skill));
        if (!includeHeroItems) return result;
        if (skill == PlayerSkill.HeroDamage && HasEffect("valor-elixir")) return result * 1.2f;
        if (skill == PlayerSkill.Cooldown && HasEffect("time-glass")) return result * .8f;
        if (skill == PlayerSkill.CriticalChance && HasEffect("hawk-eye")) return Mathf.Clamp01(result + .1f);
        return result;
    }

    internal static float AttackDamage(float damage, bool isSkill, bool isTownArcher)
    {
        if (!isSkill) damage = CombatBonus(PlayerSkill.NormalDamage, damage);
        return isTownArcher ? damage : CombatBonus(PlayerSkill.HeroDamage, damage);
    }

    // Standalone heroes without the Heroes base class roll once per normal attack.
    internal static float RollHeroAttack(float damage, float chance = 0f, float multiplier = 2f)
    {
        damage = AttackDamage(damage, false, false);
        chance = CombatBonus(PlayerSkill.CriticalChance, chance);
        return chance > 0f && UnityEngine.Random.value < chance ? damage * multiplier : damage;
    }

    private static float ApplyBonus(PlayerSkill skill, float baseValue, float bonus)
    {
        float bonusRate = bonus/100f;
        if(skill == PlayerSkill.CriticalChance)
        {
            return Mathf.Clamp01(baseValue + bonusRate);
        }

        return baseValue*(1f+bonusRate);
    }

    private BigInteger ApplyRewardBonus(PlayerSkill skill, BigInteger baseValue)
    {
        // 1% = 100 điểm cơ bản. Chia sau khi nhân để chỉ bỏ phần lẻ ở cuối.
        int bonusPoints = Mathf.RoundToInt(GetSkillBonus((int)skill) * 100f);
        return baseValue * (10000 + bonusPoints) / 10000;
    }
    public bool CanUpgradeSkill(int index)
    {
        if (!IsReady || data.skillLevels == null) return false;

        if (index < 0 || index >= data.skillLevels.Length) return false;

        if (data.skillPoints <= 0) return false;

        if (data.skillLevels[index] >= MaxSkillLevel) return false;

        return true;
    }

    public bool TryUpgradeSkill(int index)
    {
        if (!CanUpgradeSkill(index)) return false;

        data.skillPoints--;
        data.skillLevels[index]++;
        CommitEconomyChange();
        return true;
    }

#if UNITY_EDITOR
    [ContextMenu("Test/Inventory/Add Next Item")]
    private void TestAddNextItem()
    {
        if (!Application.isPlaying || !IsReady) return;
        string[] ids = { "reward_chest", "mystery_box", "auto_battle_2h", "iron_blade",
                         "ember_blade", "wind_ring", "storm_ring" };
        string next = Array.Find(ids, id => GetItemCount(id) == 0);
        if (next == null)
        {
            Debug.Log("Túi đã có đủ 7 loại vật phẩm thử nghiệm.", this);
            return;
        }
        TestStoreItem(next, 1);
    }

    [ContextMenu("Test/Inventory/Add 5 Chests")]
    private void TestAddChests() => TestStoreItem("reward_chest", 5);

    private void TestStoreItem(string id, int amount)
    {
        if (!Application.isPlaying || !IsReady) return;
        if (!TryStoreItem(id, amount))
        {
            Debug.LogWarning("Túi đầy hoặc số lượng vật phẩm đã đạt giới hạn.", this);
            return;
        }
        CommitEconomyChange();
        Debug.Log($"{id} x{GetItemCount(id)} | {data.inventory.Count}/{InventoryCapacity} ô", this);
    }

    [ContextMenu("Test/Add 30000 Coins for Hero Upgrades")]
    private void TestAddHeroUpgradeCoins()
    {
        if (!Application.isPlaying || !IsReady)
        {
            Debug.LogWarning("Hãy vào Play Mode và chờ Player khởi tạo xong.", this);
            return;
        }

        // Test funds bypass reward bonuses and the daily earning counter.
        int added = Math.Min(30_000, MaxCurrencyBalance - Coin);
        if (added > 0)
        {
            data.coin += added;
            CommitEconomyChange();
        }
        Debug.Log($"Đã cộng {added:N0} coin test. Số dư {Coin:N0} coin.", this);
    }

[ContextMenu("Test/Add 10 SP")]
private void TestAddSkillPoints()
{
    if(!Application.isPlaying || !IsReady) return;
    data.skillPoints +=10;
    CommitEconomyChange();
    Debug.Log($"Current SP: {data.skillPoints}");
}

[ContextMenu("Test/Check All Skill Bonuses")]
private void TestAllSkillBonus()
{
    if(!Application.isPlaying || !IsReady) return;

    foreach(PlayerSkill skill in Enum.GetValues(typeof(PlayerSkill)))
    {
        float baseValue = skill == PlayerSkill.CriticalChance ? 0.2f : 100f;
        float finalValue = ApplySkillBonus(skill, baseValue);
        int level = GetSkillLevel((int)skill);
        Debug.Log(
            $"{skill} | level: {level} | " +
            $"Base: {baseValue} | Final: {finalValue: 0.###}"
        );
    }
}

#endif

    private bool TryBuyUpgrade(ref int purchases, long price)
    {
        if (!IsReady || Coin < price) return false;

        data.coin -= (int)price;
        purchases++;
        CommitEconomyChange();
        return true;
    }

    public void AwardGold(BigInteger amount)
    {
        if (!IsReady || amount <= 0) return;
        BigInteger gold = ApplyRewardBonus(PlayerSkill.Gold, amount);
        if (CreditCurrency(RewardType.Coin, gold, GetToday()) > 0)
            CommitEconomyChange();
    }

    private void SaveProgress()
    {
        if (IsReady && data == session) SaveManager.Save(data);
    }

    private void CommitEconomyChange()
    {
        SaveProgress();
        RefreshUI();
        EconomyChanged?.Invoke();
    }

    public void RefreshUI()
    {
        if (!IsReady)
            return;

        if (coinText != null)
            coinText.text = GameLanguage.Number(Coin);

        if (diamondText != null)
            diamondText.text = GameLanguage.Number(Diamond);

        // An already open scene can still have the old slot references.
        if (!inventoryBoard && GameManager._i && GameManager._i.InventoryPanel)
            inventoryBoard = GameManager._i.InventoryPanel.transform.Find("Inventory_board") as RectTransform;

        if (inventoryBoard)
        {
            inventoryGrid ??= new InventoryGrid(inventoryBoard, this);
            inventoryGrid.Refresh(data.inventory, InventoryCapacity);
        }
    }

    // A stack occupies one slot, regardless of its quantity.
    public long InventoryCapacity => 10L + 5L * (PlayerLevel - 1);

    public bool CanStoreItem(string id, int amount)
    {
        if (string.IsNullOrWhiteSpace(id) || amount <= 0) return false;
        int quantity = GetItemCount(id);
        return quantity == 0 ? data.inventory.Count < InventoryCapacity : quantity <= int.MaxValue - amount;
    }

    private bool TryStoreItem(string id, int amount)
    {
        if (!CanStoreItem(id, amount)) return false;
        var stack = data.inventory.Find(item => item.itemId == id);
        if (stack == null)
        {
            data.inventory.Add(new InventoryEntry { itemId = id, quantity = amount });
            return true;
        }

        stack.quantity += amount;
        return true;
    }
}
