using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UngrownCastle.Wave;

public sealed partial class CastleLobby
{
    private const float SkipPopupDuration = 8f;

    private TMP_FontAsset skipFont;
    private Material skipOutlinedMaterial;
    private RectTransform skipPopup;
    private RectTransform skipTimerFill;
    private float skipPopupRemaining;
    private Coroutine skipPopupRoutine;
    private RectTransform skipBanner;
    private Coroutine skipBannerRoutine;

    private TMP_FontAsset GetSkipFont()
    {
        if (!skipFont)
            skipFont = Resources.Load<TMP_FontAsset>("Fonts & Materials/Roboto-Bold SDF");
        if (!skipFont && TMP_Settings.instance != null)
            skipFont = TMP_Settings.defaultFontAsset;
        return skipFont;
    }

    private Material GetSkipOutlinedMaterial(TMP_FontAsset asset)
    {
        if (!skipOutlinedMaterial && asset && asset.material)
        {
            skipOutlinedMaterial = new Material(asset.material);
            skipOutlinedMaterial.EnableKeyword("OUTLINE_ON");
            skipOutlinedMaterial.SetFloat(ShaderUtilities.ID_FaceDilate, 0.10f);
            skipOutlinedMaterial.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.28f);
            skipOutlinedMaterial.SetColor(ShaderUtilities.ID_OutlineColor, Color.black);
            skipOutlinedMaterial.EnableKeyword("UNDERLAY_ON");
            skipOutlinedMaterial.SetColor(ShaderUtilities.ID_UnderlayColor, new Color(0f, 0f, 0f, 0.85f));
            skipOutlinedMaterial.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0f);
            skipOutlinedMaterial.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -0.65f);
            skipOutlinedMaterial.SetFloat(ShaderUtilities.ID_UnderlayDilate, 0.45f);
            skipOutlinedMaterial.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0.15f);
        }
        return skipOutlinedMaterial;
    }

    private void DisposeSkipResources()
    {
        if (skipOutlinedMaterial)
        {
            Destroy(skipOutlinedMaterial);
            skipOutlinedMaterial = null;
        }
    }

    private TextMeshProUGUI SkipTmpLabel(
        RectTransform parent,
        string value,
        float size,
        Color color,
        TextAlignmentOptions alignment = TextAlignmentOptions.Center,
        bool bold = false,
        float outlineWidth = 0f)
    {
        var r = Rect("Label", parent);
        Stretch(r);
        var tmp = r.gameObject.AddComponent<TextMeshProUGUI>();
        var asset = GetSkipFont();
        if (asset) tmp.font = asset;
        tmp.text = value;
        tmp.fontSize = size;
        tmp.color = color;
        tmp.alignment = alignment;
        tmp.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
        tmp.richText = true;
        tmp.textWrappingMode = TextWrappingModes.Normal;
        tmp.raycastTarget = false;
        if (outlineWidth > 0f && asset)
        {
            var mat = GetSkipOutlinedMaterial(asset);
            if (mat) tmp.fontSharedMaterial = mat;
            tmp.UpdateMeshPadding();
        }
        return tmp;
    }

    private void OnWaveStarted(int waveNumber)
    {
        if (!waves || !Owner || waveNumber >= waves.MaxRounds || waves.IsSkipWaveActive || GuideVisible)
            return;

        OpenSkipWavePopup(SkipPopupDuration);
    }

    private void OpenSkipWavePopup(float duration)
    {
        if (!waves || !Owner || !waves.IsWaveRunning || waves.IsSkipWaveActive || !root)
            return;

        CloseSkipWavePopup();
        skipPopupRemaining = Mathf.Clamp(duration, 0.1f, SkipPopupDuration);

        const float width = 560f;
        const float height = 278f;

        // Compact floating wood card (Grow Castle style) without a fullscreen dim blocker
        skipPopup = Box("Skip wave card", root, Ink);
        ApplyFrame(skipPopup, wood, 1.5f);
        skipPopup.anchorMin = skipPopup.anchorMax = skipPopup.pivot = new Vector2(0.5f, 0.5f);
        skipPopup.anchoredPosition = new Vector2(0f, 40f);
        skipPopup.sizeDelta = new Vector2(width, height);

        // Top green countdown bar
        var track = Box("TimerTrack", skipPopup, Color.black);
        track.GetComponent<Image>().raycastTarget = false;
        Place(track, 20f, 14f, width - 86f, 22f);

        skipTimerFill = Box("TimerFill", track, new Color(0.49f, 0.85f, 0.08f, 1f));
        skipTimerFill.GetComponent<Image>().raycastTarget = false;
        skipTimerFill.anchorMin = new Vector2(0f, 0f);
        skipTimerFill.anchorMax = new Vector2(Mathf.Clamp01(skipPopupRemaining / SkipPopupDuration), 1f);
        skipTimerFill.offsetMin = new Vector2(3f, 3f);
        skipTimerFill.offsetMax = new Vector2(-3f, -3f);

        // Top-right close (X) button
        var close = Button(skipPopup, "Close", width - 62f, 2f, 58f, 58f, CloseSkipWavePopup, showLabel: false);
        if (castle.closeIcon)
        {
            ApplyFrame(close, castle.closeIcon);
            close.GetComponent<Image>().preserveAspect = true;
        }
        else
        {
            SkipTmpLabel(close, "×", 30f, Color.white, bold: true);
        }

        // Title
        var titleRect = Rect("Title", skipPopup);
        Place(titleRect, 30f, 46f, width - 60f, 48f);
        SkipTmpLabel(titleRect,
            GameLanguage.Pick("BỎ QUA WAVE", "SKIP WAVE"),
            38f, Color.white, bold: true, outlineWidth: 0.26f);

        // Two clean option buttons: 10 WAVE & 20 WAVE
        int currentWave = waves.CurrentWave;
        BuildSkipOptionColumn(10, 56f, 104f, 190f, 156f, currentWave);
        BuildSkipOptionColumn(20, 314f, 104f, 190f, 156f, currentWave);

        skipPopupRoutine = StartCoroutine(RunSkipPopupTimer());
    }

    private void BuildSkipOptionColumn(int skipCount, float x, float y, float w, float h, int currentWave)
    {
        int tier = Mathf.Max(1, skipCount / 10);
        int cost = tier * WaveSpawner.SkipWaveCostPerTen;
        bool canAfford = Owner.Diamond >= cost && currentWave < waves.MaxRounds;

        var col = Rect($"Option{skipCount}", skipPopup);
        Place(col, x, y, w, h);

        // Golden clickable button
        const float btnH = 110f;
        var btnRect = Button(col, $"Skip{skipCount}", 0f, 0f, w, btnH, () =>
        {
            if (!waves || !canAfford) return;
            CloseSkipWavePopup();
            waves.StartSkipWave(skipCount);
        }, enabled: canAfford, showLabel: false);
        ApplyFrame(btnRect, castle.reviewButton, 2.2f);
        btnRect.GetComponent<Button>().navigation = new Navigation { mode = Navigation.Mode.None };
        btnRect.GetComponent<Image>().color = canAfford
            ? new Color(1f, 0.82f, 0.25f, 1f)
            : new Color(0.62f, 0.59f, 0.56f, 0.90f);

        var numRect = Rect("Num", btnRect);
        Place(numRect, 8f, 10f, w - 16f, 54f);
        SkipTmpLabel(numRect,
            skipCount.ToString(),
            38f, canAfford ? Color.white : new Color(0.84f, 0.82f, 0.80f),
            bold: true, outlineWidth: 0.26f);

        var subRect = Rect("Sub", btnRect);
        Place(subRect, 8f, 60f, w - 16f, 36f);
        SkipTmpLabel(subRect,
            "WAVE",
            22f, canAfford ? Color.white : new Color(0.82f, 0.80f, 0.78f),
            bold: true, outlineWidth: 0.22f);

        // Diamond icon + cost directly beneath the button
        Artwork(col, "Diamond", w * 0.5f - 38f, 118f, 30f, 30f);
        var costRect = Rect("Cost", col);
        Place(costRect, w * 0.5f - 2f, 116f, 76f, 34f);
        SkipTmpLabel(costRect,
            cost.ToString(),
            26f, canAfford ? Color.white : new Color(1f, 0.42f, 0.42f),
            TextAlignmentOptions.MidlineLeft, bold: true, outlineWidth: 0.22f);
    }

    private IEnumerator RunSkipPopupTimer()
    {
        while (skipPopupRemaining > 0f && skipPopup)
        {
            bool paused = GameManager._i && GameManager._i.isPause;
            if (!paused)
            {
                skipPopupRemaining -= Time.unscaledDeltaTime;
                if (skipTimerFill)
                {
                    float frac = Mathf.Clamp01(skipPopupRemaining / SkipPopupDuration);
                    skipTimerFill.anchorMax = new Vector2(frac, 1f);
                }
            }
            yield return null;
        }
        CloseSkipWavePopup();
    }

    private void CloseSkipWavePopup()
    {
        if (skipPopupRoutine != null)
        {
            StopCoroutine(skipPopupRoutine);
            skipPopupRoutine = null;
        }
        if (skipPopup)
        {
            Destroy(skipPopup.gameObject);
            skipPopup = null;
        }
        skipTimerFill = null;
    }

    private void ShowSkipWaveBanner(int skipWaves, float hpBonus, float damageBonus, float rewardBonus)
    {
        ClearSkipWaveBanner();
        if (!root) return;

        int dmgPct = Mathf.RoundToInt(damageBonus * 100f);
        int hpPct = Mathf.RoundToInt(hpBonus * 100f);
        int rewPct = Mathf.RoundToInt(rewardBonus * 100f);
        int targetWave = waves ? Mathf.Min(waves.MaxRounds, waves.CurrentWave + skipWaves) : skipWaves;

        skipBanner = Rect("Skip wave banner", root);
        skipBanner.anchorMin = skipBanner.anchorMax = skipBanner.pivot = new Vector2(0.5f, 0.5f);
        skipBanner.anchoredPosition = new Vector2(0f, 16f);
        skipBanner.sizeDelta = new Vector2(560f, 206f);

        var group = skipBanner.gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.interactable = false;
        group.alpha = 1f;

        var titleRect = Rect("BannerTitle", skipBanner);
        Place(titleRect, 0f, 0f, 560f, 36f);
        SkipTmpLabel(titleRect,
            GameLanguage.Pick($"BỎ QUA {skipWaves} WAVE", $"SKIP {skipWaves} WAVES"),
            28f, new Color(0.29f, 1f, 0.36f), bold: true, outlineWidth: 0.28f);

        string[] lines =
        {
            GameLanguage.Pick($"Sức tấn công của quái vật +{dmgPct}%", $"Enemy attack +{dmgPct}%"),
            GameLanguage.Pick($"HP của quái vật +{hpPct}%", $"Enemy HP +{hpPct}%"),
            GameLanguage.Pick("Thêm 1 quái vật Boss", "+1 Extra Boss enemy"),
            GameLanguage.Pick($"Kinh nghiệm thưởng +{rewPct}%", $"Bonus experience +{rewPct}%"),
            GameLanguage.Pick($"Vàng thưởng +{rewPct}%", $"Bonus gold +{rewPct}%"),
            GameLanguage.Pick($"Thắng: nhảy thẳng tới Đợt {targetWave}", $"Win: jump to Wave {targetWave}")
        };
        Color[] colors =
        {
            new Color(1f, 0.32f, 0.29f),
            new Color(1f, 0.32f, 0.29f),
            new Color(1f, 0.44f, 0.26f),
            new Color(0.36f, 1f, 0.42f),
            new Color(1f, 0.88f, 0.21f),
            new Color(0.44f, 0.93f, 1f)
        };

        for (int i = 0; i < lines.Length; i++)
        {
            var lineRect = Rect($"Line{i}", skipBanner);
            Place(lineRect, 0f, 44f + i * 26f, 560f, 28f);
            SkipTmpLabel(lineRect, lines[i], 18.5f, colors[i], bold: true, outlineWidth: 0.28f);
        }

        skipBannerRoutine = StartCoroutine(FadeSkipWaveBanner(group));
    }

    private IEnumerator FadeSkipWaveBanner(CanvasGroup group)
    {
        yield return new WaitForSecondsRealtime(2.0f);
        float elapsed = 0f;
        const float exitDuration = 0.5f;
        Vector2 startPos = skipBanner ? skipBanner.anchoredPosition : Vector2.zero;
        Vector2 endPos = startPos + Vector2.down * 70f;
        while (elapsed < exitDuration && group != null && skipBanner != null)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / exitDuration);
            float ease = t * t;
            skipBanner.anchoredPosition = Vector2.Lerp(startPos, endPos, ease);
            group.alpha = 1f - t;
            yield return null;
        }
        ClearSkipWaveBanner();
    }

    private void ClearSkipWaveBanner()
    {
        if (skipBannerRoutine != null)
        {
            StopCoroutine(skipBannerRoutine);
            skipBannerRoutine = null;
        }
        if (skipBanner)
        {
            Destroy(skipBanner.gameObject);
            skipBanner = null;
        }
    }
}
