using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Unity.InferenceEngine;
using Unity.MLAgents.Policies;
using UnityEngine;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;

/// <summary>
/// Pętla: N rund z graczem -> trening enemy z ghostem (mlagents-learn) -> nowy model -> kolejne N rund.
/// Trening działa tylko w edytorze Unity, bo import pliku ONNX wymaga AssetDatabase.
/// </summary>
[DefaultExecutionOrder(-1000)] // model musi być ustawiony, zanim agent się zainicjalizuje
public class TrainingLoopManager : MonoBehaviour
{
    [Serializable]
    public class LoopState
    {
        public int generation;
        public string runId = "loop_gen_000"; // trening modelu startowego
        public string modelPath = "";
    }

    public EnemyAgent enemy;
    public PlayerStyleAnalyzer analyzer;
    public ModelAsset initialModel;

    [Header("Trening")]
    [Tooltip("Puste = %USERPROFILE%/miniconda3/envs/mlagents/python.exe")]
    public string pythonPath = "";
    public int maxSteps = 100000;
    [Range(1, 16), Tooltip("Ile kopii gry uruchomić naraz")]
    public int parallelEnvs = 4;
    [Range(1, 64), Tooltip("Ile aren walczy jednocześnie w każdej kopii gry")]
    public int areasPerEnv = 8;
    [Range(1, 50)] public int timeScale = 20;
    [Range(0f, 0.5f), Tooltip("O ile ghost odbiega losowo od zmierzonego stylu gracza")]
    public float profileVariation = 0.2f;

    public static string ProjectRoot => Path.GetDirectoryName(Application.dataPath);
    public static string LoopDir => Path.Combine(ProjectRoot, "TrainingRuns");
    public static string StatePath => Path.Combine(LoopDir, "state.json");
    public static string BuildStampPath => Path.Combine(LoopDir, "build.stamp");
    public static string TrainingExe => Path.Combine(ProjectRoot, "Builds", "GhostTraining", "GhostTraining.exe");
    public const string ModelsDir = "Assets/Models/Loop";

    public LoopState State { get; private set; } = new LoopState();

    private enum Phase { Playing, Training, Failed }
    private Phase phase = Phase.Playing;
    private string message = "";
    private string warning = "";

    private Process process;
    private readonly ConcurrentQueue<string> output = new ConcurrentQueue<string>();
    private readonly Queue<string> lastLines = new Queue<string>();
    private StreamWriter logWriter;
    private int currentStep;
    private string meanReward = "-";
    private float trainingStarted;
    private bool startRequested;

    private static readonly Regex StepRegex = new Regex(@"Step: (\d+)");
    private static readonly Regex RewardRegex = new Regex(@"Mean Reward: (-?[\d.]+)");

    void Awake()
    {
        Application.runInBackground = true;
        if (File.Exists(StatePath))
            State = JsonUtility.FromJson<LoopState>(File.ReadAllText(StatePath));

        ModelAsset model = LoadCurrentModel();
        if (model == null)
        {
            warning = "Brak modelu: enemy będzie stał w miejscu.";
            return;
        }
        var behavior = enemy.GetComponent<BehaviorParameters>();
        behavior.Model = model;
        behavior.BehaviorType = BehaviorType.InferenceOnly;
    }

    ModelAsset LoadCurrentModel()
    {
#if UNITY_EDITOR
        if (!string.IsNullOrEmpty(State.modelPath))
        {
            var model = UnityEditor.AssetDatabase.LoadAssetAtPath<ModelAsset>(State.modelPath);
            if (model != null) return model;
            Debug.LogWarning($"Nie znaleziono modelu {State.modelPath}, używam startowego.");
        }
#endif
        return initialModel;
    }

    void Start()
    {
        analyzer.RoundFinished += OnRoundFinished;

        // Sprawdzamy od razu, żeby gracz nie dowiedział się o problemie dopiero po 20 rundach.
        if (!Application.isEditor)
            warning = "Trening działa tylko w edytorze Unity.";
        else if (!File.Exists(TrainingExe))
            warning = "Brak builda treningowego. Zatrzymaj grę i użyj menu Arena > 2. Zbuduj trening.";
        else if (BuildIsOutdated())
            warning = "Build treningowy jest starszy niż skrypty. Użyj menu Arena > 2. Zbuduj trening.";
        else if (!File.Exists(ResolvePython()))
            warning = "Nie znaleziono Pythona: " + ResolvePython();

        if (warning != "") Debug.LogWarning(warning);
    }

    static bool BuildIsOutdated()
    {
        DateTime built = File.GetLastWriteTimeUtc(BuildStampPath);
        foreach (string script in new[] { "EnemyAgent", "GhostShooter", "Projectile", "EnemyProjectile", "Health", "Ballistics" })
            if (File.GetLastWriteTimeUtc(Path.Combine(Application.dataPath, "Script", script + ".cs")) > built)
                return true;
        return File.GetLastWriteTimeUtc(Path.Combine(Application.dataPath, "Scenes", "GhostArena.unity")) > built;
    }

    string ResolvePython()
    {
        if (!string.IsNullOrEmpty(pythonPath)) return pythonPath;
        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return Path.Combine(home, "miniconda3", "envs", "mlagents", "python.exe");
    }

    void OnRoundFinished(RoundResult result, float duration)
    {
        Directory.CreateDirectory(LoopDir);
        string csv = Path.Combine(LoopDir, "rounds.csv");
        if (!File.Exists(csv)) File.WriteAllText(csv, "time,generation,round,result,duration_s\n");
        File.AppendAllText(csv, string.Format(CultureInfo.InvariantCulture, "{0:s},{1},{2},{3},{4:F1}\n",
            DateTime.Now, State.generation, analyzer.roundsPlayed, result, duration));

        // Jesteśmy w środku kroku agenta, więc trening startuje dopiero w Update.
        if (analyzer.roundsPlayed >= analyzer.roundsToTrain) startRequested = true;
    }

    void Update()
    {
        if (startRequested)
        {
            startRequested = false;
            FreezeArena();
            StartTraining();
        }

        if (phase != Phase.Training) return;

        bool exited = process.HasExited;
        if (exited) process.WaitForExit(); // czeka też na dokończenie odczytu wyjścia
        while (output.TryDequeue(out string line)) HandleLine(line);
        if (exited) FinishTraining();
    }

    void FreezeArena()
    {
        enemy.gameObject.SetActive(false);
        analyzer.enabled = false;
        if (analyzer.TryGetComponent(out PlayerController player)) player.enabled = false;
        if (analyzer.TryGetComponent(out GhostShooter bot)) bot.enabled = false;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    void StartTraining()
    {
        try
        {
            string python = ResolvePython();
            if (!Application.isEditor) throw new InvalidOperationException("Trening działa tylko w edytorze Unity.");
            if (!File.Exists(python)) throw new FileNotFoundException("Nie znaleziono Pythona: " + python);
            if (!File.Exists(TrainingExe)) throw new FileNotFoundException("Brak builda. Zatrzymaj grę i użyj menu Arena > 2. Zbuduj trening.");

            int generation = State.generation + 1;
            string runId = RunId(generation);
            string resultsDir = Path.Combine(LoopDir, "results");
            string genDir = Path.Combine(LoopDir, $"gen_{generation:000}");
            Directory.CreateDirectory(genDir);

            PlayerProfile profile = analyzer.BuildProfile();
            File.WriteAllText(Path.Combine(genDir, "profile.json"), JsonUtility.ToJson(profile, true));
            string config = Path.Combine(genDir, "config.yaml");
            File.WriteAllText(config, BuildConfig(profile));

            var args = new StringBuilder();
            args.Append($"-m mlagents.trainers.learn \"{config}\" --env=\"{TrainingExe}\" --run-id={runId}");
            args.Append($" --results-dir=\"{resultsDir}\" --num-envs={parallelEnvs} --num-areas={areasPerEnv} --time-scale={timeScale}");
            args.Append(" --no-graphics --torch-device=cpu --base-port=5105 --force");
            // Kolejna generacja uczy się dalej od poprzedniej, a nie od zera.
            if (!string.IsNullOrEmpty(State.runId) &&
                File.Exists(Path.Combine(resultsDir, State.runId, "Enemy", "checkpoint.pt")))
                args.Append($" --initialize-from={State.runId}");

            var info = new ProcessStartInfo(python, args.ToString())
            {
                WorkingDirectory = ProjectRoot,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };
            string envRoot = Path.GetDirectoryName(python);
            info.EnvironmentVariables["PATH"] = string.Join(";", envRoot, Path.Combine(envRoot, "Library", "bin"),
                Path.Combine(envRoot, "Scripts"), Environment.GetEnvironmentVariable("PATH"));
            info.EnvironmentVariables["PYTHONUNBUFFERED"] = "1";
            info.EnvironmentVariables["PYTHONIOENCODING"] = "utf-8";

            currentStep = 0;
            meanReward = "-";
            lastLines.Clear();
            logWriter = new StreamWriter(Path.Combine(genDir, "training.log")) { AutoFlush = true };
            process = new Process { StartInfo = info };
            process.OutputDataReceived += (_, e) => { if (e.Data != null) output.Enqueue(e.Data); };
            process.ErrorDataReceived += (_, e) => { if (e.Data != null) output.Enqueue(e.Data); };
            process.Start();
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();

            trainingStarted = Time.realtimeSinceStartup;
            phase = Phase.Training;
            Debug.Log($"Start treningu {runId}. Profil gracza: {JsonUtility.ToJson(profile)}");
        }
        catch (Exception e)
        {
            CloseProcess();
            Fail(e.Message);
        }
    }

    static string RunId(int generation) => $"loop_gen_{generation:000}";

    string BuildConfig(PlayerProfile p)
    {
        int summary = Mathf.Max(500, maxSteps / 50);
        var sb = new StringBuilder();
        sb.Append($@"behaviors:
  Enemy:
    trainer_type: ppo
    hyperparameters:
      batch_size: 256
      buffer_size: 4096
      learning_rate: 0.0003
      beta: 0.005
      epsilon: 0.2
      lambd: 0.95
      num_epoch: 3
      learning_rate_schedule: linear
    network_settings:
      normalize: true
      hidden_units: 128
      num_layers: 2
    reward_signals:
      extrinsic:
        gamma: 0.99
        strength: 1.0
    max_steps: {maxSteps}
    time_horizon: 128
    summary_freq: {summary}
environment_parameters:
");
        AddSampler(sb, "shot_distance", p.shotDistance, 2f, 20f);
        AddSampler(sb, "shots_per_second", p.shotsPerSecond, 0.2f, 8f);
        AddSampler(sb, "lead_factor", p.leadFactor, 0f, 1.5f);
        AddSampler(sb, "aim_error", p.aimError, 0.5f, 30f);
        AddSampler(sb, "move_speed", p.moveSpeed, 0.5f, 6f);
        AddSampler(sb, "strafe_speed", p.strafeSpeed, 0f, 6f);
        AddSampler(sb, "strafe_interval", p.strafeInterval, 0.3f, 10f);
        return sb.ToString().Replace("\r\n", "\n");
    }

    void AddSampler(StringBuilder sb, string name, float value, float min, float max)
    {
        float low = Mathf.Clamp(value * (1f - profileVariation), min, max);
        float high = Mathf.Clamp(value * (1f + profileVariation), min, max);
        // InvariantCulture: w polskim systemie przecinek dziesiętny zepsułby YAML.
        sb.Append(string.Format(CultureInfo.InvariantCulture,
            "  {0}:\n    sampler_type: uniform\n    sampler_parameters:\n      min_value: {1:F4}\n      max_value: {2:F4}\n",
            name, low, high));
    }

    void HandleLine(string line)
    {
        logWriter?.WriteLine(line);
        lastLines.Enqueue(line);
        if (lastLines.Count > 12) lastLines.Dequeue();

        Match step = StepRegex.Match(line);
        if (step.Success) currentStep = int.Parse(step.Groups[1].Value);
        Match reward = RewardRegex.Match(line);
        if (reward.Success) meanReward = reward.Groups[1].Value;
    }

    void FinishTraining()
    {
#if UNITY_EDITOR
        int exitCode = process.ExitCode;
        CloseProcess();

        int generation = State.generation + 1;
        string runId = RunId(generation);
        string onnx = Path.Combine(LoopDir, "results", runId, "Enemy.onnx");
        if (exitCode != 0 || !File.Exists(onnx))
        {
            Fail($"Trening zakończył się błędem (kod {exitCode}).\n" + string.Join("\n", lastLines));
            return;
        }

        string modelPath = $"{ModelsDir}/Enemy_gen_{generation:000}.onnx";
        Directory.CreateDirectory(Path.Combine(ProjectRoot, ModelsDir));
        File.Copy(onnx, Path.Combine(ProjectRoot, modelPath), true);
        UnityEditor.AssetDatabase.ImportAsset(modelPath, UnityEditor.ImportAssetOptions.ForceSynchronousImport);
        if (UnityEditor.AssetDatabase.LoadAssetAtPath<ModelAsset>(modelPath) == null)
        {
            Fail("Unity nie zaimportowało modelu " + modelPath);
            return;
        }

        State = new LoopState { generation = generation, runId = runId, modelPath = modelPath };
        File.WriteAllText(StatePath, JsonUtility.ToJson(State, true));
        Debug.Log($"Generacja {generation} gotowa: {modelPath}");
        phase = Phase.Playing;
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
#endif
    }

    void Fail(string error)
    {
        phase = Phase.Failed;
        message = error;
        Debug.LogError(error);
    }

    void CloseProcess()
    {
        process?.Dispose();
        process = null;
        logWriter?.Dispose();
        logWriter = null;
    }

    void OnDestroy()
    {
        if (analyzer != null) analyzer.RoundFinished -= OnRoundFinished;
        if (process == null) return;

        // Zatrzymanie gry w trakcie treningu: zamknij trenera razem ze środowiskami, które uruchomił.
        if (!process.HasExited)
        {
            var info = new ProcessStartInfo("taskkill", $"/PID {process.Id} /T /F")
                { CreateNoWindow = true, UseShellExecute = false };
            using (Process kill = Process.Start(info)) kill.WaitForExit(5000);
        }
        CloseProcess();
    }

    void OnGUI()
    {
        var label = new GUIStyle(GUI.skin.label) { fontSize = 18, wordWrap = true };

        if (phase == Phase.Playing)
        {
            Health player = analyzer.GetComponent<Health>();
            Health foe = enemy.GetComponent<Health>();
            GUI.Label(new Rect(20, Screen.height - 90, 500, 70),
                $"Generacja enemy: {State.generation}\nTwoje HP: {(player ? player.currentHealth : 0):F0}   Enemy HP: {(foe ? foe.currentHealth : 0):F0}", label);
            if (warning != "")
            {
                GUI.color = Color.yellow;
                GUI.Label(new Rect(20, 20, Screen.width - 40, 60), warning, label);
                GUI.color = Color.white;
            }
            return;
        }

        GUILayout.BeginArea(new Rect(Screen.width * 0.15f, Screen.height * 0.2f, Screen.width * 0.7f, Screen.height * 0.6f), GUI.skin.box);
        if (phase == Phase.Training)
        {
            float progress = Mathf.Clamp01((float)currentStep / maxSteps);
            GUILayout.Label($"Enemy uczy się na Twoim ghoście (generacja {State.generation + 1})", label);
            GUILayout.Label(currentStep == 0
                ? "Uruchamianie trenera..."
                : $"Krok {currentStep} / {maxSteps} ({progress * 100f:F0}%)   Średnia nagroda: {meanReward}", label);
            GUILayout.Label($"Czas: {Time.realtimeSinceStartup - trainingStarted:F0} s", label);
            Rect bar = GUILayoutUtility.GetRect(10, 24, GUILayout.ExpandWidth(true));
            GUI.Box(bar, "");
            GUI.DrawTexture(new Rect(bar.x, bar.y, bar.width * progress, bar.height), Texture2D.whiteTexture);
        }
        else
        {
            GUILayout.Label("Trening się nie udał", label);
            GUILayout.Label(message);
            if (GUILayout.Button("Spróbuj ponownie", GUILayout.Height(36))) StartTraining();
            if (GUILayout.Button("Graj dalej ze starym modelem", GUILayout.Height(36)))
                SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }
        GUILayout.EndArea();
    }
}
