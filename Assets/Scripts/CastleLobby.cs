using System.Collections.Generic;
using System;
using UnityEngine;
using UnityEngine.UI;
using UngrownCastle.Wave;

public sealed partial class CastleLobby : MonoBehaviour
{
    private CastleUpgrades castle;
    private WaveSpawner waves;
    private Canvas canvas;
    private RectTransform root, slots, manaBars, modal, panel;
    private Font font;
    private Sprite wood;
    private Text waveLabel;
    private RectTransform waveClip, waveFill;
    private RectTransform waveBar, hpBar, mpBar;
    private bool capturedActionButtonPositions;
    private Vector2 replayLobbyPos, battleButtonPos;
    private int selectedSlot;

    private bool treasureOpen;
    private Action refreshWindow;

    private void RefreshLanguage()
    {
        if (guideOverlay)
        {
            if (step < 0) ShowChoice();
            else ShowStep(step);
        }
        if (modal) refreshWindow?.Invoke();
        if (skipPopup && skipPopupRemaining > 0f) OpenSkipWavePopup(skipPopupRemaining);
    }
    private readonly List<RectTransform> manaBarRoots = new();
    private readonly List<Image> manaBarFills = new();
    private static readonly Color Ink = new(.16f, .11f, .09f, .98f);
    private static readonly Color Leather = new(.36f, .25f, .16f);
    private static readonly Color Gold = new(.96f, .78f, .37f);
    private static readonly Color ManaCharging = new(.20f, .68f, .98f, .96f);
    private static readonly Color ManaReady = new(.45f, .95f, 1f, 1f);
    private static readonly Color ManaPassive = new(.62f, .70f, .78f, .75f);
    public static CastleLobby Instance { get; private set; }
#if UNITY_EDITOR
    // Script reload clears runtime button listeners without running Awake/Start again.
    // Rebuild the lobby only if this is an existing Play Mode scene, never mid-wave.
    [UnityEditor.Callbacks.DidReloadScripts]
    private static void RestoreLobbyAfterScriptReload()
    {
        if (!UnityEditor.EditorApplication.isPlaying || Instance) return;
        var lobby = FindFirstObjectByType<CastleLobby>();
        if (!lobby || !lobby.waves || lobby.waves.IsWaveRunning) return;
        int index = lobby.gameObject.scene.buildIndex;
        if (index < 0) return;
        UnityEngine.SceneManagement.SceneManager.LoadScene(index);
    }
#endif

    public bool IsModalOpen => modal != null;
    public static bool IsLobbyModeActive => Instance != null &&
        (Instance.modal != null || (Instance.slots != null && Instance.slots.gameObject.activeSelf));

    private static readonly Color ManaInsufficient = new(.36f, .44f, .58f, .92f);
    private Player Owner => castle.Owner;

    public void Initialize(CastleUpgrades owner, Image levelBar)
    {
        Instance = this;
        castle = owner;
        GameLanguage.Changed += RefreshLanguage;
        // Older open scenes shared one rectangle between the title and Review.
        if (castle.heroBanner && castle.heroBanner.name == "btn_rectangle_01_n_brown")
            castle.heroBanner = null;
        if (!castle.heroBanner) castle.heroBanner = Resources.Load<Sprite>("HeroHeaderFlag");
        if (!castle.reviewButton) castle.reviewButton = Resources.Load<Sprite>("HeroReviewButton");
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
        slots = castle.heroSlots;
        if (slots)
        {
            for (int i = 0; i < slots.childCount; i++)
            {
                int index = i;
                var button = slots.GetChild(i).GetComponent<Button>();
                button.onClick.AddListener(() => OpenSlot(index));
            }
        }
        else Debug.LogError("Castle is missing the Hero Slots canvas reference.", castle);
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
        background.type = Image.Type.Sliced;
        background.pixelsPerUnitMultiplier = 3f;
        background.raycastTarget = false;

        // Keep the sprite's bevel at a fixed width and reveal the same silhouette from the left.
        waveClip = Rect("Wave fill mask", waveBar);
        Stretch(waveClip);
        waveClip.gameObject.AddComponent<RectMask2D>();
        waveFill = Box("Cleared", waveClip, levelBar.color);
        Stretch(waveFill);
        waveFill.anchorMax = Vector2.up;
        waveFill.pivot = new Vector2(0, .5f);
        var green = waveFill.GetComponent<Image>();
        green.sprite = levelBarSprite;
        green.type = background.type;
        green.pixelsPerUnitMultiplier = background.pixelsPerUnitMultiplier;
        green.raycastTarget = false;
        waveLabel = Label(waveBar, "", 26);
        var outline = waveLabel.gameObject.AddComponent<Outline>();
        outline.effectColor = Color.black;
        outline.effectDistance = new Vector2(1, -1);
        if (waves)
        {
            waves.WaveStarted += OnWaveStarted;
            waves.WaveEnded += ShowWaveResult;
            waves.SkipWaveStarted += ShowSkipWaveBanner;
        }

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
        r.anchorMin = new Vector2(-0.5f, -0.5f);
        r.anchorMax = new Vector2(1.5f, 1.5f);
        r.offsetMin = r.offsetMax = Vector2.zero;
        r.localScale = Vector3.one * 0.5f;
        var t = r.gameObject.AddComponent<Text>();
        t.font = font;
        t.fontSize = size * 2;
        t.text = value;
        t.color = Color.white;
        t.alignment = TextAnchor.MiddleCenter;
        t.raycastTarget = false;
        return t;
    }

    private void StatRow(RectTransform parent, float x, float y, float width, float height, string caption, string value, string captionHex)
    {
        var row = Box("Stat", parent, new Color(0f, 0f, 0f, 0.22f));
        row.GetComponent<Image>().raycastTarget = false;
        Place(row, x, y, width, height);

        var leftRect = Rect("Caption", row);
        Place(leftRect, 10f, 0f, width * 0.5f - 12f, height);
        HeroDetailLabel(leftRect, $"<color={captionHex}>{caption}</color>", 20);

        var rightRect = Rect("Value", row);
        Place(rightRect, width * 0.5f + 2f, 0f, width * 0.5f - 12f, height);
        HeroDetailLabel(rightRect, $"<b>{value}</b>", 20, TextAnchor.MiddleRight);
    }

    private RectTransform Button(RectTransform parent, string name, float x, float y, float w, float h,
        Action click, bool enabled = true, bool showLabel = true)
    {
        var r = Box(name, parent, Leather);
        Place(r, x, y, w, h);
        var button = r.gameObject.AddComponent<Button>();
        button.targetGraphic = r.GetComponent<Image>();
        button.interactable = enabled;
        button.onClick.AddListener(() => click());
        if (showLabel) Label(r, name, 19);
        return r;
    }

    private void LateUpdate()
    {
        if (!canvas) return;
        var gm = GameManager._i;
        bool battle = waves && waves.IsWaveRunning;
        bool otherPanel = gm && (gm.isInventoryActive || gm.isCalendarActive || gm.isPlayerSkillsActive || gm.isPause);
        canvas.sortingOrder = otherPanel || (Round1Settings.Instance && Round1Settings.Instance.IsOpen) ? -1 : 40;
        if (guideOverlay)
        {
            canvas.sortingOrder = 300;
            PositionGuide();
        }
        if (slots) slots.gameObject.SetActive(!battle);
        bool hideBattleButton = battle || (waves && waves.IsAwaitingContinue);
        if (castle && castle.BattleButton)
        {
            if (!capturedActionButtonPositions && castle.ReplayButton)
            {
                battleButtonPos = ((RectTransform)castle.BattleButton.transform).anchoredPosition;
                replayLobbyPos = ((RectTransform)castle.ReplayButton.transform).anchoredPosition;
                capturedActionButtonPositions = true;
            }
            castle.BattleButton.gameObject.SetActive(!hideBattleButton);
            if (capturedActionButtonPositions && castle.ReplayButton)
            {
                ((RectTransform)castle.ReplayButton.transform).anchoredPosition =
                    hideBattleButton ? battleButtonPos : replayLobbyPos;
            }
        }
        if (battle && modal) Close();
        waveBar.gameObject.SetActive(battle);
        if (battle)
        {
            AlignWaveBar();
            float fraction = Mathf.Clamp01(waves.Progress);
            waveFill.sizeDelta = new Vector2(waveBar.rect.width, 0);
            waveClip.anchorMax = new Vector2(fraction, 1);
            string skipTag = waves.IsSkipWaveActive ? $"   +{waves.ActiveSkipWaves} SKIP" : "";
            waveLabel.text = $"{GameLanguage.Pick("Đợt", "Wave")} {waves.CurrentWave}   {Mathf.RoundToInt(fraction * 100)}%{skipTag}";
        }
        else
        {
            if (skipPopup) CloseSkipWavePopup();
            if (skipBanner) ClearSkipWaveBanner();
        }
        UpdateHeroManaBars(otherPanel);
        if (!slots || battle) return;
        int capacity = DefenseProgression.HeroCapacity(Owner.CastlePurchases);
        for (int i = 0; i < slots.childCount; i++)
            slots.GetChild(i).gameObject.SetActive(i < capacity);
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
        GameLanguage.Changed -= RefreshLanguage;
        if (guideOverlay) ReleaseGuide();
        CloseSkipWavePopup();
        ClearSkipWaveBanner();
        DisposeSkipResources();
        if (waves)
        {
            waves.WaveStarted -= OnWaveStarted;
            waves.WaveEnded -= ShowWaveResult;
            waves.SkipWaveStarted -= ShowSkipWaveBanner;
        }
        if (castle && castle.BattleButton) castle.BattleButton.gameObject.SetActive(true);
        if (capturedActionButtonPositions && castle && castle.ReplayButton)
            ((RectTransform)castle.ReplayButton.transform).anchoredPosition = replayLobbyPos;
        if (Instance == this) Instance = null;
        if (waveBar) Destroy(waveBar.gameObject);
    }

    public void CloseModal() => Close();

    private void ShowWaveResult(WaveResult result)
    {
        Close();
        var asset = Resources.Load<GameObject>("WaveClearPopup");
        if (!asset || !asset.TryGetComponent<WaveClearPopup>(out var prefab))
        {
            Debug.LogError("Missing Resources/WaveClearPopup prefab or component.", this);
            waves.ContinueAfterResult();
            return;
        }
        modal = Box("Lobby overlay", root, new Color(0.04f, 0.025f, 0.02f, 0.65f));
        Stretch(modal);
        var popup = Instantiate(prefab, modal, false);
        popup.name = "WaveClearPopup";
        popup.Show(result, waves.AutoAdvancePending, advance =>
        {
            Close();
            waves.ContinueAfterResult(advance);
        });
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
        refreshWindow = null;
        if (treasureOpen && GameManager._i) GameManager._i.TreasurePanelOff();
        treasureOpen = false;
    }

    private static void ApplyFrame(RectTransform target, Sprite sprite, float sliceScale = 0f)
    {
        if (!sprite) return;
        var image = target.GetComponent<Image>();
        image.sprite = sprite;
        image.color = Color.white;
        if (sliceScale > 0f && sprite.border != Vector4.zero)
        {
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = sliceScale;
        }
    }

    private void Window(string title, int width, int height, bool right, Action back, bool useHeroBanner = false)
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
        if (useHeroBanner)
        {
            float bannerWidth = Mathf.Min(344f, width - 160f);
            Place(header, (width - bannerWidth) / 2f, 3, bannerWidth, bannerWidth * 84f / 344f);
            ApplyFrame(header, castle.heroBanner);
            if (castle.heroBanner) header.GetComponent<Image>().color = castle.heroBannerTint;
        }
        else Place(header, 18, 18, width - 36, 48);
        var heading = Label(header, title, 26);
        heading.color = Gold;
        if (useHeroBanner) heading.rectTransform.offsetMin = new Vector2(0, 18);
        var close = Button(panel, "Close", width - 72, 14, 56, 56, back, showLabel: false);
        if (castle.closeIcon)
        {
            ApplyFrame(close, castle.closeIcon);
            close.GetComponent<Image>().preserveAspect = true;
        }
        else Label(close, "×", 22);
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
        Window(GameLanguage.Pick("Tướng", "Heroes"), 470, 620, true, Close, useHeroBanner: true);
        refreshWindow = ShowList;
        var viewport = Box("Hero list", panel, Ink);
        Place(viewport, 20, 84, 430, 514);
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
            var owned = Owner.OwnedHero(hero.name);
            string price = owned == null ? $"{GameLanguage.Number(HeroMarket.Price(hero.name))} G" : owned.slot >= 0 ? $"{GameLanguage.Pick("Ô", "Slot")} {owned.slot + 1}" : GameLanguage.Pick("Đã có", "Owned");
            var row = Button(content, GameLanguage.HeroName(hero.name), 4, 2 + i++ * 68, 420, 62, () => ShowDetail(hero));
            Portrait(row, hero, 8, 4, 54);
            var tag = Rect("Price", row);
            Place(tag, 317, 0, 96, 62);
            Label(tag, price, 17).color = Gold;
        }
        scroll.verticalNormalizedPosition = 1;
    }

    // Roster entries are prefabs. Older prefabs may have no serialized element.
    private static (string label, string icon) HeroBadge(string id, HeroElement elements)
    {
        string key = id.Replace("(Clone)", "").Replace(" ", "").ToLowerInvariant();
        string support = key switch
        {
            "whitemage" => "Cooldown",
            "militaryband(f)" or "militarybandf" => "Experience",
            "militaryband(m)" or "militarybandm" => "Gold",
            "defender" => "Defense",
            "smith" => "Repair",
            _ => null
        };
        if (support != null)
            return (GameLanguage.Pick("Hỗ trợ", "Support"), "HeroElements/" + support);

        HeroElement display = key switch
        {
            "hunter" or "elf" or "knight" or "archer" => HeroElement.None,
            "firemage" or "goblin" or "ignis" or "bazookaman" => HeroElement.Fire,
            "icemage" or "elizabeth" or "icesorceress" or "icesocceress" or "poseidon" => HeroElement.Ice,
            "assassin" or "assasin" or "lightningmage" or "zeus" => HeroElement.Lightning,
            "succubus" or "alchemist" or "tinker" or "rogue" => HeroElement.Poison,
            "druid" or "golemmaster" or "tinygiant" => HeroElement.Summon,
            "slinger" when elements == HeroElement.None => HeroElement.Summon,
            _ => elements
        };
        if (display.HasElement(HeroElement.Summon))
            return (HeroElementCounter.FormatElements(display), "HeroElements/Summon");
        foreach (var element in HeroElementExtensions.SingleElements)
            if (display.HasElement(element))
                return (HeroElementCounter.FormatElements(display), "HeroElements/" + element);
        return (GameLanguage.Pick("Vật lý", "Physical"), "crossed_swords_transparent");
    }

    private void ShowReview(Heroes hero)
    {
        Window(GameLanguage.HeroName(hero.name), 390, 398, false, () => ShowDetail(hero));
        refreshWindow = () => ShowReview(hero);
        Portrait(panel, hero, 60, 94, 260);
    }

    private void HeroDetailLabel(RectTransform parent, string value, int size, TextAnchor alignment = TextAnchor.MiddleLeft)
    {
        var label = Label(parent, value, size);
        label.alignment = alignment;
        // Label renders at double resolution on a half-scale transform.
        label.resizeTextMaxSize = label.fontSize;
        label.resizeTextMinSize = 30;
        label.resizeTextForBestFit = true;
        label.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(1, -2);
    }

    private void ShowDetail(Heroes hero)
    {
        var owned = Owner.OwnedHero(hero.name);
        Window(GameLanguage.HeroName(hero.name), 802, 468, false, Owner.AtSlot(selectedSlot) == null ? ShowList : Close, useHeroBanner: true);
        refreshWindow = () => ShowDetail(hero);
        var review = Button(panel, GameLanguage.Pick("Xem", "Review"), 610, 12, 108, 62, () => ShowReview(hero));
        ApplyFrame(review, castle.reviewButton);
        review.GetComponent<Image>().preserveAspect = true;
        var portrait = Box("Hero portrait", panel, Leather);
        ApplyFrame(portrait, castle.portraitFrame, 1.7f);
        Place(portrait, 24, 84, 176, 245);
        Artwork(portrait, "Treasure_Assets/Treasure_Assets/pedestal_1", 25, 124, 126, 52);
        Portrait(portrait, hero, 22, 14, 132);
        var level = Rect("Level and element", portrait);
        Place(level, 12, 173, 152, 58);
        var badge = HeroBadge(hero.name, hero.Elements);
        HeroDetailLabel(level, $"<color=#AAED57><b>{GameLanguage.Pick("Cấp", "LV")} {owned?.Level ?? 1}/{HeroPlacement.MaxLevel}</b></color>\n{badge.label}", 21, TextAnchor.MiddleCenter);

        var info = Box("Combat and skill", panel, Ink);
        ApplyFrame(info, castle.heroInfoFrame);
        Place(info, 214, 84, 564, 245);


        var skillHeader = Box("Skill header", info, new Color(0f, 0f, 0f, 0.24f));
        skillHeader.GetComponent<Image>().raycastTarget = false;
        Place(skillHeader, 30, 24, 504, 66);
        Artwork(info, badge.icon, 38, 33, 48, 48);
        var skill = Rect("Technique", info);
        Place(skill, 94, 27, 432, 60);
        var description = Label(skill, $"<color=#B6EF67>{hero.DescribeSkill(owned?.DamageMultiplier ?? 1f)}</color>", 16);
        description.alignment = TextAnchor.MiddleLeft;
        description.resizeTextForBestFit = true;
        description.resizeTextMinSize = 20;
        description.resizeTextMaxSize = 32;
        description.lineSpacing = 1.12f;
        description.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(1, -2);

        var divider = Box("Divider", info, new Color(1f, 1f, 1f, 0.14f));
        divider.GetComponent<Image>().raycastTarget = false;
        Place(divider, 30, 94, 504, 2);

        float damage = hero.BaseAttack * (owned?.DamageMultiplier ?? 1);
        float speed = hero.BaseSpeed * (owned?.SpeedMultiplier ?? 1);

        float colLeftX = 30f;
        float colRightX = 288f;
        float colWidth = 246f;
        float rowHeight = owned != null ? 26f : 34f;
        float rowGap = owned != null ? 4f : 5f;
        float startY = owned != null ? 100f : 102f;

        StatRow(info, colLeftX, startY, colWidth, rowHeight,
            GameLanguage.Pick("Công", "Attack"),
            GameLanguage.Format($"{damage:0.#}"), "#FFCF67");
        StatRow(info, colRightX, startY, colWidth, rowHeight,
            GameLanguage.Pick("Tốc đánh", "Speed"),
            GameLanguage.Format($"{speed:0.##}/s"), "#FFCF67");

        float row2Y = startY + rowHeight + rowGap;
        StatRow(info, colLeftX, row2Y, colWidth, rowHeight,
            GameLanguage.Pick("Tầm đánh", "Range"),
            GameLanguage.Format($"{hero.Range:0.#}"), "#FFCF67");
        StatRow(info, colRightX, row2Y, colWidth, rowHeight,
            GameLanguage.Pick("Chí mạng", "Critical"),
            $"{Mathf.RoundToInt(hero.CritChance * 100f)}% ({Mathf.RoundToInt(hero.CritMultiplier * 100f)}%)", "#FF9D7A");

        float row3Y = row2Y + rowHeight + rowGap;
        StatRow(info, colLeftX, row3Y, colWidth, rowHeight,
            GameLanguage.Pick("Năng lượng", "Mana"),
            GameLanguage.Format($"{hero.ManaCost:0} MP"), "#71D6FF");
        StatRow(info, colRightX, row3Y, colWidth, rowHeight,
            GameLanguage.Pick("Hồi chiêu", "Recharge"),
            GameLanguage.Format($"{hero.RechargeSeconds:0.#} s"), "#71D6FF");

        if (owned != null)
        {
            var bonusBar = Box("Level bonus", info, new Color(0.16f, 0.25f, 0.10f, 0.45f));
            bonusBar.GetComponent<Image>().raycastTarget = false;
            Place(bonusBar, 30, 190, 504, 25);
            var bonusLabel = Label(bonusBar,
                $"<color=#B6EF67><b>{GameLanguage.Pick("Theo cấp", "Level bonus")}:</b>   {GameLanguage.Pick("Công", "ATK")} +{owned.DamageBonusPercent}%   |   {GameLanguage.Pick("Tốc đánh", "Speed")} +{owned.SpeedBonusPercent}%</color>", 14);
            bonusLabel.alignment = TextAnchor.MiddleCenter;
            bonusLabel.resizeTextForBestFit = true;
            bonusLabel.resizeTextMinSize = 18;
            bonusLabel.resizeTextMaxSize = 28;
            bonusLabel.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(1, -2);
        }


        bool equipped = owned != null && owned.slot == selectedSlot;
        int price = HeroMarket.Price(hero.name);
        DetailAction(equipped ? GameLanguage.Pick("Gỡ tướng", "Unequip") : GameLanguage.Pick("Ra trận", "Equip"), 157, () =>
        {
            if (Owner.SetHeroEquipped(hero.name, selectedSlot, !equipped))
                ShowDetail(hero);
        }, owned != null && (equipped || Owner.AtSlot(selectedSlot) == null));

        if (owned == null)
        {
            DetailAction(price < 0 ? GameLanguage.Pick("Chưa mở", "Unavailable") : $"{GameLanguage.Pick("Chiêu mộ", "Hire")}\n{GameLanguage.Number(price)} G", 415, () =>
            {
                if (Owner.HireHero(hero.name)) ShowDetail(hero);
            }, price >= 0 && Owner.Coin >= price);
            return;
        }

        DetailAction(owned.IsMaxLevel ? GameLanguage.Pick("CẤP TỐI ĐA", "MAX LEVEL") : $"{GameLanguage.Pick("Nâng cấp", "Level Up")}\n{GameLanguage.Number(owned.UpgradePrice)} G", 415, () =>
        {
            if (Owner.LevelHero(hero.name)) ShowDetail(hero);
        }, !owned.IsMaxLevel && Owner.Coin >= owned.UpgradePrice);
    }

    private void DetailAction(string caption, float x, Action action, bool enabled)
    {
        var r = Button(panel, caption, x, 346, 230, 88, action, enabled);
        ApplyFrame(r, castle.reviewButton, 2.2f);
        var text = r.GetComponentInChildren<Text>();
        text.fontStyle = FontStyle.Bold;
        text.color = enabled ? Gold : new Color(.78f, .73f, .64f);
        text.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(1, -2);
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

    private void ShowInventory()
    {
        treasureOpen = false;
        Window(GameLanguage.Pick("Kho báu", "Treasure"), 550, 460, false, Close);
        refreshWindow = ShowInventory;
        treasureOpen = true;
        int row = 0;
        foreach (string id in HeroMarket.Treasures)
        {
            var item = Box(id, panel, Ink);
            Place(item, 26, 86 + row++ * 80, 498, 68);
            Label(item, $"{HeroMarket.ItemName(id)}    ×{Owner.GetItemCount(id)}\n{GameLanguage.Pick("Còn trống", "Available")} {Owner.Available(id)}", 18);
        }
    }
}
