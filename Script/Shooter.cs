using UnityEngine;

public class Shooter : MonoBehaviour
{
    public GameObject projectilePrefab;
    public Transform enemy;          // przypisz Enemy
    public float fireRate = 2f;
    private float timer;

    void Update()
    {
        timer += Time.deltaTime;
        if (timer >= fireRate)
        {
            Shoot();
            timer = 0f;
        }
    }

    void Shoot()
    {
        if (projectilePrefab == null || enemy == null) return;

        Vector3 direction = (enemy.position - transform.position).normalized;
        GameObject proj = Instantiate(projectilePrefab, transform.position + Vector3.up * 0.5f, Quaternion.LookRotation(direction));
    }
}