using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class SetupVRScene
{
    // Deprecated: the menu entry now lives in LegacySetupGuard so this step cannot rebuild the scene by accident.
    public static void Run()
    {
        const string scenePath = "Assets/Scenes/main.unity";
        var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

        var templateRig = GameObject.Find("Complete XR Origin Set Up Hands Variant");
        var handsRig = GameObject.Find("XR Origin Hands (XR Rig)");
        if (handsRig != null)
            handsRig.SetActive(false);
        if (templateRig != null)
            templateRig.SetActive(false);

        var origin = GameObject.Find("XR Origin (XR Rig)");
        if (origin == null)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Samples/XR Interaction Toolkit/3.5.1/Starter Assets/Prefabs/XR Origin (XR Rig).prefab");
            if (prefab == null) throw new System.Exception("Не найден XR Origin prefab");
            origin = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            origin.name = "XR Origin (XR Rig)";
        }
        origin.SetActive(true);
        // Use the former hands-rig spawn point, which is inside the greenhouse.
        origin.transform.position = new Vector3(-1.105f, 0f, -1.76f);

        var originComponent = origin.GetComponent<Unity.XR.CoreUtils.XROrigin>();
        if (originComponent != null)
        {
            originComponent.CameraYOffset = 1.65f;
            if (originComponent.CameraFloorOffsetObject != null)
                originComponent.CameraFloorOffsetObject.transform.localPosition = Vector3.up * 1.65f;
        }
        var characterController = origin.GetComponent<CharacterController>();
        if (characterController != null)
        {
            characterController.center = new Vector3(0f, 0.9f, 0f);
            characterController.height = 1.8f;
            characterController.radius = 0.25f;
            characterController.stepOffset = 0.25f;
        }
        // Desktop fallback is a locomotion-only extra; XR is driven by XROrigin + locomotion providers.
        var desktopController = origin.GetComponent<EditorVRPlayerController>();
        if (desktopController == null)
            desktopController = Undo.AddComponent<EditorVRPlayerController>(origin);
        var head = origin.GetComponentInChildren<Camera>(true);
        var controllerObject = new SerializedObject(desktopController);
        controllerObject.FindProperty("head").objectReferenceValue = head != null ? head.transform : null;
        controllerObject.ApplyModifiedPropertiesWithoutUndo();

        // The imported scene also contains a separate hands-template rig/camera.
        // Disable it so the XR Origin camera is the only active player view.
        var simulator = GameObject.Find("XR Device Simulator");
        if (simulator == null)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Samples/XR Interaction Toolkit/3.5.1/XR Device Simulator/XR Device Simulator.prefab");
            if (prefab == null) throw new System.Exception("Не найден XR Device Simulator prefab");
            simulator = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            simulator.name = "XR Device Simulator";
        }

        // The authored environment already contains the original camera; keep a single active listener.
        foreach (var listener in Object.FindObjectsByType<AudioListener>())
            if (listener.gameObject != origin.GetComponentInChildren<Camera>(true)?.gameObject)
                listener.enabled = false;

        // Copy sample Input Action assets and rewire simulator references so its input works in the project.
        var simulatorComponent = simulator.GetComponent("XRDeviceSimulator");
        var serializedSimulator = new SerializedObject(simulatorComponent);
        var deviceAsset = AssetDatabase.LoadAssetAtPath<UnityEngine.InputSystem.InputActionAsset>("Assets/Samples/XR Interaction Toolkit/3.5.1/XR Device Simulator/XR Device Simulator Controls.inputactions");
        var controllerAsset = AssetDatabase.LoadAssetAtPath<UnityEngine.InputSystem.InputActionAsset>("Assets/Samples/XR Interaction Toolkit/3.5.1/XR Device Simulator/XR Device Controller Controls.inputactions");
        if (deviceAsset == null || controllerAsset == null)
            throw new System.Exception("Не импортированы Input Actions симулятора. Дождитесь завершения импорта и повторите настройку.");
        serializedSimulator.FindProperty("m_DeviceSimulatorActionAsset").objectReferenceValue = deviceAsset;
        serializedSimulator.FindProperty("m_ControllerActionAsset").objectReferenceValue = controllerAsset;
        serializedSimulator.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        var scenes = new EditorBuildSettingsScene[]
        {
            new EditorBuildSettingsScene(scenePath, true),
            new EditorBuildSettingsScene("Assets/Scenes/SampleScene.unity", true)
        };
        EditorBuildSettings.scenes = scenes;
        AssetDatabase.SaveAssets();
        Debug.Log("VR setup complete: XR Origin + XR Device Simulator added to main.unity");
    }
}
