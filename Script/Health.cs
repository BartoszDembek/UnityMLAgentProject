using System;
using UnityEngine;

public class Health : MonoBehaviour
{
    public float maxHealth = 100f;
    public float currentHealth;

    /// <summary>Wywoływane po każdym trafieniu, z liczbą zadanych obrażeń.</summary>
    public event Action<float> Damaged;

    void Awake()
    {
        ResetHealth();
    }

    public void ResetHealth()
    {
        currentHealth = maxHealth;
    }

    public void TakeDamage(float damage)
    {
        currentHealth = Mathf.Max(0f, currentHealth - damage);
        Damaged?.Invoke(damage);
    }

    public float GetHealthPercent()
    {
        return currentHealth / maxHealth;
    }
}
