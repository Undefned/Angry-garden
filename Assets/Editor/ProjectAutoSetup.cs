using UnityEditor;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning;

/// <summary>
/// Applies the desktop/hand-tracking setup to the open scene automatically once, after scripts compile.
/// Marker lives in EditorPrefs so it does not touch the project files. Menu entry re-runs it on demand.
/// </summary>
[InitializeOnLoad]
public static class ProjectAutoSetup
{
    private const string DoneKey = "AngryGarden.AutoSetup.v3";
    private const string RigName = "XR Origin (XR Rig)";
    private const string SceneName = "main";

    static ProjectAutoSetup()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlaying || EditorApplication.isCompiling || EditorApplication.isUpdating)
                return;
            if (EditorPrefs.GetBool(DoneKey, false))
                return;
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != SceneName)
                return;
            Apply();
        };
    }

    [MenuItem("Tools/Angry Garden/Применить авто-настройку к сцене", priority = 30)]
    public static void Apply()
    {
        var rig = GameObject.Find(RigName);
        if (rig == null)
        {
            Debug.LogWarning($"[AutoSetup] В открытой сцене нет '{RigName}' — пропущено.");
            return;
        }

        // 1. Hands rig + toggle (visible only when the headset reports hand tracking).
        AddHandsRig.Run();

        // 2. Localhost debug console.
        AddDebugConsole.Run();

        // 3. Desktop keyboard bridge for the same locomotion providers.
        var move = rig.GetComponentInChildren<ContinuousMoveProvider>(true);
        var turn = rig.GetComponentInChildren<SnapTurnProvider>(true);
        if (move != null)
        {
            var bridge = rig.GetComponent<DesktopLocomotionController>();
            if (bridge == null)
                bridge = rig.AddComponent<DesktopLocomotionController>();
            var serialized = new SerializedObject(bridge);
            serialized.FindProperty("moveProvider").objectReferenceValue = move;
            serialized.FindProperty("snapTurnProvider").objectReferenceValue = turn;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        // 4. OpenXR loader for Standalone (PC with headset).
        EnableOpenXRStandalone.Run();

        EditorPrefs.SetBool(DoneKey, true);
        Debug.Log("[AutoSetup] Готово: руки, локальная консоль, ходьба на клавиатуре, OpenXR для ПК.");
    }
}
