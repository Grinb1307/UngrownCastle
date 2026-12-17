using System;
using System.Collections.Generic;
using UnityEngine;

internal static class WaveDrops
{
    // The ID is also the sprite filename in Resources/WaveDrops.
    internal static readonly (string id, string vi, string en, int price, int waves, int hours, string infoVi, string infoEn)[] Items =
    {
        ("coin-boon", "Đồng xu tài lộc", "Fortune Coin", 500, 5, 0, "Nhân đôi vàng khi thắng trong 5 trận.", "Double victory gold for 5 battles."),
        ("sage-book", "Sách hiền triết", "Sage's Book", 400, 5, 0, "+50% EXP trong 5 trận, kể cả khi thua.", "+50% XP for 5 battles, including losses."),
        ("valor-elixir", "Thuốc sức mạnh", "Strength Potion", 800, 0, 24, "+20% sát thương đánh thường và kỹ năng của tướng trong 24 giờ.", "+20% hero attack and skill damage for 24 hours."),
        ("wind-feather", "Lông vũ thần tốc", "Swift Feather", 450, 5, 0, "Cung thủ thành bắn nhanh hơn 30% trong 5 trận.", "Town Archers fire 30% faster for 5 battles."),
        ("time-glass", "Đồng hồ hồi chiêu", "Cooldown Hourglass", 600, 3, 0, "Giảm 20% hồi chiêu của tướng trong 3 trận.", "Reduce hero cooldowns by 20% for 3 battles."),
        ("mana-crystal", "Tinh thể mana", "Mana Crystal", 350, 3, 0, "Hồi 5 MP cho mỗi tướng sau mỗi 5 giây trong 3 trận.", "Restore 5 MP per hero every 5 seconds for 3 battles."),
        ("fortress-crest", "Khiên thành cổ", "Fortress Shield", 500, 3, 0, "Mỗi trận tạo khiên bằng 25% HP tối đa của thành trong 3 trận.", "Start each of 3 battles with a shield worth 25% of castle HP."),
        ("repair-kit", "Bộ sửa thành", "Castle Repair Kit", 300, 0, 0, "Tự hồi 30% HP thành một lần khi còn từ 1 đến 35% máu.", "Once, heal 30% of castle HP when at or below 35% and still alive."),
        ("frost-seal", "Ấn băng giá", "Frost Seal", 450, 3, 0, "Làm chậm quái 40% và trùm 20% trong 6 giây đầu của 3 trận.", "Slow enemies by 40% and bosses by 20% for the first 6 seconds of 3 battles."),
        ("summon-horn", "Tù và tiếp viện", "Reinforcement Horn", 600, 5, 0, "Thêm 1 lính mỗi lần triệu hồi trong 5 trận.", "Summon 1 extra unit per summon for 5 battles."),
        ("hawk-eye", "Mắt diều hâu", "Hawk Eye", 700, 0, 12, "Tăng 10 điểm phần trăm tỉ lệ chí mạng của tướng trong 12 giờ.", "Add 10 percentage points to hero critical chance for 12 hours."),
        ("phoenix", "Lông phượng hoàng", "Phoenix Feather", 1000, 0, 0, "Khi thành bị phá, hồi sinh với 40% HP một lần.", "Revive the castle once at 40% HP after a lethal hit.")
    };

    internal static string Name(string id)
    {
        foreach (var item in Items)
            if (item.id == id) return GameLanguage.Pick(item.vi, item.en);
        return null;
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
        int price = Array.Find(WaveDrops.Items, d => d.id == stack.itemId).price;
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

    internal bool UseDrop(InventoryEntry stack, out string error)
    {
        error = "";
        if (!IsReady || stack == null || stack.quantity <= 0 || !data.inventory.Contains(stack)) return false;
        var item = Array.Find(WaveDrops.Items, d => d.id == stack.itemId);
        if (item.id == null) return false;
        data.effects.RemoveAll(e => e.Expired);
        var effect = FindEffect(item.id);
        if (effect == null)
        {
            if (data.effects.Count >= EffectLimit)
            {
                error = GameLanguage.Pick("Đã dùng đủ 3 hiệu ứng cùng lúc.", "All 3 effect slots are in use.");
                return false;
            }
            effect = new ActiveItem { id = item.id };
            data.effects.Add(effect);
        }
        else if (item.waves == 0 && item.hours == 0)
        {
            error = GameLanguage.Pick("Vật phẩm này đã sẵn sàng.", "This item is already armed.");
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
        foreach (var item in WaveDrops.Items)
            if (GetItemCount(item.id) == 0 && !TryStoreItem(item.id, 2)) break;
        CommitEconomyChange();
    }
#endif
}
