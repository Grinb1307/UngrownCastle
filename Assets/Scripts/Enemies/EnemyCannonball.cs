using System.Collections;
using UnityEngine;

namespace UngrownCastle.Enemies
{
    /// <summary>
    /// Parabolic artillery cannonball fired by ranged flying/siege enemies (e.g., OrcZeppelin).
    /// </summary>
    public class EnemyCannonball : MonoBehaviour
    {
        private static Sprite fallbackCannonballSprite;

        private Vector3 startPos;
        private Vector3 targetPos;
        private float arcHeight;
        private float damage;
        private CastleUpgrades targetCastle;
        private Collider2D targetCollider;
        private SpriteRenderer spriteRenderer;
        private float duration;
        private float elapsed;
        private bool launched;
        private bool impacted;

        /// <summary>
        /// Launches the cannonball along a parabolic arc toward the castle target.
        /// </summary>
        public void Launch(
            Vector3 startPosition,
            Vector3 targetPosition,
            float speed,
            float arc,
            float hitDamage,
            CastleUpgrades castle,
            Sprite sprite = null,
            Collider2D castleCollider = null)
        {
            startPos = startPosition;
            targetPos = targetPosition;
            arcHeight = Mathf.Max(0.15f, arc);
            damage = Mathf.Max(0f, hitDamage);
            targetCastle = castle;
            targetCollider = castleCollider;

            float dist = Vector3.Distance(startPos, targetPos);
            duration = Mathf.Max(0.25f, dist / Mathf.Max(0.5f, speed));
            elapsed = 0f;
            launched = true;
            impacted = false;

            transform.position = startPos;

            spriteRenderer = GetComponent<SpriteRenderer>();
            if (spriteRenderer == null)
            {
                spriteRenderer = gameObject.AddComponent<SpriteRenderer>();
            }
            spriteRenderer.sprite = sprite != null ? sprite : GetOrCreateFallbackSprite();
            spriteRenderer.sortingOrder = 12;
            transform.localScale = Vector3.one * 0.85f;
        }

        private void Update()
        {
            if (!launched || impacted) return;

            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);

            Vector3 linearPos = Vector3.Lerp(startPos, targetPos, t);
            float parabolicOffset = 4f * arcHeight * t * (1f - t);
            Vector3 nextPos = linearPos + new Vector3(0f, parabolicOffset, 0f);

            Vector3 velocity = nextPos - transform.position;
            if (velocity.sqrMagnitude > 0.00001f)
            {
                transform.Rotate(0f, 0f, -360f * Time.deltaTime);
            }

            transform.position = nextPos;

            if (targetCollider != null && targetCollider.enabled && targetCollider.OverlapPoint(nextPos))
            {
                OnImpact();
                return;
            }

            if (t >= 1f)
            {
                OnImpact();
            }
        }

        private void OnImpact()
        {
            impacted = true;

            if (targetCastle != null && damage > 0f)
            {
                targetCastle.TakeDamage(damage);
            }

            StartCoroutine(ImpactPuffRoutine());
        }

        private IEnumerator ImpactPuffRoutine()
        {
            if (spriteRenderer != null)
            {
                spriteRenderer.color = new Color(1f, 0.55f, 0.2f, 0.9f);
            }

            Vector3 baseScale = transform.localScale;
            float puffTime = 0.18f;
            float t = 0f;

            while (t < puffTime)
            {
                t += Time.deltaTime;
                float norm = Mathf.Clamp01(t / puffTime);
                transform.localScale = Vector3.Lerp(baseScale * 1.15f, baseScale * 2.1f, norm);
                if (spriteRenderer != null)
                {
                    Color c = spriteRenderer.color;
                    c.a = Mathf.Lerp(0.9f, 0f, norm);
                    spriteRenderer.color = c;
                }
                yield return null;
            }

            Destroy(gameObject);
        }

        private static Sprite GetOrCreateFallbackSprite()
        {
            if (fallbackCannonballSprite != null) return fallbackCannonballSprite;

            const int size = 24;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point
            };

            Vector2 center = new Vector2(size * 0.5f, size * 0.5f);
            float radius = size * 0.44f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), center);
                    if (d > radius)
                    {
                        tex.SetPixel(x, y, Color.clear);
                    }
                    else if (d > radius - 1.8f)
                    {
                        tex.SetPixel(x, y, new Color(0.08f, 0.08f, 0.10f, 1f));
                    }
                    else
                    {
                        float spec = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), center + new Vector2(-3f, 3f));
                        Color col = spec < 3.2f
                            ? new Color(0.65f, 0.68f, 0.72f, 1f)
                            : new Color(0.22f, 0.24f, 0.28f, 1f);
                        tex.SetPixel(x, y, col);
                    }
                }
            }

            tex.Apply();
            fallbackCannonballSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 64f);
            return fallbackCannonballSprite;
        }
    }
}
