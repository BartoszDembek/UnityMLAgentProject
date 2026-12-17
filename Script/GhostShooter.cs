using Unity.MLAgents;
using UnityEngine;

/// <summary>
/// Ghost: bot naśladujący gracza. W treningu wartości profilu przychodzą z mlagents-learn
/// (environment_parameters w YAML) i są losowane co rundę wokół zmierzonego stylu gracza.
/// </summary>
public class GhostShooter : MonoBehaviour
{
    public Transform enemy;
    public GameObject projectilePrefab;
    public Transform firePoint;

    [Header("Profil (bez trenera używane są te wartości)")]
    public float shotDistance = 8f;
    public float shotsPerSecond = 1f;
    public float leadFactor = 0.3f;
    public float aimError = 3f;
    public float moveSpeed = 3f;
    public float strafeSpeed = 2f;
    public float strafeInterval = 1.5f;

    public float arenaLimit = 21f;

    private float fireTimer;
    private float strafeTimer;
    private float strafeSign = 1f;
    private float projectileSpeed = 10f;
    private EnemyAgent enemyAgent;

    void Start()
    {
        if (enemy != null) enemyAgent = enemy.GetComponent<EnemyAgent>();
        if (projectilePrefab != null && projectilePrefab.TryGetComponent(out Projectile p))
            projectileSpeed = p.speed;
    }

    /// <summary>Wywoływane przez EnemyAgent na początku każdej rundy.</summary>
    public void BeginRound()
    {
        EnvironmentParameters env = Academy.Instance.EnvironmentParameters;
        shotDistance = env.GetWithDefault("shot_distance", shotDistance);
        shotsPerSecond = env.GetWithDefault("shots_per_second", shotsPerSecond);
        leadFactor = env.GetWithDefault("lead_factor", leadFactor);
        aimError = env.GetWithDefault("aim_error", aimError);
        moveSpeed = env.GetWithDefault("move_speed", moveSpeed);
        strafeSpeed = env.GetWithDefault("strafe_speed", strafeSpeed);
        strafeInterval = env.GetWithDefault("strafe_interval", strafeInterval);

        fireTimer = 0f;
        strafeTimer = 0f;
        strafeSign = Random.value < 0.5f ? -1f : 1f;
    }

    void FixedUpdate()
    {
        if (enemy == null) return;
        float dt = Time.fixedDeltaTime;

        Move(dt);

        fireTimer += dt;
        if (fireTimer >= 1f / Mathf.Max(shotsPerSecond, 0.1f))
        {
            Shoot();
            fireTimer = 0f;
        }
    }

    void Move(float dt)
    {
        // Pozycje względem areny: w treningu stoi ich wiele w różnych miejscach świata.
        Vector3 toEnemy = Ballistics.Flat(enemy.localPosition - transform.localPosition);
        float distance = toEnemy.magnitude;
        if (distance < 0.01f) return;

        Vector3 forward = toEnemy / distance;
        Vector3 side = Vector3.Cross(Vector3.up, forward);

        strafeTimer -= dt;
        if (strafeTimer <= 0f)
        {
            strafeSign = -strafeSign;
            strafeTimer = strafeInterval * Random.Range(0.6f, 1.4f);
        }

        float approach = Mathf.Clamp((distance - shotDistance) / 2f, -1f, 1f);
        Vector3 velocity = forward * (approach * moveSpeed) + side * (strafeSign * strafeSpeed);

        Vector3 wanted = transform.localPosition + velocity * dt;
        Vector3 pos = wanted;
        pos.x = Mathf.Clamp(pos.x, -arenaLimit, arenaLimit);
        pos.z = Mathf.Clamp(pos.z, -arenaLimit, arenaLimit);
        if (pos != wanted) strafeTimer = Mathf.Min(strafeTimer, 0.2f); // ściana: zaraz zawróć

        transform.SetLocalPositionAndRotation(pos, Quaternion.LookRotation(forward));
    }

    void Shoot()
    {
        if (projectilePrefab == null || firePoint == null) return;

        Vector3 velocity = enemyAgent != null ? enemyAgent.Velocity : Vector3.zero;
        Vector3 intercept = Ballistics.InterceptPoint(firePoint.position, enemy.position, velocity, projectileSpeed);
        Vector3 aim = Vector3.LerpUnclamped(enemy.position, intercept, leadFactor);

        Quaternion error = Quaternion.Euler(0f, RandomGaussian() * aimError, 0f);
        Vector3 direction = error * (aim - firePoint.position);

        // Bot podstawiony za gracza (PlayerStyleAnalyzer na tym samym obiekcie) też jest mierzony.
        if (TryGetComponent(out PlayerStyleAnalyzer analyzer))
            analyzer.RegisterShot(firePoint.position, direction);

        Instantiate(projectilePrefab, firePoint.position, Quaternion.LookRotation(direction), transform.parent);
    }

    static float RandomGaussian()
    {
        float u = Mathf.Max(1e-6f, Random.value);
        return Mathf.Sqrt(-2f * Mathf.Log(u)) * Mathf.Cos(2f * Mathf.PI * Random.value);
    }
}
