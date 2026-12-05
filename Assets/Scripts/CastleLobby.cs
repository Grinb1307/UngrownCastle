using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UngrownCastle.Wave;

public sealed class CastleLobby : MonoBehaviour
{
    private CastleUpgrades castle;
    private WaveSpawner waves;
    private Canvas canvas;
    private RectTransform root, slots, modal, panel;
    private Font font;
    private Sprite wood;
    private Text waveLabel;
    private Image progress;
    private readonly List<RectTransform> markers = new();
    private int selectedSlot;
    private Heroes selectedHero;
    private bool treasureOpen;
    private static readonly Color Ink = new(.16f, .11f, .09f, .98f);
    private static readonly Color Leather = new(.36f, .25f, .16f);
    private static readonly Color Gold = new(.96f, .78f, .37f);
    private Player Owner => castle.Owner;

    public void Initialize(CastleUpgrades owner)
    {
        castle = owner;
        waves = owner.GetComponent<WaveSpawner>();
        if (waves == null) waves = FindFirstObjectByType<WaveSpawner>();
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        wood = Resources.Load<Sprite>("meenu_large_wood_board");
        var obj = new GameObject("Castle lobby controls", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster));
        obj.transform.SetParent(transform, false);
        root = (RectTransform)obj.transform;
        canvas = obj.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 40;
        var scaler = obj.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, 720);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        slots = Rect("Hero slots", root);
        Stretch(slots);
        var bar = Box("Wave progress", root, Ink);
        bar.anchorMin = bar.anchorMax = bar.pivot = new Vector2(1, 1);
        bar.anchoredPosition = new Vector2(-120, -62);
        bar.sizeDelta = new Vector2(430, 30);
        var fill = Box("Cleared", bar, new Color(.34f, .51f, .25f));
        Stretch(fill);
        progress = fill.GetComponent<Image>();
        progress.raycastTarget = bar.GetComponent<Image>().raycastTarget = false;
        waveLabel = Label(bar, "", 20);

    }

    private static RectTransform Rect(string title, Transform parent)
    {
        var r = (RectTransform)new GameObject(title, typeof(RectTransform)).transform;
        r.SetParent(parent, false);
        return r;
    }

    private static void Stretch(RectTransform r)
    {
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = r.offsetMax = Vector2.zero;
    }

    private static void Place(RectTransform r, float x, float y, float width, float height)
    {
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 1);
        r.anchoredPosition = new Vector2(x, -y);
        r.sizeDelta = new Vector2(width, height);
    }

    private static RectTransform Box(string name, Transform parent, Color color)
    {
        var r = Rect(name, parent);
        r.gameObject.AddComponent<Image>().color = color;
        return r;
    }

    private Text Label(RectTransform parent, string value, int size)
    {
        var r = Rect("Label", parent);
        Stretch(r);
        var t = r.gameObject.AddComponent<Text>();
        t.font = font;
        t.fontSize = size;
        t.text = value;
        t.color = Color.white;
        t.alignment = TextAnchor.MiddleCenter;
        t.raycastTarget = false;
        return t;
    }

    private RectTransform Button(RectTransform parent, string name, float x, float y, float w, float h,
        Action click, bool enabled = true)
    {
        var r = Box(name, parent, Leather);
        Place(r, x, y, w, h);
        var button = r.gameObject.AddComponent<Button>();
        button.targetGraphic = r.GetComponent<Image>();
        button.interactable = enabled;
        button.onClick.AddListener(() => click());
        Label(r, name, 19);
        return r;
    }

    private void LateUpdate()
    {
        if (!canvas) return;
        var gm = GameManager._i;
        bool battle = waves && waves.IsWaveRunning;
        bool treasures = gm && gm.isTreasureActive && !battle;
        if (treasures && !treasureOpen) ShowInventory();
        if (!treasures && treasureOpen) Close();
        bool otherPanel = gm && (gm.isInventoryActive || gm.isCalendarActive || gm.isPlayerSkillsActive || gm.isPause);
        canvas.sortingOrder = otherPanel || (Round1Settings.Instance && Round1Settings.Instance.IsOpen) ? -1 : 40;
        slots.gameObject.SetActive(!battle);
        if (battle && modal) Close();
        var bar = (RectTransform)progress.transform.parent;
        bool dropped = waves && !string.IsNullOrEmpty(waves.LastLoot);
        bar.gameObject.SetActive(battle || (dropped && !modal && slots.gameObject.activeSelf));
        if (bar.gameObject.activeSelf)
        {
            progress.rectTransform.anchorMax = new Vector2(battle ? waves.Progress : 1, 1);
            waveLabel.text = battle ? $"Wave {waves.CurrentWave}   {Mathf.RoundToInt(waves.Progress * 100)}%"
                : $"Boss treasure  •  {HeroMarket.ItemName(waves.LastLoot)}";
        }
        if (!slots.gameObject.activeSelf || !Camera.main) return;
        int capacity = DefenseProgression.HeroCapacity(Owner.CastlePurchases);
        while (markers.Count < capacity)
        {
            int i = markers.Count;
            var r = Box($"Hero slot {i + 1}", slots, new Color(1, 1, 1, .22f));
            var outline = r.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(.17f, .12f, .09f, .8f);
            outline.effectDistance = new Vector2(2, -2);
            var button = r.gameObject.AddComponent<Button>();
            button.targetGraphic = r.GetComponent<Image>();
            button.onClick.AddListener(() => OpenSlot(i));
            markers.Add(r);
        }
        var cam = Camera.main;
        for (int i = 0; i < markers.Count; i++)
        {
            var center = castle.Garrison.SlotCenter(i);
            Vector2 point = cam.WorldToScreenPoint(center);
            float side = Mathf.Abs(cam.WorldToScreenPoint(center + Vector3.right * .66f).x - point.x);
            markers[i].sizeDelta = Vector2.one * side / canvas.scaleFactor;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(slots, point, null, out var local);
            markers[i].anchoredPosition = local;
        }
    }

    private void OpenSlot(int slot)
    {
        selectedSlot = slot;
        var owned = Owner.AtSlot(slot);
        if (owned != null)
        {
            foreach (var hero in castle.Garrison.Roster)
                if (hero && hero.name == owned.id) { ShowDetail(hero); return; }
        }
        ShowList();
    }

    private void Close()
    {
        if (modal) { modal.gameObject.SetActive(false); Destroy(modal.gameObject); }
        modal = null;
        if (treasureOpen && GameManager._i) GameManager._i.TreasurePanelOff();
        treasureOpen = false;
    }

    private void Window(string title, int width, int height, bool right, Action back)
    {
        Close();
        modal = Box("Lobby overlay", root, new Color(0, 0, 0, .62f));
        Stretch(modal);
        panel = Box(title, modal, wood ? Color.white : Ink);
        if (wood) panel.GetComponent<Image>().sprite = wood;
        panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(right ? 1 : .5f, .5f);
        panel.anchoredPosition = new Vector2(right ? -22 : 0, 0);
        panel.sizeDelta = new Vector2(width, height);
        var header = Box("Header", panel, Ink);
        Place(header, 18, 18, width - 36, 48);
        Label(header, title, 26).color = Gold;
        Button(panel, "×", width - 72, 20, 46, 44, back);
    }

    private void Portrait(RectTransform parent, Heroes hero, float x, float y, float side)
    {
        var parts = hero.GetComponentsInChildren<SpriteRenderer>();
        Array.Sort(parts, (a, b) => a.sortingOrder.CompareTo(b.sortingOrder));
        Bounds bounds = default;
        bool first = true;
        foreach (var part in parts)
        {
            if (!part.enabled || !part.sprite) continue;
            if (first) bounds = part.bounds;
            else bounds.Encapsulate(part.bounds);
            first = false;
        }
        if (first) return;
        float fit = side / Mathf.Max(.01f, Mathf.Max(bounds.size.x, bounds.size.y));
        var portrait = Rect("Portrait", parent);
        Place(portrait, x, y, side, side);
        foreach (var part in parts)
        {
            if (!part.enabled || !part.sprite) continue;
            var r = Box(part.name, portrait, part.color);
            var scale = part.transform.lossyScale;
            r.sizeDelta = Vector2.Scale(part.sprite.bounds.size, new Vector2(Mathf.Abs(scale.x), Mathf.Abs(scale.y))) * fit;
            r.anchoredPosition = (Vector2)(part.bounds.center - bounds.center) * fit;
            r.localRotation = part.transform.rotation;
            r.localScale = new Vector3((part.flipX ? -1 : 1) * Mathf.Sign(scale.x),
                (part.flipY ? -1 : 1) * Mathf.Sign(scale.y), 1);
            var image = r.GetComponent<Image>();
            image.sprite = part.sprite;
            image.raycastTarget = false;
        }
    }

    private void ShowList()
    {
        Window("Heroes", 470, 620, true, Close);
        var viewport = Box("Hero list", panel, Ink);
        Place(viewport, 20, 78, 430, 520);
        viewport.gameObject.AddComponent<RectMask2D>();
        var scroll = viewport.gameObject.AddComponent<ScrollRect>();
        var content = Rect("Heroes", viewport);
        Place(content, 0, 0, 430, castle.Garrison.Roster.Count * 68);
        scroll.viewport = viewport;
        scroll.content = content;
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 36;
        int i = 0;
        foreach (var hero in castle.Garrison.Roster)
        {
            if (!hero) continue;
            var owned = Owner.OwnedHero(hero.name) != null;
            string price = owned ? "Owned" : $"{HeroMarket.Price(hero.name)} G";
            var row = Button(content, hero.name, 4, 2 + i++ * 68, 420, 62, () => ShowDetail(hero));
            Portrait(row, hero, 8, 4, 54);
            var tag = Rect("Price", row);
            Place(tag, 317, 0, 96, 62);
            Label(tag, price, 17).color = Gold;
        }
        scroll.verticalNormalizedPosition = 1;
    }

    private void ShowDetail(Heroes hero)
    {
        selectedHero = hero;
        var owned = Owner.OwnedHero(hero.name);
        Window(hero.name, 690, 390, false, Owner.AtSlot(selectedSlot) == null ? ShowList : Close);
        Portrait(panel, hero, 38, 80, 106);
        var info = Box("Hero information", panel, Ink);
        Place(info, 180, 83, 484, 170);
        float damage = hero.BaseAttack * (owned?.DamageMultiplier ?? 1);
        float speed = hero.BaseSpeed * (owned?.SpeedMultiplier ?? 1);
        Label(info, $"{hero.Elements}    •    {damage:0.#} ATK    •    {speed:0.##} attacks/s\n" +
            $"{hero.ManaCost:0} MP    •    {hero.RechargeSeconds:0.#} s recharge\n\n{HeroMarket.Technique(hero.name)}", 19);
        Button(panel, "Weapon\n" + HeroMarket.ItemName(owned?.weapon), 26, 268, 310, 88,
            () => ShowGear(true), owned != null);
        Button(panel, "Charm\n" + HeroMarket.ItemName(owned?.charm), 350, 268, 312, 88,
            () => ShowGear(false), owned != null);
        if (owned == null)
        {
            int price = HeroMarket.Price(hero.name);
            Button(panel, $"Hire\n{price} G", 28, 185, 135, 66, () =>
            {
                if (Owner.Recruit(hero.name, selectedSlot)) Close();
            }, price >= 0 && Owner.Coin >= price);
        }
    }

    private void ShowGear(bool weapon)
    {
        Window(weapon ? "Choose weapon" : "Choose charm", 540, 370, false, () => ShowDetail(selectedHero));
        for (int i = 0; i < 2; i++)
        {
            string id = HeroMarket.Treasures[(weapon ? 0 : 2) + i];
            int available = Owner.Available(id);
            Button(panel, $"{HeroMarket.ItemName(id)}    ×{available}", 28, 85 + 74 * i, 484, 62, () =>
            {
                if (Owner.Equip(selectedHero.name, weapon, id)) ShowDetail(selectedHero);
            }, available > 0);
        }
        Button(panel, "Unequip", 145, 252, 250, 62, () =>
        {
            Owner.Equip(selectedHero.name, weapon, null);
            ShowDetail(selectedHero);
        });
    }

    private void ShowInventory()
    {
        Window("Treasure", 550, 460, false, Close);
        treasureOpen = true;
        int row = 0;
        foreach (string id in HeroMarket.Treasures)
        {
            var item = Box(id, panel, Ink);
            Place(item, 26, 86 + row++ * 80, 498, 68);
            Label(item, $"{HeroMarket.ItemName(id)}    ×{Owner.GetItemCount(id)}\n{Owner.Available(id)} available", 18);
        }
    }
}
