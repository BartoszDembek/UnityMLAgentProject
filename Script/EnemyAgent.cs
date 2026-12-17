using Unity.MLAgents;
using Unity.MLAgents.Actuators;
using Unity.MLAgents.Sensors;
using UnityEngine;

public enum RoundResult { EnemyWon, PlayerWon, Timeout }

public class EnemyAgent : Agent
{
    public Transform target;
    public float moveSpeed = 5f;
    public GameObject projectilePrefab;
    public Transform firePoint;
    [Tooltip("Odstęp między strzałami w sekundach")]
    public float fireRate = 0.8f;
    [Range(0f, 1f), Tooltip("0 = strzela w aktualną pozycję celu, 1 = pełne wyprzedzenie")]
    public float leadFactor = 1f;
    public float arenaLimit = 21f;

    /// <summary>
    /// Arena, w której walczy enemy (rodzic w hierarchii). W treningu jest ich wiele obok siebie,
    /// dlatego wszystkie pozycje liczymy względem areny (localPosition). W PlayerArena enemy nie ma
    /// rodzica, więc localPosition to zwykła pozycja w świecie.
    /// </summary>
    public Transform Arena => transform.parent;

    /// <summary>Aktualna prędkość, potrzebna do liczenia wyprzedzenia strzałów.</summary>
    public Vector3 Velocity { get; private set; }

    private Health myHealth;
    private Health targetHealth;
    private PlayerStyleAnalyzer analyzer;
    private GhostShooter ghost;
    private Vector3 targetStartPosition;
    private Quaternion targetStartRotation;
    private float fireTimer;
    private float projectileSpeed = 10f;
    private Vector3 targetVelocity;
    private Vector3 lastTargetPosition;
    private bool canShoot = true;
    private bool roundActive;

    public override void Initialize()
    {
        myHealth = GetComponent<Health>();
        if (myHealth != null) myHealth.Damaged += OnDamaged;
        if (projectilePrefab != null && projectilePrefab.TryGetComponent(out EnemyProjectile p))
            projectileSpeed = p.speed;
        if (target == null) return;

        targetHealth = target.GetComponent<Health>();
        analyzer = target.GetComponent<PlayerStyleAnalyzer>();
        ghost = target.GetComponent<GhostShooter>();
        targetStartPosition = target.localPosition;
        targetStartRotation = target.localRotation;
        if (targetHealth != null) targetHealth.Damaged += OnTargetDamaged;

        // Ustawienie z BotSettingsMenu dotyczy tylko walki z botem (TrainingArena).
        if (target.GetComponent<TargetStyles>() != null)
            canShoot = PlayerPrefs.GetInt("EnemyCanShoot", 1) == 1;
    }

    void OnDestroy()
    {
        if (myHealth != null) myHealth.Damaged -= OnDamaged;
        if (targetHealth != null) targetHealth.Damaged -= OnTargetDamaged;
    }

    void OnDamaged(float damage) => AddReward(-0.1f);
    void OnTargetDamaged(float damage) => AddReward(0.1f);

    public override void OnEpisodeBegin()
    {
        // Runda była w toku, a epizod zaczyna się od nowa: minął MaxStep.
        if (roundActive) ReportRound(RoundResult.Timeout);
        roundActive = true;

        ClearProjectiles();
        fireTimer = 0f;
        Velocity = Vector3.zero;
        if (myHealth != null) myHealth.ResetHealth();

        if (target == null)
        {
            transform.localPosition = new Vector3(Random.Range(-8f, 8f), 1f, Random.Range(-8f, 8f));
            return;
        }

        ResetTarget();
        transform.localPosition = FindSpawnPosition();
        LookAtTarget();
    }

    void ResetTarget()
    {
        if (targetHealth != null) targetHealth.ResetHealth();

        // CharacterController nadpisuje pozycję, trzeba go wyłączyć na czas teleportu.
        CharacterController controller = target.GetComponent<CharacterController>();
        bool wasEnabled = controller != null && controller.enabled;
        if (wasEnabled) controller.enabled = false;
        target.SetLocalPositionAndRotation(targetStartPosition, targetStartRotation);
        if (wasEnabled) controller.enabled = true;
        lastTargetPosition = target.position;
        targetVelocity = Vector3.zero;

        if (ghost != null) ghost.BeginRound();
        if (analyzer != null) analyzer.BeginRound();
    }

    Vector3 FindSpawnPosition()
    {
        Vector3 pos = Vector3.zero;
        for (int i = 0; i < 30; i++)
        {
            float angle = Random.Range(0f, 2f * Mathf.PI);
            float distance = Random.Range(8f, 14f);
            pos = target.localPosition + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * distance;
            if (Mathf.Abs(pos.x) < arenaLimit && Mathf.Abs(pos.z) < arenaLimit) break;
        }
        pos.x = Mathf.Clamp(pos.x, -arenaLimit, arenaLimit);
        pos.z = Mathf.Clamp(pos.z, -arenaLimit, arenaLimit);
        pos.y = 1f;
        return pos;
    }

    // Tylko pociski z tej areny: inne areny w tym czasie dalej walczą.
    void ClearProjectiles()
    {
        for (int i = Projectile.Active.Count - 1; i >= 0; i--)
            if (Projectile.Active[i].transform.parent == Arena) Projectile.Active[i].Despawn();
        for (int i = EnemyProjectile.Active.Count - 1; i >= 0; i--)
            if (EnemyProjectile.Active[i].transform.parent == Arena) EnemyProjectile.Active[i].Despawn();
    }

    // 19 wartości. Zmiana ich liczby unieważnia wszystkie wytrenowane modele.
    public override void CollectObservations(VectorSensor sensor)
    {
        sensor.AddObservation(transform.localPosition);
        sensor.AddObservation(target != null ? target.localPosition : Vector3.zero);
        sensor.AddObservation(target != null ? target.localPosition - transform.localPosition : Vector3.zero);
        sensor.AddObservation(myHealth != null ? myHealth.GetHealthPercent() : 1f);

        // Najbliższy pocisk przeciwnika (własne pociski nie są zagrożeniem)
        Projectile closest = null;
        float minDist = float.MaxValue;
        foreach (Projectile p in Projectile.Active)
        {
            if (p.transform.parent != Arena) continue; // pocisk z innej areny
            float d = (p.transform.position - transform.position).sqrMagnitude;
            if (d < minDist)
            {
                minDist = d;
                closest = p;
            }
        }
        sensor.AddObservation(closest != null ? closest.transform.localPosition : Vector3.zero);
        sensor.AddObservation(closest != null ? closest.transform.localPosition - transform.localPosition : Vector3.zero);
        sensor.AddObservation(closest != null ? closest.transform.forward : Vector3.zero);
    }

    public override void OnActionReceived(ActionBuffers actions)
    {
        float dt = Time.fixedDeltaTime;
        Vector3 before = transform.localPosition;

        Vector3 pos = before + new Vector3(actions.ContinuousActions[0], 0f, actions.ContinuousActions[1]) * moveSpeed * dt;
        pos.x = Mathf.Clamp(pos.x, -arenaLimit, arenaLimit);
        pos.z = Mathf.Clamp(pos.z, -arenaLimit, arenaLimit);
        transform.localPosition = pos;
        Velocity = (pos - before) / dt;
        LookAtTarget();
        TrackTargetVelocity(dt);

        fireTimer += dt;
        if (fireTimer >= fireRate && target != null)
        {
            Shoot();
            fireTimer = 0f;
        }

        // Mała kara za czas: opłaca się wygrać, a nie przeczekać rundę.
        if (MaxStep > 0) AddReward(-0.5f / MaxStep);
        CheckHealth();
    }

    void TrackTargetVelocity(float dt)
    {
        if (target == null) return;
        // Gracz rusza się w Update, więc prędkość między krokami fizyki skacze i trzeba ją wygładzić.
        Vector3 current = Ballistics.Flat(target.position - lastTargetPosition) / dt;
        targetVelocity = Vector3.Lerp(targetVelocity, current, 0.2f);
        lastTargetPosition = target.position;
    }

    void LookAtTarget()
    {
        if (target == null) return;
        Vector3 dir = Ballistics.Flat(target.position - transform.position);
        if (dir.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(dir);
    }

    void Shoot()
    {
        if (!canShoot || projectilePrefab == null || firePoint == null) return;

        Vector3 intercept = Ballistics.InterceptPoint(firePoint.position, target.position, targetVelocity, projectileSpeed);
        Vector3 aim = Vector3.Lerp(target.position, intercept, leadFactor);
        Vector3 direction = (aim - firePoint.position).normalized;
        // Pocisk trafia do tej samej areny, żeby jego localPosition była liczona względem niej.
        Instantiate(projectilePrefab, firePoint.position, Quaternion.LookRotation(direction), Arena);
    }

    void CheckHealth()
    {
        if (myHealth != null && myHealth.currentHealth <= 0)
            EndRound(-1f, RoundResult.PlayerWon);
        else if (targetHealth != null && targetHealth.currentHealth <= 0)
            EndRound(1f, RoundResult.EnemyWon);
    }

    void EndRound(float reward, RoundResult result)
    {
        AddReward(reward);
        ReportRound(result);
        EndEpisode();
    }

    void ReportRound(RoundResult result)
    {
        roundActive = false;
        if (analyzer != null) analyzer.OnRoundEnd(result);
    }
}
