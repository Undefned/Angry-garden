using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class PrepareGreenhouseForXR
{
    // Deprecated: the menu entry now lives in LegacySetupGuard so this step cannot rebuild the scene by accident.
    public static void Run()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/main.unity");
        var root = GameObject.Find("vr");
        if (root == null)
            throw new System.Exception("В main не найден объект vr");

        var added = 0;
        foreach (var mesh in root.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mesh.sharedMesh == null || mesh.GetComponent<Collider>() != null)
                continue;

            var collider = Undo.AddComponent<MeshCollider>(mesh.gameObject);
            collider.sharedMesh = mesh.sharedMesh;
            added++;
        }

        // The plane beneath the greenhouse is its walkable floor.
        var floor = GameObject.Find("Plane");
        if (floor != null && floor.GetComponent<Collider>() == null)
            Undo.AddComponent<MeshCollider>(floor);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log($"Готово: добавлено MeshCollider: {added}; пол проверен. Проверь WASD у стен ангара в Play.");
    }
}
