using System.Collections.Generic;
using UnityEngine;

public enum GameDifficulty { Easy, Normal, Hard }

public sealed class GreenhouseGameManager : MonoBehaviour
{
    [SerializeField] private PlantStress[] plants;
    [SerializeField] private GameObject menuPanel;
    [SerializeField] private GameObject resultPanel;
    [SerializeField] private GameObject pausePanel;
    [SerializeField] private GameObject hudPanel;
    [SerializeField] private UnityEngine.UI.Text timerText;
    [SerializeField] private UnityEngine.UI.Text resultText;
    [SerializeField] private UnityEngine.UI.Text[] plantStatusTexts;
    [SerializeField] private GreenhouseWeather weather;
    [SerializeField] private GameObject debugSettingsPanel;
    [SerializeField] private UnityEngine.UI.Text difficultyLabel;
    [SerializeField] private float roundDuration = 300f;

    [Header("Сложность: рост стресса, %/с (Лёгкая / Средняя / Тяжёлая)")]
    [SerializeField] private float[] stressRateByDifficulty = { 0.8f, 1.3f, 1.7f };
    [Tooltip("Во сколько раз ускоряется рост стресса к концу раунда (шторм усиливается).")]
    [SerializeField] private float[] stressRampByDifficulty = { 1.3f, 1.4f, 1.55f };

    private float remaining;
    private GameDifficulty difficulty = GameDifficulty.Normal;
    private bool running;
    private bool paused;
    private int lastLoggedSecond = -1;
    private float baseStressRate = 0.8f;
    private float stressRamp = 1.3f;
    private bool stressRateOverridden;

    public static GreenhouseGameManager Instance { get; private set; }
    public bool IsRunning => running;
    public bool IsPaused => paused;
    public float RemainingSeconds => remaining;
    public float RoundDuration => roundDuration;
    public GameDifficulty Difficulty => difficulty;
    public float BaseStressRate => baseStressRate;
    public float StressRamp => stressRamp;
    public float CurrentStressRate => baseStressRate * CurrentRampFactor();

    private void Awake()
    {
        Instance = this;
        if (timerText != null) timerText.gameObject.SetActive(false);
        if (plants == null || plants.Length == 0)
            plants = FindObjectsByType<PlantStress>();
        foreach (var plant in plants)
            if (plant != null) plant.ReachedCriticalStress += OnPlantFailed;
        Debug.Log($"[GameFlow] Ready. Plants found: {plants.Length}. World menu is waiting for Start.");
        ShowMenu();
    }

    private void Update()
    {
        // Pause on desktop: F1 (F2 is input mode switch, Esc belongs to the XR Device Simulator).
        // Escape is reserved for XR Device Simulator (Stop Manipulation).
        // F1 toggles the desktop pause menu without breaking simulator controller rotation.
        if (UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.f1Key.wasPressedThisFrame)
        {
            if (running) TogglePause();
            else if (paused) ResumeGame();
        }
        if (!running) return;
        remaining -= Time.deltaTime;
        // The storm builds up: stress grows faster towards the end of the round.
        if (!stressRateOverridden) ApplyStressRate(CurrentRampFactor());
        if (timerText != null) timerText.text = FormatTime(remaining);
        var second = Mathf.CeilToInt(remaining);
        if (second != lastLoggedSecond)
        {
            lastLoggedSecond = second;
            Debug.Log($"[GameFlow] Time remaining: {FormatTime(remaining)}");
        }
        UpdatePlantStatus();
        if (remaining <= 0f) FinishVictory();
    }

    public void SetDifficulty(int value)
    {
        difficulty = (GameDifficulty)Mathf.Clamp(value, 0, 2);
        ApplyDifficulty();
        if (difficultyLabel != null) difficultyLabel.text = $"СЛОЖНОСТЬ: {DifficultyName(difficulty)}";
        Debug.Log($"[GameFlow] Difficulty selected: {difficulty}.");
    }

    public void SelectEasy() => SetDifficulty(0);
    public void SelectNormal() => SetDifficulty(1);
    public void SelectHard() => SetDifficulty(2);

    public void StartGame()
    {
        Time.timeScale = 1f;
        paused = false;
        remaining = roundDuration;
        ApplyDifficulty();
        lastLoggedSecond = -1;
        if (weather != null) weather.ResetWeather();
        running = true;
        if (menuPanel != null) menuPanel.SetActive(false);
        if (resultPanel != null) resultPanel.SetActive(false);
        if (pausePanel != null) pausePanel.SetActive(false);
        if (hudPanel != null) hudPanel.SetActive(true);
        paused = false;
        Time.timeScale = 1f;
        if (timerText != null) timerText.gameObject.SetActive(true);
        Debug.Log($"[GameFlow] HUD timer bound: {(timerText != null ? timerText.name : "NULL")}, active={(timerText != null && timerText.gameObject.activeSelf)}.");
        foreach (var plant in plants)
        {
            if (plant == null) continue;
            plant.ResetStress(50f);
            plant.IsGameRunning = true;
        }
        if (weather != null) weather.BeginStorm(roundDuration);
        UpdatePlantStatus();
        Debug.Log($"[GameFlow] Round started. Difficulty={difficulty}, duration={roundDuration:0}s, stressRate={baseStressRate:0.00}%/s -> {baseStressRate * stressRamp:0.00}%/s by the end (x{stressRamp:0.00}).");
    }

    public void RestartGame()
    {
        foreach (var plant in plants)
        {
            if (plant == null) continue;
            plant.IsGameRunning = false;
            plant.ResetStress(50f);
        }
        StartGame();
    }

    public void ShowMenu()
    {
        running = false;
        paused = false;
        Time.timeScale = 1f;
        if (menuPanel != null) menuPanel.SetActive(true);
        if (debugSettingsPanel != null) debugSettingsPanel.SetActive(false);
        if (resultPanel != null) resultPanel.SetActive(false);
        if (pausePanel != null) pausePanel.SetActive(false);
        if (hudPanel != null) hudPanel.SetActive(false);
        if (timerText != null) timerText.gameObject.SetActive(false);
        if (weather != null) weather.ResetWeather();
        foreach (var plant in plants)
            if (plant != null) plant.IsGameRunning = false;
    }

    public void TogglePause()
    {
        if (!running) return;
        paused = !paused;
        Time.timeScale = paused ? 0f : 1f;
        if (pausePanel != null) pausePanel.SetActive(paused);
        Debug.Log($"[GameFlow] {(paused ? "Paused" : "Resumed")}.");
    }

    /// <summary>HUD button target: pause from the HUD, never back into a round from another state.</summary>
    public void PauseGame()
    {
        if (!running || paused) return;
        TogglePause();
    }

    public void ResumeGame()
    {
        if (!paused) return;
        paused = false;
        Time.timeScale = 1f;
        if (pausePanel != null) pausePanel.SetActive(false);
        Debug.Log("[GameFlow] Resumed.");
    }

    public void QuitGame()
    {
        Debug.Log("[GameFlow] Quit requested.");
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    public void OpenDebugSettings()
    {
        if (debugSettingsPanel != null) debugSettingsPanel.SetActive(true);
        if (menuPanel != null) menuPanel.SetActive(false);
        Debug.Log("[GameFlow] Developer settings opened.");
    }

    public void CloseDebugSettings()
    {
        if (debugSettingsPanel != null) debugSettingsPanel.SetActive(false);
        if (menuPanel != null) menuPanel.SetActive(true);
        Debug.Log("[GameFlow] Developer settings closed.");
    }

    /// <summary>Debug console hook: fixes the stress rate (no storm ramp) until the round is restarted.</summary>
    public void SetStressRate(float rate)
    {
        stressRateOverridden = true;
        foreach (var plant in plants)
            if (plant != null) plant.SetStressRate(rate);
        Debug.Log($"[DebugSettings] Stress rate = {rate:0.00}%/s (фиксированная, без разгона шторма).");
    }

    private float CurrentRampFactor()
    {
        if (roundDuration <= 0.01f) return 1f;
        var elapsed = Mathf.Clamp01(1f - remaining / roundDuration);
        return Mathf.Lerp(1f, stressRamp, elapsed);
    }

    private void ApplyStressRate(float multiplier)
    {
        var rate = baseStressRate * multiplier;
        foreach (var plant in plants)
            if (plant != null) plant.SetStressRate(rate);
    }

    private float PickByDifficulty(float[] values, float fallback)
    {
        if (values == null || values.Length == 0) return fallback;
        return values[Mathf.Clamp((int)difficulty, 0, values.Length - 1)];
    }

    public void SetTimeRemaining(float seconds)
    {
        if (!running) return;
        remaining = Mathf.Clamp(seconds, 0f, roundDuration);
        lastLoggedSecond = -1;
        if (timerText != null) timerText.text = FormatTime(remaining);
    }

    public void StartRound()
    {
        if (running) return;
        StartGame();
    }

    public void ResetRound()
    {
        foreach (var plant in plants)
            if (plant != null)
            {
                plant.IsGameRunning = false;
                plant.ResetStress(50f);
            }
        ShowMenu();
        Debug.Log("[DebugSettings] Round reset.");
    }

    private static string DifficultyName(GameDifficulty value) => value switch
    {
        GameDifficulty.Easy => "ЛЁГКАЯ",
        GameDifficulty.Normal => "СРЕДНЯЯ",
        _ => "ТЯЖЁЛАЯ"
    };

    private void ApplyDifficulty()
    {
        baseStressRate = PickByDifficulty(stressRateByDifficulty, 0.8f);
        stressRamp = Mathf.Max(1f, PickByDifficulty(stressRampByDifficulty, 1.3f));
        stressRateOverridden = false;
        ApplyStressRate(CurrentRampFactor());
    }

    private static string PlantDisplayName(PlantStress plant) => plant == null ? "растение" : plant.CareType switch
    {
        PlantCareType.Feed => "Мухоловка",
        PlantCareType.Water => "Кувшиночник",
        _ => "Неоновый цветок"
    };

    private void UpdatePlantStatus()
    {
        if (plantStatusTexts == null) return;
        for (var i = 0; i < plantStatusTexts.Length; i++)
        {
            var label = plantStatusTexts[i];
            if (label == null) continue;
            if (i >= plants.Length || plants[i] == null) { label.text = "—"; continue; }
            label.text = $"{PlantDisplayName(plants[i]).ToUpperInvariant()}   {Mathf.RoundToInt(plants[i].Stress)}%";
        }
    }

    private void OnPlantFailed(PlantStress plant)
    {
        var deadName = PlantDisplayName(plant);
        Finish(false, $"ПОРАЖЕНИЕ\nРастение погибло: {deadName}");
        Debug.Log($"[GameFlow] Plant failed: {deadName} ({(plant != null ? plant.name : "NULL")}).");
    }

    public void FinishVictory() => Finish(true, "ПОБЕДА\nТы пережил(а) шторм!");

    private void Finish(bool won, string message)
    {
        if (!running) return;
        running = false;
        foreach (var plant in plants)
            if (plant != null) plant.IsGameRunning = false;
        if (resultText != null) resultText.text = message;
        if (menuPanel != null) menuPanel.SetActive(false);
        if (resultPanel != null) resultPanel.SetActive(true);
        if (timerText != null) timerText.gameObject.SetActive(false);
        if (pausePanel != null) pausePanel.SetActive(false);
        if (hudPanel != null) hudPanel.SetActive(false);
        paused = false;
        Time.timeScale = 1f;
        if (weather != null) weather.EndStorm(won);
        if (!won)
        {
            var restartButton = resultPanel != null ? resultPanel.transform.Find("ПОВТОРИТЬ") : null;
            if (restartButton != null) restartButton.gameObject.SetActive(true);
        }
        Debug.Log($"[GameFlow] Round ended. Result={(won ? "WIN" : "LOSS")}, timeLeft={remaining:0.0}s.");
    }

    private static string FormatTime(float seconds)
    {
        var value = Mathf.CeilToInt(Mathf.Max(0f, seconds));
        return $"{value / 60:00}:{value % 60:00}";
    }
}
