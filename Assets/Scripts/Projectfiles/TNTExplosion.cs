using UnityEngine;
using System.Collections;

public class TNTExplosion : MonoBehaviour
{
    [SerializeField] private float animationDuration = 0.6f;
    [SerializeField] private float baseVisualDiameter = 1.89f;

    public void SetExplosionRadius(float radius)
    {
        if (radius <= 0f || baseVisualDiameter <= 0f)
            return;

        float scale = (radius * 2f) / baseVisualDiameter;
        transform.localScale = new Vector3(scale, scale, 1f);
    }

    private void Start()
    {
        Round1Settings.RegisterEffect(gameObject);
        StartCoroutine(DestroyAfterAnimation());
    }

    private IEnumerator DestroyAfterAnimation()
    {
        yield return new WaitForSeconds(animationDuration);

        Destroy(gameObject);
    }
}
