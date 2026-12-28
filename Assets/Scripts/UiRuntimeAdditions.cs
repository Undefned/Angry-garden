using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Runtime additions to the existing world UI, applied on scene load (no scene edits):
/// 1) "ПАУЗА" button in the Shift HUD (works with the XR pointer and with desktop clicks);
/// 2) makes the Pause Menu "ПРОДОЛЖИТЬ" button resume the game reliably.
/// Existing objects are reused by name, nothing is recreated if it already exists.
/// </summary>
public static class UiRuntimeAdditions
{
    private const string HudRootName = "Shift HUD";
    private const string PauseMenuName = "Pause Menu";
    private const string PauseButtonName = "Pause Button";
    private const string ResumeButtonName = "\u041F\u0420\u041E\u0414\u041E\u041B\u0416\u0418\u0422\u042C";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Apply()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        // AfterSceneLoad runs AFTER the first scene's sceneLoaded event has already fired,
        // so the initial scene must be processed right here (otherwise the pause button is never created).
        OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        // The HUD and Pause Menu are runtime scene objects; find them once they exist.
        var hud = FindInScene(scene, HudRootName);
        var game = Object.FindAnyObjectByType<GreenhouseGameManager>();
        if (hud != null && game != null)
            EnsurePauseButton(hud, game);

        var pauseMenu = FindInScene(scene, PauseMenuName);
        if (pauseMenu != null && game != null)
            EnsureResume(pauseMenu, game);
    }

    private static Transform FindInScene(Scene scene, string name)
    {
        foreach (var root in scene.GetRootGameObjects())
        {
            var found = FindDeep(root.transform, name);
            if (found != null) return found;
        }

        return null;
    }

    private static Transform FindDeep(Transform root, string name)
    {
        if (root.name == name) return root;
        foreach (Transform child in root)
        {
            var found = FindDeep(child, name);
            if (found != null) return found;
        }

        return null;
    }

    private static void EnsurePauseButton(Transform hud, GreenhouseGameManager game)
    {
        var existing = FindDeep(hud, PauseButtonName);
        if (existing == null)
        {
            var template = FindDeep(hud, "HudTimer") ?? FindDeep(hud, "HudHeader");
            if (template == null)
            {
                Debug.LogWarning("[UI] Кнопка паузы не создана: в HUD нет шаблона HudTimer/HudHeader.");
                return;
            }
            var created = Object.Instantiate(template.gameObject, hud, false);
            created.name = PauseButtonName;
            var rect = created.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(1f, 1f);
            rect.anchoredPosition = new Vector2(-24f, -24f);
            rect.sizeDelta = new Vector2(200f, 64f);
            existing = created.transform;

            var image = created.GetComponent<Image>();
            if (image == null) image = created.AddComponent<Image>();
            image.color = new Color(0.05f, 0.28f, 0.22f, 0.95f);
            image.raycastTarget = true;

            var label = created.GetComponent<Text>();
            if (label == null) label = created.AddComponent<Text>();
            label.text = "ПАУЗА";
            label.alignment = TextAnchor.MiddleCenter;
            label.color = Color.white;
            label.fontSize = 26;
            label.raycastTarget = false;

            var button = created.GetComponent<Button>();
            if (button == null)
            {
                button = created.AddComponent<Button>();
                button.targetGraphic = image;
            }
            Debug.Log($"[UI] Кнопка 'ПАУЗА' создана в HUD '{hud.name}' (шаблон '{template.name}'), жми её лучом контроллера или центром экрана.");
        }

        existing.SetAsLastSibling();
        var pauseButton = existing.GetComponent<Button>();
        if (pauseButton != null)
        {
            pauseButton.onClick.RemoveAllListeners();
            pauseButton.onClick.AddListener(game.PauseGame);
        }
    }

    private static void EnsureResume(Transform pauseMenu, GreenhouseGameManager game)
    {
        var resume = pauseMenu.Find(ResumeButtonName) ?? FindDeep(pauseMenu, ResumeButtonName);
        if (resume == null)
        {
            Debug.LogWarning($"[UI] В '{pauseMenu.name}' не найдена кнопка '{ResumeButtonName}'.");
            return;
        }
        var button = resume.GetComponent<Button>();
        if (button == null) return;
        button.onClick.RemoveAllListeners();
        button.onClick.AddListener(game.ResumeGame);
    }
}
