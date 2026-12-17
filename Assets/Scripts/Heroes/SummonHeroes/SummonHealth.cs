using System.Collections.Generic;
using UnityEngine;

public abstract class SummonHealth : MonoBehaviour
{
    private static readonly List<SummonHealth> activeUnits = new List<SummonHealth>();
    [SerializeField, Min(1f)] private float maxHealth = 50f;
    public float Health { get; private set; }

    protected virtual void OnEnable()
    {
        Health = maxHealth;
        activeUnits.Add(this);
    }

    protected virtual void OnDisable() => activeUnits.Remove(this);

    public static SummonHealth NearestInRange(Transform attacker, float range)
    {
        float best = range * range;
        SummonHealth target = null;
        foreach (var unit in activeUnits)
        {
            if (unit == null || unit.gameObject.scene != attacker.gameObject.scene) continue;
            Vector2 delta = unit.transform.position - attacker.position;
            float distance = delta.sqrMagnitude;
            if (distance > best) continue;
            best = distance;
            target = unit;
        }
        return target;
    }

    public void TakeDamage(float amount)
    {
        if (amount <= 0f || Health <= 0f) return;
        float damage = Player.CombatBonus(PlayerSkill.SummonDamageTaken, amount);
        Health = Mathf.Max(0f, Health - damage);
        if (Health > 0f) return;
        gameObject.SetActive(false);
        Destroy(gameObject);
    }
}
