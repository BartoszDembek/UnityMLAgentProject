using Unity.MLAgents;
using Unity.MLAgents.Actuators;
using Unity.MLAgents.Sensors;
using UnityEngine;

public class EnemyAgent : Agent
{
    public Transform target;
    public float moveSpeed = 5f;
    private Health myHealth;
    public GameObject projectilePrefab;
    public Transform firePoint;
    public float fireRate = 1.5f;
    private float fireTimer;
    private bool canShoot;
    public override void Initialize()
    {
        canShoot = PlayerPrefs.GetInt("EnemyCanShoot", 1) == 1;
        myHealth = GetComponent<Health>();
    }
    public override void OnEpisodeBegin()
    {
        // Reset HP
        if (myHealth != null)
            myHealth.currentHealth = myHealth.maxHealth;

        if (target == null)
        {
            // Fallback, jeœli nie ma targetu
            transform.localPosition = new Vector3(Random.Range(-8f, 8f), 1f, Random.Range(-8f, 8f));
            return;
        }

        // Spawn w pewnej odleg³oœci od Targetu
        float minDistance = 8f;
        float maxDistance = 14f;

        Vector3 spawnPos = Vector3.zero;
        int attempts = 0;

        do
        {
            // Losowy kierunek
            Vector2 randomCircle = Random.insideUnitCircle.normalized;
            float distance = Random.Range(minDistance, maxDistance);

            spawnPos = target.position + new Vector3(randomCircle.x, 0f, randomCircle.y) * distance;
            spawnPos.y = 1f;

            attempts++;
        }
        while (attempts < 30 && !IsPositionValid(spawnPos)); // opcjonalna walidacja

        transform.position = spawnPos;
    }

    // Opcjonalnie: sprawdŸ, czy pozycja jest w granicach areny
    bool IsPositionValid(Vector3 pos)
    {
        float limit = 12f; // dostosuj do rozmiaru areny
        return Mathf.Abs(pos.x) < limit && Mathf.Abs(pos.z) < limit;
    }

    public override void CollectObservations(VectorSensor sensor)
    {
        // Istniej¹ce obserwacje (pozycja itd.)
        sensor.AddObservation(transform.localPosition);
        sensor.AddObservation(target != null ? target.localPosition : Vector3.zero);
        sensor.AddObservation(target != null ? target.localPosition - transform.localPosition : Vector3.zero);
        sensor.AddObservation(myHealth != null ? myHealth.GetHealthPercent() : 1f);

        // Najbli¿szy pocisk
        GameObject[] projectiles = GameObject.FindGameObjectsWithTag("Projectile");
        if (projectiles.Length > 0)
        {
            // ZnajdŸ najbli¿szy
            GameObject closest = projectiles[0];
            float minDist = Vector3.Distance(transform.position, closest.transform.position);
            foreach (var p in projectiles)
            {
                float d = Vector3.Distance(transform.position, p.transform.position);
                if (d < minDist)
                {
                    minDist = d;
                    closest = p;
                }
            }
            sensor.AddObservation(closest.transform.localPosition);
            sensor.AddObservation(closest.transform.localPosition - transform.localPosition);
        }
        else
        {
            // Brak pocisków — zera
            sensor.AddObservation(Vector3.zero);
            sensor.AddObservation(Vector3.zero);
        }
    }

    public override void OnActionReceived(ActionBuffers actions)
    {
        float moveX = actions.ContinuousActions[0];
        float moveZ = actions.ContinuousActions[1]; 

        // Ruch
        transform.localPosition += new Vector3(moveX, 0, moveZ) * moveSpeed * Time.deltaTime;

        // --- Opcja 2: Ograniczenie pozycji ---
        float limit = 24f;
        Vector3 pos = transform.localPosition;
        pos.x = Mathf.Clamp(pos.x, -limit, limit);
        pos.z = Mathf.Clamp(pos.z, -limit, limit);
        transform.localPosition = pos;

        // --- Opcja 3: Kara za wyjœcie (opcjonalnie) ---
        if (Mathf.Abs(transform.localPosition.x) > 24f || Mathf.Abs(transform.localPosition.z) > 24f)
        {
            SetReward(-1f);
            EndRound();
            return;
        }

        fireTimer += Time.deltaTime;
        if (fireTimer >= fireRate && target != null)
        {
            Shoot();
            fireTimer = 0f;
        }

        CheckHealth();

    }

    void Shoot()
    {
        if (!canShoot) return;
        if (projectilePrefab == null || firePoint == null || target == null) return;

        Vector3 direction = (target.position - firePoint.position).normalized;
        GameObject proj = Instantiate(projectilePrefab, firePoint.position, Quaternion.LookRotation(direction));
        // Mo¿esz daæ pociskom inny tag, np. "EnemyProjectile"
    }

    void CheckHealth()
    {
        if (myHealth != null && myHealth.currentHealth <= 0)
        {
            SetReward(-1f);
            EndRound();
            return;
        }

        Health targetHealth = target != null ? target.GetComponent<Health>() : null;
        if (targetHealth != null && targetHealth.currentHealth <= 0)
        {
            SetReward(1f);   // nagroda za zabicie targetu
            EndRound();
            return;
        }
        AddReward(0.001f);
    }

    void EndRound()
    {
        PlayerStyleAnalyzer analyzer = FindObjectOfType<PlayerStyleAnalyzer>();
        if (analyzer != null)
            analyzer.OnRoundEnd();

        EndEpisode();
    }
}