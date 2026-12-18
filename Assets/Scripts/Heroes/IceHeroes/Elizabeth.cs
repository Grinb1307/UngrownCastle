
using UnityEngine;

public class Elizabeth : IceHeroes
{
    public override string SkillDetails => GameLanguage.Vietnamese
            ? GameLanguage.Format($"<b>Phát bắn chí mạng</b>\nTăng vĩnh viễn hệ số sát thương chí mạng thêm {critDamageBonus:0.#}.")
            : GameLanguage.Format($"<b>Critical Shot</b>\nPermanently adds {critDamageBonus:0.#} to the critical damage multiplier.");

    [Header("Elizabeth Skill")]
    [SerializeField] private float critDamageBonus = 2f;
    [Header("Elizabeth Weapon")]
    [SerializeField] private Transform flintlock;

    [SerializeField] private float rotationOffset = 0f;

    private bool skillActivated;
    protected override void UpdateAim()
    {
        // Giữ nguyên chức năng ngắm của IceHeroes
        base.UpdateAim();

        if (target == null || flintlock == null)
            return;

        // Hướng từ súng đến Enemy
        Vector2 direction =
            ProjectileGroundHelper.GetTargetAimPoint(target) - (Vector2)flintlock.position;

        float angle = Mathf.Atan2(
            direction.y,
            direction.x
        ) * Mathf.Rad2Deg;

        // Xoay khẩu Flintlock
        flintlock.rotation = Quaternion.Euler(
            0f,
            0f,
            angle + rotationOffset
        );
    }

    // Không cần Enemy để kích hoạt skill
    protected override bool CanUseSkill()
    {
        return !skillActivated;
    }

    // Skill: Tăng Crit Damage vĩnh viễn
    public override void UseSkill()
    {
        if (skillActivated)
            return;

        // Tăng Crit Damage (tăng thêm +30% ở mốc 3 Băng)
        float skillMult = ElementSynergyManager.Instance != null
            ? ElementSynergyManager.Instance.GetSkillDamageMultiplier(Elements)
            : 1f;
        critMultiplier += critDamageBonus * skillMult;

        skillActivated = true;

        Debug.Log(
            $"Elizabeth kích hoạt skill! Crit Damage hiện tại: x{critMultiplier}"
        );
    }
}
