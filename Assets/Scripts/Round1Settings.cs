using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>Scene-owned settings. Never reads or writes the player's save data.</summary>
public sealed class Round1Settings : MonoBehaviour
{
    private const string Key = "UngrownCastle.Settings.";
    public GameObject panel;
    public Button openButton, closeButton;
    public Slider soundSlider, musicSlider;
    public Dropdown effectDropdown, languageDropdown;
    public AudioSource musicSource, uiSource;
    public Text[] labels;
    public Text availabilityNote;
    public Text soundValue, musicValue;
    public RectTransform safeArea;

    public static Round1Settings Instance { get; private set; }
    private static readonly List<RaycastResult> pointerHits = new List<RaycastResult>();
    public static bool BlocksGameplay
    {
        get
        {
            if (Instance != null && Instance.IsOpen) return true;
            if (GameManager._i != null &&
                (GameManager._i.isPause || GameManager._i.isInventoryActive ||
                 GameManager._i.isCalendarActive || GameManager._i.isPlayerSkillsActive))
                return true;
            return IsPointerOverBlockingUI();
        }
    }

    private static bool IsPointerOverBlockingUI()
    {
        EventSystem eventSystem = EventSystem.current;
        if (eventSystem == null) return false;

        Vector2 pointerPos = Input.mousePosition;
#if ENABLE_INPUT_SYSTEM
        if (UnityEngine.InputSystem.Mouse.current != null)
            pointerPos = UnityEngine.InputSystem.Mouse.current.position.ReadValue();
#endif
        var pointer = new PointerEventData(eventSystem) { position = pointerPos };
        pointerHits.Clear();
        eventSystem.RaycastAll(pointer, pointerHits);

        for (int i = 0; i < pointerHits.Count; i++)
        {
            GameObject hit = pointerHits[i].gameObject;
            if (hit == null) continue;

            if (hit.GetComponentInParent<Selectable>() != null ||
                ExecuteEvents.GetEventHandler<IPointerClickHandler>(hit) != null ||
                ExecuteEvents.GetEventHandler<IDragHandler>(hit) != null)
            {
                return true;
            }

            Graphic graphic = hit.GetComponent<Graphic>();
            if (graphic != null && graphic.color.a > 0.01f)
            {
                return true;
            }
        }

        return false;
    }
    public bool IsOpen => panel != null && panel.activeSelf;
    public bool EffectsEnabled => effectDropdown.value == 0;
    private float previousTimeScale;
    private bool ownsPause;
    private GameObject previousSelection;
    private readonly Dictionary<Renderer, bool> effectRenderers = new Dictionary<Renderer, bool>();

    private void Awake()
    {
        Instance = this;
        panel.SetActive(false);
        soundSlider.SetValueWithoutNotify(Mathf.Clamp01(PlayerPrefs.GetFloat(Key + "Sound", 1f)));
        musicSlider.SetValueWithoutNotify(Mathf.Clamp01(PlayerPrefs.GetFloat(Key + "Music", .75f)));
        effectDropdown.SetValueWithoutNotify(Mathf.Clamp(PlayerPrefs.GetInt(Key + "Effects", 0), 0, 1));
        languageDropdown.SetValueWithoutNotify(Mathf.Clamp(PlayerPrefs.GetInt(Key + "Language", 0), 0, 1));
        soundSlider.onValueChanged.AddListener(SetSound);
        musicSlider.onValueChanged.AddListener(SetMusic);
        effectDropdown.onValueChanged.AddListener(SetEffects);
        languageDropdown.onValueChanged.AddListener(SetLanguage);
        ApplyAudio();
        ApplyLanguage();
    }

    private void Start()
    {
        if (musicSource.clip != null) musicSource.Play();
    }

    private void Update()
    {
        Rect area = Screen.safeArea;
        safeArea.anchorMin = new Vector2(area.xMin / Screen.width, area.yMin / Screen.height);
        safeArea.anchorMax = new Vector2(area.xMax / Screen.width, area.yMax / Screen.height);
#if ENABLE_INPUT_SYSTEM
        bool escape = UnityEngine.InputSystem.Keyboard.current != null &&
            UnityEngine.InputSystem.Keyboard.current.escapeKey.wasPressedThisFrame;
#else
        bool escape = Input.GetKeyDown(KeyCode.Escape);
#endif
        if (escape && IsOpen)
        {
            // Let an expanded dropdown consume Escape first.
            if (effectDropdown.transform.Find("Dropdown List") != null ||
                languageDropdown.transform.Find("Dropdown List") != null) return;
            Close();
        }
    }

    public void Open()
    {
        if (IsOpen) return;
        previousSelection = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        previousTimeScale = SkillFreezeController.IsFrozen ? 1f : Time.timeScale;
        ownsPause = true;
        Time.timeScale = 0f;
        panel.SetActive(true);
        closeButton.Select();
        PlayClick();
    }

    public void Close()
    {
        if (!IsOpen) return;
        effectDropdown.Hide();
        languageDropdown.Hide();
        panel.SetActive(false);
        RestorePause();
        PlayerPrefs.Save();
        PlayClick();
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(previousSelection != null ? previousSelection : openButton.gameObject);
    }

    private void RestorePause()
    {
        if (!ownsPause) return;
        Time.timeScale = previousTimeScale;
        ownsPause = false;
    }

    private void OnDisable()
    {
        if (panel != null) panel.SetActive(false);
        RestorePause();
    }

    private void OnDestroy()
    {
        foreach (var item in effectRenderers)
            if (item.Key != null) item.Key.enabled = item.Value;
        if (Instance == this) Instance = null;
    }

    private void OnApplicationPause(bool paused) { if (paused) PlayerPrefs.Save(); }

    public void SetSound(float value)
    {
        PlayerPrefs.SetFloat(Key + "Sound", Mathf.Clamp01(value));
        ApplyAudio();
    }

    public void SetMusic(float value)
    {
        PlayerPrefs.SetFloat(Key + "Music", Mathf.Clamp01(value));
        ApplyAudio();
    }

    private void ApplyAudio()
    {
        uiSource.volume = soundSlider.value;
        musicSource.volume = musicSlider.value;
        soundValue.text = Mathf.RoundToInt(soundSlider.value * 100) + "%";
        musicValue.text = Mathf.RoundToInt(musicSlider.value * 100) + "%";
    }

    public void PlayClick() { if (uiSource.clip != null) uiSource.PlayOneShot(uiSource.clip); }

    public void SetEffects(int value)
    {
        PlayerPrefs.SetInt(Key + "Effects", value);
        var expired = new List<Renderer>();
        foreach (var item in effectRenderers)
        {
            if (item.Key == null) expired.Add(item.Key);
            else item.Key.enabled = EffectsEnabled && item.Value;
        }
        foreach (var renderer in expired) effectRenderers.Remove(renderer);
        PlayClick();
    }

    // Hide only decorative renderers. Damage, colliders and effect lifetime still run.
    public static void RegisterEffect(GameObject effect)
    {
        if (Instance == null || effect == null) return;
        // Effects are short-lived; do not retain destroyed renderer wrappers indefinitely.
        var expired = new List<Renderer>();
        foreach (var item in Instance.effectRenderers)
            if (item.Key == null) expired.Add(item.Key);
        foreach (var renderer in expired) Instance.effectRenderers.Remove(renderer);
        foreach (var renderer in effect.GetComponentsInChildren<Renderer>(true))
        {
            if (!Instance.effectRenderers.ContainsKey(renderer))
                Instance.effectRenderers.Add(renderer, renderer.enabled);
            renderer.enabled = Instance.EffectsEnabled && Instance.effectRenderers[renderer];
        }
    }

    public void SetLanguage(int value)
    {
        PlayerPrefs.SetInt(Key + "Language", value);
        ApplyLanguage();
        PlayClick();
    }

    private void ApplyLanguage()
    {
        bool vi = languageDropdown.value == 0;
        string[] text = vi
            ? new[] { "HIỆU ỨNG", "TỰ ĐỘNG LƯU", "LÊN CẤP", "KHÓA BÁN", "NGÔN NGỮ" }
            : new[] { "EFFECT", "AUTO SAVE", "LEVEL UP", "SELL LOCK", "LANGUAGE" };
        for (int i = 0; i < labels.Length; i++) labels[i].text = text[i];
        if (availabilityNote != null)
        {
            availabilityNote.text = vi
                ? "Tự động lưu, lên cấp và khóa bán: chưa khả dụng.\nNgôn ngữ áp dụng cho bảng cài đặt."
                : "Auto save, level up and sell lock: not available yet.\nLanguage applies to this settings panel.";
        }
    }
}
