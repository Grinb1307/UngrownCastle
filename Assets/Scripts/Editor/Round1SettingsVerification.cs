using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>Batch-mode integration check using the actual saved scene and persistent On Click().</summary>
[InitializeOnLoad]
public static class Round1SettingsVerification
{
    private const string Running = "Round1Settings.Verifying";
    private const string Prefix = "UngrownCastle.Settings.";
    private static int frames;
    private static double started;
    private static bool tested;
    private static readonly string[] Keys = { "Sound", "Music", "Effects", "Language" };

    static Round1SettingsVerification()
    {
        if (SessionState.GetBool(Running, false))
        {
            started = EditorApplication.timeSinceStartup;
            EditorApplication.update += Tick;
        }
    }

    public static void Run()
    {
        UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/Round1_ForestScene.unity");
        foreach (string key in Keys)
        {
            SessionState.SetBool(Running + key, PlayerPrefs.HasKey(Prefix + key));
            SessionState.SetFloat(Running + key + "Value", key == "Sound" || key == "Music"
                ? PlayerPrefs.GetFloat(Prefix + key) : PlayerPrefs.GetInt(Prefix + key));
        }
        SessionState.SetString(Running + "Player", PlayerPrefs.GetString("UngrownCastle.Player.v1", ""));
        SessionState.SetBool(Running, true);
        EditorApplication.EnterPlaymode();
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static void Tick()
    {
        if (EditorApplication.timeSinceStartup - started > 120) { Finish(false, "Timed out"); return; }
        if (!EditorApplication.isPlaying || EditorApplication.isCompiling) return;
        frames++;
        // In this uGUI version Dropdown initializes its tween runner in Start,
        // so allow a frame after the first activation before driving controls.
        if (!tested && frames == 5)
        {
            if (!Round1Settings.Instance) { Finish(false, "Round1 Settings controller is inactive or missing"); return; }
            Round1Settings.Instance.Open();
        }
        if (!tested && frames == 10) Round1Settings.Instance.Close();
        if (frames < 15) return;
        try
        {
            if (!tested)
            {
                var settings = UnityEngine.Object.FindFirstObjectByType<Round1Settings>();
                Require(settings != null && !settings.IsOpen, "Panel must start closed");
                Require(settings.openButton.onClick.GetPersistentEventCount() > 0, "Missing serialized On Click");
                Time.timeScale = .5f;
                Canvas.ForceUpdateCanvases();
                var gear = (RectTransform)settings.openButton.transform;
                var click = new PointerEventData(EventSystem.current) {
                    position = RectTransformUtility.WorldToScreenPoint(null, gear.TransformPoint(gear.rect.center))
                };
                var targets = new System.Collections.Generic.List<RaycastResult>();
                EventSystem.current.RaycastAll(click, targets);
                Require(targets.Count > 0 && ExecuteEvents.GetEventHandler<IPointerClickHandler>(targets[0].gameObject) == gear.gameObject,
                    "Visible gear must receive pointer clicks");
                ExecuteEvents.ExecuteHierarchy(targets[0].gameObject, click, ExecuteEvents.pointerClickHandler);
                Require(settings.IsOpen && Time.timeScale == 0 && Round1Settings.BlocksGameplay, "Open must pause and block gameplay");
                settings.soundSlider.value = 0;
                settings.musicSlider.value = .32f;
                Require(settings.uiSource.volume == 0 && Mathf.Approximately(settings.musicSource.volume, .32f), "Audio channels must be independent");
                Require(Mathf.Approximately(PlayerPrefs.GetFloat(Prefix + "Music"), .32f), "Music preference not saved");
                var effect = new GameObject("Settings Test Effect", typeof(SpriteRenderer), typeof(BoxCollider2D));
                var renderer = effect.GetComponent<SpriteRenderer>();
                settings.effectDropdown.value = 1;
                Round1Settings.RegisterEffect(effect);
                Require(!renderer.enabled && effect.GetComponent<BoxCollider2D>().enabled, "Effect toggle must preserve gameplay colliders");
                settings.effectDropdown.value = 0;
                Require(renderer.enabled, "Effect renderer must restore");
                UnityEngine.Object.Destroy(effect);
                settings.languageDropdown.value = 1;
                Require(settings.labels.Length == 2 && settings.labels[1].text == "LANGUAGE" && settings.labels[0].text == "EFFECT", "English localization failed");
                settings.languageDropdown.value = 0;
                Require(settings.labels[1].text == "NGÔN NGỮ" && settings.labels[0].text == "HIỆU ỨNG", "Vietnamese localization failed");
                settings.effectDropdown.Show();
                Require(settings.effectDropdown.transform.Find("Dropdown List") != null, "Dropdown template did not open");
                settings.effectDropdown.Hide();
                settings.closeButton.onClick.Invoke();
                Require(!settings.IsOpen && Time.timeScale == .5f, "Close must restore the prior time scale");
                Time.timeScale = 0;
                settings.Open();
                settings.Close();
                Require(Time.timeScale == 0, "Already-paused game must remain paused");
                Time.timeScale = 1;
                settings.Open();
                settings.enabled = false;
                Require(Time.timeScale == 1 && !settings.IsOpen, "Disable must release pause");
                settings.enabled = true;
                settings.Open();
                settings.soundSlider.value = 1;
                settings.musicSlider.value = .75f;
                settings.languageDropdown.value = 1;
                Require(PlayerPrefs.GetString("UngrownCastle.Player.v1", "") == SessionState.GetString(Running + "Player", ""), "Player save was changed");
                Canvas.ForceUpdateCanvases();
                // Raycast the visible X, proving the overlay doesn't swallow the close action.
                var pointer = new PointerEventData(EventSystem.current);
                pointer.position = RectTransformUtility.WorldToScreenPoint(null, settings.closeButton.transform.TransformPoint(((RectTransform)settings.closeButton.transform).rect.center));
                var hits = new System.Collections.Generic.List<RaycastResult>();
                EventSystem.current.RaycastAll(pointer, hits);
                Require(hits.Count > 0 && hits[0].gameObject == settings.closeButton.gameObject, "Close button is not the top raycast target");
                tested = true;
                frames = 0;
                Debug.Log("ROUND1_SETTINGS_FUNCTIONAL_CHECKS_OK");
            }
            else if (frames > 40)
            {
                CapturePreview();
                Round1Settings.Instance.Close();
                Finish(true, "Open/close, pause restoration, input blocking, independent audio, preferences, effect renderers, dropdown, localization, close raycast and unchanged player data passed.");
            }
        }
        catch (Exception exception) { Finish(false, exception.ToString()); }
    }

    private static void CapturePreview()
    {
        // ScreenCapture has no Game View backbuffer in batch mode. Render the actual
        // scene and canvases into a texture instead, without saving these temporary changes.
        Camera camera = Camera.main;
        Require(camera != null, "Missing preview camera");
        var canvases = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None);
        var overlayCanvases = new System.Collections.Generic.List<Canvas>();
        var target = new RenderTexture(1920, 1080, 24);
        var previousTarget = camera.targetTexture;
        var previousActive = RenderTexture.active;
        var pixels = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
        try
        {
            camera.targetTexture = target;
            foreach (var canvas in canvases)
            {
                if (canvas.renderMode != RenderMode.ScreenSpaceOverlay) continue;
                overlayCanvases.Add(canvas);
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 1;
            }
            Canvas.ForceUpdateCanvases();
            camera.Render();
            RenderTexture.active = target;
            pixels.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
            pixels.Apply();
            File.WriteAllBytes("Logs/settings-preview.png", pixels.EncodeToPNG());
        }
        finally
        {
            foreach (var canvas in overlayCanvases) canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            camera.targetTexture = previousTarget;
            RenderTexture.active = previousActive;
            UnityEngine.Object.Destroy(pixels);
            target.Release();
            UnityEngine.Object.Destroy(target);
        }
    }

    private static void Finish(bool success, string message)
    {
        EditorApplication.update -= Tick;
        SessionState.SetBool(Running, false);
        foreach (string key in Keys)
        {
            if (!SessionState.GetBool(Running + key, false)) PlayerPrefs.DeleteKey(Prefix + key);
            else if (key == "Sound" || key == "Music") PlayerPrefs.SetFloat(Prefix + key, SessionState.GetFloat(Running + key + "Value", 0));
            else PlayerPrefs.SetInt(Prefix + key, (int)SessionState.GetFloat(Running + key + "Value", 0));
        }
        PlayerPrefs.Save();
        File.WriteAllText("Logs/settings-verification.txt", (success ? "PASS\n" : "FAIL\n") + message);
        Debug.Log("ROUND1_SETTINGS_VERIFY_" + (success ? "OK: " : "FAILED: ") + message);
        EditorApplication.Exit(success ? 0 : 1);
    }
}
