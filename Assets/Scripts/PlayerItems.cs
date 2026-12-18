using System;
using System.Collections.Generic;
using UnityEngine;

internal static class ItemCatalog
{
    internal const string AutoBattle = "auto_battle_2h";
    internal const string Chest = "reward_chest";
    internal const string MysteryBox = "mystery_box";

    // The ID is also the sprite filename in Resources/WaveDrops.
    internal static readonly (string id, string vi, string en, int price, int waves, int hours, string infoVi, string infoEn)[] WaveRewards =
    {
        ("coin-boon", "Đồng xu tài lộc", "Fortune Coin", 200, 5, 0, "Nhân đôi vàng khi thắng trong 5 trận.", "Double victory gold for 5 battles."),
        ("sage-book", "Sách hiền triết", "Sage's Book", 150, 5, 0, "+50% EXP trong 5 trận, kể cả khi thua.", "+50% XP for 5 battles, including losses."),
        ("valor-elixir", "Thuốc sức mạnh", "Strength Potion", 400, 0, 24, "+20% sát thương đánh thường và kỹ năng của tướng trong 24 giờ.", "+20% hero attack and skill damage for 24 hours."),
        ("wind-feather", "Lông vũ thần tốc", "Swift Feather", 175, 5, 0, "Cung thủ thành bắn nhanh hơn 30% trong 5 trận.", "Town Archers fire 30% faster for 5 battles."),
        ("time-glass", "Đồng hồ hồi chiêu", "Cooldown Hourglass", 250, 3, 0, "Giảm 20% hồi chiêu của tướng trong 3 trận.", "Reduce hero cooldowns by 20% for 3 battles."),
        ("mana-crystal", "Tinh thể mana", "Mana Crystal", 125, 3, 0, "Hồi 5 MP cho mỗi tướng sau mỗi 5 giây trong 3 trận.", "Restore 5 MP per hero every 5 seconds for 3 battles."),
        ("fortress-crest", "Khiên thành cổ", "Fortress Shield", 200, 3, 0, "Mỗi trận tạo khiên bằng 25% HP tối đa của thành trong 3 trận.", "Start each of 3 battles with a shield worth 25% of castle HP."),
        ("repair-kit", "Bộ sửa thành", "Castle Repair Kit", 100, 0, 0, "Tự hồi 30% HP thành một lần khi còn từ 1 đến 35% máu.", "Once, heal 30% of castle HP when at or below 35% and still alive."),
        ("frost-seal", "Ấn băng giá", "Frost Seal", 175, 3, 0, "Làm chậm quái 40% và trùm 20% trong 6 giây đầu của 3 trận.", "Slow enemies by 40% and bosses by 20% for the first 6 seconds of 3 battles."),
        ("summon-horn", "Tù và tiếp viện", "Reinforcement Horn", 250, 5, 0, "Thêm 1 lính mỗi lần triệu hồi trong 5 trận.", "Summon 1 extra unit per summon for 5 battles."),
        ("hawk-eye", "Mắt diều hâu", "Hawk Eye", 300, 0, 12, "Tăng 10 điểm phần trăm tỉ lệ chí mạng của tướng trong 12 giờ.", "Add 10 percentage points to hero critical chance for 12 hours."),
        ("phoenix", "Lông phượng hoàng", "Phoenix Feather", 500, 0, 0, "Khi thành bị phá, hồi sinh với 40% HP một lần.", "Revive the castle once at 40% HP after a lethal hit.")
    };

    internal static (string id, string vi, string en, int price, int waves, int hours, string infoVi, string infoEn) Find(string id)
    {
        // Calendar rewards are usable items, but never roll themselves as loot.
        return id switch
        {
            AutoBattle => (id, "Tự động chiến đấu", "Auto Battle", 250, 0, 2,
                "Trong 2 giờ, nhấn Chiến đấu để tự sang đợt tiếp theo sau mỗi lần thắng. Dừng khi thua hoặc về sảnh.",
                "For 2 hours, press Battle to advance automatically after each win. Stops on defeat or return to the lobby."),
            Chest => (id, "Rương thưởng", "Reward chest", 100, 0, 0,
                "Mở để nhận 1 vật phẩm ngẫu nhiên.", "Open for 1 random item."),
            MysteryBox => (id, "Hộp bí ẩn", "Mystery box", 250, 0, 0,
                "Mở để nhận 2 vật phẩm ngẫu nhiên.", "Open for 2 random items."),
            _ => Array.Find(WaveRewards, item => item.id == id)
        };
    }

    internal static string Name(string id)
    {
        var item = Find(id);
        return item.id == null ? null : GameLanguage.Pick(item.vi, item.en);
    }
}

[Serializable]
public class ActiveItem
{
    public string id;
    public int remainingWaves;
    public long expiresUtc;

    public bool Expired => expiresUtc > 0 && DateTime.UtcNow.Ticks >= expiresUtc;

    public string Remaining()
    {
        if (remainingWaves > 0) return remainingWaves + GameLanguage.Pick(" trận", " waves");
        if (expiresUtc == 0) return GameLanguage.Pick("Sẵn sàng", "Ready");
        var time = TimeSpan.FromTicks(Math.Max(0L, expiresUtc - DateTime.UtcNow.Ticks));
        return $"{(int)time.TotalHours:D2}:{time.Minutes:D2}:{time.Seconds:D2}";
    }
}

public partial class Player
{
    internal const int EffectLimit = 3;
    internal IReadOnlyList<ActiveItem> Effects => data.effects;

    private static ActiveItem FindEffect(string id)
    {
        if (session?.effects == null) return null;
        foreach (var effect in session.effects)
            if (effect.id == id && !effect.Expired) return effect;
        return null;
    }

    internal static bool HasEffect(string id) => FindEffect(id) != null;

    private void RemoveOne(InventoryEntry stack)
    {
        if (--stack.quantity == 0) data.inventory.Remove(stack);
        CommitEconomyChange();
    }

    internal bool SellDrop(InventoryEntry stack, out string error)
    {
        error = "";
        if (!IsReady || stack == null || stack.quantity <= 0 || !data.inventory.Contains(stack)) return false;
        int price = ItemCatalog.Find(stack.itemId).price;
        if (price <= 0) return false;
        int today = GetToday();
        if (RemainingCapacity(RewardType.Coin, today) < price)
        {
            error = GameLanguage.Pick("Đã chạm giới hạn vàng. Vật phẩm được giữ lại.", "Gold limit reached. Item kept.");
            return false;
        }
        CreditCurrency(RewardType.Coin, price, today);
        RemoveOne(stack);
        return true;
    }

    private bool OpenContainer(InventoryEntry stack, int count, out string message)
    {
        // Plan the whole reward first. Consuming the last container frees one slot.
        long free = InventoryCapacity - data.inventory.Count + (stack.quantity == 1 ? 1 : 0);
        var rolls = new List<string>(count);
        for (int i = 0; i < count; i++)
        {
            var choices = Array.FindAll(ItemCatalog.WaveRewards, item =>
            {
                int quantity = GetItemCount(item.id);
                int pending = 0;
                foreach (var rolled in rolls)
                    if (rolled == item.id) pending++;
                return (quantity > 0 || pending > 0 || free > 0) && quantity < int.MaxValue - pending;
            });
            if (choices.Length == 0)
            {
                message = GameLanguage.Pick("Túi đầy. Vật phẩm được giữ lại.", "Inventory full. Item kept.");
                return false;
            }
            string id = choices[UnityEngine.Random.Range(0, choices.Length)].id;
            if (GetItemCount(id) == 0 && !rolls.Contains(id)) free--;
            rolls.Add(id);
        }

        if (--stack.quantity == 0) data.inventory.Remove(stack);
        foreach (string id in rolls) TryStoreItem(id, 1);
        CommitEconomyChange();
        message = GameLanguage.Pick("Đã nhận", "Received") + "\n" +
            string.Join("\n", rolls.ConvertAll(id => "+1 " + ItemCatalog.Name(id)));
        return true;
    }

    internal bool UseDrop(InventoryEntry stack, out string message)
    {
        message = "";
        if (!IsReady || stack == null || stack.quantity <= 0 || !data.inventory.Contains(stack)) return false;
        var item = ItemCatalog.Find(stack.itemId);
        if (item.id == null) return false;
        if (item.id == ItemCatalog.Chest || item.id == ItemCatalog.MysteryBox)
            return OpenContainer(stack, item.id == ItemCatalog.Chest ? 1 : 2, out message);
        data.effects.RemoveAll(e => e.Expired);
        var effect = FindEffect(item.id);
        if (effect == null)
        {
            if (data.effects.Count >= EffectLimit)
            {
                message = GameLanguage.Pick("Đã dùng đủ 3 hiệu ứng cùng lúc.", "All 3 effect slots are in use.");
                return false;
            }
            effect = new ActiveItem { id = item.id };
            data.effects.Add(effect);
        }
        else if (item.waves == 0 && item.hours == 0)
        {
            message = GameLanguage.Pick("Vật phẩm này đã sẵn sàng.", "This item is already armed.");
            return false;
        }

        if (item.hours > 0)
            effect.expiresUtc = Math.Max(DateTime.UtcNow.Ticks, effect.expiresUtc) + TimeSpan.FromHours(item.hours).Ticks;
        else
            effect.remainingWaves += item.waves;
        RemoveOne(stack);
        return true;
    }

    internal bool TriggerProtection(string id)
    {
        var effect = FindEffect(id);
        if (effect == null) return false;
        data.effects.Remove(effect);
        SaveProgress();
        RefreshUI();
        return true;
    }

    private void FinishItemWave()
    {
        data.effects.RemoveAll(e => e.Expired || (e.remainingWaves > 0 && --e.remainingWaves == 0));
    }

    private float nextEffectUpdate;
    private void Update()
    {
        if (!IsReady || data.effects.Count == 0 || Time.unscaledTime < nextEffectUpdate) return;
        nextEffectUpdate = Time.unscaledTime + 1f;
        if (data.effects.RemoveAll(e => e.Expired) > 0) SaveProgress();
        inventoryGrid?.RefreshEffects();
    }

#if UNITY_EDITOR
    [ContextMenu("Test/Inventory/Add Wave Items")]
    private void TestAddWaveItems()
    {
        if (!Application.isPlaying || !IsReady) return;
        foreach (var item in ItemCatalog.WaveRewards)
            if (GetItemCount(item.id) == 0 && !TryStoreItem(item.id, 2)) break;
        CommitEconomyChange();
    }
#endif
}
