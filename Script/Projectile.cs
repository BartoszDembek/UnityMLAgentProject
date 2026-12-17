using System.Collections.Generic;
using UnityEngine;

/// <summary>Pocisk gracza / ghosta. Rani tylko enemy.</summary>
public class Projectile : MonoBehaviour
{
    /// <summary>Wszystkie lecące pociski wymierzone w enemy (używane w obserwacjach agenta).</summary>
    public static readonly List<Projectile> Active = new List<Projectile>();

    public float speed = 10f;
    public float lifetime = 3f;

    private float age;

    void OnEnable() => Active.Add(this);
    void OnDisable() => Active.Remove(this);

    // FixedUpdate, a nie Update: przy treningu z time_scale 20 jedna klatka to ok. 0,3 s,
    // więc pocisk poruszany w Update przeskakiwałby przez cel.
    void FixedUpdate()
    {
        transform.position += transform.forward * speed * Time.fixedDeltaTime;
        age += Time.fixedDeltaTime;
        if (age >= lifetime) Despawn();
    }

    void OnTriggerEnter(Collider other)
    {
        if (!gameObject.activeSelf || !other.CompareTag("Enemy")) return;

        Health health = other.GetComponent<Health>();
        Despawn();
        if (health != null) health.TakeDamage(20f);
    }

    public void Despawn()
    {
        gameObject.SetActive(false); // Destroy działa dopiero na końcu klatki
        Destroy(gameObject);
    }
}
