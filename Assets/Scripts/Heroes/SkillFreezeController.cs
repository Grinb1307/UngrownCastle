using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Freezes the battle scene briefly whenever a hero activates a skill,
/// and manages scene freeze while aiming area-targeted skills.
/// </summary>
public sealed class SkillFreezeController : MonoBehaviour
{
    public static SkillFreezeController Instance { get; private set; }

    private readonly HashSet<object> targetingTokens = new HashSet<object>();
    private Coroutine castFreezeCoroutine;
    private float savedTimeScale = 1f;
    private bool isFreezing;

    private Canvas overlayCanvas;
    private Image dimImage;
    private Text bannerText;
    private RectTransform bannerBox;

    private const float TargetingDimAlpha = 0.45f;
    private const float CastDimAlpha = 0.35f;

    public static bool IsFrozen => Instance != null && Instance.isFreezing;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoEnsureInstance()
    {
        EnsureInstance();
    }

    public static SkillFreezeController EnsureInstance()
    {
        if (Instance != null) return Instance;
        SkillFreezeController existing = FindFirstObjectByType<SkillFreezeController>();
        if (existing != null)
        {
            Instance = existing;
            return existing;
        }

        GameObject go = new GameObject("SkillFreezeController");
        Instance = go.AddComponent<SkillFreezeController>();
        DontDestroyOnLoad(go);
        return Instance;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
        BuildOverlay();
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            ReleaseFreezeImmediate();
            Instance = null;
        }
    }

    private void BuildOverlay()
    {
        GameObject canvasObj = new GameObject("SkillFreezeOverlay",
            typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        canvasObj.transform.SetParent(transform, false);

        overlayCanvas = canvasObj.GetComponent<Canvas>();
        overlayCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        overlayCanvas.sortingOrder = 25;

        CanvasScaler scaler = canvasObj.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, 720);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        GameObject dimObj = new GameObject("Dim", typeof(RectTransform), typeof(Image));
        dimObj.transform.SetParent(canvasObj.transform, false);
        RectTransform dimRect = (RectTransform)dimObj.transform;
        dimRect.anchorMin = Vector2.zero;
        dimRect.anchorMax = Vector2.one;
        dimRect.offsetMin = dimRect.offsetMax = Vector2.zero;

        dimImage = dimObj.GetComponent<Image>();
        dimImage.color = new Color(0.03f, 0.06f, 0.14f, 0f);
        dimImage.raycastTarget = false;

        GameObject bannerObj = new GameObject("SkillBanner", typeof(RectTransform), typeof(Image));
        bannerObj.transform.SetParent(canvasObj.transform, false);
        bannerBox = (RectTransform)bannerObj.transform;
        bannerBox.anchorMin = new Vector2(0.5f, 0.84f);
        bannerBox.anchorMax = new Vector2(0.5f, 0.84f);
        bannerBox.pivot = new Vector2(0.5f, 0.5f);
        bannerBox.sizeDelta = new Vector2(380f, 44f);
        Image bannerBg = bannerObj.GetComponent<Image>();
        bannerBg.color = new Color(0.08f, 0.11f, 0.18f, 0.82f);
        bannerBg.raycastTarget = false;

        GameObject textObj = new GameObject("Label", typeof(RectTransform), typeof(Text));
        textObj.transform.SetParent(bannerObj.transform, false);
        RectTransform textRect = (RectTransform)textObj.transform;
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = textRect.offsetMax = Vector2.zero;

        bannerText = textObj.GetComponent<Text>();
        bannerText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        bannerText.fontSize = 22;
        bannerText.fontStyle = FontStyle.Bold;
        bannerText.alignment = TextAnchor.MiddleCenter;
        bannerText.color = new Color(0.98f, 0.86f, 0.42f, 1f);
        bannerText.raycastTarget = false;

        Outline outline = textObj.AddComponent<Outline>();
        outline.effectColor = Color.black;
        outline.effectDistance = new Vector2(1f, -1f);

        overlayCanvas.gameObject.SetActive(false);
    }

    public static void BeginTargetingFreeze(object token, string label = null)
    {
        if (token == null) return;
        EnsureInstance().BeginTargetingInternal(token, label);
    }

    public static void EndTargetingFreeze(object token)
    {
        if (token == null || Instance == null) return;
        Instance.EndTargetingInternal(token);
    }

    public static void CancelAllFreezes()
    {
        if (Instance == null) return;
        Instance.targetingTokens.Clear();
        if (Instance.castFreezeCoroutine != null)
        {
            Instance.StopCoroutine(Instance.castFreezeCoroutine);
            Instance.castFreezeCoroutine = null;
        }
        Instance.ReleaseFreezeImmediate();
    }

    public static void TriggerSkillFreeze(Heroes caster, float duration = 0.45f)
    {
        if (duration <= 0f) return;
        if (Round1Settings.Instance != null && Round1Settings.Instance.IsOpen) return;
        string caption = caster != null ? $"{caster.name} - SKILL!" : "SKILL!";
        EnsureInstance().TriggerCastFreezeInternal(duration, caption);
    }

    private void BeginTargetingInternal(object token, string label)
    {
        if (!targetingTokens.Add(token)) return;
        ApplyFreeze(TargetingDimAlpha, label);
    }

    private void EndTargetingInternal(object token)
    {
        if (!targetingTokens.Remove(token)) return;
        if (targetingTokens.Count == 0 && castFreezeCoroutine == null)
        {
            ReleaseFreezeImmediate();
        }
    }

    private void TriggerCastFreezeInternal(float duration, string caption)
    {
        if (castFreezeCoroutine != null)
        {
            StopCoroutine(castFreezeCoroutine);
            castFreezeCoroutine = null;
        }
        castFreezeCoroutine = StartCoroutine(CastFreezeRoutine(duration, caption));
    }

    private IEnumerator CastFreezeRoutine(float duration, string caption)
    {
        ApplyFreeze(CastDimAlpha, caption);
        yield return new WaitForSecondsRealtime(duration);
        castFreezeCoroutine = null;

        if (targetingTokens.Count > 0)
        {
            ShowOverlay(TargetingDimAlpha, null);
        }
        else
        {
            ReleaseFreezeImmediate();
        }
    }

    private void ApplyFreeze(float alpha, string caption)
    {
        if (!isFreezing)
        {
            savedTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
            isFreezing = true;
        }

        Time.timeScale = 0f;
        ShowOverlay(alpha, caption);
    }

    private void ShowOverlay(float alpha, string caption)
    {
        if (overlayCanvas == null) return;
        overlayCanvas.gameObject.SetActive(true);
        if (dimImage != null)
        {
            dimImage.color = new Color(0.03f, 0.06f, 0.14f, alpha);
        }

        if (bannerBox != null && bannerText != null)
        {
            bool showBanner = !string.IsNullOrEmpty(caption);
            bannerBox.gameObject.SetActive(showBanner);
            if (showBanner) bannerText.text = caption;
        }
    }

    private void ReleaseFreezeImmediate()
    {
        if (overlayCanvas != null)
        {
            overlayCanvas.gameObject.SetActive(false);
        }

        if (!isFreezing) return;
        isFreezing = false;

        bool settingsPaused = Round1Settings.Instance != null && Round1Settings.Instance.IsOpen;
        bool gameManagerPaused = GameManager._i != null && GameManager._i.isPause;
        if (!settingsPaused && !gameManagerPaused)
        {
            Time.timeScale = savedTimeScale > 0f ? savedTimeScale : 1f;
        }
    }
}
