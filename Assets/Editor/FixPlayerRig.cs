using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Minimal, non-destructive fix for the player rig in main.unity:
/// activates the camera+locomotion XR Origin instead of the camera-less hands rig,
/// re-points/removes the stale desktop controller, and keeps a single player view.
/// Does not create or rebuild UI, plants, weather or the game loop.
/// </summary>
public static class FixPlayerRig
{
    [MenuItem("Angry Garden/Починить игрока (XR Origin + локомоция)")]
    public static void Run()
    {
        const string scenePath = "Assets/Scenes/main.unity";
        var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

        var origin = GameObject.Find("XR Origin (XR Rig)");
        if (origin == null)
            throw new System.Exception("В main не найден 'XR Origin (XR Rig)'. Запусти сначала 'Настроить VR-сцену (main)'.");

        // If 'Настроить VR-сцену' turned the hands rig back on, the scene now has two live XR rigs.
        // Reuse the hands rig's camera as the player view instead of instantiating anything.
        var handsRig = GameObject.Find("XR Origin Hands (XR Rig)");
        if (handsRig != null && handsRig.activeSelf && handsRig.transform.Find("Camera Offset") != null)
            origin = handsRig;

        origin.SetActive(true);

        var templateRig = GameObject.Find("Complete XR Origin Set Up Hands Variant");
        if (templateRig != null)
            templateRig.SetActive(false);

        // The stale controller lives on a disabled rig; one active controller is enough.
        if (handsRig != null && handsRig != origin)
        {
            var stale = handsRig.GetComponent<EditorVRPlayerController>();
            if (stale != null)
                Undo.DestroyObjectImmediate(stale);
        }

        var desktopController = origin.GetComponent<EditorVRPlayerController>();
        if (desktopController == null)
            desktopController = Undo.AddComponent<EditorVRPlayerController>(origin);
        var camera = origin.GetComponentInChildren<Camera>(true);
        var controllerObject = new SerializedObject(desktopController);
        controllerObject.FindProperty("head").objectReferenceValue = camera != null ? camera.transform : null;
        controllerObject.ApplyModifiedPropertiesWithoutUndo();

        var originComponent = origin.GetComponent<Unity.XR.CoreUtils.XROrigin>();
        if (originComponent != null)
        {
            originComponent.CameraYOffset = 1.65f;
            if (originComponent.CameraFloorOffsetObject != null)
                originComponent.CameraFloorOffsetObject.transform.localPosition = Vector3.up * 1.65f;
        }

        // One active AudioListener: the camera that is now rendering.
        foreach (var listener in Object.FindObjectsByType<AudioListener>(FindObjectsInactive.Include))
            listener.enabled = camera != null && listener.gameObject == camera.gameObject;

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log($"[PlayerRig] Active rig: {origin.name}, camera: {(camera != null ? camera.name : "none")}, rig active: {origin.activeInHierarchy}");
    }

    [MenuItem("Angry Garden/Починить игрока (XR Origin + локомоция)", true)]
    public static bool RunValidate() => !EditorApplication.isPlaying;
}
