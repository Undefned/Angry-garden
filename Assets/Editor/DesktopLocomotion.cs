using UnityEditor;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning;

/// <summary>
/// One-off editor step: lets the PC keyboard drive the same locomotion providers the headset uses
/// (WASD = left stick, Q/E = snap turn), so the desktop view matches the Quest view.
/// The XR Device Simulator is only needed for grabbing/testing controllers.
/// </summary>
public static class DesktopLocomotion
{
    private const string RigName = "XR Origin (XR Rig)";
    private const string SimulatorName = "XR Device Simulator";
    public static void Run()
    {
        if (EditorApplication.isPlaying)
            throw new System.Exception("Сначала останови Play Mode.");

        var rig = GameObject.Find(RigName);
        if (rig == null)
            throw new System.Exception($"В main не найден '{RigName}'.");
        var move = rig.GetComponentInChildren<ContinuousMoveProvider>(true);
        var turn = rig.GetComponentInChildren<SnapTurnProvider>(true);
        if (move == null)
            throw new System.Exception("У rig нет ContinuousMoveProvider (Move).");

        var bridge = rig.GetComponent<DesktopLocomotionController>();
        if (bridge == null)
            bridge = rig.AddComponent<DesktopLocomotionController>();
        var serialized = new SerializedObject(bridge);
        serialized.FindProperty("moveProvider").objectReferenceValue = move;
        serialized.FindProperty("snapTurnProvider").objectReferenceValue = turn;
        serialized.FindProperty("moveSpeed").floatValue = move.moveSpeed;
        serialized.ApplyModifiedPropertiesWithoutUndo();

        var simulator = GameObject.Find(SimulatorName);
        if (simulator != null)
            simulator.SetActive(false);

        EditorUtility.SetDirty(rig);
        AssetDatabase.SaveAssets();
        Debug.Log("[Locomotion] ПК: WASD — ходьба как в шлеме. Симулятор выключен — включи его для теста грейба.");
    }
    public static bool RunValidate() => !EditorApplication.isPlaying;
}
