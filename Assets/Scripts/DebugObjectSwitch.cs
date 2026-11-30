using UnityEngine;

public sealed class DebugObjectSwitch : MonoBehaviour
{
    [SerializeField] private GameObject target;
    public GameObject Target => target;
    [SerializeField] private PlantStress[] plants;
    private bool stressMode = true;
    public void Toggle() => SetActive(!target.activeSelf);
    public void SetActive(bool active)
    {
        if (target == null) return;
        target.SetActive(active);
        Debug.Log($"[DebugSettings] {target.name} active={active}.");
    }

    public void ToggleStress()
    {
        stressMode = !stressMode;
        SetStressEnabled(stressMode);
    }

    public void SetStressEnabled(bool enabled)
    {
        stressMode = enabled;
        foreach (var plant in plants)
            if (plant != null) plant.SetStressEnabled(stressMode);
        Debug.Log($"[DebugSettings] Plant stress {(stressMode ? "ON" : "OFF")}.");
    }

    public void SetPlants(PlantStress[] values) => plants = values;
}
