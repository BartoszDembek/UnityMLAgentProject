using System;
using TMPro;
using UnityEngine;

/// <summary>Mierzy styl gry gracza i liczy rundy. Trening uruchamia TrainingLoopManager.</summary>
public class PlayerStyleAnalyzer : MonoBehaviour
{
    public Transform enemy;

    [Header("Profil (podgląd)")]
    public float averageShotDistance;
    public float shotsPerSecond;
    public float leadFactor;
    public float aimError;
    public int totalShots;

    public int roundsPlayed = 0;
    public int roundsToTrain = 20;
    public float projectileSpeed = 10f;
    public TextMeshProUGUI roundText;

    /// <summary>Koniec rundy: wynik i czas trwania w sekundach.</summary>
    public event Action<RoundResult, float> RoundFinished;

    private EnemyAgent enemyAgent;
    private float playTime, roundTime;

    // Ruch
    private Vector3 lastPosition;
    private bool hasLastPosition;
    private float sampleTimer;
    private float distanceSum;
    private int distanceSamples;
    private float movingSpeedSum, strafeSpeedSum;
    private int movingSamples, movementSamples;
    private float strafingTime, lastStrafeSign;
    private int strafeFlips;

    // Strzały. Model: odchylenie strzału = leadFactor * odchylenie idealne + błąd celowania
    private float shotDistanceSum;
    private int aimedShots;
    private float sumShotIdeal, sumIdealIdeal, sumShotShot;

    void Start()
    {
        if (enemy != null) enemyAgent = enemy.GetComponent<EnemyAgent>();
        UpdateText();
    }

    /// <summary>Wywoływane przez EnemyAgent na początku każdej rundy.</summary>
    public void BeginRound()
    {
        hasLastPosition = false; // gracz został teleportowany, nie licz tego jako ruchu
        lastStrafeSign = 0f;
        roundTime = 0f;
    }

    void FixedUpdate()
    {
        if (enemy == null) return;
        float dt = Time.fixedDeltaTime;
        playTime += dt;
        roundTime += dt;

        Vector3 toEnemy = Ballistics.Flat(enemy.position - transform.position);
        distanceSum += toEnemy.magnitude;
        distanceSamples++;

        if (!hasLastPosition)
        {
            lastPosition = transform.position;
            hasLastPosition = true;
            sampleTimer = 0f;
            return;
        }

        // CharacterController rusza się w Update, więc prędkość liczymy w oknach 0,1 s.
        sampleTimer += dt;
        if (sampleTimer < 0.099f) return;

        SampleMovement(Ballistics.Flat(transform.position - lastPosition) / sampleTimer, toEnemy.normalized);
        lastPosition = transform.position;
        sampleTimer = 0f;
    }

    void SampleMovement(Vector3 velocity, Vector3 toEnemy)
    {
        movementSamples++;
        float speed = velocity.magnitude;
        if (speed > 0.3f)
        {
            movingSpeedSum += speed;
            movingSamples++;
        }

        float strafe = Vector3.Dot(velocity, Vector3.Cross(Vector3.up, toEnemy));
        strafeSpeedSum += Mathf.Abs(strafe);
        if (Mathf.Abs(strafe) > 0.5f)
        {
            strafingTime += sampleTimer;
            float sign = Mathf.Sign(strafe);
            if (lastStrafeSign != 0f && sign != lastStrafeSign) strafeFlips++;
            lastStrafeSign = sign;
        }
    }

    public void RegisterShot(Vector3 shotOrigin, Vector3 shotDirection)
    {
        if (enemy == null || !enabled) return;

        Vector3 velocity = enemyAgent != null ? enemyAgent.Velocity : Vector3.zero;
        Vector3 direct = Ballistics.Flat(enemy.position - shotOrigin);
        Vector3 ideal = Ballistics.Flat(
            Ballistics.InterceptPoint(shotOrigin, enemy.position, velocity, projectileSpeed) - shotOrigin);

        totalShots++;
        shotDistanceSum += direct.magnitude;

        float shotAngle = Vector3.SignedAngle(direct, Ballistics.Flat(shotDirection), Vector3.up);
        float idealAngle = Vector3.SignedAngle(direct, ideal, Vector3.up);

        // Strzały daleko obok (np. kliknięcie tyłem do enemy) nie mówią nic o celowaniu.
        if (Mathf.Abs(shotAngle) < 45f)
        {
            aimedShots++;
            sumShotIdeal += shotAngle * idealAngle;
            sumIdealIdeal += idealAngle * idealAngle;
            sumShotShot += shotAngle * shotAngle;
        }

        PlayerProfile p = BuildProfile();
        averageShotDistance = p.shotDistance;
        shotsPerSecond = p.shotsPerSecond;
        leadFactor = p.leadFactor;
        aimError = p.aimError;
    }

    public PlayerProfile BuildProfile()
    {
        var p = new PlayerProfile { shots = totalShots, rounds = roundsPlayed };

        if (totalShots > 0) p.shotDistance = shotDistanceSum / totalShots;
        else if (distanceSamples > 0) p.shotDistance = distanceSum / distanceSamples;

        if (playTime > 1f) p.shotsPerSecond = totalShots / playTime;

        if (sumIdealIdeal > 1f) p.leadFactor = Mathf.Clamp(sumShotIdeal / sumIdealIdeal, 0f, 1.5f);
        if (aimedShots >= 5)
        {
            float k = p.leadFactor;
            float residual = sumShotShot - 2f * k * sumShotIdeal + k * k * sumIdealIdeal;
            p.aimError = Mathf.Sqrt(Mathf.Max(0f, residual) / aimedShots);
        }

        if (movementSamples > 0)
        {
            p.moveSpeed = movingSamples > 0 ? movingSpeedSum / movingSamples : 0f;
            p.strafeSpeed = strafeSpeedSum / movementSamples;
            p.strafeInterval = Mathf.Clamp(strafingTime / (strafeFlips + 1), 0.3f, 10f);
        }
        return p;
    }

    /// <summary>Wywoływane przez EnemyAgent na końcu każdej rundy.</summary>
    public void OnRoundEnd(RoundResult result)
    {
        if (roundsPlayed >= roundsToTrain) return;

        roundsPlayed++;
        UpdateText();
        RoundFinished?.Invoke(result, roundTime);
    }

    void UpdateText()
    {
        if (roundText != null)
            roundText.text = $"Runda: {roundsPlayed} / {roundsToTrain}";
    }
}
