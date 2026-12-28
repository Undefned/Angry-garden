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
            // Image and Text are both UI Graphics and cannot live on the same GameObject
            // ("Can't add 'Image' ... because a 'Text' is already added"), so the button is built
            // from scratch: a fresh object with Image + Button and a child object with the label.
            var buttonObject = new GameObject(PauseButtonName, typeof(RectTransform));
            buttonObject.transform.SetParent(hud, false);
            buttonObject.layer = hud.gameObject.layer;
            var rect = buttonObject.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(1f, 1f);
            rect.anchoredPosition = new Vector2(-24f, -24f);
            rect.sizeDelta = new Vector2(200f, 64f);

            var image = buttonObject.AddComponent<Image>();
            image.color = new Color(0.05f, 0.28f, 0.22f, 0.95f);
            image.raycastTarget = true;

            var button = buttonObject.AddComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(0.8f, 1f, 0.9f, 1f);
            colors.selectedColor = new Color(0.8f, 1f, 0.9f, 1f);
            colors.pressedColor = new Color(0.6f, 0.9f, 0.75f, 1f);
            button.colors = colors;

            var labelObject = new GameObject("Label", typeof(RectTransform));
            labelObject.transform.SetParent(buttonObject.transform, false);
            labelObject.layer = hud.gameObject.layer;
            var labelRect = labelObject.GetComponent<RectTransform>();
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = Vector2.zero;
            labelRect.offsetMax = Vector2.zero;

            var label = labelObject.AddComponent<Text>();
            var templateText = template != null ? template.GetComponent<Text>() : null;
            if (templateText != null && templateText.font != null) label.font = templateText.font;
            else label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.text = "ПАУЗА";
            label.alignment = TextAnchor.MiddleCenter;
            label.color = Color.white;
            label.fontSize = 26;
            label.fontStyle = FontStyle.Bold;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.raycastTarget = false;

            existing = buttonObject.transform;
            Debug.Log($"[UI] Кнопка 'ПАУЗА' создана в HUD '{hud.name}' (шрифт={(templateText != null ? templateText.name : "встроенный")}), жми её лучом контроллера или центром экрана.");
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
