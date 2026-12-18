using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UngrownCastle.Enemies;

public class ZeusSkill : MonoBehaviour
{
    [Header("Cài đặt hiệu ứng")]
    public float duration = 0.2f;      // Thời gian hoàn thành hiệu ứng sét đánh (giây)
    public float hideDelay = 0.3f;     // Thời gian lưu lại trên màn hình trước khi tắt
    public float boltYOffset = 0f;     // Độ lệch Y bổ sung nếu muốn tinh chỉnh thêm

    private Transform[] childTransforms;
    private Transform[] activeTargets;
    private Vector3[] targetLocalPositions; // Lưu vị trí gốc của các con
    private Vector3[] targetScales;         // Lưu kích thước gốc của các con
    private Vector3[] animStartLocalPositions;
    private Vector3[] animEndLocalPositions;
    private float[] animEndScaleY;

    private float timer = 0f;
    private bool isAnimating = false;

    void Awake()
    {
        EnsureInitialized();
    }

    private void EnsureInitialized()
    {
        if (childTransforms != null) return;

        int childCount = transform.childCount;
        childTransforms = new Transform[childCount];
        activeTargets = new Transform[childCount];
        targetLocalPositions = new Vector3[childCount];
        targetScales = new Vector3[childCount];
        animStartLocalPositions = new Vector3[childCount];
        animEndLocalPositions = new Vector3[childCount];
        animEndScaleY = new float[childCount];

        for (int i = 0; i < childCount; i++)
        {
            Transform child = transform.GetChild(i);
            childTransforms[i] = child;
            activeTargets[i] = null;
            targetLocalPositions[i] = child.localPosition;
            targetScales[i] = child.localScale;
            animEndLocalPositions[i] = targetLocalPositions[i];
            animStartLocalPositions[i] = targetLocalPositions[i] + new Vector3(0f, targetScales[i].y, 0f);
            animEndScaleY[i] = targetScales[i].y;
        }
    }

    private Vector2 GetColliderCenter(Transform target)
    {
        if (target == null) return Vector2.zero;

        Collider2D col = target.GetComponentInChildren<Collider2D>();
        if (col != null && col.enabled)
        {
            return col.bounds.center;
        }
        return target.position;
    }

    private void ComputeBoltWorldPositions(
        int boltIndex,
        Vector2 colliderCenter,
        out Vector3 worldStart,
        out Vector3 worldEnd,
        out float finalScaleY)
    {
        Transform bolt = childTransforms[boltIndex];
        Camera cam = Camera.main;

        float parentLossyY = Mathf.Abs(transform.lossyScale.y);
        if (parentLossyY < 0.0001f) parentLossyY = 1f;

        float skyTopY = (cam != null && cam.orthographic)
            ? cam.transform.position.y + cam.orthographicSize + 0.5f
            : colliderCenter.y + 6f;

        float desiredWorldHeight = Mathf.Max(skyTopY - (colliderCenter.y + boltYOffset), 1.5f);

        SpriteRenderer sr = bolt != null ? bolt.GetComponent<SpriteRenderer>() : null;
        float spriteHeight = (sr != null && sr.sprite != null) ? sr.sprite.bounds.size.y : 1f;
        finalScaleY = desiredWorldHeight / Mathf.Max(spriteHeight * parentLossyY, 0.001f);

        float boltWorldScaleX = transform.lossyScale.x * targetScales[boltIndex].x;
        float spriteCenterOffsetX = (sr != null && sr.sprite != null) ? sr.sprite.bounds.center.x * boltWorldScaleX : 0f;
        float alignedX = colliderCenter.x - spriteCenterOffsetX;

        worldStart = new Vector3(alignedX, skyTopY, 0f);
        worldEnd = new Vector3(alignedX, skyTopY - desiredWorldHeight * 0.5f, 0f);
    }

    public void TriggerSkill()
    {
        StopAllCoroutines();
        gameObject.SetActive(true);
        EnsureInitialized();

        if (childTransforms == null || childTransforms.Length == 0) return;

        for (int i = 0; i < childTransforms.Length; i++)
        {
            activeTargets[i] = null;
            if (childTransforms[i] == null) continue;

            childTransforms[i].gameObject.SetActive(true);

            Vector3 endPos = targetLocalPositions[i];
            Vector3 startPos = endPos + new Vector3(0f, targetScales[i].y, 0f);

            animEndLocalPositions[i] = endPos;
            animStartLocalPositions[i] = startPos;
            animEndScaleY[i] = targetScales[i].y;

            childTransforms[i].localPosition = startPos;
            childTransforms[i].localScale = new Vector3(targetScales[i].x, 0f, targetScales[i].z);
        }

        timer = 0f;
        isAnimating = true;
    }

    public void TriggerSkillOnTargets(List<Transform> targets)
    {
        StopAllCoroutines();
        gameObject.SetActive(true);
        EnsureInitialized();

        if (childTransforms == null || childTransforms.Length == 0) return;

        // Lọc trùng để mỗi Enemy còn sống chỉ nhận tối đa 1 tia sét
        List<Transform> uniqueTargets = new List<Transform>();
        HashSet<Enemy> seenEnemies = new HashSet<Enemy>();
        HashSet<Transform> seenTransforms = new HashSet<Transform>();

        if (targets != null)
        {
            foreach (Transform t in targets)
            {
                if (t == null) continue;
                Enemy enemy = t.GetComponentInParent<Enemy>();
                if (enemy != null)
                {
                    if (enemy.IsDead || seenEnemies.Contains(enemy)) continue;
                    seenEnemies.Add(enemy);
                    uniqueTargets.Add(enemy.transform);
                }
                else
                {
                    if (seenTransforms.Contains(t)) continue;
                    seenTransforms.Add(t);
                    uniqueTargets.Add(t);
                }
            }
        }

        for (int i = 0; i < childTransforms.Length; i++)
        {
            if (childTransforms[i] == null)
            {
                activeTargets[i] = null;
                continue;
            }

            if (i < uniqueTargets.Count && uniqueTargets[i] != null)
            {
                activeTargets[i] = uniqueTargets[i];
                childTransforms[i].gameObject.SetActive(true);

                Vector2 colliderCenter = GetColliderCenter(uniqueTargets[i]);
                ComputeBoltWorldPositions(i, colliderCenter, out Vector3 worldStart, out Vector3 worldEnd, out float finalScaleY);

                animEndScaleY[i] = finalScaleY;
                animStartLocalPositions[i] = transform.InverseTransformPoint(worldStart);
                animEndLocalPositions[i] = transform.InverseTransformPoint(worldEnd);

                childTransforms[i].rotation = Quaternion.identity;
                childTransforms[i].localPosition = animStartLocalPositions[i];
                childTransforms[i].localScale = new Vector3(targetScales[i].x, 0f, targetScales[i].z);
            }
            else
            {
                activeTargets[i] = null;
                childTransforms[i].gameObject.SetActive(false);
            }
        }

        timer = 0f;
        isAnimating = true;
    }

    void Update()
    {
        if (!isAnimating || childTransforms == null) return;

        timer += Time.deltaTime;
        float progress = Mathf.Clamp01(timer / Mathf.Max(duration, 0.001f));

        for (int i = 0; i < childTransforms.Length; i++)
        {
            if (childTransforms[i] == null || !childTransforms[i].gameObject.activeSelf) continue;

            if (activeTargets != null && i < activeTargets.Length && activeTargets[i] != null)
            {
                Enemy e = activeTargets[i].GetComponentInParent<Enemy>();
                bool targetValid = e != null
                    ? (e.gameObject.activeInHierarchy && !e.IsDead)
                    : activeTargets[i].gameObject.activeInHierarchy;
                if (targetValid)
                {
                    Vector2 liveCenter = GetColliderCenter(activeTargets[i]);
                    ComputeBoltWorldPositions(i, liveCenter, out Vector3 worldStart, out Vector3 worldEnd, out float finalScaleY);
                    animStartLocalPositions[i] = transform.InverseTransformPoint(worldStart);
                    animEndLocalPositions[i] = transform.InverseTransformPoint(worldEnd);
                    animEndScaleY[i] = finalScaleY;
                }
            }

            childTransforms[i].localPosition = Vector3.Lerp(animStartLocalPositions[i], animEndLocalPositions[i], progress);

            float currentY = Mathf.Lerp(0f, animEndScaleY[i], progress);
            childTransforms[i].localScale = new Vector3(targetScales[i].x, currentY, targetScales[i].z);
        }

        if (progress >= 1f)
        {
            isAnimating = false;

            for (int i = 0; i < childTransforms.Length; i++)
            {
                if (childTransforms[i] != null && childTransforms[i].gameObject.activeSelf)
                {
                    childTransforms[i].localPosition = animEndLocalPositions[i];
                    childTransforms[i].localScale = new Vector3(targetScales[i].x, animEndScaleY[i], targetScales[i].z);
                }
            }

            StartCoroutine(HideAfterDelay());
        }
    }

    IEnumerator HideAfterDelay()
    {
        yield return new WaitForSeconds(hideDelay);

        if (childTransforms != null)
        {
            foreach (Transform child in childTransforms)
            {
                if (child != null) child.gameObject.SetActive(false);
            }
        }
        gameObject.SetActive(false);
    }
}
