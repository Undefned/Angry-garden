using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// One-off editor step: adds the hand-tracking rig to the existing player.
/// The hands are visible only while the headset reports hand tracking; controllers stay usable.
/// Nothing else in the scene is rebuilt.
/// </summary>
public static class AddHandsRig
{
    private const string ScenePath = "Assets/Scenes/main.unity";
    private const string RigName = "XR Origin (XR Rig)";
    private const string LeftHandPrefab = "Assets/Samples/XR Interaction Toolkit/3.5.1/Hands Interaction Demo/Prefabs/LeftHandQuestVisual.prefab";
    private const string RightHandPrefab = "Assets/Samples/XR Interaction Toolkit/3.5.1/Hands Interaction Demo/Prefabs/RightHandQuestVisual.prefab";
    public static void Run()
    {
        if (EditorApplication.isPlaying)
            throw new System.Exception("Сначала останови Play Mode.");

        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var rig = GameObject.Find(RigName);
        if (rig == null)
            throw new System.Exception($"В main не найден '{RigName}'.");
        var camera = rig.GetComponentInChildren<Camera>(true);
        if (camera == null)
            throw new System.Exception("У rig нет камеры.");

        // Hands are children of the head, so they follow the tracking space like the sample does.
        var handsRoot = camera.transform.Find("Hands");
        if (handsRoot == null)
        {
            var handsObject = new GameObject("Hands");
            Undo.RegisterCreatedObjectUndo(handsObject, "Add hands");
            handsObject.transform.SetParent(camera.transform, false);
            handsRoot = handsObject.transform;
        }

        var left = EnsureHand(handsRoot, "Left Hand", LeftHandPrefab);
        var right = EnsureHand(handsRoot, "Right Hand", RightHandPrefab);

        var toggle = rig.GetComponent<HandVisualToggle>();
        if (toggle == null)
            toggle = Undo.AddComponent<HandVisualToggle>(rig);
        var serialized = new SerializedObject(toggle);
        serialized.FindProperty("leftHandVisual").objectReferenceValue = left;
        serialized.FindProperty("rightHandVisual").objectReferenceValue = right;
        serialized.FindProperty("leftControllerVisual").objectReferenceValue = FindControllerVisual(rig.transform, "Left Controller");
        serialized.FindProperty("rightControllerVisual").objectReferenceValue = FindControllerVisual(rig.transform, "Right Controller");
        serialized.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("[Hands] Руки добавлены. Они видны, только когда шлем передаёт hand tracking; " +
                  "для этого в OpenXR включён Hand Tracking (Meta Quest Support).");
    }

    private static GameObject EnsureHand(Transform parent, string name, string prefabPath)
    {
        var existing = parent.Find(name);
        if (existing != null)
            return existing.gameObject;

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (prefab == null)
            throw new System.Exception($"Не найден префаб {prefabPath}");

        var hand = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        Undo.RegisterCreatedObjectUndo(hand, "Add hand visual");
        hand.name = name;
        hand.transform.localPosition = Vector3.zero;
        hand.transform.localRotation = Quaternion.identity;
        hand.transform.localScale = Vector3.one;

        // The sample uses the URP hand shader; plain Lit is safer in this project's pipeline.
        var lit = AssetDatabase.LoadAssetAtPath<Material>("Assets/Samples/XR Hands/1.8.1/HandVisualizer/Materials/HandsDefaultMaterial.mat");
        if (lit != null)
            foreach (var renderer in hand.GetComponentsInChildren<Renderer>(true))
                renderer.sharedMaterial = lit;

        return hand;
    }

    private static GameObject FindControllerVisual(Transform rig, string controllerName)
    {
        var controller = FindChild(rig, controllerName);
        return controller != null ? FindChild(controller, "Controller Visual")?.gameObject : null;
    }

    private static Transform FindChild(Transform root, string name)
    {
        if (root.name == name)
            return root;
        foreach (Transform child in root)
        {
            var found = FindChild(child, name);
            if (found != null)
                return found;
        }

        return null;
    }
    public static bool RunValidate() => !EditorApplication.isPlaying;
}
