using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// One-off editor step: adds visible Quest controller models to the existing XR rig.
/// Nothing else in the scene is rebuilt. The models only show up while the controller is tracked.
/// </summary>
public static class AddControllerVisuals
{
    private const string ScenePath = "Assets/Scenes/main.unity";
    private const string RigName = "XR Origin (XR Rig)";
    private const string LeftPrefab = "Assets/Samples/XR Interaction Toolkit/3.5.1/Hands Interaction Demo/Prefabs/LeftHandQuestVisual.prefab";
    private const string RightPrefab = "Assets/Samples/XR Interaction Toolkit/3.5.1/Hands Interaction Demo/Prefabs/RightHandQuestVisual.prefab";

    [MenuItem("Angry Garden/Добавить визуальные контроллеры")]
    public static void Run()
    {
        if (EditorApplication.isPlaying)
            throw new System.Exception("Сначала останови Play Mode.");

        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var rig = GameObject.Find(RigName);
        if (rig == null)
            throw new System.Exception($"В main не найден '{RigName}'.");

        var left = Attach(rig, "Left Controller", LeftPrefab);
        var right = Attach(rig, "Right Controller", RightPrefab);
        if (left == null || right == null)
            throw new System.Exception("Не найдены контроллеры или префабы рук.");

        // The sample hand prefabs carry their own hand-tracking interactors; the rig already has
        // real controller interactors, so keep only the meshes here (decoration, no gameplay).
        StripInteraction(left);
        StripInteraction(right);

        var toggle = rig.GetComponent<ControllerVisualToggle>();
        if (toggle == null)
            toggle = Undo.AddComponent<ControllerVisualToggle>(rig);
        var serialized = new SerializedObject(toggle);
        serialized.FindProperty("leftControllerVisual").objectReferenceValue = left;
        serialized.FindProperty("rightControllerVisual").objectReferenceValue = right;
        serialized.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log($"[Hands] Визуальные контроллеры добавлены: {left.name}, {right.name}.");
    }

    private static GameObject Attach(GameObject rig, string controllerName, string prefabPath)
    {
        var controller = FindChild(rig.transform, controllerName);
        if (controller == null)
            return null;

        var existing = controller.Find("Controller Visual");
        if (existing != null)
            return existing.gameObject;

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (prefab == null)
            throw new System.Exception($"Не найден префаб {prefabPath}");

        var visual = (GameObject)PrefabUtility.InstantiatePrefab(prefab, controller);
        Undo.RegisterCreatedObjectUndo(visual, "Add controller visual");
        visual.name = "Controller Visual";
        visual.transform.localPosition = Vector3.zero;
        visual.transform.localRotation = Quaternion.identity;
        visual.transform.localScale = Vector3.one;

        // Visuals must never block the controller's own raycasts or the player's body.
        foreach (var child in visual.GetComponentsInChildren<Transform>(true))
            child.gameObject.layer = LayerMask.NameToLayer("Ignore Raycast");

        return visual;
    }

    private static void StripInteraction(GameObject visual)
    {
        foreach (var child in visual.GetComponentsInChildren<Transform>(true))
        {
            if (child.GetComponent<Collider>() != null)
                Undo.DestroyObjectImmediate(child.GetComponent<Collider>());

            foreach (var behaviour in child.GetComponents<MonoBehaviour>())
            {
                if (behaviour == null || !(behaviour is IInteractor || behaviour is IXRInteractable))
                    continue;
                Undo.DestroyObjectImmediate(behaviour);
            }
        }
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

    [MenuItem("Angry Garden/Добавить визуальные контроллеры", true)]
    public static bool RunValidate() => !EditorApplication.isPlaying;
}
