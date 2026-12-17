using System.Collections.Generic;
using UnityEngine;

/// <summary>Pocisk enemy. Rani każdy obiekt z Health, który nie jest enemy.</summary>
public class EnemyProjectile : MonoBehaviour
{
    public static readonly List<EnemyProjectile> Active = new List<EnemyProjectile>();

    public float speed = 10f;
    public float lifetime = 3f;

    private float age;

    void OnEnable() => Active.Add(this);
    void OnDisable() => Active.Remove(this);

    void FixedUpdate()
    {
        transform.position += transform.forward * speed * Time.fixedDeltaTime;
        age += Time.fixedDeltaTime;
        if (age >= lifetime) Despawn();
    }

    void OnTriggerEnter(Collider other)
    {
        // Gracz ma dwa collidery (Capsule + CharacterController), więc zdarzenie może przyjść
        // dwa razy. Po pierwszym trafieniu pocisk jest już nieaktywny.
        if (!gameObject.activeSelf || other.CompareTag("Enemy")) return;

        Health health = other.GetComponent<Health>();
        if (health == null) return;

        Despawn();
        health.TakeDamage(20f);
    }

    public void Despawn()
    {
        gameObject.SetActive(false);
        Destroy(gameObject);
    }
}
