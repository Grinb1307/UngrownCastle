using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

public sealed partial class CastleLobby
{
    private (RectTransform target, string title, string hint, string enTitle, string enHint)[] steps;
    private RectTransform guideOverlay, guideCard, focus;
    private readonly RectTransform[] shade = new RectTransform[4];
    private readonly Vector3[] corners = new Vector3[4];
    private int step;
    private bool preview;
    private static RectTransform activeGuide;
    internal static bool GuideVisible => activeGuide;
    private static readonly Color Dim = new(.045f, .025f, .015f, .72f);

    internal void InitializeGuide(Button battle, Button replay, Button fort, Button archers,
        Button skills, RectTransform inventory, RectTransform settings, RectTransform calendar)
    {
        RectTransform Target(Button button) => button ? (RectTransform)button.transform : null;
        // Older scene instances may still lack references to the outer icon frames.
        var hud = GameManager._i ? GameManager._i.NotificationPanel : null;
        if (hud)
        {
            if (!inventory) inventory = hud.transform.Find("Inventory_image") as RectTransform;
            var menu = hud.transform.parent;
            if (!settings && menu) settings = menu.Find("Setting_button") as RectTransform;
            if (!calendar && menu) calendar = menu.Find("Calender_button") as RectTransform;
        }
        RectTransform emptySlot = null;
        for (int i = 0; slots && i < slots.childCount && i < DefenseProgression.HeroCapacity(Owner.CastlePurchases); i++)
        {
            if (Owner.AtSlot(i) != null) continue;
            emptySlot = (RectTransform)slots.GetChild(i);
            break;
        }

        steps = new (RectTransform, string, string, string, string)[]
        {
            (Target(battle), "Bắt đầu trận đấu", "Nhấn <b>Chiến đấu</b> để vào trận. Nếu thắng, lần nhấn sau sẽ bắt đầu đợt tiếp theo. Nếu thua, bạn sẽ thử lại đợt vừa chơi.",
                "Start a battle", "Press <b>Battle</b> to fight. After a win, press it again to start the next wave. After a loss, press it to retry the same wave."),
            (Target(replay), "Chơi lại", "Nhấn <b>Chơi lại</b> để đánh lại đợt vừa chơi, dù thắng hay thua.",
                "Replay a wave", "Press <b>Replay</b> to repeat the last wave you played, whether you won or lost."),
            (emptySlot, "Chiêu mộ tướng", "Nhấn một ô trống trên thành, chọn tướng rồi nhấn <b>Chiêu mộ</b> để mua bằng vàng. Nhấn <b>Ra trận</b> để đưa tướng vào ô đó.",
                "Recruit a hero", "Select an empty castle slot, choose a hero and press <b>Hire</b> to buy them with gold. Press <b>Equip</b> to deploy them."),
            (Target(fort), "Nâng cấp thành", $"Nhấn <b>Nâng cấp thành</b> để tăng máu thành. Thành mở thêm ô đặt tướng ở cấp {DefenseProgression.HeroTier2CastleLevel}, {DefenseProgression.HeroTier3CastleLevel} và {DefenseProgression.HeroTier4CastleLevel}.",
                "Upgrade your castle", $"Press <b>Upgrade Castle</b> to increase its health. More hero slots unlock at levels {DefenseProgression.HeroTier2CastleLevel}, {DefenseProgression.HeroTier3CastleLevel} and {DefenseProgression.HeroTier4CastleLevel}."),
            (Target(archers), "Nâng cấp cung thủ", "Nhấn <b>Nâng cấp cung thủ</b> để mua thêm cung thủ. Khi đã đủ quân, nút này sẽ nâng cấp từng cung thủ.",
                "Upgrade your archers", "Press <b>Upgrade Archer</b> to recruit town archers. Once the ranks are full, this button upgrades individual archers."),
            (Target(skills), "Nâng kỹ năng người chơi", "Nhấn biểu tượng trái tim để mở bảng kỹ năng. Chọn kỹ năng rồi nhấn <b>Nâng cấp</b> để dùng điểm SP nhận được khi lên cấp.",
                "Upgrade player skills", "Press the heart icon, choose a skill and press <b>Level Up</b> to spend the SP you earn when you level up."),
            (inventory, "Túi đồ", "Nhấn biểu tượng <b>túi đồ</b> để xem các vật phẩm đã thu thập. Con số trên mỗi ô cho biết bạn đang có bao nhiêu vật phẩm loại đó.",
                "Inventory", "Press the bag icon to view your items. Each slot shows how many you own."),
            (settings, "Cài đặt", "Nhấn biểu tượng <b>bánh răng</b> để chỉnh âm lượng nhạc nền và âm thanh, bật hoặc tắt hiệu ứng và chọn ngôn ngữ.",
                "Settings", "Press the gear to adjust sound and music volume, toggle effects and choose a language."),
            (calendar, "Điểm danh hằng ngày", "Nhấn biểu tượng <b>lịch</b> để mở bảng điểm danh. Chọn ô phần thưởng đang sáng để nhận quà. Mỗi ngày bạn có thể nhận một lần.",
                "Daily Rewards", "Press the calendar to open <b>Daily Rewards</b>. Select the highlighted reward to claim it. You can claim one reward per day.")
        };
        if (Owner.NeedsWelcome) OpenGuide(false);
#if UNITY_EDITOR
        else if (previewOnPlay) PreviewGuide();
#endif
    }

#if UNITY_EDITOR
    private const string PreviewRequest = "Library/UngrownCastle.preview-guide";
    private static bool previewOnPlay;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void ReadGuidePreviewRequest()
    {
        // Keep the request across the initial redirect to the saved campaign map.
        previewOnPlay = System.IO.File.Exists(PreviewRequest);
        if (previewOnPlay) System.IO.File.Delete(PreviewRequest);
    }

    [UnityEditor.MenuItem("Tools/UngrownCastle/Preview First Login")]
    private static void RequestGuidePreview()
    {
        if (!Application.isPlaying)
        {
            System.IO.File.WriteAllText(PreviewRequest, "");
            Debug.Log("Press Play to preview the first login guide.");
            return;
        }
        if (Instance) Instance.PreviewGuide();
    }

    internal void PreviewGuide()
    {
        if (guideOverlay || modal || (waves && waves.IsWaveRunning)) return;
        OpenGuide(true);
    }
#endif

    private void OpenGuide(bool test)
    {
        preview = test;
        if (EventSystem.current) EventSystem.current.SetSelectedGameObject(null);
        // A transparent raycast blocker covers even the highlighted control.
        guideOverlay = activeGuide = Box("First login", root, Color.clear);
        Stretch(guideOverlay);
        canvas.sortingOrder = 300;
        for (int i = 0; i < shade.Length; i++)
            shade[i] = Box("Shade", guideOverlay, Dim);
        focus = Box("Highlighted control", guideOverlay, Color.clear);
        for (int i = 0; i < 4; i++)
        {
            var edge = Box("Gold border", focus, Gold);
            bool horizontal = i < 2;
            float side = i % 2;
            edge.anchorMin = horizontal ? new Vector2(0, side) : new Vector2(side, 0);
            edge.anchorMax = horizontal ? new Vector2(1, side) : new Vector2(side, 1);
            edge.sizeDelta = horizontal ? new Vector2(4, 4) : new Vector2(4, 0);
            edge.anchoredPosition = Vector2.zero;
        }
        if (!test && Owner.Welcome == WelcomeState.Tutorial) ShowStep(0);
        else ShowChoice();
    }

    private void GuideCard(float width, float height)
    {
        if (guideCard)
        {
            guideCard.gameObject.SetActive(false);
            Destroy(guideCard.gameObject);
        }
        guideCard = Box("Guide card", guideOverlay, Ink);
        ApplyFrame(guideCard, wood, 1.5f);
        Place(guideCard, 0, 0, width, height);
    }

    private void GuideText(string value, float y, float height, int size, Color color, RectTransform parent = null)
    {
        float inset = parent ? 16 : 36;
        if (!parent) parent = guideCard;
        var area = Rect("Text", parent);
        Place(area, inset, y, parent.sizeDelta.x - 2 * inset, height);
        var label = Label(area, value, size);
        label.color = color;
        // Label renders at twice the requested size on a half-scale transform.
        label.resizeTextForBestFit = true;
        label.resizeTextMaxSize = label.fontSize;
        label.resizeTextMinSize = 36;
        label.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(1, -2);
    }

    private void GuideButton(string caption, float x, float width, Action action, bool primary = false)
    {
        var control = Button(guideCard, caption, x, guideCard.sizeDelta.y - 92, width, 62, action);
        ApplyFrame(control, castle.reviewButton, 2.2f);
        var label = control.GetComponentInChildren<Text>();
        label.fontStyle = FontStyle.Bold;
        label.fontSize = 46;
        label.color = primary ? Gold : Color.white;
        label.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(1, -2);
        // Keep keyboard navigation inside the guide.
        control.GetComponent<Button>().navigation = new Navigation { mode = Navigation.Mode.None };
    }

    private void ChoiceButton(string caption, string hint, string icon, float x, Action action)
    {
        var control = Button(guideCard, caption, x, 128, 320, 198, action, showLabel: false);
        ApplyFrame(control, castle.reviewButton, 2.2f);
        control.GetComponent<Button>().navigation = new Navigation { mode = Navigation.Mode.None };
        Artwork(control, icon, 126, 18, 68, 68);
        GuideText($"<b>{caption}</b>", 88, 44, 32, Gold, control);
        GuideText(hint, 134, 46, 21, Color.white, control);
    }

    private void ShowChoice()
    {
        step = -1;
        GuideCard(760, 370);
        GuideText(GameLanguage.Pick("<b>Chào mừng đến với Rune Castle!</b>", "<b>Welcome to Rune Castle!</b>"), 28, 52, 36, Gold);
        GuideText(GameLanguage.Pick("Bạn muốn bắt đầu thế nào?", "How would you like to start?"), 80, 36, 24, Color.white);
        ChoiceButton(GameLanguage.Pick("Tân thủ", "Beginner"),
            GameLanguage.Pick($"Xem hướng dẫn {steps.Length} bước", $"Start the {steps.Length}-step guide"), "blue_shield_transparent", 46, () =>
        {
            if (!preview) Owner.SetWelcome(WelcomeState.Tutorial);
            ShowStep(0);
        });
        ChoiceButton(GameLanguage.Pick("Kì cựu", "Veteran"),
            GameLanguage.Pick("Vào thẳng sảnh", "Go straight to the lobby"), "crossed_swords_transparent", 394,
            () => FinishGuide(WelcomeState.Veteran));
        PositionGuide();
    }

    private void ShowStep(int index)
    {
        step = index;
        GuideCard(590, 330);
        GuideText($"{GameLanguage.Pick("BƯỚC", "STEP")} {index + 1} / {steps.Length}", 24, 32, 20, Color.white);
        GuideText($"<b>{GameLanguage.Pick(steps[index].title, steps[index].enTitle)}</b>", 56, 44, 29, Gold);
        GuideText(GameLanguage.Pick(steps[index].hint, steps[index].enHint), 104, 120, 22, Color.white);
        GuideButton(GameLanguage.Pick("Bỏ qua", "Skip"), 36, 144, () => FinishGuide(WelcomeState.Beginner));
        if (index > 0) GuideButton(GameLanguage.Pick("Quay lại", "Back"), 194, 156, () => ShowStep(index - 1));
        if (index + 1 < steps.Length)
            GuideButton(GameLanguage.Pick("Tiếp theo", "Next"), 364, 190, () => ShowStep(index + 1), true);
        else
            GuideButton(GameLanguage.Pick("Hoàn tất", "Finish"), 364, 190, () => FinishGuide(WelcomeState.Beginner), true);
        PositionGuide();
    }

    private void PositionGuide()
    {
        float w = root.rect.width, h = root.rect.height;
        var size = guideCard.sizeDelta;
        var target = step < 0 ? null : steps[step].target;
        bool visible = target && target.gameObject.activeInHierarchy;
        focus.gameObject.SetActive(visible);
        if (!visible)
        {
            Stretch(shade[0]);
            for (int i = 1; i < 4; i++) Place(shade[i], 0, 0, 0, 0);
            guideCard.anchoredPosition = new Vector2((w - size.x) / 2, -(h - size.y) / 2);
            return;
        }

        // The hero slot uses a world-space canvas. HUD buttons use an overlay.
        var source = target.GetComponentInParent<Canvas>().rootCanvas;
        Camera cam = source.renderMode == RenderMode.ScreenSpaceOverlay ? null : source.worldCamera;
        target.GetWorldCorners(corners);
        float left = w, right = 0, top = h, bottom = 0;
        foreach (var corner in corners)
        {
            Vector2 screen = RectTransformUtility.WorldToScreenPoint(cam, corner);
            float x = screen.x / canvas.scaleFactor;
            float y = (Screen.height - screen.y) / canvas.scaleFactor;
            left = Mathf.Min(left, x - 7);
            right = Mathf.Max(right, x + 7);
            top = Mathf.Min(top, y - 7);
            bottom = Mathf.Max(bottom, y + 7);
        }
        left = Mathf.Clamp(left, 0, w);
        right = Mathf.Clamp(right, left, w);
        top = Mathf.Clamp(top, 0, h);
        bottom = Mathf.Clamp(bottom, top, h);
        Place(shade[0], 0, 0, w, top);
        Place(shade[1], 0, bottom, w, h - bottom);
        Place(shade[2], 0, top, left, bottom - top);
        Place(shade[3], right, top, w - right, bottom - top);
        Place(focus, left, top, right - left, bottom - top);
        float cardX = left > w - right ? left - size.x - 38 : right + 38;
        float cardY = (top + bottom - size.y) / 2;
        if (Mathf.Max(left, w - right) < size.x + 54)
            cardY = top > h - bottom ? top - size.y - 20 : bottom + 20;
        guideCard.anchoredPosition = new Vector2(Mathf.Clamp(cardX, 16, w - size.x - 16),
            -Mathf.Clamp(cardY, 16, h - size.y - 16));
    }

    private void FinishGuide(WelcomeState state)
    {
#if UNITY_EDITOR
        previewOnPlay = false;
#endif
        if (!preview) Owner.SetWelcome(state);
        ReleaseGuide();
    }

    private void ReleaseGuide()
    {
        guideOverlay.gameObject.SetActive(false);
        Destroy(guideOverlay.gameObject);
        guideOverlay = activeGuide = null;
    }
}
