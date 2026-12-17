using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Recycle four rows as the player scrolls through a three-row viewport.
internal sealed class InventoryGrid
{
    private const int Columns = 5, VisibleRows = 3, Pitch = 136;
    private const string Calendar = "Calendar+Setting/Calendar/";
    private readonly RectTransform content;
    private readonly TMP_FontAsset font;
    private readonly Sprite frame = SpriteAt("Inventory_Sprites/Inventory_Sprites/Slot");
    private readonly TMP_Text capacityText, detail;
    private readonly Player owner;
    private readonly Button sell, use;
    private readonly TMP_Text sellText, useText;
    private readonly Image[] effectIcons = new Image[Player.EffectLimit];
    private readonly TMP_Text[] timers = new TMP_Text[Player.EffectLimit];
    private readonly Cell[] cells = new Cell[Columns * (VisibleRows + 1)];
    private readonly Dictionary<string, Sprite> icons = new()
    {
        ["auto_battle_2h"] = SpriteAt(Calendar + "icon_autobattle_day_3"),
        ["reward_chest"] = SpriteAt(Calendar + "icon_chest_day_5"),
        ["mystery_box"] = SpriteAt(Calendar + "icon_box_day_6")
    };
    private List<InventoryEntry> stacks;
    private long capacity;
    private int firstRow = -1;
    private InventoryEntry selected;

    private sealed class Cell
    {
        public RectTransform rect;
        public Image icon, frame;
        public TMP_Text name, count;
        public InventoryEntry entry;
    }

    public InventoryGrid(RectTransform board, Player owner)
    {
        this.owner = owner;
        foreach (var item in WaveDrops.Items)
            icons[item.id] = SpriteAt("WaveDrops/" + item.id);

        // Legacy scenes have item1..item12 with blank Image components and "0" labels.
        for (int i = 1; i <= 12; i++)
        {
            var placeholder = board.Find("item" + i);
            if (placeholder) placeholder.gameObject.SetActive(false);
        }
        var heading = board.Find("Text (TMP)");
        font = heading && heading.TryGetComponent<TMP_Text>(out var title) ? title.font : TMP_Settings.defaultFontAsset;
        var view = Rect("Inventory scroll", board, 55, 169, Pitch * Columns, Pitch * VisibleRows);
        view.gameObject.AddComponent<Image>().color = Color.clear;
        view.gameObject.AddComponent<RectMask2D>();
        content = Rect("Rows", view, 0, 0, Pitch * Columns, 0);
        content.anchorMin = content.anchorMax = content.pivot = new Vector2(.5f, 1);
        var scroll = view.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = view;
        scroll.content = content;
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = Pitch;
        scroll.onValueChanged.AddListener(_ => DrawRows());

        detail = Label(board, "Item details", 55, -228, 655, 142, 23);
        detail.textWrappingMode = TextWrappingModes.Normal;
        detail.lineSpacing = 14;
        capacityText = Label(board, "Capacity", 55, -63, 660, 37, 21);
        capacityText.color = new Color(1, .87f, .5f);
        for (int i = 0; i < timers.Length; i++)
        {
            float x = 55 + (i - 1) * 227;
            effectIcons[i] = Rect("Active item", board, x - 82, -112, 48, 48).gameObject.AddComponent<Image>();
            effectIcons[i].raycastTarget = false;
            timers[i] = Label(board, "Remaining", x + 25, -112, 160, 40, 18);
        }
        sell = ActionButton(board, "Sell", -110, out sellText);
        use = ActionButton(board, "Use", 220, out useText);
        sell.onClick.AddListener(() => PerformAction(false));
        use.onClick.AddListener(() => PerformAction(true));
    }

    private Button ActionButton(RectTransform board, string name, float x, out TMP_Text caption)
    {
        var rect = Rect(name, board, x, -372, 306, 88);
        var background = rect.gameObject.AddComponent<Image>();
        background.sprite = SpriteAt("menu_blue_box");
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = background;
        caption = Label(rect, "Caption", 0, 1, 265, 65, 24);
        caption.fontStyle = FontStyles.Bold;
        return button;
    }

    private void PerformAction(bool activate)
    {
        if (selected == null) return;
        string error;
        bool ok = activate ? owner.UseDrop(selected, out error) : owner.SellDrop(selected, out error);
        if (!ok && error.Length > 0) detail.text = error;
    }

    internal void RefreshEffects()
    {
        for (int i = 0; i < timers.Length; i++)
        {
            var effect = i < owner.Effects.Count ? owner.Effects[i] : null;
            effectIcons[i].enabled = effect != null;
            effectIcons[i].sprite = effect != null ? icons[effect.id] : null;
            timers[i].text = effect?.Remaining() ?? "";
        }
    }

    private Cell CreateCell()
    {
        var cell = new Cell();
        cell.rect = Rect("Slot", content, 0, 0, 130, 126);
        cell.rect.anchorMin = cell.rect.anchorMax = new Vector2(.5f, 1);
        cell.frame = cell.rect.gameObject.AddComponent<Image>();
        cell.frame.sprite = frame;
        var button = cell.rect.gameObject.AddComponent<Button>();
        button.targetGraphic = cell.frame;
        button.onClick.AddListener(() => Select(cell.entry));
        cell.icon = Rect("Icon", cell.rect, 0, 15, 82, 64).gameObject.AddComponent<Image>();
        cell.icon.preserveAspect = true;
        cell.icon.raycastTarget = false;
        cell.name = Label(cell.rect, "Item", 0, 12, 100, 68, 19);
        cell.count = Label(cell.rect, "Count", 0, -29, 102, 31, 21);
        cell.count.color = new Color(1, .89f, .52f);
        return cell;
    }

    public void Refresh(List<InventoryEntry> items, long limit)
    {
        stacks = items;
        capacity = limit;
        // Only occupied rows should contribute to the scrollable area.
        int rows = Mathf.CeilToInt(items.Count / (float)Columns);
        content.sizeDelta = new Vector2(Columns * Pitch, rows * Pitch);
        float maxOffset = Mathf.Max(0, rows - VisibleRows) * Pitch;
        content.anchoredPosition = new Vector2(0, Mathf.Clamp(content.anchoredPosition.y, 0, maxOffset));
        capacityText.text = GameLanguage.Pick("Đã dùng ", "Used ") + items.Count + "/" + GameLanguage.Number(limit);
        RefreshEffects();
        Select(selected != null && items.Contains(selected) ? selected : null);
        firstRow = -1;
        DrawRows();
    }

    private void DrawRows()
    {
        if (stacks == null) return;
        int row = Mathf.Max(0, Mathf.FloorToInt(content.anchoredPosition.y / Pitch));
        if (row == firstRow) return;
        firstRow = row;
        for (int i = 0; i < cells.Length; i++)
        {
            long index = (long)row * Columns + i;
            var item = index < stacks.Count ? stacks[(int)index] : null;
            if (item == null || item.quantity <= 0)
            {
                if (cells[i] != null) cells[i].rect.gameObject.SetActive(false);
                continue;
            }
            var cell = cells[i] ??= CreateCell();
            cell.entry = item;
            Highlight(cell);
            cell.rect.anchoredPosition = new Vector2((i % Columns - 2) * Pitch, -(row + i / Columns + .5f) * Pitch);
            cell.rect.name = "Slot " + (index + 1);
            cell.icon.sprite = icons.TryGetValue(item.itemId, out var sprite) ? sprite : null;
            cell.icon.enabled = cell.icon.sprite != null;
            cell.name.text = cell.icon.enabled ? "" : ShortName(item.itemId).Replace(' ', '\n');
            cell.count.text = "x" + GameLanguage.Number(item.quantity);
            cell.rect.gameObject.SetActive(true);
        }
    }

    private void Highlight(Cell cell)
    {
        cell.frame.color = cell.entry == selected ? new Color(1f, .8f, .35f) : Color.white;
    }

    private void Select(InventoryEntry item)
    {
        selected = item;
        foreach (var cell in cells)
            if (cell != null) Highlight(cell);
        var drop = Array.Find(WaveDrops.Items, d => d.id == item?.itemId);
        sell.gameObject.SetActive(drop.id != null);
        use.gameObject.SetActive(drop.id != null);
        if (drop.id != null)
        {
            sellText.text = GameLanguage.Pick("Bán ", "Sell ") + GameLanguage.Number(drop.price) + " G";
            useText.text = GameLanguage.Pick("Sử dụng", "Use");
            detail.text = $"<color=#FFDF88>{WaveDrops.Name(drop.id)}  x{item.quantity}</color>\n" +
                GameLanguage.Pick(drop.infoVi, drop.infoEn);
            return;
        }
        if (item == null)
        {
            detail.text = stacks.Count >= capacity ? GameLanguage.Pick("Túi đã đầy", "Inventory full")
                : GameLanguage.Pick("Mỗi cấp mở thêm 5 ô", "Each level unlocks 5 slots");
            return;
        }
        string title = Array.IndexOf(HeroMarket.Treasures, item.itemId) >= 0
            ? HeroMarket.ItemName(item.itemId) : ShortName(item.itemId);
        detail.text = title + "\n" + GameLanguage.Pick("Số lượng ", "Quantity ") + GameLanguage.Number(item.quantity);
    }

    private static string ShortName(string id) => id switch
    {
        "reward_chest" => GameLanguage.Pick("Rương thưởng", "Reward chest"),
        "mystery_box" => GameLanguage.Pick("Hộp bí ẩn", "Mystery box"),
        "auto_battle_2h" => GameLanguage.Pick("Tự động chiến đấu", "Auto battle"),
        "iron_blade" => GameLanguage.Pick("Kiếm sắt", "Iron Blade"),
        "ember_blade" => GameLanguage.Pick("Kiếm lửa", "Ember Blade"),
        "wind_ring" => GameLanguage.Pick("Nhẫn gió", "Wind Ring"),
        "storm_ring" => GameLanguage.Pick("Nhẫn bão", "Storm Ring"),
        _ => WaveDrops.Name(id) ?? id.Replace('_', ' ')
    };

    private static Sprite SpriteAt(string path)
    {
        var sprites = Resources.LoadAll<Sprite>(path);
        return sprites.Length > 0 ? sprites[0] : null;
    }

    private static RectTransform Rect(string name, RectTransform parent, float x, float y, float w, float h)
    {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.gameObject.layer = parent.gameObject.layer;
        rect.SetParent(parent, false);
        rect.sizeDelta = new Vector2(w, h);
        rect.anchoredPosition = new Vector2(x, y);
        return rect;
    }

    private TMP_Text Label(RectTransform parent, string name, float x, float y, float w, float h, int size)
    {
        var text = Rect(name, parent, x, y, w, h).gameObject.AddComponent<TextMeshProUGUI>();
        text.font = font;
        text.fontSize = size;
        text.alignment = TextAlignmentOptions.Center;
        text.enableAutoSizing = true;
        text.fontSizeMax = size;
        text.fontSizeMin = 10;
        text.raycastTarget = false;
        return text;
    }
}
