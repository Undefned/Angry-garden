using UnityEditor;
using UnityEditor.XR.Management;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.Management;

/// <summary>
/// Enables the OpenXR loader for Standalone (PC with headset) without rebuilding the XR settings asset.
/// </summary>
public static class EnableOpenXRStandalone
{
    [MenuItem("Angry Garden/Включить OpenXR для PC (Standalone)")]
    public static void Run()
    {
        if (EditorApplication.isPlaying)
            throw new System.Exception("Сначала останови Play Mode.");

        var settings = XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(BuildTargetGroup.Standalone);
        if (settings == null)
            throw new System.Exception("Не найден XR General Settings для Standalone. Проверь Project Settings > XR Plug-in Management.");

        var loaders = settings.Manager.loaders;
        var openXR = AssetDatabase.LoadAssetAtPath<XRLoader>("Assets/XR/Loaders/OpenXRLoader.asset");
        if (openXR == null)
            throw new System.Exception("Не найден Assets/XR/Loaders/OpenXRLoader.asset");

        var changed = false;
        if (!loaders.Contains(openXR))
        {
            loaders.Add(openXR);
            changed = true;
        }

        if (changed)
        {
            settings.Manager.loaders = loaders;
            EditorUtility.SetDirty(settings.Manager);
            EditorUtility.SetDirty(settings);
        }

        AssetDatabase.SaveAssets();
        Debug.Log($"[XR] Standalone loaders: {string.Join(", ", settings.Manager.loaders.ConvertAll(loader => loader != null ? loader.name : "null"))}");
    }

    [MenuItem("Angry Garden/Включить OpenXR для PC (Standalone)", true)]
    public static bool RunValidate() => !EditorApplication.isPlaying;
}
