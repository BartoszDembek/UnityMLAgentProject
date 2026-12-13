using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;

public class PlayerStyleAnalyzer : MonoBehaviour
{
    public Transform enemy;

    [Header("Profil")]
    public float averageShotDistance;
    public float shotsPerSecond;
    public float leadFactor;          // 0 = strzela w aktualn¹ pozycjê, 1 = mocne wyprzedzenie
    public int totalShots;

    private List<float> shotDistances = new List<float>();
    private float sessionTime;
    private Vector3 lastEnemyPos;
    private Vector3 enemyVelocity;
    public int roundsPlayed = 0;
    public int roundsToTrain = 20;
    public TextMeshProUGUI roundText;


    void Start()
    {
        if (roundText != null)
            roundText.text = $"Runda: {roundsPlayed} / {roundsToTrain}";
    }

    void Update()
    {
        sessionTime += Time.deltaTime;

        if (enemy != null)
        {
            enemyVelocity = (enemy.position - lastEnemyPos) / Time.deltaTime;
            lastEnemyPos = enemy.position;
        }
    }

    public void RegisterShot(Vector3 shotOrigin, Vector3 shotDirection)
    {
        if (enemy == null) return;

        totalShots++;
        float distance = Vector3.Distance(shotOrigin, enemy.position);
        shotDistances.Add(distance);

        // Œredni dystans
        float sum = 0f;
        foreach (var d in shotDistances) sum += d;
        averageShotDistance = sum / shotDistances.Count;

        // Czêstotliwoœæ
        shotsPerSecond = totalShots / Mathf.Max(sessionTime, 0.1f);

        // Prosty lead factor (jak bardzo kierunek strza³u wyprzedza ruch enemy)
        Vector3 toEnemy = (enemy.position - shotOrigin).normalized;
        float lead = Vector3.Dot(shotDirection.normalized, enemyVelocity.normalized);
        leadFactor = Mathf.Lerp(leadFactor, Mathf.Clamp01(lead), 0.1f);

        Debug.Log($"Profil | Dystans: {averageShotDistance:F1} | SPS: {shotsPerSecond:F2} | Lead: {leadFactor:F2}");
    }

    public void SaveProfile()
    {
        PlayerPrefs.SetFloat("Profile_ShotDistance", averageShotDistance);
        PlayerPrefs.SetFloat("Profile_ShotsPerSecond", shotsPerSecond);
        PlayerPrefs.SetFloat("Profile_LeadFactor", leadFactor);
        PlayerPrefs.Save();
        Debug.Log("Profil zapisany");
    }

    public void OnRoundEnd()
    {
        roundsPlayed++;
        SaveProfile();

        if (roundText != null)
            roundText.text = $"Runda: {roundsPlayed} / {roundsToTrain}";

        Debug.Log($"Runda {roundsPlayed}/{roundsToTrain}");

        if (roundsPlayed >= roundsToTrain)
        {
            Debug.Log("Przechodzê do treningu z Ghostem");
            SceneManager.LoadScene("TrainingArena");
        }
    }
}