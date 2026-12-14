using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Hides extra locomotion the greenhouse does not need: teleport, climb, grab-move and jump.
/// Keeps Turn (snap turn) and Move (left stick) — the LyokhaVR-style controller setup.
/// Only toggles child objects of the existing player rig; nothing is created or rebuilt.
/// </summary>
public static class TrimPlayerLocomotion
{
    private static readonly string[] ExtraLocomotion = { "Teleportation", "Climb", "Grab Move", "Jump" };

    [MenuItem("Angry Garden/Оставить только ходьбу и поворот (убрать телепорт/прыжок/подъём)")]
    public static void Run()
    {
        if (EditorApplication.isPlaying)
            throw new System.Exception("Сначала останови Play Mode.");

        const string scenePath = "Assets/Scenes/main.unity";
        var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        var changed = 0;
        foreach (var rig in new[] { "XR Origin (XR Rig)", "XR Origin Hands (XR Rig)" })
        {
            var root = GameObject.Find(rig);
            if (root == null) continue;
            var locomotion = root.transform.Find("Locomotion");
            if (locomotion == null) continue;
            foreach (var name in ExtraLocomotion)
            {
                var child = locomotion.Find(name);
                if (child == null || !child.gameObject.activeSelf) continue;
                Undo.RecordObject(child.gameObject, "Disable extra locomotion");
                child.gameObject.SetActive(false);
                changed++;
            }
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log($"[PlayerRig] Отключено лишней локомоции: {changed}. Остались Turn и Move.");
    }

    [MenuItem("Angry Garden/Оставить только ходьбу и поворот (убрать телепорт/прыжок/подъём)", true)]
    public static bool RunValidate() => !EditorApplication.isPlaying;
}
