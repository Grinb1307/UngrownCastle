using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;

public class PlayerSkillsUI : MonoBehaviour
{
    private sealed class SkillSlotWidgets
    {
        public PlayerSkillMetadata Metadata;
        public RectTransform FrameRect;
        public Button Button;
        public Image SelectionBorder;
        public Image BadgeBg;
        public TMP_Text BadgeText;
        public Coroutine PulseCoroutine;
    }

    private static readonly Color BadgeIdleBg = new Color(0.08f, 0.06f, 0.04f, 0.86f);
    private static readonly Color BadgeActiveBg = new Color(0.11f, 0.25f, 0.12f, 0.92f);
    private static readonly Color BadgeMaxBg = new Color(0.32f, 0.22f, 0.04f, 0.95f);

    private static readonly Color BadgeIdleText = new Color(0.90f, 0.88f, 0.84f, 1f);
    private static readonly Color BadgeActiveText = new Color(0.55f, 1f, 0.55f, 1f);
    private static readonly Color BadgeMaxText = new Color(1f, 0.86f, 0.34f, 1f);

    private static readonly Color SelectionHighlightColor = new Color(1f, 0.86f, 0.28f, 0.24f);
    private static readonly Color SelectionBorderColor = new Color(1f, 0.88f, 0.25f, 1f);
    private static readonly Color PointsAvailableColor = new Color(1f, 0.85f, 0.32f, 1f);
    private static readonly Color PointsEmptyColor = new Color(0.76f, 0.72f, 0.68f, 1f);

    private static TMP_FontAsset crispUiFont;
    private static Material crispUiMaterial;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticFonts()
    {
        crispUiFont = null;
        crispUiMaterial = null;
    }

    private readonly List<SkillSlotWidgets> slots = new List<SkillSlotWidgets>(Player.PlayerSkillCount);

    private Player player;
    private RectTransform skillBoard;
    private TMP_Text descriptionText;
    private TMP_Text pointsLabel;
    private TMP_Text tabHeaderLabel;
    private Button levelUpButton;
    private TMP_Text levelUpButtonText;

    private GameObject hudPointsBadgeRoot;
    private TMP_Text hudPointsBadgeText;

    private PlayerSkillType selectedSkill = PlayerSkillType.BonusGold;
    private bool uiBuilt;
    private bool playerBound;

    public void InitializeFromManager()
    {
        EnsureUiBuilt();
        BindPlayer();
        BindHudIndicator();
        RefreshAll();
    }

    private void Awake()
    {
        EnsureUiBuilt();
        BindPlayer();
    }

    private void OnEnable()
    {
        EnsureUiBuilt();
        BindPlayer();
        RefreshAll();
    }

    private void OnDestroy()
    {
        if (player != null && playerBound)
        {
            player.EconomyChanged -= RefreshAll;
            playerBound = false;
        }
    }

    private void BindPlayer()
    {
        if (player == null)
        {
            player = Player.ActivePlayer != null ? Player.ActivePlayer : FindFirstObjectByType<Player>();
        }

        if (player != null && !playerBound)
        {
            player.EconomyChanged += RefreshAll;
            playerBound = true;
        }
    }

    private void EnsureUiBuilt()
    {
        if (uiBuilt)
            return;

        Transform boardTransform = FindDescendantByName(transform, "Skill_board");
        skillBoard = boardTransform as RectTransform;
        if (skillBoard == null)
            return;

        Transform descTransform = FindDescendantByName(skillBoard, "Index_board_text");
        if (descTransform != null)
        {
            descriptionText = descTransform.GetComponent<TMP_Text>();
        }

        Transform levelUpTransform = FindDescendantByName(skillBoard, "level_up_button");
        if (levelUpTransform != null)
        {
            levelUpButton = levelUpTransform.GetComponent<Button>();
            levelUpButtonText = levelUpTransform.GetComponentInChildren<TMP_Text>(true);
            if (levelUpButton != null)
            {
                levelUpButton.onClick.RemoveListener(OnClickLevelUp);
                levelUpButton.onClick.AddListener(OnClickLevelUp);
            }
        }

        ConfigureDescriptionBox();
        CreateHeaderAndPointsLabels();
        BuildSkillSlots();

        uiBuilt = true;
    }

    private void ConfigureDescriptionBox()
    {
        if (descriptionText == null)
            return;

        ApplyCrispFont(descriptionText);

        RectTransform rt = descriptionText.rectTransform;
        rt.anchoredPosition = new Vector2(34f, -220f);
        rt.sizeDelta = new Vector2(560f, 134f);

        descriptionText.alignment = TextAlignmentOptions.Center;
        descriptionText.textWrappingMode = TextWrappingModes.Normal;
        descriptionText.overflowMode = TextOverflowModes.Truncate;
        descriptionText.enableAutoSizing = true;
        descriptionText.fontSizeMin = 21f;
        descriptionText.fontSizeMax = 30f;
        descriptionText.lineSpacing = 6f;
        descriptionText.extraPadding = true;
        descriptionText.richText = true;
        descriptionText.raycastTarget = false;
    }

    private void CreateHeaderAndPointsLabels()
    {
        if (skillBoard == null || descriptionText == null)
            return;

        // Nhãn số điểm khả dụng ngay cạnh nút Level Up (góc dưới bên trái của bảng)
        GameObject pointsObj = new GameObject("SkillPointsLabel", typeof(RectTransform));
        pointsObj.transform.SetParent(skillBoard, false);
        RectTransform pointsRt = (RectTransform)pointsObj.transform;
        pointsRt.anchorMin = new Vector2(0.5f, 0.5f);
        pointsRt.anchorMax = new Vector2(0.5f, 0.5f);
        pointsRt.pivot = new Vector2(0.5f, 0.5f);
        pointsRt.anchoredPosition = new Vector2(-72f, -354f);
        pointsRt.sizeDelta = new Vector2(370f, 76f);

        pointsLabel = CreateStyledTmpText(pointsObj, 28f, 20f, 32f, TextAlignmentOptions.MidlineLeft);

        // Nhãn cấp độ & điểm trên tab phía trên bên trái của Skill_board
        GameObject tabObj = new GameObject("SkillTabHeader", typeof(RectTransform));
        tabObj.transform.SetParent(skillBoard, false);
        RectTransform tabRt = (RectTransform)tabObj.transform;
        tabRt.anchorMin = new Vector2(0.5f, 0.5f);
        tabRt.anchorMax = new Vector2(0.5f, 0.5f);
        tabRt.pivot = new Vector2(0.5f, 0.5f);
        tabRt.anchoredPosition = new Vector2(-95f, 434f);
        tabRt.sizeDelta = new Vector2(320f, 56f);

        tabHeaderLabel = CreateStyledTmpText(tabObj, 26f, 18f, 30f, TextAlignmentOptions.Center);
        tabHeaderLabel.color = new Color(0.98f, 0.94f, 0.82f, 1f);
    }

    private void BuildSkillSlots()
    {
        slots.Clear();

        for (int i = 0; i < Player.PlayerSkillsCatalog.Length; i++)
        {
            PlayerSkillMetadata meta = Player.PlayerSkillsCatalog[i];
            Transform btnTransform = FindDescendantByName(skillBoard, meta.ButtonName);
            if (btnTransform == null)
                continue;

            Button btn = btnTransform.GetComponent<Button>();
            RectTransform frameRt = btnTransform.parent as RectTransform;
            if (btn == null || frameRt == null)
                continue;

            // Xóa text trống mặc định bên trong button để tránh chồng chữ
            TMP_Text oldButtonText = btn.GetComponentInChildren<TMP_Text>(true);
            if (oldButtonText != null)
            {
                oldButtonText.text = string.Empty;
                oldButtonText.raycastTarget = false;
            }

            // Khung sáng gọn khi được chọn (nền vàng mờ nhẹ + viền 4 cạnh sắc nét)
            GameObject borderObj = new GameObject("SelectionHighlight", typeof(RectTransform), typeof(Image));
            borderObj.transform.SetParent(frameRt, false);
            borderObj.transform.SetAsFirstSibling();
            RectTransform borderRt = (RectTransform)borderObj.transform;
            borderRt.anchorMin = Vector2.zero;
            borderRt.anchorMax = Vector2.one;
            borderRt.offsetMin = new Vector2(4f, 4f);
            borderRt.offsetMax = new Vector2(-4f, -4f);

            Image borderImg = borderObj.GetComponent<Image>();
            borderImg.color = SelectionHighlightColor;
            borderImg.raycastTarget = false;

            CreateSelectionEdge(borderRt, "Top", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(-5f, -3f), new Vector2(5f, 5f));
            CreateSelectionEdge(borderRt, "Bottom", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(-5f, -5f), new Vector2(5f, 3f));
            CreateSelectionEdge(borderRt, "Left", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(-5f, -5f), new Vector2(3f, 5f));
            CreateSelectionEdge(borderRt, "Right", new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-3f, -5f), new Vector2(5f, 5f));
            borderObj.SetActive(false);

            // Badge hiển thị số cấp hiện tại (0/20, 1/20...) ở góc trên bên phải mỗi khung icon
            GameObject badgeObj = new GameObject("LevelBadge", typeof(RectTransform), typeof(Image));
            badgeObj.transform.SetParent(frameRt, false);
            badgeObj.transform.SetAsLastSibling();

            RectTransform badgeRt = (RectTransform)badgeObj.transform;
            badgeRt.anchorMin = new Vector2(0.38f, 0.69f);
            badgeRt.anchorMax = new Vector2(0.96f, 0.96f);
            badgeRt.offsetMin = Vector2.zero;
            badgeRt.offsetMax = Vector2.zero;

            Image badgeBg = badgeObj.GetComponent<Image>();
            badgeBg.color = BadgeIdleBg;
            badgeBg.raycastTarget = false;

            Outline badgeOutline = badgeObj.AddComponent<Outline>();
            badgeOutline.effectColor = new Color(0f, 0f, 0f, 0.9f);
            badgeOutline.effectDistance = new Vector2(1.5f, -1.5f);

            GameObject textObj = new GameObject("LevelText", typeof(RectTransform));
            textObj.transform.SetParent(badgeRt, false);
            RectTransform textRt = (RectTransform)textObj.transform;
            textRt.anchorMin = Vector2.zero;
            textRt.anchorMax = Vector2.one;
            textRt.offsetMin = new Vector2(4f, 1f);
            textRt.offsetMax = new Vector2(-4f, -1f);

            TMP_Text badgeText = CreateStyledTmpText(textObj, 26f, 16f, 28f, TextAlignmentOptions.Center);

            PlayerSkillType capturedType = meta.Type;
            btn.onClick.AddListener(() => SelectSkill(capturedType));

            slots.Add(new SkillSlotWidgets
            {
                Metadata = meta,
                FrameRect = frameRt,
                Button = btn,
                SelectionBorder = borderImg,
                BadgeBg = badgeBg,
                BadgeText = badgeText
            });
        }
    }

    private void BindHudIndicator()
    {
        if (hudPointsBadgeRoot != null)
            return;

        Canvas parentCanvas = GetComponentInParent<Canvas>();
        Canvas rootCanvas = parentCanvas != null ? parentCanvas.rootCanvas : null;
        if (rootCanvas == null)
            return;

        // Tìm nút mở PlayerSkillsPanel (nút gọi PlayerSkillsActive) hoặc thanh Blackbar_Level
        Button openButton = null;
        Button[] allButtons = rootCanvas.GetComponentsInChildren<Button>(true);
        for (int i = 0; i < allButtons.Length; i++)
        {
            Button candidate = allButtons[i];
            if (candidate == null) continue;
            int count = candidate.onClick.GetPersistentEventCount();
            for (int j = 0; j < count; j++)
            {
                if (candidate.onClick.GetPersistentMethodName(j) == nameof(GameManager.PlayerSkillsActive))
                {
                    openButton = candidate;
                    break;
                }
            }
            if (openButton != null) break;
        }

        RectTransform anchorTarget = openButton != null ? openButton.GetComponent<RectTransform>() : null;
        if (anchorTarget == null)
            return;

        GameObject badgeObj = new GameObject("UnspentSkillPointsBadge", typeof(RectTransform), typeof(Image));
        badgeObj.transform.SetParent(anchorTarget, false);
        RectTransform rt = (RectTransform)badgeObj.transform;
        rt.anchorMin = new Vector2(1f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.75f, 0.75f);
        rt.anchoredPosition = new Vector2(6f, 6f);
        rt.sizeDelta = new Vector2(44f, 28f);

        Image bg = badgeObj.GetComponent<Image>();
        bg.color = new Color(0.88f, 0.16f, 0.14f, 0.96f);
        bg.raycastTarget = false;

        Outline outline = badgeObj.AddComponent<Outline>();
        outline.effectColor = Color.black;
        outline.effectDistance = new Vector2(1.5f, -1.5f);

        GameObject txtObj = new GameObject("Count", typeof(RectTransform));
        txtObj.transform.SetParent(rt, false);
        RectTransform txtRt = (RectTransform)txtObj.transform;
        txtRt.anchorMin = Vector2.zero;
        txtRt.anchorMax = Vector2.one;
        txtRt.offsetMin = Vector2.zero;
        txtRt.offsetMax = Vector2.zero;

        hudPointsBadgeText = CreateStyledTmpText(txtObj, 22f, 14f, 24f, TextAlignmentOptions.Center);
        hudPointsBadgeText.color = Color.white;

        hudPointsBadgeRoot = badgeObj;
        hudPointsBadgeRoot.SetActive(false);
    }

    private TMP_Text CreateStyledTmpText(
        GameObject host,
        float fontSize,
        float minSize,
        float maxSize,
        TextAlignmentOptions alignment)
    {
        TextMeshProUGUI tmp = host.AddComponent<TextMeshProUGUI>();
        ApplyCrispFont(tmp);

        tmp.fontSize = fontSize;
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = minSize;
        tmp.fontSizeMax = maxSize;
        tmp.alignment = alignment;
        tmp.extraPadding = true;
        tmp.richText = true;
        tmp.raycastTarget = false;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.overflowMode = TextOverflowModes.Overflow;
        return tmp;
    }

    private void ApplyCrispFont(TMP_Text target)
    {
        if (target == null)
            return;

        TMP_FontAsset font = GetOrCreateCrispFont();
        if (font != null)
        {
            target.font = font;
            if (crispUiMaterial != null)
            {
                target.fontSharedMaterial = crispUiMaterial;
            }
            return;
        }

        if (descriptionText != null && target != descriptionText)
        {
            target.font = descriptionText.font;
            target.fontSharedMaterial = descriptionText.fontSharedMaterial;
        }
    }

    private static TMP_FontAsset GetOrCreateCrispFont()
    {
        if (crispUiFont != null)
            return crispUiFont;

        try
        {
            Font osFont = Font.CreateDynamicFontFromOSFont(
                new[] { "Segoe UI Semibold", "Segoe UI", "Arial", "Tahoma" },
                48
            );
            if (osFont == null)
                return null;

            crispUiFont = TMP_FontAsset.CreateFontAsset(
                osFont,
                90,
                9,
                GlyphRenderMode.SDFAA_HINTED,
                1024,
                1024,
                AtlasPopulationMode.Dynamic,
                true
            );

            if (crispUiFont != null && crispUiFont.material != null)
            {
                crispUiMaterial = new Material(crispUiFont.material);
                if (crispUiMaterial.HasProperty("_Sharpness"))
                    crispUiMaterial.SetFloat("_Sharpness", 0.45f);
                if (crispUiMaterial.HasProperty("_WeightBold"))
                    crispUiMaterial.SetFloat("_WeightBold", 0.35f);
                if (crispUiMaterial.HasProperty("_FaceDilate"))
                    crispUiMaterial.SetFloat("_FaceDilate", 0.04f);
            }
        }
        catch
        {
            crispUiFont = null;
            crispUiMaterial = null;
        }

        return crispUiFont;
    }

    private void SelectSkill(PlayerSkillType skill)
    {
        selectedSkill = skill;
        if (Round1Settings.Instance != null)
        {
            Round1Settings.Instance.PlayClick();
        }
        RefreshAll();
    }

    private void OnClickLevelUp()
    {
        BindPlayer();
        if (player == null || !player.TryUpgradeSkill(selectedSkill))
            return;

        if (Round1Settings.Instance != null)
        {
            Round1Settings.Instance.PlayClick();
        }

        SkillSlotWidgets slot = FindSlot(selectedSkill);
        if (slot != null && isActiveAndEnabled)
        {
            if (slot.PulseCoroutine != null)
            {
                StopCoroutine(slot.PulseCoroutine);
            }
            slot.PulseCoroutine = StartCoroutine(PulseSlot(slot));
        }

        RefreshAll();
    }

    public void RefreshAll()
    {
        BindPlayer();

        int availablePoints = player != null ? player.AvailableSkillPoints : 0;
        int playerLevel = player != null ? player.PlayerLevel : 1;

        if (hudPointsBadgeRoot != null)
        {
            bool showHudBadge = availablePoints > 0;
            hudPointsBadgeRoot.SetActive(showHudBadge);
            if (showHudBadge && hudPointsBadgeText != null)
            {
                hudPointsBadgeText.text = $"+{availablePoints}";
            }
        }

        if (!uiBuilt)
            return;

        for (int i = 0; i < slots.Count; i++)
        {
            SkillSlotWidgets slot = slots[i];
            int level = player != null ? player.GetSkillLevel(slot.Metadata.Type) : 0;
            bool isSelected = slot.Metadata.Type == selectedSkill;
            bool isMaxed = level >= Player.MaxPlayerSkillLevel;

            if (slot.SelectionBorder != null)
            {
                slot.SelectionBorder.gameObject.SetActive(isSelected);
            }

            if (slot.BadgeText != null)
            {
                slot.BadgeText.text = $"{level}/{Player.MaxPlayerSkillLevel}";
                slot.BadgeText.color = isMaxed
                    ? BadgeMaxText
                    : (level > 0 ? BadgeActiveText : BadgeIdleText);
            }

            if (slot.BadgeBg != null)
            {
                slot.BadgeBg.color = isMaxed
                    ? BadgeMaxBg
                    : (level > 0 ? BadgeActiveBg : BadgeIdleBg);
            }
        }

        if (tabHeaderLabel != null)
        {
            tabHeaderLabel.text = $"LV.{playerLevel}   •   SP: {availablePoints}";
        }

        if (pointsLabel != null)
        {
            pointsLabel.text = $"Lượt tăng stat: {availablePoints}";
            pointsLabel.color = availablePoints > 0 ? PointsAvailableColor : PointsEmptyColor;
        }

        SkillSlotWidgets selected = FindSlot(selectedSkill);
        int selectedLevel = player != null ? player.GetSkillLevel(selectedSkill) : 0;
        bool selectedMaxed = selectedLevel >= Player.MaxPlayerSkillLevel;

        if (descriptionText != null && selected != null)
        {
            string currentValue = Player.FormatSkillValue(selectedSkill, selectedLevel);
            string statLine = selectedMaxed
                ? $"Hiện tại: <color=#FFD54F>{currentValue}</color> (Tối đa)"
                : $"Hiện tại: <color=#FFFFFF>{currentValue}</color>  →  <color=#8CFF8C>{Player.FormatSkillValue(selectedSkill, selectedLevel + 1)}</color>";

            string pointHint = availablePoints > 0
                ? $"<color=#FFD54F>Còn {availablePoints} điểm để nâng cấp</color>"
                : "<color=#C4BCB2>Lên cấp để nhận thêm 1 lượt tăng stat</color>";

            descriptionText.text =
                $"<color=#FFD54F>{selected.Metadata.DisplayName}</color>  (Lv.{selectedLevel}/{Player.MaxPlayerSkillLevel})\n" +
                $"{statLine}\n" +
                $"{pointHint}";
        }

        if (levelUpButton != null)
        {
            levelUpButton.interactable = player != null && player.CanUpgradeSkill(selectedSkill);
        }

        if (levelUpButtonText != null)
        {
            levelUpButtonText.text = selectedMaxed ? "MAX" : "Level Up";
        }
    }

    private SkillSlotWidgets FindSlot(PlayerSkillType type)
    {
        for (int i = 0; i < slots.Count; i++)
        {
            if (slots[i].Metadata.Type == type)
                return slots[i];
        }
        return null;
    }

    private static IEnumerator PulseSlot(SkillSlotWidgets slot)
    {
        if (slot == null || slot.FrameRect == null)
            yield break;

        Transform target = slot.FrameRect;
        Vector3 baseScale = Vector3.one;
        Vector3 peakScale = baseScale * 1.14f;
        const float halfDuration = 0.08f;

        float t = 0f;
        while (t < halfDuration && target != null)
        {
            t += Time.unscaledDeltaTime;
            target.localScale = Vector3.Lerp(baseScale, peakScale, t / halfDuration);
            yield return null;
        }

        t = 0f;
        while (t < halfDuration && target != null)
        {
            t += Time.unscaledDeltaTime;
            target.localScale = Vector3.Lerp(peakScale, baseScale, t / halfDuration);
            yield return null;
        }

        if (target != null)
            target.localScale = baseScale;

        slot.PulseCoroutine = null;
    }

    private static void CreateSelectionEdge(
        RectTransform parent,
        string edgeName,
        Vector2 anchorMin,
        Vector2 anchorMax,
        Vector2 offsetMin,
        Vector2 offsetMax)
    {
        GameObject edgeObj = new GameObject(edgeName, typeof(RectTransform), typeof(Image));
        edgeObj.transform.SetParent(parent, false);
        RectTransform rt = (RectTransform)edgeObj.transform;
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.offsetMin = offsetMin;
        rt.offsetMax = offsetMax;

        Image img = edgeObj.GetComponent<Image>();
        img.color = SelectionBorderColor;
        img.raycastTarget = false;
    }

    private static Transform FindDescendantByName(Transform root, string targetName)
    {
        if (root == null || string.IsNullOrEmpty(targetName))
            return null;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform child = root.GetChild(i);
            if (child.name == targetName || child.name.Trim() == targetName)
                return child;

            Transform nested = FindDescendantByName(child, targetName);
            if (nested != null)
                return nested;
        }

        return null;
    }
}
