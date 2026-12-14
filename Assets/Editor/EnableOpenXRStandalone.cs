using UnityEditor;
using UnityEditor.XR.Management;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.Management;

/// <summary>
/// Editor-only working mode: PC has no headset, so OpenXR must not start while testing in the Editor.
/// Otherwise XR reports an active device, the XR Device Simulator refuses to work and no controllers appear.
/// The Standalone player build keeps OpenXR enabled, so a built game with a headset works as before.
/// </summary>
public static class EnableOpenXRStandalone
{
    public static void Run()
    {
        if (EditorApplication.isPlaying)
            throw new System.Exception("Сначала останови Play Mode.");

        var settings = XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(BuildTargetGroup.Standalone);
        if (settings == null)
            throw new System.Exception("Не найден XR General Settings для Standalone.");

        settings.InitManagerOnStart = false;
        EditorUtility.SetDirty(settings);
        AssetDatabase.SaveAssets();
        Debug.Log("[XR] OpenXR выключен только в редакторе (Standalone). В сборке остаётся включённым.");
    }
}
