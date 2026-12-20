
using UnityEngine;

public class DummyTarget : MonoBehaviour
{
    [SerializeField] private float health = 1000f;

    public void TakeDamage(float damage)
    {
        health -= damage;


        if (health <= 0)
        {
            Destroy(gameObject);
        }
    }
}
