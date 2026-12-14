using UnityEditor;
using UnityEditor.XR.Management;
using UnityEngine;
using UnityEngine.XR.Management;

/// <summary>
/// Applies the desktop development setup to the project automatically once, after scripts compile.
/// Marker lives in EditorPrefs so it does not touch the project files. No menu items: everything
/// here is automatic and idempotent.
/// </summary>
[InitializeOnLoad]
public static class ProjectAutoSetup
{
    private const string DoneKey = "AngryGarden.AutoSetup.v6";
    private const string RigName = "XR Origin (XR Rig)";
    private const string SimulatorName = "XR Device Simulator";

    static ProjectAutoSetup()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlaying || EditorApplication.isCompiling || EditorApplication.isUpdating)
                return;
            if (EditorPrefs.GetBool(DoneKey, false))
                return;
            if (GameObject.Find(RigName) == null)
                return;
            Run();
        };
    }

    private static void Run()
    {
        // Editor testing must not start OpenXR: otherwise XR reports an active device, the Device
        // Simulator refuses to work and no controllers/UI clicks appear. Player builds keep OpenXR.
        var settings = XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(BuildTargetGroup.Standalone);
        if (settings != null)
        {
            settings.InitManagerOnStart = false;
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
        }

        // Default desktop controls: XR Device Simulator is NOT used in the PC mouse+WASD mode.
        // It stays in the scene, disabled, for the browser "VR-контроллеры" switch.
        var simulator = GameObject.Find(SimulatorName);
        if (simulator != null)
        {
            simulator.SetActive(false);
            EditorUtility.SetDirty(simulator);
        }

        // Hands rig (visible only when the headset reports hand tracking) + localhost console.
        AddHandsRig.Run();
        AddDebugConsole.Run();

        EditorPrefs.SetBool(DoneKey, true);
        Debug.Log("[AutoSetup] Редактор: OpenXR в Play выключен, XR Device Simulator включён, руки и консоль добавлены.");
    }
}
