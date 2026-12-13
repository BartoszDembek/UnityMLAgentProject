using UnityEngine;

public class TargetStyles : MonoBehaviour
{
    public Transform enemy;
    public float moveSpeed = 3f;
    public float fireRate = 1.5f;
    public GameObject projectilePrefab;
    public Transform firePoint;

    public enum Style { Distance, Aggressive, Mixed }
    public Style currentStyle = Style.Distance;

    private float fireTimer;
    private float styleTimer;
    private Vector3 randomDirection;


    void Start()
    {
        int style = PlayerPrefs.GetInt("TargetStyle", 0);
        currentStyle = (Style)style;
    }

    void Update()
    {
        if (enemy == null) return;

        switch (currentStyle)
        {
            case Style.Distance:
                DistanceStyle();
                break;
            case Style.Aggressive:
                AggressiveStyle();
                break;
            case Style.Mixed:
                MixedStyle();
                break;
        }

        // Strzelanie
        fireTimer += Time.deltaTime;
        if (fireTimer >= fireRate)
        {
            Shoot();
            fireTimer = 0f;
        }

        ClampToArena();
    }

    void ClampToArena()
    {
        float limit = 24f; // dostosuj do rozmiaru areny (trochê mniej ni¿ po³owa)

        Vector3 pos = transform.position;
        pos.x = Mathf.Clamp(pos.x, -limit, limit);
        pos.z = Mathf.Clamp(pos.z, -limit, limit);
        pos.y = 1f;
        transform.position = pos;
    }

    // Styl 1: Trzyma dystans
    void DistanceStyle()
    {
        float distance = Vector3.Distance(transform.position, enemy.position);
        Vector3 direction = (transform.position - enemy.position).normalized;
        direction.y = 0; // zablokuj Y
        direction.Normalize();

        if (distance < 8f)
            transform.position += direction * moveSpeed * Time.deltaTime;
        else if (distance > 12f)
            transform.position -= direction * moveSpeed * 0.5f * Time.deltaTime;

        // Wymuœ sta³¹ wysokoœæ
        Vector3 pos = transform.position;
        pos.y = 1f; // lub jaka wysokoœæ ma byæ
        transform.position = pos;

        LookAtEnemy();
    }

    // Styl 2: Agresywny (podchodzi blisko)
    void AggressiveStyle()
    {
        Vector3 direction = (enemy.position - transform.position).normalized;
        direction.y = 0;
        direction.Normalize();

        float distance = Vector3.Distance(transform.position, enemy.position);
        if (distance > 3f)
            transform.position += direction * moveSpeed * 1.3f * Time.deltaTime;

        Vector3 pos = transform.position;
        pos.y = 1f;
        transform.position = pos;

        LookAtEnemy();
    }

    // Styl 3: Mieszany (czasem podchodzi, czasem siê cofa)
    void MixedStyle()
    {
        styleTimer += Time.deltaTime;
        if (styleTimer > 3f)
        {
            randomDirection = new Vector3(Random.Range(-1f, 1f), 0, Random.Range(-1f, 1f)).normalized;
            styleTimer = 0f;
        }

        float distance = Vector3.Distance(transform.position, enemy.position);
        Vector3 moveDir = (distance < 5f) ? randomDirection : (enemy.position - transform.position).normalized;
        moveDir.y = 0;
        moveDir.Normalize();

        transform.position += moveDir * moveSpeed * (distance < 5f ? 1f : 0.7f) * Time.deltaTime;

        Vector3 pos = transform.position;
        pos.y = 1f;
        transform.position = pos;

        LookAtEnemy();
    }

    void LookAtEnemy()
    {
        if (enemy == null) return;
        Vector3 lookPos = enemy.position;
        lookPos.y = transform.position.y; // patrz tylko w poziomie
        transform.LookAt(lookPos);
    }

    void Shoot()
    {
        if (projectilePrefab == null || firePoint == null) return;

        Vector3 direction = (enemy.position - firePoint.position).normalized;
        Instantiate(projectilePrefab, firePoint.position, Quaternion.LookRotation(direction));
    }
}