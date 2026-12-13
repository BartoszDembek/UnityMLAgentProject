using UnityEngine;

public class GhostShooter : MonoBehaviour
{
    public Transform enemy;
    public GameObject projectilePrefab;
    public Transform firePoint;

    [Header("Profil (wczytywany z PlayerStyleAnalyzer)")]
    public float shotDistance = 8f;
    public float shotsPerSecond = 1f;
    public float leadFactor = 0.3f;

    private float fireTimer;
    private PlayerStyleAnalyzer analyzer;

    void Start()
    {
        shotDistance = PlayerPrefs.GetFloat("Profile_ShotDistance", 8f);
        shotsPerSecond = PlayerPrefs.GetFloat("Profile_ShotsPerSecond", 1f);
        leadFactor = PlayerPrefs.GetFloat("Profile_LeadFactor", 0.3f);

        Debug.Log($"Ghost wczyta³ profil | Dystans: {shotDistance:F1} | SPS: {shotsPerSecond:F2}");
    }

    void Update()
    {
        if (enemy == null) return;

        // Trzymaj mniej wiêcej dystans z profilu
        float distance = Vector3.Distance(transform.position, enemy.position);
        Vector3 direction = (enemy.position - transform.position).normalized;
        direction.y = 0;

        if (distance > shotDistance + 2f)
            transform.position += direction * 3f * Time.deltaTime;
        else if (distance < shotDistance - 2f)
            transform.position -= direction * 3f * Time.deltaTime;

        // Strzelanie wed³ug czêstotliwoœci z profilu
        fireTimer += Time.deltaTime;
        float fireInterval = 1f / Mathf.Max(shotsPerSecond, 0.2f);

        if (fireTimer >= fireInterval)
        {
            Shoot();
            fireTimer = 0f;
        }

        // Patrz na enemy
        Vector3 lookPos = enemy.position;
        lookPos.y = transform.position.y;
        transform.LookAt(lookPos);
    }

    void Shoot()
    {
        if (projectilePrefab == null || firePoint == null || enemy == null) return;

        // Proste wyprzedzenie
        Vector3 targetPos = enemy.position + enemy.GetComponent<Rigidbody>()?.linearVelocity * leadFactor * 0.5f ?? enemy.position;
        Vector3 dir = (targetPos - firePoint.position).normalized;

        Instantiate(projectilePrefab, firePoint.position, Quaternion.LookRotation(dir));
    }
}