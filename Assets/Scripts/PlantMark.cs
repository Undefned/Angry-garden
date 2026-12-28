using UnityEngine;

/// <summary>
/// Stress label (Mark_Neon / Mark_Flytrap / Mark_Pitcher): tints every renderer of the mark
/// from the plant's calm color (green) to the stressed color (red) with a MaterialPropertyBlock,
/// so the shared material asset is never modified.
/// </summary>
public sealed class PlantMark : MonoBehaviour
{
    private PlantStress plant;
    private Renderer[] renderers;
    private MaterialPropertyBlock block;
    private float lastStress = -1f;

    public PlantStress Plant => plant;

    public void Bind(PlantStress target)
    {
        plant = target;
        renderers = GetComponentsInChildren<Renderer>(true);
        block ??= new MaterialPropertyBlock();
        lastStress = -1f;
        Apply();
    }

    private void LateUpdate()
    {
        if (plant == null) return;
        if (Mathf.Approximately(lastStress, plant.Stress)) return;
        Apply();
    }

    private void Apply()
    {
        if (plant == null || renderers == null) return;
        lastStress = plant.Stress;
        var color = Color.Lerp(plant.CalmColor, plant.StressedColor, Mathf.Clamp01(plant.Stress / 100f));
        foreach (var renderer in renderers)
        {
            if (renderer == null) continue;
            renderer.GetPropertyBlock(block);
            block.SetColor("_BaseColor", color);
            block.SetColor("_Color", color);
            block.SetColor("_EmissionColor", color * 1.6f);
            renderer.SetPropertyBlock(block);
        }
    }
}
