using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class SetupPlantFeeding
{
    // Deprecated: the menu entry now lives in LegacySetupGuard so this step cannot rebuild the scene by accident.
    public static void Run()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/main.unity");
        var model = GameObject.Find("vr");
        if (model == null) throw new System.Exception("Could not find scene object 'vr'.");

        var flytrapNames = new[] { "верхняя челюсть", "нижняя челюсть", "горшок1", "стебель", "листья вверх" };
        var flytrap = GetOrCreateGroup(model.transform, "Растение — Мухоловка");
        PositionGroupFromMeshes(model.transform, flytrap, flytrapNames);
        var flytrapStress = ConfigurePlant(flytrap.gameObject, PlantCareType.Feed, FindRenderers(model.transform, flytrapNames));
        AddMouthZone(model.transform, flytrap.transform, flytrapStress);

        var pitcherNames = Join(new[] { "горшок1.001", "лепестки" }, CubeNames(4, 21));
        var pitcher = GetOrCreateGroup(model.transform, "Растение — Кувшиночник");
        PositionGroupFromMeshes(model.transform, pitcher, pitcherNames);
        ConfigurePlant(pitcher.gameObject, PlantCareType.Water, FindRenderers(model.transform, pitcherNames));

        var neonNames = Join(new[] { "горшок3" }, CubeNames(22, 38));
        var neon = GetOrCreateGroup(model.transform, "Растение — Неоновый цветок");
        PositionGroupFromMeshes(model.transform, neon, neonNames);
        ConfigurePlant(neon.gameObject, PlantCareType.Console, FindRenderers(model.transform, neonNames));

        var food = GameObject.Find("Grab Test Cube");
        if (food != null && food.GetComponent<FeedableFood>() == null)
            Undo.AddComponent<FeedableFood>(food);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("Plants configured. A thrown FeedableFood reduces flytrap stress when it reaches the mouth trigger.");
    }

    private static string[] CubeNames(int first, int last)
    {
        var names = new string[last - first + 1];
        for (var i = first; i <= last; i++) names[i - first] = $"Cube.{i:000}";
        return names;
    }

    private static string[] Join(string[] first, string[] second)
    {
        var names = new string[first.Length + second.Length];
        first.CopyTo(names, 0);
        second.CopyTo(names, first.Length);
        return names;
    }

    private static Transform GetOrCreateGroup(Transform parent, string name)
    {
        var existing = parent.Find(name);
        if (existing != null) return existing;
        var group = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(group, "Create plant group");
        group.transform.SetParent(parent, false);
        return group.transform;
    }

    private static void PositionGroupFromMeshes(Transform root, Transform group, string[] names)
    {
        var renderers = FindRenderers(root, names);
        if (renderers.Length == 0) return;
        var bounds = renderers[0].bounds;
        foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
        group.position = bounds.center;
    }

    private static Renderer[] FindRenderers(Transform root, string[] names)
    {
        var results = new List<Renderer>();
        foreach (var name in names)
        {
            var item = FindDescendant(root, name);
            if (item == null) continue;
            foreach (var renderer in item.GetComponentsInChildren<Renderer>(true))
                if (!results.Contains(renderer)) results.Add(renderer);
        }
        return results.ToArray();
    }

    private static Transform FindDescendant(Transform root, string name)
    {
        foreach (Transform child in root)
        {
            if (child.name == name) return child;
            var nested = FindDescendant(child, name);
            if (nested != null) return nested;
        }
        return null;
    }

    private static PlantStress ConfigurePlant(GameObject target, PlantCareType type, Renderer[] renderers)
    {
        var stress = target.GetComponent<PlantStress>();
        if (stress == null) stress = Undo.AddComponent<PlantStress>(target);
        var serialized = new SerializedObject(stress);
        serialized.FindProperty("careType").enumValueIndex = (int)type;
        serialized.FindProperty("stress").floatValue = 50f;
        serialized.FindProperty("increasePerSecond").floatValue = 0.9f;
        serialized.FindProperty("careReductionPerSecond").floatValue = 30f;
        var indicators = serialized.FindProperty("indicators");
        indicators.arraySize = renderers.Length;
        for (var i = 0; i < renderers.Length; i++)
            indicators.GetArrayElementAtIndex(i).objectReferenceValue = renderers[i];
        serialized.ApplyModifiedPropertiesWithoutUndo();
        return stress;
    }

    private static void AddMouthZone(Transform source, Transform plant, PlantStress stress)
    {
        var bounds = new Bounds(plant.position + Vector3.up * 1.25f, Vector3.one * 0.45f);
        var hasBounds = false;
        foreach (var name in new[] { "верхняя челюсть", "нижняя челюсть" })
        {
            var jaw = FindDescendant(source, name);
            if (jaw == null) continue;
            foreach (var renderer in jaw.GetComponentsInChildren<Renderer>(true))
            {
                if (!hasBounds) { bounds = renderer.bounds; hasBounds = true; }
                else bounds.Encapsulate(renderer.bounds);
            }
        }

        var mouth = plant.Find("Зона кормления");
        if (mouth == null)
        {
            mouth = new GameObject("Зона кормления").transform;
            Undo.RegisterCreatedObjectUndo(mouth.gameObject, "Create flytrap mouth trigger");
            mouth.SetParent(plant, true);
        }
        mouth.position = bounds.center;
        var box = mouth.GetComponent<BoxCollider>();
        if (box == null) box = Undo.AddComponent<BoxCollider>(mouth.gameObject);
        box.isTrigger = true;
        box.size = new Vector3(Mathf.Max(bounds.size.x + 0.25f, 0.5f), Mathf.Max(bounds.size.y + 0.3f, 0.45f), Mathf.Max(bounds.size.z + 0.25f, 0.5f));
        var zone = mouth.GetComponent<PlantCareZone>();
        if (zone == null) zone = Undo.AddComponent<PlantCareZone>(mouth.gameObject);
        var zoneData = new SerializedObject(zone);
        zoneData.FindProperty("plant").objectReferenceValue = stress;
        zoneData.FindProperty("careType").enumValueIndex = (int)PlantCareType.Feed;
        zoneData.FindProperty("stressReduction").floatValue = 30f;
        zoneData.ApplyModifiedPropertiesWithoutUndo();
    }
}
