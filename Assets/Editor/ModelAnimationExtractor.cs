#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// vr.blend contains Flytrap actions (Flytrap_Chew, Flytrap_Sway_Chew). Unity imports them as
/// sub-assets of the model, which a scene-free runtime script cannot reference. This importer
/// copies every animation clip of vr.blend into Assets/Resources/Animations as a legacy .anim
/// asset, so FlytrapAnimator can load and play them at runtime (editor and builds) with no scene
/// wiring. Runs automatically when vr.blend is (re)imported and once on editor load if the copies
/// are missing.
/// </summary>
public sealed class ModelAnimationExtractor : AssetPostprocessor
{
    private const string ModelPath = "Assets/Models/vr.blend";
    private const string ResourcesFolder = "Assets/Resources";
    private const string OutputFolder = "Assets/Resources/Animations";
    private static bool extracting;

    [InitializeOnLoadMethod]
    private static void EnsureOnLoad()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!Directory.Exists(OutputFolder) || Directory.GetFiles(OutputFolder, "*.anim").Length == 0)
                Extract(false);
        };
    }

    private static void OnPostprocessAllAssets(string[] importedAssets, string[] deletedAssets, string[] movedAssets, string[] movedFromAssetPaths)
    {
        if (extracting) return;
        foreach (var path in importedAssets)
        {
            if (string.Equals(path, ModelPath, System.StringComparison.OrdinalIgnoreCase))
            {
                Extract(true);
                return;
            }
        }
    }

    private static void Extract(bool force)
    {
        if (extracting || !File.Exists(ModelPath)) return;
        var assets = AssetDatabase.LoadAllAssetsAtPath(ModelPath);
        if (assets == null || assets.Length == 0) return;

        extracting = true;
        try
        {
            if (!AssetDatabase.IsValidFolder(ResourcesFolder)) AssetDatabase.CreateFolder("Assets", "Resources");
            if (!AssetDatabase.IsValidFolder(OutputFolder)) AssetDatabase.CreateFolder(ResourcesFolder, "Animations");

            var written = 0;
            foreach (var asset in assets)
            {
                if (!(asset is AnimationClip source)) continue;
                if (source.name.StartsWith("__preview__")) continue;
                var safeName = source.name.Replace('|', '_').Replace('/', '_').Replace('\\', '_');
                var outputPath = OutputFolder + "/" + safeName + ".anim";
                if (!force && File.Exists(outputPath)) continue;

                var loop = source.name.IndexOf("sway", System.StringComparison.OrdinalIgnoreCase) >= 0;
                var bindings = AnimationUtility.GetCurveBindings(source);
                var firstPath = bindings.Length > 0 ? bindings[0].path : "-";
                Debug.Log($"[AnimExtractor] Клип '{source.name}': длина={source.length:0.00} с, кривых={bindings.Length}, первый путь='{firstPath}'.");
                var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(outputPath);
                if (existing != null)
                {
                    EditorUtility.CopySerialized(source, existing);
                    existing.legacy = true;
                    existing.wrapMode = loop ? WrapMode.Loop : WrapMode.Once;
                    EditorUtility.SetDirty(existing);
                }
                else
                {
                    var copy = Object.Instantiate(source);
                    copy.name = safeName;
                    copy.legacy = true;
                    copy.wrapMode = loop ? WrapMode.Loop : WrapMode.Once;
                    AssetDatabase.CreateAsset(copy, outputPath);
                }
                written++;
            }

            if (written > 0)
            {
                AssetDatabase.SaveAssets();
                Debug.Log($"[AnimExtractor] Клипов из {ModelPath} выложено в {OutputFolder}: {written}.");
            }
        }
        finally
        {
            extracting = false;
        }
    }
}
#endif
