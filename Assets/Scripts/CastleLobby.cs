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
    private RectTransform root, slots, manaBars, modal, panel;
    private Font font;
    private Sprite wood;
    private Text waveLabel;
    private Image progress;
    private RectTransform waveBar, hpBar, mpBar;
    private readonly List<RectTransform> markers = new();
    private readonly List<RectTransform> manaBarRoots = new();
    private readonly List<Image> manaBarFills = new();
    private int selectedSlot;
    private Heroes selectedHero;
    private static readonly Color Ink = new(.16f, .11f, .09f, .98f);
    private static readonly Color Leather = new(.36f, .25f, .16f);
    private static readonly Color Gold = new(.96f, .78f, .37f);
    private static readonly Color ManaCharging = new(.20f, .68f, .98f, .96f);
    private static readonly Color ManaReady = new(.45f, .95f, 1f, 1f);
    private static readonly Color ManaPassive = new(.62f, .70f, .78f, .75f);
    public static CastleLobby Instance { get; private set; }
    public bool IsModalOpen => modal != null;
    public static bool IsLobbyModeActive => Instance != null &&
        (Instance.modal != null || (Instance.slots != null && Instance.slots.gameObject.activeSelf));

    private static readonly Color ManaInsufficient = new(.36f, .44f, .58f, .92f);
    private Player Owner => castle.Owner;

    public void Initialize(CastleUpgrades owner, Image levelBar)
    {
        Instance = this;
        castle = owner;
        waves = owner.GetComponent<WaveSpawner>();
        if (waves == null) waves = FindFirstObjectByType<WaveSpawner>();
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        wood = LoadArtwork("meenu_large_wood_board");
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
        manaBars = Rect("Hero mana bars", root);
        Stretch(manaBars);
        var status = levelBar.transform.parent.parent;
        hpBar = (RectTransform)status.Find("Blackbar_HP");
        mpBar = (RectTransform)status.Find("Blackbar_MP");
        Sprite levelBarSprite = levelBar.sprite;
        waveBar = Box("Wave progress", status, Color.black);
        waveBar.anchorMin = waveBar.anchorMax = ((RectTransform)status).pivot;
        waveBar.pivot = new Vector2(0, 1);
        waveBar.gameObject.SetActive(false);
        var background = waveBar.GetComponent<Image>();
        background.sprite = levelBarSprite;
        var fill = Box("Cleared", waveBar, levelBarSprite ? Color.white : new Color(.44f, .8f, .12f));
        Stretch(fill);
        progress = fill.GetComponent<Image>();
        progress.sprite = levelBarSprite;
        progress.type = Image.Type.Filled;
        progress.fillMethod = Image.FillMethod.Horizontal;
        progress.fillOrigin = (int)Image.OriginHorizontal.Left;
        progress.fillAmount = 0;
        progress.raycastTarget = background.raycastTarget = false;
        waveLabel = Label(waveBar, "", 26);
        var outline = waveLabel.gameObject.AddComponent<Outline>();
        outline.effectColor = Color.black;
        outline.effectDistance = new Vector2(1, -1);
        if (waves) waves.WaveCleared += ShowWaveResult;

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
        bool otherPanel = gm && (gm.isInventoryActive || gm.isCalendarActive || gm.isPlayerSkillsActive || gm.isPause);
        canvas.sortingOrder = otherPanel || (Round1Settings.Instance && Round1Settings.Instance.IsOpen) ? -1 : 40;
        slots.gameObject.SetActive(!battle);
        if (battle && modal) Close();
        waveBar.gameObject.SetActive(battle);
        if (battle)
        {
            AlignWaveBar();
            progress.fillAmount = waves.Progress;
            waveLabel.text = $"Wave {waves.CurrentWave}   {Mathf.RoundToInt(progress.fillAmount * 100)}%";
        }

        UpdateHeroManaBars(otherPanel);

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
            float side = Mathf.Abs(cam.WorldToScreenPoint(center + Vector3.right * .79f).x - point.x);
            markers[i].sizeDelta = Vector2.one * side / canvas.scaleFactor;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(slots, point, null, out var local);
            markers[i].anchoredPosition = local;
        }
    }

    private void UpdateHeroManaBars(bool otherPanel)
    {
        if (!manaBars) return;
        bool show = !otherPanel && modal == null && Camera.main != null && castle != null && castle.Garrison != null;
        manaBars.gameObject.SetActive(show);
        if (!show) return;

        int maxSlots = DefenseProgression.MaxHeroes;
        while (manaBarRoots.Count < maxSlots)
        {
            int idx = manaBarRoots.Count;
            var barBg = Box($"Hero mana {idx + 1}", manaBars, new Color(0.05f, 0.08f, 0.14f, 0.90f));
            barBg.GetComponent<Image>().raycastTarget = false;
            var outline = barBg.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.95f);
            outline.effectDistance = new Vector2(1f, -1f);

            var fillRect = Box("Fill", barBg, ManaCharging);
            fillRect.anchorMin = new Vector2(0.04f, 0.14f);
            fillRect.anchorMax = new Vector2(0.96f, 0.86f);
            fillRect.offsetMin = fillRect.offsetMax = Vector2.zero;
            var fillImg = fillRect.GetComponent<Image>();
            fillImg.raycastTarget = false;

            manaBarRoots.Add(barBg);
            manaBarFills.Add(fillImg);
        }

        var cam = Camera.main;
        float scaleFactor = Mathf.Max(0.01f, canvas.scaleFactor);
        for (int i = 0; i < maxSlots; i++)
        {
            Heroes hero = castle.Garrison.GetOccupant(i);
            bool active = hero != null && hero.gameObject.activeInHierarchy;
            manaBarRoots[i].gameObject.SetActive(active);
            if (!active) continue;

            Vector3 barWorld = castle.Garrison.SlotCenter(i) + Vector3.down * 0.44f;
            Vector2 screenPos = cam.WorldToScreenPoint(barWorld);
            float widthPx = Mathf.Abs(cam.WorldToScreenPoint(barWorld + Vector3.right * 0.72f).x - screenPos.x);
            float barWidth = Mathf.Clamp(widthPx / scaleFactor, 38f, 92f);
            float barHeight = Mathf.Clamp(barWidth * 0.16f, 7f, 11f);

            manaBarRoots[i].sizeDelta = new Vector2(barWidth, barHeight);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(manaBars, screenPos, null, out var local);
            manaBarRoots[i].anchoredPosition = local;

            float ratio = hero.HasActiveSkill ? hero.ManaRatio : 1f;
            var fillRectTransform = manaBarFills[i].rectTransform;
            fillRectTransform.anchorMin = new Vector2(0.04f, 0.14f);
            fillRectTransform.anchorMax = new Vector2(0.04f + 0.92f * ratio, 0.86f);
            fillRectTransform.offsetMin = fillRectTransform.offsetMax = Vector2.zero;
            if (!hero.HasActiveSkill)
            {
                manaBarFills[i].color = ManaPassive;
            }
            else if (hero.IsManaFull())
            {
                if (hero.HasEnoughCastleMana())
                {
                    float pulse = 0.82f + 0.18f * Mathf.Sin(Time.unscaledTime * 7f);
                    manaBarFills[i].color = Color.Lerp(ManaCharging, ManaReady, pulse);
                }
                else
                {
                    manaBarFills[i].color = ManaInsufficient;
                }
            }
            else
            {
                manaBarFills[i].color = ManaCharging;
            }
        }
    }

    private void AlignWaveBar()
    {
        var status = waveBar.parent;
        Vector2 left = status.InverseTransformPoint(hpBar.TransformPoint(hpBar.rect.min));
        Vector2 right = status.InverseTransformPoint(mpBar.TransformPoint(
            new Vector2(mpBar.rect.xMax, mpBar.rect.yMin)));
        waveBar.anchoredPosition = new Vector2(left.x, Mathf.Min(left.y, right.y) - 6f);
        waveBar.sizeDelta = new Vector2(right.x - left.x, 38f);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (waves) waves.WaveCleared -= ShowWaveResult;
        if (waveBar) Destroy(waveBar.gameObject);
    }

    public void CloseModal() => Close();

    private void ShowWaveResult(WaveResult result)
    {
        bool levelUp = result.Level > result.PreviousLevel;
        string rewards = $"<color=#FFCF67>+{result.Gold:N0} gold</color>     <color=#B6EF67>+{result.Experience:N0} XP</color>";
        if (levelUp) rewards += $"\nLevel up!   {result.PreviousLevel} → {result.Level}";
        if (result.Loot != null) rewards += $"\nBoss treasure: {HeroMarket.ItemName(result.Loot)}";

        int bodyHeight = 88 + (levelUp ? 38 : 0) + (result.Loot != null ? 50 : 0);
        Window($"Wave {result.Wave} cleared!", 540, bodyHeight + 180, false, Close);
        var body = Box("Wave rewards", panel, Ink);
        Place(body, 26, 82, 488, bodyHeight);
        Label(body, rewards, 23).lineSpacing = 1.2f;
        Button(panel, "Continue", 165, bodyHeight + 98, 210, 56, Close);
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
            var local = part.sprite.bounds;
            // Prefab assets have no scene renderer bounds. Project the sprite corners directly.
            for (int corner = 0; corner < 4; corner++)
            {
                var point = new Vector3((corner & 1) == 0 ? local.min.x : local.max.x,
                    (corner & 2) == 0 ? local.min.y : local.max.y, 0);
                if (part.flipX) point.x *= -1;
                if (part.flipY) point.y *= -1;
                var world = part.transform.TransformPoint(point);
                if (first && corner == 0) bounds = new Bounds(world, Vector3.zero);
                else bounds.Encapsulate(world);
            }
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
            Vector3 center = part.sprite.bounds.center;
            if (part.flipX) center.x *= -1;
            if (part.flipY) center.y *= -1;
            r.anchoredPosition = (Vector2)(part.transform.TransformPoint(center) - bounds.center) * fit;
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
        Window(hero.name, 802, 468, false, Owner.AtSlot(selectedSlot) == null ? ShowList : Close);
        Button(panel, "Inspect", 604, 20, 102, 44, () =>
        {
            Window(hero.name, 390, 398, false, () => ShowDetail(hero));
            Portrait(panel, hero, 60, 94, 260);
        });
        var portrait = Box("Hero portrait", panel, Leather);
        Place(portrait, 24, 84, 176, 245);
        Artwork(portrait, "Treasure_Assets/Treasure_Assets/pedestal_1", 25, 124, 126, 52);
        Portrait(portrait, hero, 22, 14, 132);
        var level = Rect("Level and element", portrait);
        Place(level, 6, 166, 164, 70);
        Label(level, $"<color=#AAED57><b>LV {owned?.Level ?? 1}</b></color>\n{(hero.Elements == HeroElement.None ? "Physical" : hero.Elements.ToString())}", 21);

        var info = Box("Combat and skill", panel, Ink);
        Place(info, 214, 84, 564, 245);
        Artwork(info, "crossed_swords_transparent", 15, 12, 48, 48);
        var skill = Rect("Technique", info);
        Place(skill, 76, 8, 470, 88);
        var description = Label(skill, $"<color=#B6EF67>{hero.SkillDetails}</color>", 20);
        description.alignment = TextAnchor.MiddleLeft;
        var stats = Rect("Combat stats", info);
        Place(stats, 24, 100, 515, 136);
        float damage = hero.BaseAttack * (owned?.DamageMultiplier ?? 1);
        float speed = hero.BaseSpeed * (owned?.SpeedMultiplier ?? 1);
        var summary = Label(stats,
            $"<color=#FFCF67>Attack</color>  {damage:0.#}     <color=#FFCF67>Speed</color>  {speed:0.##}/s     <color=#FFCF67>Range</color>  {hero.Range:0.#}\n" +
            $"<color=#FF9D7A>Critical</color>  {hero.CritChance:P0}   ×{hero.CritMultiplier:0.#}\n" +
            $"<color=#71D6FF>Mana</color>  {hero.ManaCost:0} MP     <color=#71D6FF>Recharge</color>  {hero.RechargeSeconds:0.#} s", 20);
        summary.alignment = TextAnchor.MiddleLeft;

        var weapon = DetailAction("Weapon", 24, 96, () => ShowGear(true), owned != null);
        var charm = DetailAction("Charm", 124, 96, () => ShowGear(false), owned != null);
        Artwork(weapon, "Treasure_Assets/Treasure_Assets/Angular Dark Sword Silhouette", 30, 5, 36, 36);
        Artwork(charm, "Treasure_Assets/Treasure_Assets/equipment_icon_2", 30, 5, 36, 36);
        DetailAction("Swap", 224, 92, () => ShowSwap(hero), owned != null);
        bool hasActiveSkill = hero.HasActiveSkill;
        DetailAction(owned?.autoSkill == true ? "AI • Auto" : "AI • Manual", 325, 120, () =>
        {
            Owner.ToggleAutoSkill(hero.name);
            ShowDetail(hero);
        }, owned != null && hasActiveSkill);
        DetailAction("Equipment", 450, 140, () =>
        {
            Window("Equipment", 520, 300, false, () => ShowDetail(hero));
            Button(panel, HeroMarket.ItemName(owned.weapon), 30, 90, 460, 70, () => ShowGear(true));
            Button(panel, HeroMarket.ItemName(owned.charm), 30, 170, 460, 70, () => ShowGear(false));
        }, owned != null);
        long price = owned?.UpgradePrice ?? HeroMarket.Price(hero.name);
        DetailAction(owned == null ? $"Hire\n{price} G" : $"LV UP\n{price} G", 598, 180, () =>
        {
            if (owned == null)
            {
                if (Owner.Recruit(hero.name, selectedSlot)) Close();
            }
            else if (Owner.LevelHero(hero.name)) ShowDetail(hero);
        }, Owner.Coin >= price);
    }

    private RectTransform DetailAction(string caption, float x, float width, Action action, bool enabled)
    {
        var r = Button(panel, caption, x, 350, width, 85, action, enabled);
        var bg = r.GetComponent<Image>();
        bg.sprite = LoadArtwork("Menu_small_wood_board");
        if (bg.sprite) bg.color = Color.white;
        var text = r.GetComponentInChildren<Text>();
        text.fontStyle = FontStyle.Bold;
        text.color = Gold;
        text.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(1, -2);
        if (caption == "Weapon" || caption == "Charm") text.rectTransform.offsetMax = new Vector2(0, -36);
        return r;
    }

    private static Sprite LoadArtwork(string resource)
    {
        var sprites = Resources.LoadAll<Sprite>(resource);
        return sprites.Length > 0 ? sprites[0] : null;
    }

    private static void Artwork(RectTransform parent, string resource, float x, float y, float w, float h)
    {
        var sprite = LoadArtwork(resource);
        if (!sprite) return;
        var r = Box(sprite.name, parent, Color.white);
        Place(r, x, y, w, h);
        var image = r.GetComponent<Image>();
        image.sprite = sprite;
        image.preserveAspect = true;
        image.raycastTarget = false;
    }

    private void ShowSwap(Heroes hero)
    {
        int count = DefenseProgression.HeroCapacity(Owner.CastlePurchases);
        Window("Choose castle slot", 550, 120 + 72 * ((count + 2) / 3), false, () => ShowDetail(hero));
        for (int i = 0; i < count; i++)
        {
            int slot = i;
            var current = Owner.AtSlot(slot);
            Button(panel, $"{slot + 1}   {current?.id ?? "Empty"}", 22 + i % 3 * 170,
                82 + i / 3 * 72, 160, 62, () => { Owner.MoveHero(hero.name, slot); Close(); }, current?.id != hero.name);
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
        int row = 0;
        foreach (string id in HeroMarket.Treasures)
        {
            var item = Box(id, panel, Ink);
            Place(item, 26, 86 + row++ * 80, 498, 68);
            Label(item, $"{HeroMarket.ItemName(id)}    ×{Owner.GetItemCount(id)}\n{Owner.Available(id)} available", 18);
        }
    }
}
