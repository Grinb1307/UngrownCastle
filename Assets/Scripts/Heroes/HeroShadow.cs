using UnityEngine;

[ExecuteAlways]
public class HeroShadow : MonoBehaviour
{
    private const string ShadowObjectName = "HeroShadow";

    [Header("Shadow Visual")]
    [SerializeField] private Sprite shadowSprite;
    [SerializeField] private Color shadowColor = new Color(0f, 0f, 0f, 0.45f);
    [SerializeField] [Range(0.2f, 1.2f)] private float widthRatio = 0.78f;
    [SerializeField] [Range(0.1f, 0.6f)] private float heightToWidthRatio = 0.28f;
    [SerializeField] private float verticalOffset = 0.02f;
    [SerializeField] private int sortingOrderOffset = -1;

    private GameObject shadowObject;
    private SpriteRenderer shadowRenderer;
    private bool needsRefresh;

    private static Sprite fallbackOvalSprite;

    private void OnEnable()
    {
        needsRefresh = true;
        if (!Application.isPlaying)
        {
            RefreshShadow();
        }
    }

    private void Start()
    {
        if (Application.isPlaying)
        {
            RefreshShadow();
        }
    }

    private void OnValidate()
    {
        needsRefresh = true;
    }

    private void LateUpdate()
    {
        if (!Application.isPlaying)
        {
            if (needsRefresh || transform.hasChanged)
            {
                transform.hasChanged = false;
                RefreshShadow();
            }
        }
        else if (needsRefresh)
        {
            RefreshShadow();
        }
    }

    private void OnDisable()
    {
        if (!Application.isPlaying)
        {
            CleanupEditorShadow();
        }
        else if (shadowRenderer != null)
        {
            shadowRenderer.enabled = false;
        }
    }

    private void OnDestroy()
    {
        if (shadowObject != null)
        {
            if (Application.isPlaying)
            {
                Destroy(shadowObject);
            }
            else
            {
                DestroyImmediate(shadowObject);
            }

            shadowObject = null;
            shadowRenderer = null;
        }
    }

    public void RefreshShadow()
    {
        needsRefresh = false;

        if (!TryMeasureHeroBounds(
            out Bounds referenceBounds,
            out bool hasLegs,
            out Bounds legBounds,
            out int sortingLayerId,
            out int minSortingOrder,
            out Material referenceMaterial))
        {
            if (shadowRenderer != null)
            {
                shadowRenderer.enabled = false;
            }
            return;
        }

        EnsureShadowObject();
        if (shadowRenderer == null)
            return;

        Sprite spriteToUse = shadowSprite != null ? shadowSprite : GetFallbackOvalSprite();
        if (spriteToUse == null)
            return;

        shadowRenderer.sprite = spriteToUse;
        shadowRenderer.color = shadowColor;
        shadowRenderer.sortingLayerID = sortingLayerId;
        shadowRenderer.sortingOrder = minSortingOrder + sortingOrderOffset;
        shadowRenderer.enabled = true;

        if (referenceMaterial != null)
        {
            shadowRenderer.sharedMaterial = referenceMaterial;
        }

        float heroWidth = referenceBounds.size.x;
        if (heroWidth <= 0.001f)
            return;

        float centerX = hasLegs ? legBounds.center.x : referenceBounds.center.x;
        float footY = hasLegs ? legBounds.min.y : referenceBounds.min.y;

        float targetWidth = heroWidth * widthRatio;
        if (hasLegs)
        {
            float minFootCover = Mathf.Min(heroWidth * 0.92f, legBounds.size.x * 1.15f);
            targetWidth = Mathf.Max(targetWidth, minFootCover);
        }

        float targetHeight = targetWidth * heightToWidthRatio;

        Transform shadowTransform = shadowObject.transform;
        shadowTransform.rotation = Quaternion.identity;
        shadowTransform.position = new Vector3(centerX, footY + verticalOffset, transform.position.z);

        Vector2 spriteSize = spriteToUse.bounds.size;
        if (spriteSize.x > 0.0001f && spriteSize.y > 0.0001f)
        {
            float invScaleX = transform.InverseTransformVector(Vector3.right).magnitude;
            float invScaleY = transform.InverseTransformVector(Vector3.up).magnitude;

            float localScaleX = (targetWidth / spriteSize.x) * invScaleX;
            float localScaleY = (targetHeight / spriteSize.y) * invScaleY;
            shadowTransform.localScale = new Vector3(localScaleX, localScaleY, 1f);
        }
    }

    private void EnsureShadowObject()
    {
        if (shadowObject == null)
        {
            Transform existing = transform.Find(ShadowObjectName);
            if (existing != null)
            {
                shadowObject = existing.gameObject;
                shadowRenderer = shadowObject.GetComponent<SpriteRenderer>();
                if (shadowRenderer == null)
                {
                    shadowRenderer = shadowObject.AddComponent<SpriteRenderer>();
                }
            }
            else
            {
                shadowObject = new GameObject(ShadowObjectName);
                shadowObject.transform.SetParent(transform, false);
                shadowRenderer = shadowObject.AddComponent<SpriteRenderer>();
            }
        }

        if (shadowObject != null)
        {
            shadowObject.hideFlags = Application.isPlaying ? HideFlags.None : HideFlags.DontSave;
        }
    }

    private void CleanupEditorShadow()
    {
        if (shadowObject != null && (shadowObject.hideFlags & HideFlags.DontSave) != 0)
        {
            DestroyImmediate(shadowObject);
            shadowObject = null;
            shadowRenderer = null;
        }
    }

    private bool TryMeasureHeroBounds(
        out Bounds referenceBounds,
        out bool hasLegs,
        out Bounds legBounds,
        out int sortingLayerId,
        out int minSortingOrder,
        out Material referenceMaterial)
    {
        referenceBounds = default;
        hasLegs = false;
        legBounds = default;
        sortingLayerId = 0;
        minSortingOrder = int.MaxValue;
        referenceMaterial = null;

        bool hasAll = false;
        Bounds allBounds = default;
        bool hasBody = false;
        Bounds bodyBounds = default;

        SpriteRenderer[] renderers = GetComponentsInChildren<SpriteRenderer>(true);
        foreach (SpriteRenderer sr in renderers)
        {
            if (sr == null || sr == shadowRenderer || !sr.enabled || sr.sprite == null)
                continue;

            if (!IsActiveUnderRoot(sr.transform))
                continue;

            string lowerName = sr.gameObject.name.ToLowerInvariant();
            if (lowerName.Contains("shadow") || IsExcludedEffect(lowerName))
                continue;

            Bounds b = sr.bounds;
            if (b.size.x <= 0.0001f && b.size.y <= 0.0001f)
                continue;

            if (sr.sortingOrder < minSortingOrder)
            {
                minSortingOrder = sr.sortingOrder;
                sortingLayerId = sr.sortingLayerID;
            }

            if (referenceMaterial == null && sr.sharedMaterial != null)
            {
                referenceMaterial = sr.sharedMaterial;
            }

            if (!hasAll)
            {
                allBounds = b;
                hasAll = true;
            }
            else
            {
                allBounds.Encapsulate(b);
            }

            if (IsLegName(lowerName))
            {
                if (!hasLegs)
                {
                    legBounds = b;
                    hasLegs = true;
                }
                else
                {
                    legBounds.Encapsulate(b);
                }
            }

            if (!IsWeaponOrProp(lowerName))
            {
                if (!hasBody)
                {
                    bodyBounds = b;
                    hasBody = true;
                }
                else
                {
                    bodyBounds.Encapsulate(b);
                }
            }
        }

        if (!hasAll)
            return false;

        referenceBounds = hasBody ? bodyBounds : allBounds;
        if (minSortingOrder == int.MaxValue)
        {
            minSortingOrder = 0;
        }

        return true;
    }

    private bool IsActiveUnderRoot(Transform node)
    {
        Transform current = node;
        while (current != null && current != transform)
        {
            if (!current.gameObject.activeSelf)
                return false;

            current = current.parent;
        }

        return current == transform;
    }

    private static bool IsLegName(string lowerName)
    {
        return lowerName.Contains("characters_184") ||
               lowerName.Contains("foot") ||
               lowerName.Contains("leg");
    }

    private static bool IsExcludedEffect(string lowerName)
    {
        return lowerName.Contains("explosion") ||
               lowerName.Contains("targetingcircle") ||
               lowerName.Contains("lightningball") ||
               lowerName.Contains("skill") ||
               lowerName.Contains("ultimate") ||
               lowerName.Contains("heart");
    }

    private static bool IsWeaponOrProp(string lowerName)
    {
        return lowerName == "bow" ||
               lowerName == "bazooka" ||
               lowerName == "staff" ||
               lowerName == "scythe" ||
               lowerName == "sword" ||
               lowerName == "flintlock" ||
               lowerName == "knife" ||
               lowerName == "hammer" ||
               lowerName == "stick" ||
               lowerName == "vessel" ||
               lowerName == "projectfiles" ||
               lowerName == "spear" ||
               lowerName == "wand" ||
               lowerName == "arrow";
    }

    private static Sprite GetFallbackOvalSprite()
    {
        if (fallbackOvalSprite != null)
            return fallbackOvalSprite;

        const int width = 64;
        const int height = 32;
        Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;

        Color[] pixels = new Color[width * height];
        float rx = width * 0.5f;
        float ry = height * 0.5f;

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                float dx = (x + 0.5f - rx) / rx;
                float dy = (y + 0.5f - ry) / ry;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                float alpha = Mathf.Clamp01((1f - dist) * 5f);
                pixels[y * width + x] = new Color(1f, 1f, 1f, alpha);
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();

        fallbackOvalSprite = Sprite.Create(
            tex,
            new Rect(0f, 0f, width, height),
            new Vector2(0.5f, 0.5f),
            100f
        );

        return fallbackOvalSprite;
    }
}
