using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// One-off editor step: adds the localhost debug console to the scene.
/// It listens on http://localhost:8787/ while the game runs (Editor or headset build).
/// </summary>
public static class AddDebugConsole
{
    private const string ScenePath = "Assets/Scenes/main.unity";
    private const string RootName = "Debug Console";
    public static void Run()
    {
        if (EditorApplication.isPlaying)
            throw new System.Exception("Сначала останови Play Mode.");

        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var root = GameObject.Find(RootName);
        if (root == null)
        {
            root = new GameObject(RootName);
            Undo.RegisterCreatedObjectUndo(root, "Add debug console");
        }

        var server = root.GetComponent<DebugConsoleServer>();
        if (server == null)
            server = Undo.AddComponent<DebugConsoleServer>(root);

        var serialized = new SerializedObject(server);
        serialized.FindProperty("waterSpawner").objectReferenceValue = GameObject.Find("Water_Spawner");
        var weather = GameObject.Find("Weather System");
        serialized.FindProperty("rainParticles").objectReferenceValue =
            weather != null ? weather.transform.Find("Rain Particle System")?.gameObject : null;
        serialized.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("[DebugConsole] Добавлен. В Play Mode открой http://localhost:8787/");
    }
    public static bool RunValidate() => !EditorApplication.isPlaying;
}
