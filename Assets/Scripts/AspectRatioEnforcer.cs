using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Locks Camera.main to a 16:9 viewport across all screen aspect ratios
/// with clean black letterbox/pillarbox margins on wider or taller devices.
/// </summary>
public sealed class AspectRatioEnforcer : MonoBehaviour
{
    public static AspectRatioEnforcer Instance { get; private set; }

    private const float TargetAspect = 16f / 9f;

    private Camera backdropCamera;
    private Camera lastAppliedCamera;
    private int lastScreenWidth;
    private int lastScreenHeight;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoEnsureInstance()
    {
        if (Instance != null) return;

        AspectRatioEnforcer existing = FindFirstObjectByType<AspectRatioEnforcer>();
        if (existing != null)
        {
            Instance = existing;
            return;
        }

        GameObject go = new GameObject("AspectRatioEnforcer");
        Instance = go.AddComponent<AspectRatioEnforcer>();
        DontDestroyOnLoad(go);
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
        EnsureBackdropCamera();
        SceneManager.sceneLoaded += HandleSceneLoaded;
        ApplyIfNeeded(force: true);
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        ApplyIfNeeded(force: true);
    }

    private void Update()
    {
        ApplyIfNeeded(force: false);
    }

    private void EnsureBackdropCamera()
    {
        if (backdropCamera != null) return;

        GameObject child = new GameObject("LetterboxBackdropCamera");
        child.transform.SetParent(transform, false);
        backdropCamera = child.AddComponent<Camera>();
        backdropCamera.depth = -100f;
        backdropCamera.cullingMask = 0;
        backdropCamera.clearFlags = CameraClearFlags.SolidColor;
        backdropCamera.backgroundColor = Color.black;
        backdropCamera.rect = new Rect(0f, 0f, 1f, 1f);
        backdropCamera.orthographic = true;
        backdropCamera.allowHDR = false;
        backdropCamera.allowMSAA = false;
        backdropCamera.enabled = false;
    }

    private void ApplyIfNeeded(bool force)
    {
        if (Screen.width <= 0 || Screen.height <= 0) return;

        Camera cam = Camera.main;
        if (cam == null) return;

        if (!force && cam == lastAppliedCamera &&
            Screen.width == lastScreenWidth && Screen.height == lastScreenHeight)
        {
            return;
        }

        lastAppliedCamera = cam;
        lastScreenWidth = Screen.width;
        lastScreenHeight = Screen.height;

        EnsureBackdropCamera();

        float windowAspect = (float)Screen.width / Screen.height;
        float scaleHeight = windowAspect / TargetAspect;

        if (Mathf.Abs(scaleHeight - 1f) < 0.002f)
        {
            cam.rect = new Rect(0f, 0f, 1f, 1f);
            if (backdropCamera != null) backdropCamera.enabled = false;
        }
        else if (scaleHeight < 1f)
        {
            cam.rect = new Rect(0f, (1f - scaleHeight) * 0.5f, 1f, scaleHeight);
            if (backdropCamera != null) backdropCamera.enabled = true;
        }
        else
        {
            float scaleWidth = 1f / scaleHeight;
            cam.rect = new Rect((1f - scaleWidth) * 0.5f, 0f, scaleWidth, 1f);
            if (backdropCamera != null) backdropCamera.enabled = true;
        }
    }
}
