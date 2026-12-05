using System.Collections;
using UnityEngine;

public class BombArrowExplosion : MonoBehaviour
{
    [SerializeField] private float animationDuration = 0.25f;
    [SerializeField] private float baseVisualDiameter = 0.66f;
    [SerializeField] private float sizeMultiplier = 0.78f;
    [SerializeField] private float groundBaselineLocalY = -0.16f;

    private SpriteRenderer spriteRenderer;
    private Vector3 basePosition;
    private bool hasBasePosition;
    private Sprite lastAlignedSprite;

    public void SetExplosionRadius(float radius)
    {
        if (radius <= 0f || baseVisualDiameter <= 0f)
            return;

        float scale = ((radius * 2f) / baseVisualDiameter) * sizeMultiplier;
        transform.localScale = new Vector3(scale, scale, 1f);
        transform.rotation = Quaternion.identity;

        if (!hasBasePosition)
        {
            basePosition = transform.position;
            hasBasePosition = true;
        }

        lastAlignedSprite = null;
        AlignToCurrentSprite();
    }

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        basePosition = transform.position;
        hasBasePosition = true;
        transform.rotation = Quaternion.identity;
    }

    private void Start()
    {
        Round1Settings.RegisterEffect(gameObject);
        AlignToCurrentSprite();
        StartCoroutine(DestroyAfterAnimation());
    }

    private void LateUpdate()
    {
        AlignToCurrentSprite();
    }

    private void AlignToCurrentSprite()
    {
        if (spriteRenderer == null || spriteRenderer.sprite == null)
            return;

        if (spriteRenderer.sprite == lastAlignedSprite)
            return;

        lastAlignedSprite = spriteRenderer.sprite;
        float spriteMinY = spriteRenderer.sprite.bounds.min.y;
        float offsetLocalY = groundBaselineLocalY - spriteMinY;
        transform.position = basePosition + Vector3.up * (offsetLocalY * transform.localScale.y);
    }

    private IEnumerator DestroyAfterAnimation()
    {
        yield return new WaitForSeconds(animationDuration);
        Destroy(gameObject);
    }
}
