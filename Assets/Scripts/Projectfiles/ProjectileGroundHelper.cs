using System;
using UnityEngine;
using UngrownCastle.Wave;

public static class ProjectileGroundHelper
{
    public const float DefaultGroundOffset = -0.15f;

    public static float GetGroundCutoffY(float offset = DefaultGroundOffset)
    {
        return WaveSpawner.ActiveGroundY + offset;
    }

    /// <summary>
    /// Returns the world-space center of the target's active Collider2D so projectiles
    /// aim accurately at targets whose collider is offset from transform.position (e.g., flying enemies).
    /// </summary>
    public static Vector2 GetTargetAimPoint(Transform target)
    {
        if (target == null)
            return Vector2.zero;

        Collider2D col = target.GetComponentInChildren<Collider2D>();
        if (col != null && col.enabled)
            return col.bounds.center;

        return target.position;
    }

    /// <summary>
    /// Returns true once a projectile is descending and reaches the ground surface without hitting an enemy.
    /// </summary>
    public static bool HasReachedGround(Vector2 position, Vector2 velocity, float offset = DefaultGroundOffset)
    {
        return velocity.y < 0f && position.y <= GetGroundCutoffY(offset);
    }

    public static bool IsGroundCollider(Collider2D other)
    {
        if (other == null)
            return false;

        GameObject go = other.gameObject;
        if (LayerMask.LayerToName(go.layer) == "Ground")
            return true;

        return string.Equals(go.name, "Ground", StringComparison.OrdinalIgnoreCase);
    }
}
