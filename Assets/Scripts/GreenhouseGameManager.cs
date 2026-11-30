using System.Collections.Generic;
using UnityEngine;

public enum GameDifficulty { Easy, Normal, Hard }

public sealed class GreenhouseGameManager : MonoBehaviour
{
    [SerializeField] private PlantStress[] plants;
    [SerializeField] private GameObject menuPanel;
    [SerializeField] private GameObject resultPanel;
    [SerializeField] private TMPro.TMP_Text timerText;
    [SerializeField] private TMPro.TMP_Text resultText;
    [SerializeField] private float roundDuration = 300f;

    private float remaining;
    private GameDifficulty difficulty = GameDifficulty.Normal;
    private bool running;

    private void Awake()
    {
        if (plants == null || plants.Length == 0)
            plants = FindObjectsByType<PlantStress>(FindObjectsSortMode.None);
        foreach (var plant in plants)
            if (plant != null) plant.ReachedCriticalStress += OnPlantFailed;
        Debug.Log($"[GameFlow] Ready. Plants found: {plants.Length}. World menu is waiting for Start.");
        ShowMenu();
    }

    private void Update()
    {
        if (!running) return;
        remaining -= Time.deltaTime;
        if (timerText != null) timerText.text = FormatTime(remaining);
        if (remaining <= 0f) Finish(true, "ПОБЕДА\nТы пережил(а) шторм!");
    }

    public void SetDifficulty(int value)
    {
        difficulty = (GameDifficulty)Mathf.Clamp(value, 0, 2);
        ApplyDifficulty();
        Debug.Log($"[GameFlow] Difficulty selected: {difficulty}.");
    }

    public void SelectEasy() => SetDifficulty(0);
    public void SelectNormal() => SetDifficulty(1);
    public void SelectHard() => SetDifficulty(2);

    public void StartGame()
    {
        ApplyDifficulty();
        remaining = roundDuration;
        running = true;
        if (menuPanel != null) menuPanel.SetActive(false);
        if (resultPanel != null) resultPanel.SetActive(false);
        if (timerText != null) timerText.gameObject.SetActive(true);
        foreach (var plant in plants)
            if (plant != null) plant.IsGameRunning = true;
        Debug.Log($"[GameFlow] Round started. Difficulty={difficulty}, duration={roundDuration:0}s.");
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
        if (menuPanel != null) menuPanel.SetActive(true);
        if (resultPanel != null) resultPanel.SetActive(false);
        if (timerText != null) timerText.gameObject.SetActive(false);
        foreach (var plant in plants)
            if (plant != null) plant.IsGameRunning = false;
    }

    public void QuitGame() => Application.Quit();

    private void ApplyDifficulty()
    {
        var rate = difficulty == GameDifficulty.Easy ? 0.45f : difficulty == GameDifficulty.Normal ? 0.8f : 1.2f;
        foreach (var plant in plants)
            if (plant != null) plant.SetStressRate(rate);
    }

    private void OnPlantFailed(PlantStress plant) => Finish(false, "ПОРАЖЕНИЕ\nРастение не пережило шторм.");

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
        Time.timeScale = 1f;
        Debug.Log($"[GameFlow] Round ended. Result={(won ? "WIN" : "LOSS")}, timeLeft={remaining:0.0}s.");
    }

    private static string FormatTime(float seconds)
    {
        var value = Mathf.CeilToInt(Mathf.Max(0f, seconds));
        return $"{value / 60:00}:{value % 60:00}";
    }
}
