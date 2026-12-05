using System.Collections.Generic;
using UnityEngine;

public class HeroIdleLegAnimation : MonoBehaviour
{
    [Header("Idle Breathing Motion")]
    [SerializeField] private float bobHeight = 0.03f;
    [SerializeField] private float bobSpeed = 4.5f;

    [Header("Optional Manual Override")]
    [SerializeField] private Transform[] bodyParts;
    [SerializeField] private Transform[] anchoredLegs;

    private Vector3[] initialBodyPositions;
    private Vector3[] initialLegPositions;
    private float timer;

    private void Awake()
    {
        if (bodyParts == null || bodyParts.Length == 0)
        {
            AutoDetectParts(out bodyParts, out anchoredLegs);
        }

        if (bodyParts != null && bodyParts.Length > 0)
        {
            initialBodyPositions = new Vector3[bodyParts.Length];
            for (int i = 0; i < bodyParts.Length; i++)
            {
                if (bodyParts[i] != null)
                {
                    initialBodyPositions[i] = bodyParts[i].localPosition;
                }
            }
        }

        if (anchoredLegs != null && anchoredLegs.Length > 0)
        {
            initialLegPositions = new Vector3[anchoredLegs.Length];
            for (int i = 0; i < anchoredLegs.Length; i++)
            {
                if (anchoredLegs[i] != null)
                {
                    initialLegPositions[i] = anchoredLegs[i].localPosition;
                }
            }
        }
    }

    private void Update()
    {
        if (bodyParts == null || bodyParts.Length == 0 || initialBodyPositions == null)
            return;

        timer += Time.deltaTime;

        // Nhấp nhẹ cơ thể xuống sát chân rồi trở về vị trí gốc (0 -> -bobHeight -> 0) để không bị hở khe giữa thân và chân
        float wave = (Mathf.Sin(timer * bobSpeed - Mathf.PI * 0.5f) + 1f) * 0.5f;
        Vector3 worldOffset = Vector3.down * (wave * bobHeight);

        for (int i = 0; i < bodyParts.Length; i++)
        {
            Transform part = bodyParts[i];
            if (part == null)
                continue;

            Vector3 localOffset = part.parent != null
                ? part.parent.InverseTransformVector(worldOffset)
                : worldOffset;

            part.localPosition = initialBodyPositions[i] + localOffset;
        }

        // Bù ngược cho các chân nằm làm con của Body (vd: Poseidon, Elizabeth, Druid) để 2 chân đứng yên hoàn toàn
        if (anchoredLegs != null && initialLegPositions != null)
        {
            for (int i = 0; i < anchoredLegs.Length; i++)
            {
                Transform leg = anchoredLegs[i];
                if (leg == null)
                    continue;

                Vector3 counterOffset = leg.parent != null
                    ? leg.parent.InverseTransformVector(-worldOffset)
                    : -worldOffset;

                leg.localPosition = initialLegPositions[i] + counterOffset;
            }
        }
    }

    private void OnDisable()
    {
        if (bodyParts != null && initialBodyPositions != null)
        {
            for (int i = 0; i < bodyParts.Length; i++)
            {
                if (bodyParts[i] != null)
                {
                    bodyParts[i].localPosition = initialBodyPositions[i];
                }
            }
        }

        if (anchoredLegs != null && initialLegPositions != null)
        {
            for (int i = 0; i < anchoredLegs.Length; i++)
            {
                if (anchoredLegs[i] != null)
                {
                    anchoredLegs[i].localPosition = initialLegPositions[i];
                }
            }
        }
    }

    private void AutoDetectParts(out Transform[] detectedBodyParts, out Transform[] detectedAnchoredLegs)
    {
        List<Transform> candidateBody = new List<Transform>();
        List<Transform> allLegs = new List<Transform>();
        SpriteRenderer[] renderers = GetComponentsInChildren<SpriteRenderer>(true);

        foreach (SpriteRenderer sr in renderers)
        {
            if (sr == null || sr.transform == transform)
                continue;

            if (!IsActiveUnderRoot(sr.transform))
                continue;

            string lowerName = sr.gameObject.name.ToLowerInvariant();

            if (IsLegName(lowerName))
            {
                allLegs.Add(sr.transform);
                continue;
            }

            if (IsExcludedEffectOrScriptDriven(lowerName))
                continue;

            candidateBody.Add(sr.transform);
        }

        // Loại bỏ các object con đã có cha nằm trong danh sách body để tránh bị cộng dồn độ nhấp nhô (double-bob)
        HashSet<Transform> bodySet = new HashSet<Transform>(candidateBody);
        List<Transform> topBody = new List<Transform>();
        foreach (Transform part in candidateBody)
        {
            if (!HasAncestorInSet(part, bodySet))
            {
                topBody.Add(part);
            }
        }

        // Tìm các chân có cha nằm trong topBody để bù ngược vị trí giữ chân đứng yên
        HashSet<Transform> topBodySet = new HashSet<Transform>(topBody);
        List<Transform> childLegs = new List<Transform>();
        foreach (Transform leg in allLegs)
        {
            if (HasAncestorInSet(leg, topBodySet))
            {
                childLegs.Add(leg);
            }
        }

        detectedBodyParts = topBody.ToArray();
        detectedAnchoredLegs = childLegs.ToArray();
    }

    private static bool IsLegName(string lowerName)
    {
        return lowerName.Contains("characters_184") ||
               lowerName.Contains("foot") ||
               lowerName.Contains("leg");
    }

    private static bool IsExcludedEffectOrScriptDriven(string lowerName)
    {
        return lowerName.Contains("shadow") ||
               lowerName.Contains("explosion") ||
               lowerName.Contains("targetingcircle") ||
               lowerName.Contains("lightningball") ||
               lowerName.Contains("skill") ||
               lowerName.Contains("ultimate") ||
               lowerName.Contains("heart") ||
               lowerName == "stick" ||
               lowerName == "hammer" ||
               lowerName == "knife";
    }

    private bool HasAncestorInSet(Transform node, HashSet<Transform> set)
    {
        Transform current = node.parent;
        while (current != null && current != transform)
        {
            if (set.Contains(current))
                return true;

            current = current.parent;
        }

        return false;
    }

    private bool IsActiveUnderRoot(Transform target)
    {
        Transform current = target;
        while (current != null && current != transform)
        {
            if (!current.gameObject.activeSelf)
                return false;

            current = current.parent;
        }

        return current == transform;
    }
}
