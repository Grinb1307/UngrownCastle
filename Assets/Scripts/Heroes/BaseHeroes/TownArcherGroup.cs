using UnityEngine;

public class TownArcherGroup : MonoBehaviour
{
    private void OnMouseDown()
    {
        if (Round1Settings.BlocksGameplay)
            return;

        ActivateAllSkills();
    }

    public void ActivateAllSkills()
    {
        if (!gameObject.scene.IsValid() || !gameObject.activeInHierarchy)
            return;

        Archer[] archers = GetComponentsInChildren<Archer>(false);
        int activatedCount = 0;

        foreach (Archer archer in archers)
        {
            if (archer != null &&
                archer.isActiveAndEnabled &&
                archer.gameObject.activeInHierarchy &&
                archer.TryActivateSkill())
            {
                activatedCount++;
            }
        }

        if (activatedCount > 0)
        {
            Debug.Log($"TownArcherGroup: {activatedCount} Town Archers activated skill!");
        }
    }

    public int ApplyAttackSpeedBuff(float speedMultiplier, float duration)
    {
        if (!gameObject.scene.IsValid() || !gameObject.activeInHierarchy)
            return 0;

        Archer[] archers = GetComponentsInChildren<Archer>(false);
        int buffedCount = 0;

        foreach (Archer archer in archers)
        {
            if (archer != null &&
                archer.isActiveAndEnabled &&
                archer.gameObject.activeInHierarchy)
            {
                archer.ApplyExternalAttackSpeedBuff(speedMultiplier, duration);
                buffedCount++;
            }
        }

        return buffedCount;
    }
}
