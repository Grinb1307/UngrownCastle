using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UngrownCastle.Enemies;

public interface ISlowable
{
    void ApplySlow(float multiplier, float duration);
}

public class IceSpikeZone : MonoBehaviour
{
    private float explosionRadius;
    private float damage;
    private float freezeDuration;
    private float lifeTime;
    private LayerMask enemyLayer;

    private Vector3 originalScale;

    public void Initialize(
        float radius,
        float skillDamage,
        float duration,
        float lifetime,
        LayerMask layer)
    {
        explosionRadius = radius;
        damage = skillDamage;
        freezeDuration = duration;
        lifeTime = lifetime;
        enemyLayer = layer;

        originalScale = transform.localScale;

        transform.localScale = Vector3.zero;

        StartCoroutine(GrowSpikes());
        ApplyEffect();

        Destroy(gameObject, lifeTime);
    }

    // Gai băng mọc lên
    private IEnumerator GrowSpikes()
    {
        float timer = 0f;
        float growDuration = 0.25f;

        while (timer < growDuration)
        {
            timer += Time.deltaTime;

            float progress = Mathf.Clamp01(timer / growDuration);

            transform.localScale =
                originalScale * progress;

            yield return null;
        }

        transform.localScale = originalScale;
    }

    // Áp dụng sát thương và đóng băng lên Enemy trong vùng
    private void ApplyEffect()
    {
        Collider2D[] enemies = Physics2D.OverlapCircleAll(
            transform.position,
            explosionRadius,
            enemyLayer
        );

        HashSet<Enemy> affectedEnemies = new HashSet<Enemy>();

        foreach (Collider2D enemyCollider in enemies)
        {
            Enemy enemyComponent =
                enemyCollider.GetComponentInParent<Enemy>();

            if (enemyComponent == null || enemyComponent.IsDead || affectedEnemies.Contains(enemyComponent))
                continue;

            affectedEnemies.Add(enemyComponent);

            // Gây sát thương
            enemyComponent.TakeDamage(damage);

            // Đóng băng Enemy hoàn toàn thay vì làm chậm
            enemyComponent.Freeze(freezeDuration);
        }
    }
}
