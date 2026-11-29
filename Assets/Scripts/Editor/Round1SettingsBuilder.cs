using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Builds editable, serialized UI objects only in Round1.</summary>
public static class Round1SettingsBuilder
{
    private const string ScenePath = "Assets/Scenes/Round1_ForestScene.unity";
    private const string Art = "Assets/Resources/Calendar+Setting/Setting/";
    private static Font font;
    private static readonly Color Lime = new Color(.75f, .96f, .02f);

    [MenuItem("Tools/Ungrown Castle/Rebuild Round1 Settings")]
    public static void Build()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var scene = EditorSceneManager.OpenScene(ScenePath);
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        var old = GameObject.Find("Round1 Settings");
        if (old != null) UnityEngine.Object.DestroyImmediate(old);
        var open = scene.GetRootGameObjects().SelectMany(x => x.GetComponentsInChildren<Button>(true))
            .Single(x => x.name == "Setting_btn");
        var root = new GameObject("Round1 Settings", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(2560, 1440);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        var controller = root.AddComponent<Round1Settings>();
        controller.openButton = open;
        var overlay = Rect("Settings Overlay", root.transform, 0, 0, 0, 0);
        Stretch(overlay);
        controller.panel = overlay.gameObject;
        var shade = overlay.gameObject.AddComponent<Image>();
        shade.color = new Color(0, 0, 0, .58f);
        shade.raycastTarget = true;
        var safe = Rect("Safe Area", overlay, 0, 0, 0, 0);
        Stretch(safe);
        controller.safeArea = safe;
        var panel = Rect("Settings Panel", safe, 0, 0, 906, 1272);
        panel.anchorMin = panel.anchorMax = new Vector2(1, .5f);
        panel.pivot = new Vector2(1, .5f);
        panel.anchoredPosition = new Vector2(-36, 0);
        var background = panel.gameObject.AddComponent<Image>();
        background.sprite = Sprite("panel_background");
        background.raycastTarget = true;
        ArtImage("Title", panel, "title_settings", 129, 43, 306, 80);
        var close = ArtImage("Close", panel, "close_button", 786, 69, 116, 119);
        close.raycastTarget = true;
        controller.closeButton = close.gameObject.AddComponent<Button>();
        controller.closeButton.targetGraphic = close;
        ArtImage("X", close.transform, "close_x", 24, 28, 64, 60);
        UnityEventTools.AddPersistentListener(controller.closeButton.onClick, controller.Close);
        // This is visible in the existing button's Inspector On Click().
        for (int i = open.onClick.GetPersistentEventCount() - 1; i >= 0; i--)
            if (open.onClick.GetPersistentMethodName(i) == "Open") UnityEventTools.RemovePersistentListener(open.onClick, i);
        UnityEventTools.AddPersistentListener(open.onClick, controller.Open);

        ArtImage("Sound Icon", panel, "icon_sound", 70, 168, 127, 103);
        ArtImage("Music Icon", panel, "icon_music", 70, 299, 98, 110);
        controller.soundSlider = Slider(panel, "Sound Volume", 268, 178, 542, 85);
        controller.musicSlider = Slider(panel, "Music Volume", 268, 311, 542, 85);
        controller.soundValue = Label(panel, "Sound Percent", "100%", 680, 259, 140, 36, 26);
        controller.musicValue = Label(panel, "Music Percent", "75%", 680, 392, 140, 36, 26);

        string[] icons = { "icon_effect", "icon_autosave", "icon_levelup", "icon_sell_lock", "icon_language" };
        string[] captions = { "HIỆU ỨNG", "TỰ ĐỘNG LƯU", "LÊN CẤP", "KHÓA BÁN", "NGÔN NGỮ" };
        float[] y = { 428, 616, 759, 902, 1045 };
        controller.labels = new Text[5];
        for (int i = 0; i < y.Length; i++)
        {
            ArtImage(icons[i], panel, icons[i], 68, y[i] - 5, 114, 110);
            controller.labels[i] = Label(panel, "Label " + i, captions[i], 238, y[i], 340, 96, 45);
        }
        ArtImage("Separator", panel, "separator", 91, 556, 721, 10);
        controller.effectDropdown = Dropdown(panel, "Effects", 592, 428, new[] { "ON", "OFF" });
        controller.languageDropdown = Dropdown(panel, "Language", 592, 1045, new[] { "VI", "EN" });
        for (int i = 1; i <= 3; i++)
        {
            var control = ArtImage("Unavailable " + i, panel,
                i == 1 ? "autosave_toggle" : i == 2 ? "levelup_toggle" : "sell_dropdown", 592, y[i], 222, 96);
            var button = control.gameObject.AddComponent<Button>();
            button.targetGraphic = control;
            button.interactable = false;
            Label(control.transform, "Unavailable", "--", 0, 0, 222, 96, 45);
        }
        controller.availabilityNote = Label(panel, "Availability Note", "Tự động lưu, lên cấp và khóa bán: chưa khả dụng.\nNgôn ngữ áp dụng cho bảng cài đặt.", 80, 1170, 740, 72, 25);
        controller.availabilityNote.alignment = TextAnchor.MiddleCenter;
        controller.availabilityNote.color = new Color(.9f, .84f, .7f);
        controller.musicSource = Audio(root.transform, "Settings Music", "bgm", true);
        controller.uiSource = Audio(root.transform, "Settings UI Sound", "Button", false);
        controller.soundSlider.value = 1;
        controller.musicSlider.value = .75f;
        overlay.gameObject.SetActive(false);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("ROUND1_SETTINGS_BUILD_OK");
    }

    private static AudioSource Audio(Transform parent, string name, string clip, bool loop)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var source = go.AddComponent<AudioSource>();
        source.clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/GrowCastleSprites/Assets/AudioClip/" + clip + ".ogg");
        source.loop = loop;
        source.playOnAwake = false;
        source.spatialBlend = 0;
        return source;
    }

    private static Sprite Sprite(string name)
    {
        // The source textures have auto-sliced sprites (e.g. only half the title).
        // Import an unchanged copy as a full-rect sprite without touching shared source assets.
        const string folder = "Assets/SettingsUI";
        if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets", "SettingsUI");
        string path = folder + "/" + name + ".png";
        if (!File.Exists(path))
        {
            File.Copy(Art + name + ".png", path);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
        }
        var result = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (result == null) throw new InvalidOperationException("Missing settings sprite: " + name);
        return result;
    }

    private static RectTransform Rect(string name, Transform parent, float x, float y, float w, float h)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = 5;
        var rect = go.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
        rect.pivot = new Vector2(0, 1);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(w, h);
        return rect;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    private static Image ArtImage(string name, Transform parent, string sprite, float x, float y, float w, float h)
    {
        var image = Rect(name, parent, x, y, w, h).gameObject.AddComponent<Image>();
        if (sprite != null) image.sprite = Sprite(sprite);
        image.raycastTarget = false;
        return image;
    }

    private static Text Label(Transform parent, string name, string text, float x, float y, float w, float h, int size)
    {
        var label = Rect(name, parent, x, y, w, h).gameObject.AddComponent<Text>();
        label.font = font;
        label.text = text;
        label.fontSize = size;
        label.fontStyle = FontStyle.Bold;
        label.resizeTextForBestFit = true;
        label.resizeTextMinSize = size / 2;
        label.resizeTextMaxSize = size;
        label.alignment = TextAnchor.MiddleLeft;
        label.raycastTarget = false;
        var outline = label.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(.12f, .11f, .1f, 1);
        outline.effectDistance = new Vector2(2, -2);
        return label;
    }

    private static Slider Slider(Transform parent, string name, float x, float y, float w, float h)
    {
        var rect = Rect(name, parent, x, y, w, h);
        var hit = rect.gameObject.AddComponent<Image>();
        hit.color = Color.clear;
        var slider = rect.gameObject.AddComponent<Slider>();
        var track = ArtImage("Track", rect, null, 25, 18, w - 50, 49);
        track.color = new Color(.9f, .87f, .8f);
        var fillArea = Rect("Fill Area", rect, 25, 18, w - 50, 49);
        var fill = ArtImage("Fill", fillArea, null, 0, 0, 0, 0);
        Stretch(fill.rectTransform);
        fill.color = Lime;
        var handleArea = Rect("Handle Area", rect, 25, 0, w - 50, h);
        var handle = ArtImage("Handle", handleArea, "sound_handle", 0, 0, 50, h);
        handle.rectTransform.pivot = new Vector2(.5f, .5f);
        handle.rectTransform.anchorMin = handle.rectTransform.anchorMax = new Vector2(0, .5f);
        handle.rectTransform.anchoredPosition = Vector2.zero;
        handle.rectTransform.sizeDelta = new Vector2(50, 0);
        slider.fillRect = fill.rectTransform;
        slider.handleRect = handle.rectTransform;
        slider.targetGraphic = handle;
        slider.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
        return slider;
    }

    private static Dropdown Dropdown(Transform parent, string name, float x, float y, string[] options)
    {
        var image = ArtImage(name, parent, "effect_dropdown", x, y, 222, 96);
        image.raycastTarget = true;
        var dropdown = image.gameObject.AddComponent<Dropdown>();
        dropdown.targetGraphic = image;
        dropdown.captionText = Label(image.transform, "Value", options[0], 28, 0, 130, 96, 44);
        ArtImage("Arrow", image.transform, "effect_arrow", 159, 25, 42, 47);
        var template = Rect("Template", image.transform, 0, 0, 222, 180);
        template.anchorMin = template.anchorMax = Vector2.zero;
        template.pivot = Vector2.zero;
        template.anchoredPosition = new Vector2(0, 100); // open upward, including the bottom language row
        template.gameObject.AddComponent<Image>().color = new Color(.28f, .23f, .19f);
        var scroll = template.gameObject.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.vertical = false;
        var viewport = Rect("Viewport", template, 0, 0, 0, 0);
        Stretch(viewport);
        viewport.gameObject.AddComponent<RectMask2D>();
        var content = Rect("Content", viewport, 0, 0, 222, 90);
        var item = Rect("Item", content, 0, 0, 222, 90);
        var itemBackground = item.gameObject.AddComponent<Image>();
        itemBackground.color = new Color(.58f, .52f, .42f);
        var toggle = item.gameObject.AddComponent<Toggle>();
        toggle.targetGraphic = itemBackground;
        var check = ArtImage("Check", item, null, 8, 30, 8, 30);
        check.color = Lime;
        toggle.graphic = check;
        dropdown.itemText = Label(item, "Item Label", "ON", 28, 0, 180, 90, 44);
        scroll.viewport = viewport;
        scroll.content = content;
        dropdown.template = template;
        dropdown.ClearOptions();
        dropdown.AddOptions(options.ToList());
        template.gameObject.SetActive(false);
        return dropdown;
    }
}
