using UnityEngine;
using System.Collections;

public class FireMage : FireHeroes
{
    public override string SkillDetails => GameLanguage.Vietnamese
            ? GameLanguage.Format($"<b>Mưa thiên thạch</b>\nGọi {meteorCount} thiên thạch, mỗi viên gây sát thương gấp {meteorDamageMultiplier:0.#} lần.")
            : GameLanguage.Format($"<b>Meteor Shower</b>\n{meteorCount} meteors deal {meteorDamageMultiplier:0.#}× damage each.");

    [Header("Meteor Skill")]
    [SerializeField] private GameObject meteorPrefab;

    [SerializeField] private int meteorCount = 6;

    [SerializeField] private float meteorSpacing = 1.5f;

    [SerializeField] private float meteorSpawnHeight = 8f;

    [SerializeField] private float meteorDelay = 0.3f;

    [SerializeField] private float meteorDamageMultiplier = 2.2f;

    protected override void PerformAttack()
    {
        // Đánh thường: Bắn cầu lửa
        Attack();
    }

    protected override bool CanUseSkill()
    {
        return target != null && meteorPrefab != null;
    }

    public override void UseSkill()
    {
        if (target == null || meteorPrefab == null)
            return;

        StartCoroutine(MeteorShower());
    }

    private IEnumerator MeteorShower()
    {
        // Lưu vị trí mục tiêu tại thời điểm sử dụng skill
        Vector2 center = ProjectileGroundHelper.GetTargetAimPoint(target);

        // Rơi lần lượt từ trái sang phải
        for (int i = 0; i < meteorCount; i++)
        {
            // Tính vị trí theo hàng ngang
            float offset = (i - (meteorCount - 1) / 2f)
                           * meteorSpacing;

            Vector2 impactPosition = new Vector2(
                center.x + offset,
                center.y
            );

            // Vị trí xuất hiện trên trời
            Vector3 spawnPosition = new Vector3(
                impactPosition.x,
                impactPosition.y + meteorSpawnHeight,
                0f
            );

            // Tạo thiên thạch
            GameObject meteor = Instantiate(
                meteorPrefab,
                spawnPosition,
                Quaternion.identity
            );

            Meteor meteorScript =
                meteor.GetComponent<Meteor>();

            if (meteorScript != null)
            {
                meteorScript.Initialize(
                    impactPosition,
                    CalculateDamage(isSkill: true) * meteorDamageMultiplier,
                    Elements
                );
            }

            // Chờ trước khi gọi thiên thạch tiếp theo
            yield return new WaitForSeconds(meteorDelay);
        }
    }
}
