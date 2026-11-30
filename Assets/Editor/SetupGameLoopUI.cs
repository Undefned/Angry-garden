using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

public static class SetupGameLoopUI
{
    private const string RootName = "World Game UI";

    [MenuItem("Angry Garden/Stage 4 - Create world menu and game loop")]
    public static void Run()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/main.unity");
        var origin = GameObject.Find("XR Origin Hands (XR Rig)");
        var camera = origin != null ? origin.GetComponentInChildren<Camera>() : null;
        if (camera == null) throw new System.Exception("No camera found in XR Origin Hands.");

        var root = GameObject.Find(RootName);
        if (root != null) Undo.DestroyObjectImmediate(root);
        root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root, "Create world game UI");
        foreach (var oldManager in Object.FindObjectsByType<GreenhouseGameManager>(FindObjectsSortMode.None))
            Undo.DestroyObjectImmediate(oldManager.gameObject);

        var managerObject = new GameObject("Game Flow");
        Undo.RegisterCreatedObjectUndo(managerObject, "Create game manager");
        var manager = managerObject.AddComponent<GreenhouseGameManager>();

        var canvas = new GameObject("World Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(TrackedDeviceGraphicRaycaster), typeof(EditorWorldMenuMouse));
        Undo.RegisterCreatedObjectUndo(canvas, "Create world canvas");
        canvas.transform.SetParent(root.transform, false);
        var canvasComponent = canvas.GetComponent<Canvas>();
        canvasComponent.renderMode = RenderMode.WorldSpace;
        canvasComponent.worldCamera = camera;
        var mouseMenu = canvas.GetComponent<EditorWorldMenuMouse>();
        var mouseMenuData = new SerializedObject(mouseMenu);
        mouseMenuData.FindProperty("viewCamera").objectReferenceValue = camera;
        mouseMenuData.FindProperty("raycaster").objectReferenceValue = canvas.GetComponent<GraphicRaycaster>();
        mouseMenuData.FindProperty("canvas").objectReferenceValue = canvasComponent;
        mouseMenuData.ApplyModifiedPropertiesWithoutUndo();
        var rect = canvas.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(900, 600);
        canvas.transform.position = new Vector3(-1.105f, 1.55f, 0.25f);
        canvas.transform.rotation = Quaternion.Euler(0f, 0f, 0f);
        canvas.transform.localScale = Vector3.one * 0.002f;

        EnsureEventSystem();
        var menu = CreatePanel(canvas.transform, "Main Menu", new Color(0.025f, 0.07f, 0.09f, 0.95f));
        CreateText(menu.transform, "Title", "ANGRY GARDEN", 54, new Vector2(0, 210), new Vector2(820, 100), Color.white);
        CreateText(menu.transform, "Description", "Удерживай три растения во время ночного шторма", 24, new Vector2(0, 145), new Vector2(820, 55), new Color(0.65f, 0.9f, 0.9f));
        CreateButton(menu.transform, "ЛЁГКАЯ", new Vector2(-250, 55), manager.SelectEasy);
        CreateButton(menu.transform, "СРЕДНЯЯ", new Vector2(0, 55), manager.SelectNormal);
        CreateButton(menu.transform, "ТЯЖЁЛАЯ", new Vector2(250, 55), manager.SelectHard);
        CreateText(menu.transform, "Difficulty", "Выбрана сложность: средняя", 22, new Vector2(0, 0), new Vector2(780, 40), Color.white);
        CreateButton(menu.transform, "НАЧАТЬ СМЕНУ", new Vector2(0, -100), manager.StartGame, new Vector2(400, 80));
        CreateText(menu.transform, "Controls", "Корм — бросить в пасть · Полив — направить шланг · Цветок — пульт", 18, new Vector2(0, -190), new Vector2(820, 45), new Color(0.65f, 0.9f, 0.9f));

        var timer = CreateText(canvas.transform, "Timer", "05:00", 42, new Vector2(0, 255), new Vector2(240, 70), Color.white);
        timer.gameObject.SetActive(false);

        var result = CreatePanel(canvas.transform, "Result", new Color(0.025f, 0.07f, 0.09f, 0.97f));
        result.SetActive(false);
        var resultText = CreateText(result.transform, "Result Text", "ПОБЕДА", 48, new Vector2(0, 120), new Vector2(800, 180), Color.white);
        CreateButton(result.transform, "ПОВТОРИТЬ", new Vector2(-170, -100), manager.RestartGame);
        CreateButton(result.transform, "В МЕНЮ", new Vector2(170, -100), manager.ShowMenu);

        var serialized = new SerializedObject(manager);
        serialized.FindProperty("menuPanel").objectReferenceValue = menu;
        serialized.FindProperty("resultPanel").objectReferenceValue = result;
        serialized.FindProperty("timerText").objectReferenceValue = timer;
        serialized.FindProperty("resultText").objectReferenceValue = resultText;
        var plants = Object.FindObjectsByType<PlantStress>(FindObjectsSortMode.None);
        var plantArray = serialized.FindProperty("plants");
        plantArray.arraySize = plants.Length;
        for (var i = 0; i < plants.Length; i++) plantArray.GetArrayElementAtIndex(i).objectReferenceValue = plants[i];
        serialized.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Selection.activeGameObject = root;
        Debug.Log("World-space menu, difficulty selection, 5-minute timer, win/loss screens created.");
    }

    private static GameObject CreatePanel(Transform parent, string name, Color color)
    {
        var panel = new GameObject(name, typeof(RectTransform), typeof(Image));
        panel.transform.SetParent(parent, false);
        var rect = panel.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(900, 600);
        var image = panel.GetComponent<Image>();
        image.color = color;
        return panel;
    }

    private static Text CreateText(Transform parent, string name, string value, int size, Vector2 position, Vector2 dimensions, Color color)
    {
        var textObject = new GameObject(name, typeof(RectTransform), typeof(Text));
        textObject.transform.SetParent(parent, false);
        var rect = textObject.GetComponent<RectTransform>();
        rect.anchoredPosition = position;
        rect.sizeDelta = dimensions;
        var text = textObject.GetComponent<Text>();
        text.text = value;
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = size;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = color;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        return text;
    }

    private static void CreateButton(Transform parent, string label, Vector2 position, UnityEngine.Events.UnityAction action, Vector2? size = null)
    {
        var buttonObject = new GameObject(label, typeof(RectTransform), typeof(Image), typeof(Button));
        buttonObject.transform.SetParent(parent, false);
        var rect = buttonObject.GetComponent<RectTransform>();
        rect.anchoredPosition = position;
        rect.sizeDelta = size ?? new Vector2(220, 65);
        buttonObject.GetComponent<Image>().color = new Color(0.05f, 0.45f, 0.42f, 1f);
        UnityEventTools.AddPersistentListener(buttonObject.GetComponent<Button>().onClick, action);
        CreateText(buttonObject.transform, "Label", label, 24, Vector2.zero, rect.sizeDelta, Color.white);
    }

    private static void EnsureEventSystem()
    {
        var eventSystem = Object.FindFirstObjectByType<EventSystem>();
        if (eventSystem == null)
        {
            var eventSystemObject = new GameObject("EventSystem", typeof(EventSystem));
            Undo.RegisterCreatedObjectUndo(eventSystemObject, "Create Event System");
            eventSystem = eventSystemObject.GetComponent<EventSystem>();
        }

        foreach (var module in eventSystem.GetComponents<BaseInputModule>())
            if (!(module is XRUIInputModule)) Undo.DestroyObjectImmediate(module);

        var xrModule = eventSystem.GetComponent<XRUIInputModule>();
        if (xrModule == null)
            xrModule = Undo.AddComponent<XRUIInputModule>(eventSystem.gameObject);
        var xrModuleData = new SerializedObject(xrModule);
        xrModuleData.FindProperty("m_EnableXRInput").boolValue = true;
        xrModuleData.FindProperty("m_EnableMouseInput").boolValue = true;
        xrModuleData.ApplyModifiedPropertiesWithoutUndo();
    }
}
