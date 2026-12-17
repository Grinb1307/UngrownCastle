using UnityEngine;
using System.Collections;
using System.Collections.Generic;

public class Hunter : BaseHeroes
{
    public override string SkillDetails => GameLanguage.Vietnamese
            ? GameLanguage.Format($"<b>Hiệu triệu</b>\nCung thủ trên thành bắn nhanh gấp {attackSpeedMultiplier:0.#} lần trong {skillDuration:0.#} giây.")
            : GameLanguage.Format($"<b>Rally</b>\nTown Archers fire {attackSpeedMultiplier:0.#}× faster for {skillDuration:0.#} s.");

    [Header("Town Archer Buff Skill")]
    [SerializeField] private float attackSpeedMultiplier = 2f;
    [SerializeField] private float skillDuration = 5f;
    [Tooltip("Để trống (None) để tự động buff TẤT CẢ TownArcherGroup đang active trong Scene. Chỉ kéo object từ Hierarchy nếu muốn buff riêng 1 nhóm.")]
    [SerializeField] private TownArcherGroup townArcherGroup;

    private Coroutine skillCoroutine;

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (townArcherGroup != null && UnityEditor.EditorUtility.IsPersistent(townArcherGroup))
        {
            Debug.LogWarning(
                "Hunter: Ô 'Town Archer Group' đang trỏ vào Prefab trong Project thay vì object trong Scene. Đã tự động chuyển về None để Hunter tự tìm tất cả TownArcherGroup trong Scene.",
                this
            );
            townArcherGroup = null;
        }
    }
#endif

    private List<TownArcherGroup> ResolveTargetGroups()
    {
        List<TownArcherGroup> result = new List<TownArcherGroup>();

        if (townArcherGroup != null &&
            townArcherGroup.gameObject.scene.IsValid() &&
            townArcherGroup.gameObject.activeInHierarchy)
        {
            result.Add(townArcherGroup);
            return result;
        }

        TownArcherGroup[] groups = FindObjectsByType<TownArcherGroup>(FindObjectsSortMode.None);
        foreach (TownArcherGroup group in groups)
        {
            if (group != null &&
                group.gameObject.scene.IsValid() &&
                group.gameObject.activeInHierarchy)
            {
                result.Add(group);
            }
        }

        return result;
    }

    protected override bool CanUseSkill()
    {
        if (skillCoroutine != null)
            return false;

        return ResolveTargetGroups().Count > 0;
    }

    public override void UseSkill()
    {
        // Không cho kích hoạt chồng skill của Hunter
        if (skillCoroutine != null)
            return;

        List<TownArcherGroup> targetGroups = ResolveTargetGroups();

        if (targetGroups.Count == 0)
        {
            Debug.LogWarning("Hunter: Không tìm thấy TownArcherGroup đang active trong Scene để buff tốc đánh!");
            return;
        }

        skillCoroutine = StartCoroutine(BuffTownArchers(targetGroups));
    }

    private IEnumerator BuffTownArchers(List<TownArcherGroup> targetGroups)
    {
        int buffedCount = 0;

        foreach (TownArcherGroup group in targetGroups)
        {
            if (group != null)
            {
                buffedCount += group.ApplyAttackSpeedBuff(
                    attackSpeedMultiplier,
                    skillDuration
                );
            }
        }

        Debug.Log(
            $"Hunter buffed {buffedCount} Town Archers ({targetGroups.Count} group(s)): x{attackSpeedMultiplier} attack speed for {skillDuration}s!"
        );

        yield return new WaitForSeconds(skillDuration);

        skillCoroutine = null;
    }
}
