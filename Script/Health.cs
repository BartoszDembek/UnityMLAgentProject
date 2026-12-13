using UnityEngine;

public class Health : MonoBehaviour
{
    public float maxHealth = 100f;
    public float currentHealth;

    void Start()
    {
        currentHealth = maxHealth;
    }

    public void TakeDamage(float damage)
    {
        currentHealth -= damage;
        Debug.Log("Enemy otrzyma³ obra¿enia: " + damage + ", aktualne zdrowie: " + currentHealth);
        if (currentHealth <= 0)
        {
            currentHealth = 0;
            Debug.Log("Enemy zgin¹³");
        }
    }

    public float GetHealthPercent()
    {
        return currentHealth / maxHealth;
    }
}