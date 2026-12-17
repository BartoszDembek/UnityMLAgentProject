using System;
using System.IO;
using Unity.InferenceEngine;
using Unity.MLAgents.Areas;
using Unity.MLAgents.Policies;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Menu Arena: jednorazowa konfiguracja scen i build środowiska treningowego.</summary>
public static class ArenaLoopSetup
{
    const string PlayerScene = "Assets/Scenes/PlayerArena.unity";
    const string GhostScene = "Assets/Scenes/GhostArena.unity";
    const string InitialModel = "Assets/Models/Enemy_start.onnx";
    const int RoundSteps = 3000; // 60 s
    const float FireRate = 0.8f;
    const int Observations = 19; // musi zgadzać się z EnemyAgent.CollectObservations
    const float ArenaSeparation = 100f; // arena ma ok. 50 m, więc kopie się nie dotykają

    [MenuItem("Arena/1. Skonfiguruj sceny")]
    static void ConfigureFromMenu()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        string previous = SceneManager.GetActiveScene().path;
        ConfigureScenes();
        if (!string.IsNullOrEmpty(previous)) EditorSceneManager.OpenScene(previous);
        EditorUtility.DisplayDialog("Arena", "Sceny PlayerArena i GhostArena są gotowe.\nTeraz: Arena > 2. Zbuduj trening.", "OK");
    }

    public static void ConfigureScenes()
    {
        Scene scene = EditorSceneManager.OpenScene(PlayerScene);
        EnemyAgent enemy = FindEnemy();
        ConfigureEnemy(enemy);
        GameObject player = enemy.target.gameObject;
        EnsureHealth(player);

        var manager = UnityEngine.Object.FindFirstObjectByType<TrainingLoopManager>();
        if (manager == null) manager = new GameObject("TrainingLoop").AddComponent<TrainingLoopManager>();
        manager.enemy = enemy;
        manager.analyzer = player.GetComponent<PlayerStyleAnalyzer>();
        if (manager.initialModel == null)
            manager.initialModel = AssetDatabase.LoadAssetAtPath<ModelAsset>(InitialModel);
        EditorUtility.SetDirty(manager);
        Save(scene);

        scene = EditorSceneManager.OpenScene(GhostScene);
        enemy = FindEnemy();
        ConfigureEnemy(enemy);
        GameObject ghost = enemy.target.gameObject;
        EnsureHealth(ghost);
        // Analizator na ghoście nadpisywałby profil gracza i przełączał scenę w trakcie treningu.
        if (ghost.TryGetComponent(out PlayerStyleAnalyzer analyzer)) UnityEngine.Object.DestroyImmediate(analyzer);
        SetUpArenaReplication(enemy);
        Save(scene);
    }

    static void ConfigureEnemy(EnemyAgent enemy)
    {
        enemy.MaxStep = RoundSteps;
        enemy.fireRate = FireRate;
        EditorUtility.SetDirty(enemy);

        var behavior = enemy.GetComponent<BehaviorParameters>();
        behavior.BrainParameters.VectorObservationSize = Observations;
        EditorUtility.SetDirty(behavior);
    }

    /// <summary>
    /// Zbiera podłogę, ściany, enemy i ghosta pod obiektem "Arena" i dodaje TrainingAreaReplicator,
    /// który w buildzie klonuje arenę tyle razy, ile poda mlagents-learn (--num-areas).
    /// </summary>
    static void SetUpArenaReplication(EnemyAgent enemy)
    {
        Transform arena = enemy.transform.parent;
        if (arena == null)
        {
            arena = new GameObject("Arena").transform;
            foreach (GameObject root in enemy.gameObject.scene.GetRootGameObjects())
            {
                string n = root.name;
                if (root.transform == arena) continue;
                if (n == "Ground" || n.StartsWith("Wall") || root == enemy.gameObject || root == enemy.target.gameObject)
                    root.transform.SetParent(arena, true);
            }
        }
        if (enemy.target.parent != arena)
            throw new InvalidOperationException("Enemy i ghost muszą być w tym samym obiekcie Arena.");

        var replicator = UnityEngine.Object.FindFirstObjectByType<TrainingAreaReplicator>();
        if (replicator == null) replicator = new GameObject("ArenaReplicator").AddComponent<TrainingAreaReplicator>();
        replicator.baseArea = arena.gameObject;
        replicator.separation = ArenaSeparation;
        replicator.buildOnly = true; // w edytorze zostaje jedna arena
        EditorUtility.SetDirty(replicator);
    }

    static EnemyAgent FindEnemy()
    {
        var enemy = UnityEngine.Object.FindFirstObjectByType<EnemyAgent>();
        if (enemy == null || enemy.target == null)
            throw new InvalidOperationException("W scenie brakuje EnemyAgent albo pole Target jest puste.");
        return enemy;
    }

    static void EnsureHealth(GameObject go)
    {
        if (go.GetComponent<Health>() == null) go.AddComponent<Health>();
    }

    static void Save(Scene scene)
    {
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Nie udało się zapisać " + scene.path);
    }

    [MenuItem("Arena/2. Zbuduj trening")]
    static void BuildFromMenu()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        BuildTraining();
        EditorUtility.DisplayDialog("Arena", "Build treningowy gotowy. Uruchom scenę PlayerArena.", "OK");
    }

    public static void BuildTraining()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(TrainingLoopManager.TrainingExe));
        BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { GhostScene },
            locationPathName = TrainingLoopManager.TrainingExe,
            targetGroup = BuildTargetGroup.Standalone,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        });
        if (report.summary.result != BuildResult.Succeeded)
            throw new InvalidOperationException("Build nie powiódł się, szczegóły w konsoli.");

        Directory.CreateDirectory(TrainingLoopManager.LoopDir);
        File.WriteAllText(TrainingLoopManager.BuildStampPath, DateTime.Now.ToString("s"));
    }

    [MenuItem("Arena/Zacznij od generacji 0")]
    static void ResetLoop()
    {
        if (!EditorUtility.DisplayDialog("Arena",
                "Wrócić do modelu startowego? Wytrenowane modele zostaną na dysku, ale kolejne treningi nadpiszą je od generacji 1.",
                "Tak", "Anuluj")) return;
        if (File.Exists(TrainingLoopManager.StatePath)) File.Delete(TrainingLoopManager.StatePath);
    }

    [MenuItem("Arena/1. Skonfiguruj sceny", true)]
    [MenuItem("Arena/2. Zbuduj trening", true)]
    [MenuItem("Arena/Zacznij od generacji 0", true)]
    static bool NotPlaying() => !EditorApplication.isPlaying;
}
