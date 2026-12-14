using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

public static class CreateGrabTest
{
    // Deprecated: the menu entry now lives in LegacySetupGuard so this step cannot rebuild the scene by accident.
    public static void Run()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/main.unity");
        var root = GameObject.Find("XR Origin Hands (XR Rig)");
        if (root == null)
            throw new System.Exception("Не найден XR Origin Hands (XR Rig)");

        var camera = root.GetComponentInChildren<Camera>();
        if (camera == null)
            throw new System.Exception("В XR Origin не найдена Main Camera");

        var manager = Object.FindAnyObjectByType<XRInteractionManager>();
        if (manager == null)
        {
            var managerObject = new GameObject("XR Interaction Manager");
            Undo.RegisterCreatedObjectUndo(managerObject, "Create XR Interaction Manager");
            manager = Undo.AddComponent<XRInteractionManager>(managerObject);
        }

        var item = GameObject.Find("Grab Test Cube");
        if (item == null)
        {
            item = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Undo.RegisterCreatedObjectUndo(item, "Create Grab Test Cube");
            item.name = "Grab Test Cube";
            item.transform.position = camera.transform.position + camera.transform.forward * 0.8f - Vector3.up * 0.15f;
            item.transform.localScale = Vector3.one * 0.12f;
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.color = new Color(0.15f, 0.85f, 0.9f);
            item.GetComponent<Renderer>().sharedMaterial = material;
            var body = Undo.AddComponent<Rigidbody>(item);
            body.mass = 0.25f;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.Continuous;
            var grab = Undo.AddComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>(item);
            grab.interactionManager = manager;
            grab.throwOnDetach = true;
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Selection.activeGameObject = item;
        Debug.Log("Тестовый XRGrabInteractable создан. Play: Simulator -> Controller (E), прицел на куб, удерживать левую кнопку мыши для хвата.");
    }
}
