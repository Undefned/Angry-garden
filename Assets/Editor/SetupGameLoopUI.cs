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

    // Deprecated: the menu entry now lives in LegacySetupGuard so this step cannot rebuild the scene by accident.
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
        foreach (var oldDrop in Object.FindObjectsByType<WaterDrop>()) Undo.DestroyObjectImmediate(oldDrop.gameObject);
        foreach (var oldManager in Object.FindObjectsByType<GreenhouseGameManager>())
            Undo.DestroyObjectImmediate(oldManager.gameObject);

        var managerObject = new GameObject("Game Flow");
        Undo.RegisterCreatedObjectUndo(managerObject, "Create game manager");
        var manager = managerObject.AddComponent<GreenhouseGameManager>();

        foreach (var oldWeather in Object.FindObjectsByType<GreenhouseWeather>())
            Undo.DestroyObjectImmediate(oldWeather.gameObject);
        var weatherObject = new GameObject("Weather System");
        Undo.RegisterCreatedObjectUndo(weatherObject, "Create weather system");
        var weather = weatherObject.AddComponent<GreenhouseWeather>();
        var sun = FindDirectionalLight();
        var weatherData = new SerializedObject(weather);
        weatherData.FindProperty("sun").objectReferenceValue = sun;
        var skybox = EnsureStylizedSkybox();
        weatherData.FindProperty("skyMaterial").objectReferenceValue = skybox;
        weatherData.ApplyModifiedPropertiesWithoutUndo();
        CreateRain(weatherObject.transform);

        var eventSystem = EnsureEventSystem();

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
        rect.sizeDelta = new Vector2(1100, 760);
        canvas.transform.position = new Vector3(-1.105f, 1.55f, 0.25f);
        canvas.transform.rotation = Quaternion.Euler(0f, 0f, 0f);
        canvas.transform.localScale = Vector3.one * 0.002f;

        var menu = CreatePanel(canvas.transform, "Main Menu", new Color(0.012f, 0.035f, 0.055f, 0.97f));
        menu.GetComponent<RectTransform>().sizeDelta = new Vector2(1100, 760);
        CreateRect(menu.transform, "Top Accent", new Vector2(0, 288), new Vector2(900, 5), new Color(0.18f, 0.92f, 0.82f));
        CreateText(menu.transform, "Edition", "NIGHT SHIFT  /  GREENHOUSE 07", 16, new Vector2(0, 350), new Vector2(820, 28), new Color(0.3f, 0.82f, 0.76f));
        CreateText(menu.transform, "Title", "ANGRY GARDEN", 54, new Vector2(0, 275), new Vector2(820, 100), Color.white);
        CreateText(menu.transform, "Description", "Удерживай три растения во время ночного шторма", 24, new Vector2(0, 210), new Vector2(820, 55), new Color(0.66f, 0.79f, 0.82f));
        CreateButton(menu.transform, "ЛЁГКАЯ", new Vector2(-250, 105), manager.SelectEasy);
        CreateButton(menu.transform, "СРЕДНЯЯ", new Vector2(0, 105), manager.SelectNormal);
        CreateButton(menu.transform, "ТЯЖЁЛАЯ", new Vector2(250, 105), manager.SelectHard);
        var difficultyText = CreateText(menu.transform, "Difficulty", "СЛОЖНОСТЬ: СРЕДНЯЯ", 22, new Vector2(0, 165), new Vector2(780, 40), Color.white);
        CreateButton(menu.transform, "НАЧАТЬ СМЕНУ", new Vector2(0, 5), manager.StartGame, new Vector2(400, 80));
        CreateButton(menu.transform, "НАСТРОЙКИ / ОТЛАДКА", new Vector2(0, -245), manager.OpenDebugSettings, new Vector2(370, 60));
        CreateText(menu.transform, "Controls", "Корм — бросить в пасть · Полив — направить шланг · Цветок — пульт", 18, new Vector2(0, -95), new Vector2(820, 45), new Color(0.65f, 0.9f, 0.9f));

        var hud = CreatePanel(canvas.transform, "Shift HUD", new Color(0.015f, 0.04f, 0.05f, 0.88f));
        hud.GetComponent<RectTransform>().sizeDelta = new Vector2(1100, 760);
        hud.SetActive(false);
        CreateRect(hud.transform, "HUD Top Accent", new Vector2(0, 286), new Vector2(900, 5), new Color(0.18f, 0.92f, 0.82f));
        CreateText(hud.transform, "HudHeader", "ОПЕРАТОРСКАЯ  /  ТЕПЛИЦА 07", 25, new Vector2(0, 235), new Vector2(820, 55), new Color(0.45f, 0.95f, 0.9f));
        var hudTimer = CreateText(hud.transform, "HudTimer", "05:00", 82, new Vector2(0, 150), new Vector2(500, 110), Color.white);
        var statusTexts = new UnityEngine.UI.Text[3];
        var statusNames = new[] { "МУХОЛОВКА", "КУВШИНОЧНИК", "НЕОНОВЫЙ ЦВЕТОК" };
        for (var i = 0; i < statusTexts.Length; i++)
        {
            var y = 55 - i * 75;
            CreateText(hud.transform, $"PlantName{i}", statusNames[i], 22, new Vector2(-215, y), new Vector2(330, 48), new Color(0.68f, 0.84f, 0.83f));
            statusTexts[i] = CreateText(hud.transform, $"PlantStatus{i}", "50%", 27, new Vector2(190, y), new Vector2(180, 48), new Color(0.35f, 1f, 0.55f));
            var barBack = CreateRect(hud.transform, $"StressTrack{i}", new Vector2(0, y - 25), new Vector2(620, 8), new Color(0.15f, 0.22f, 0.23f));
            CreateRect(barBack.transform, "TickLow", new Vector2(-160, 0), new Vector2(2, 8), new Color(0.1f, 0.9f, 0.4f));
            CreateRect(barBack.transform, "TickHigh", new Vector2(160, 0), new Vector2(2, 8), new Color(1f, 0.2f, 0.1f));
        }
        CreateText(hud.transform, "StormStatus", "ШТОРМ: АКТИВЕН     ·     СИСТЕМЫ: ОЖИДАНИЕ", 18, new Vector2(0, -220), new Vector2(820, 40), new Color(0.55f, 0.78f, 0.8f));

        var pausePanel = CreatePanel(canvas.transform, "Pause Menu", new Color(0.025f, 0.07f, 0.09f, 0.97f));
        pausePanel.SetActive(false);
        CreateText(pausePanel.transform, "PauseTitle", "СМЕНА ПРИОСТАНОВЛЕНА", 42, new Vector2(0, 175), new Vector2(800, 80), Color.white);
        CreateText(pausePanel.transform, "PauseHint", "Нажми ESC или кнопку ниже, чтобы продолжить", 21, new Vector2(0, 105), new Vector2(800, 45), new Color(0.65f, 0.9f, 0.9f));
        CreateButton(pausePanel.transform, "ПРОДОЛЖИТЬ", new Vector2(0, 25), manager.ResumeGame, new Vector2(360, 65));
        CreateButton(pausePanel.transform, "ЗАНОВО", new Vector2(0, -65), manager.RestartGame, new Vector2(360, 65));
        CreateButton(pausePanel.transform, "В ГЛАВНОЕ МЕНЮ", new Vector2(0, -155), manager.ShowMenu, new Vector2(360, 65));
        CreateButton(pausePanel.transform, "ВЫХОД", new Vector2(0, -245), manager.QuitGame, new Vector2(360, 65));

        var result = CreatePanel(canvas.transform, "Result", new Color(0.025f, 0.07f, 0.09f, 0.97f));
        result.SetActive(false);
        var resultText = CreateText(result.transform, "Result Text", "ПОБЕДА", 48, new Vector2(0, 120), new Vector2(800, 180), Color.white);
        CreateButton(result.transform, "ПОВТОРИТЬ", new Vector2(-170, -100), manager.RestartGame);
        CreateButton(result.transform, "В МЕНЮ", new Vector2(170, -100), manager.ShowMenu);

        foreach (var oldDebug in Object.FindObjectsByType<DebugObjectSwitch>()) Undo.DestroyObjectImmediate(oldDebug.gameObject);
        var debug = CreatePanel(canvas.transform, "Developer Settings", new Color(0.015f, 0.04f, 0.06f, 0.98f));
        debug.GetComponent<RectTransform>().sizeDelta = new Vector2(1050, 720);
        debug.SetActive(false);
        CreateRect(debug.transform, "Debug Accent", new Vector2(0, 348), new Vector2(1050, 6), new Color(0.18f, 0.92f, 0.82f));
        CreateText(debug.transform, "Debug Title", "НАСТРОЙКИ / ОТЛАДКА", 42, new Vector2(0, 290), new Vector2(900, 80), Color.white);
        CreateText(debug.transform, "Debug Subtitle", "Временное меню разработчика: включай и выключай объекты сцены", 20, new Vector2(0, 235), new Vector2(930, 45), new Color(0.6f, 0.83f, 0.84f));
        var debugItem = 0;
        var spawnerObject = GameObject.Find("Water_Spawner");
        if (spawnerObject != null)
        {
            var spawner = spawnerObject.GetComponent<WaterSpawner>();
            if (spawner == null) spawner = Undo.AddComponent<WaterSpawner>(spawnerObject);
            foreach (var oldRelay in Object.FindObjectsByType<WaterSpawnerButtonRelay>()) Undo.DestroyObjectImmediate(oldRelay.gameObject);
            var relayObject = new GameObject("Water Spawner UI Relay");
            Undo.RegisterCreatedObjectUndo(relayObject, "Create water spawner UI relay");
            var relay = relayObject.AddComponent<WaterSpawnerButtonRelay>();
            var relayData = new SerializedObject(relay);
            relayData.FindProperty("spawner").objectReferenceValue = spawner;
            relayData.ApplyModifiedPropertiesWithoutUndo();
            CreateText(debug.transform, "WaterLabel", "ТЕСТОВАЯ СТРУЯ ВОДЫ", 22, new Vector2(-180, 150), new Vector2(500, 50), Color.white);
            CreateButton(debug.transform, "ВЫПУСТИТЬ КАПЛЮ", new Vector2(300, 150), relay.SpawnDrop, new Vector2(320, 60));
            CreateButton(debug.transform, "АВТОПОТОК: ВКЛ/ВЫКЛ", new Vector2(300, 75), relay.ToggleEmission, new Vector2(320, 60));
            CreateWaterCareZone(spawner.transform);
            debugItem++;
        }
        else
        {
            CreateText(debug.transform, "NoWaterSpawner", "В сцене не найден Water_Spawner", 21, new Vector2(0, 150), new Vector2(800, 50), new Color(1f, 0.6f, 0.3f));
        }
        CreateDebugToggle(debug.transform, "Ангар / геометрия", GameObject.Find("vr"), new Vector2(-190, 35 - 65 * debugItem++));
        CreateDebugToggle(debug.transform, "Тестовый куб корма", GameObject.Find("Grab Test Cube"), new Vector2(-190, 35 - 65 * debugItem++));
        var stressToggle = CreateDebugActionToggle(debug.transform, "СТРЕСС РАСТЕНИЙ (ВКЛ/ВЫКЛ)", new Vector2(-190, 35 - 65 * debugItem++));
        var stressRelay = stressToggle.GetComponent<DebugObjectSwitch>();
        stressRelay.SetPlants(Object.FindObjectsByType<PlantStress>());
        var stressToggleControl = stressToggle.GetComponent<Toggle>();
        UnityEventTools.AddPersistentListener(stressToggleControl.onValueChanged, stressRelay.SetStressEnabled);
        stressToggleControl.isOn = true;
        CreateButton(debug.transform, "НАЗАД", new Vector2(0, -295), manager.CloseDebugSettings, new Vector2(280, 62));
        CreateText(menu.transform, "RoundLength", "СМЕНА ДЛИТСЯ 05:00", 18, new Vector2(0, -175), new Vector2(500, 40), new Color(0.45f, 0.95f, 0.9f));

        var serialized = new SerializedObject(manager);
        serialized.FindProperty("menuPanel").objectReferenceValue = menu;
        serialized.FindProperty("resultPanel").objectReferenceValue = result;
        serialized.FindProperty("timerText").objectReferenceValue = hudTimer;
        serialized.FindProperty("resultText").objectReferenceValue = resultText;
        serialized.FindProperty("pausePanel").objectReferenceValue = pausePanel;
        serialized.FindProperty("hudPanel").objectReferenceValue = hud;
        serialized.FindProperty("weather").objectReferenceValue = weather;
        serialized.FindProperty("debugSettingsPanel").objectReferenceValue = debug;
        serialized.FindProperty("difficultyLabel").objectReferenceValue = difficultyText;
        var statusArray = serialized.FindProperty("plantStatusTexts");
        statusArray.arraySize = statusTexts.Length;
        for (var i = 0; i < statusTexts.Length; i++) statusArray.GetArrayElementAtIndex(i).objectReferenceValue = statusTexts[i];
        var plants = Object.FindObjectsByType<PlantStress>();
        var plantArray = serialized.FindProperty("plants");
        plantArray.arraySize = plants.Length;
        for (var i = 0; i < plants.Length; i++) plantArray.GetArrayElementAtIndex(i).objectReferenceValue = plants[i];
        serialized.ApplyModifiedPropertiesWithoutUndo();
        BindDifficultyButtons(menu.transform, manager, difficultyText);
        BindMouseFallback(canvas, camera);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Selection.activeGameObject = root;
        Debug.Log("World-space menu, difficulty selection, 5-minute timer, win/loss screens created.");
    }

    private static void CreateDebugToggle(Transform parent, string label, GameObject target, Vector2 position)
    {
        if (target == null) return;
        var toggleObject = CreateDebugActionToggle(parent, label, position);
        var toggle = toggleObject.GetComponent<Toggle>();
        var relay = toggleObject.GetComponent<DebugObjectSwitch>();
        var relayData = new SerializedObject(relay);
        relayData.FindProperty("target").objectReferenceValue = target;
        relayData.ApplyModifiedPropertiesWithoutUndo();
        toggle.isOn = target != null && target.activeSelf;
        if (target != null)
            UnityEventTools.AddPersistentListener(toggle.onValueChanged, relay.SetActive);
        else
            Debug.LogWarning($"[DebugSettings] Object '{label}' not found; toggle disabled.");
    }

    private static GameObject CreateDebugActionToggle(Transform parent, string label, Vector2 position)
    {
        var toggleObject = new GameObject(label, typeof(RectTransform), typeof(Toggle));
        toggleObject.transform.SetParent(parent, false);
        var rect = toggleObject.GetComponent<RectTransform>();
        rect.anchoredPosition = position;
        rect.sizeDelta = new Vector2(600, 50);
        var toggle = toggleObject.GetComponent<Toggle>();
        var background = CreateRect(toggleObject.transform, "Background", new Vector2(-270, 0), new Vector2(34, 34), new Color(0.1f, 0.25f, 0.27f));
        var check = CreateRect(background.transform, "Check", Vector2.zero, new Vector2(22, 22), new Color(0.2f, 0.95f, 0.75f));
        toggle.targetGraphic = background.GetComponent<Image>();
        toggle.graphic = check.GetComponent<Image>();
        toggle.isOn = true;
        Undo.AddComponent<DebugObjectSwitch>(toggleObject);
        CreateText(toggleObject.transform, "Label", label, 22, new Vector2(15, 0), new Vector2(480, 45), Color.white);
        return toggleObject;
    }

    private static void CreateWaterCareZone(Transform spawner)
    {
        var model = GameObject.Find("vr");
        if (model == null) return;
        var group = model.transform.Find("Растение — Кувшиночник");
        var plant = group != null ? group.GetComponent<PlantStress>() : null;
        if (plant == null) return;

        var zoneTransform = group.Find("Зона полива");
        if (zoneTransform == null)
        {
            var zoneObject = new GameObject("Зона полива");
            Undo.RegisterCreatedObjectUndo(zoneObject, "Create pitcher watering zone");
            zoneTransform = zoneObject.transform;
            zoneTransform.SetParent(group, false);
        }
        zoneTransform.position = spawner.position + Vector3.down * 0.6f;
        var box = zoneTransform.GetComponent<BoxCollider>();
        if (box == null) box = Undo.AddComponent<BoxCollider>(zoneTransform.gameObject);
        box.isTrigger = true;
        box.size = new Vector3(0.7f, 0.9f, 0.7f);
        var zone = zoneTransform.GetComponent<PlantCareZone>();
        if (zone == null) zone = Undo.AddComponent<PlantCareZone>(zoneTransform.gameObject);
        var data = new SerializedObject(zone);
        data.FindProperty("plant").objectReferenceValue = plant;
        data.FindProperty("careType").enumValueIndex = (int)PlantCareType.Water;
        data.FindProperty("stressReduction").floatValue = 30f;
        data.ApplyModifiedPropertiesWithoutUndo();
        Debug.Log("[Setup] Watering trigger placed 0.6m below Water_Spawner; adjust the spawner/trigger positions in Scene view if needed.");
    }

    // Deprecated: the menu entry now lives in LegacySetupGuard so this step cannot rebuild the scene by accident.
    private static void AddWaterSpawnerToSelection()
    {
        if (Selection.activeGameObject == null)
        {
            Debug.LogError("[Water] Select Water_Spawner in Hierarchy first.");
            return;
        }
        if (Selection.activeGameObject.name != "Water_Spawner")
        {
            Debug.LogError($"[Water] Selected object is '{Selection.activeGameObject.name}', expected 'Water_Spawner'.");
            return;
        }
        var spawner = Selection.activeGameObject.GetComponent<WaterSpawner>();
        if (spawner == null) spawner = Undo.AddComponent<WaterSpawner>(Selection.activeGameObject);
        Debug.Log("[Water] WaterSpawner attached. Select the emitter and use its inspector/test menu or start the scene debug UI.");
    }

    private static void BindDifficultyButtons(Transform menu, GreenhouseGameManager manager, Text label)
    {
        var bridge = manager.GetComponent<DifficultyButtonBridge>();
        if (bridge == null) bridge = Undo.AddComponent<DifficultyButtonBridge>(manager.gameObject);
        var serialized = new SerializedObject(bridge);
        serialized.FindProperty("manager").objectReferenceValue = manager;
        serialized.FindProperty("label").objectReferenceValue = label;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        SetButtonAction(menu.Find("ЛЁГКАЯ").GetComponent<Button>(), bridge.SelectEasy);
        SetButtonAction(menu.Find("СРЕДНЯЯ").GetComponent<Button>(), bridge.SelectNormal);
        SetButtonAction(menu.Find("ТЯЖЁЛАЯ").GetComponent<Button>(), bridge.SelectHard);
    }

    private static void SetButtonAction(Button button, UnityEngine.Events.UnityAction action)
    {
        button.onClick.RemoveAllListeners();
        UnityEventTools.AddPersistentListener(button.onClick, action);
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

    private static GameObject CreateRect(Transform parent, string name, Vector2 position, Vector2 size, Color color)
    {
        var obj = new GameObject(name, typeof(RectTransform), typeof(Image));
        obj.transform.SetParent(parent, false);
        var rect = obj.GetComponent<RectTransform>();
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        obj.GetComponent<Image>().color = color;
        return obj;
    }

    private static Light FindDirectionalLight()
    {
        foreach (var light in Object.FindObjectsByType<Light>())
            if (light.type == LightType.Directional) return light;
        return null;
    }

    private static Material EnsureStylizedSkybox()
    {
        var shader = Shader.Find("Skybox/Procedural");
        if (shader == null)
        {
            Debug.LogWarning("[Weather] Procedural skybox shader unavailable; keeping current skybox.");
            return RenderSettings.skybox;
        }

        const string path = "Assets/Settings/GreenhouseSkybox.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(shader) { name = "Greenhouse Skybox" };
            AssetDatabase.CreateAsset(material, path);
        }

        material.SetColor("_SkyTint", new Color(0.68f, 0.76f, 0.86f));
        material.SetColor("_GroundColor", new Color(0.16f, 0.20f, 0.24f));
        material.SetFloat("_Exposure", 1.0f);
        material.SetFloat("_AtmosphereThickness", 1.15f);
        RenderSettings.skybox = material;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Skybox;
        RenderSettings.ambientIntensity = 1f;
        return material;
    }

    private static void CreateRain(Transform parent)
    {
        var rainObject = new GameObject("Rain", typeof(ParticleSystem));
        Undo.RegisterCreatedObjectUndo(rainObject, "Create rain particles");
        rainObject.transform.SetParent(parent, false);
        rainObject.transform.position = new Vector3(-1f, 9f, -1f);
        var system = rainObject.GetComponent<ParticleSystem>();
        var main = system.main;
        main.loop = true;
        main.playOnAwake = false;
        main.startLifetime = 1.2f;
        main.startSpeed = 12f;
        main.startSize = 0.018f;
        main.startColor = new Color(0.55f, 0.72f, 0.95f, 0.65f);
        main.startRotation3D = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var emission = system.emission;
        emission.rateOverTime = 0f;
        var shape = system.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(24f, 0.1f, 24f);
        var velocity = system.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.Local;
        velocity.y = -12f;
        var renderer = rainObject.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Stretch;
        renderer.lengthScale = 4f;
        renderer.sortingFudge = 1f;
        var weatherObject = GameObject.Find("Weather System");
        var data = new SerializedObject(weatherObject.GetComponent<GreenhouseWeather>());
        data.FindProperty("rain").objectReferenceValue = system;
        data.ApplyModifiedPropertiesWithoutUndo();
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

    private static EventSystem EnsureEventSystem()
    {
        var eventSystem = Object.FindAnyObjectByType<EventSystem>();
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
        return eventSystem;
    }

    private static void BindMouseFallback(GameObject canvas, Camera camera)
    {
        var raycaster = canvas.GetComponent<GraphicRaycaster>();
        var data = new SerializedObject(canvas.GetComponent<EditorWorldMenuMouse>());
        data.FindProperty("viewCamera").objectReferenceValue = camera;
        data.FindProperty("raycaster").objectReferenceValue = raycaster;
        data.FindProperty("canvas").objectReferenceValue = canvas.GetComponent<Canvas>();
        data.ApplyModifiedPropertiesWithoutUndo();
    }
}
