using UnityEngine;

public enum PlantCareType
{
    Feed,
    Water,
    Console
}

/// <summary>Small, testable stress model for one plant. Care reduces stress; neglect increases it.</summary>
public sealed class PlantStress : MonoBehaviour
{
    [SerializeField] private PlantCareType careType;
    [SerializeField, Range(0f, 100f)] private float stress = 50f;
    [SerializeField, Min(0f)] private float increasePerSecond = 1f;
    [SerializeField, Min(0f)] private float careReductionPerSecond = 18f;
    [SerializeField] private Renderer[] indicators;
    [SerializeField] private Color calmColor = new(0.1f, 0.9f, 0.25f);
    [SerializeField] private Color stressedColor = new(1f, 0.1f, 0.05f);
    private MaterialPropertyBlock propertyBlock;

    public float Stress => stress;
    public PlantCareType CareType => careType;
    public Color CalmColor => calmColor;
    public Color StressedColor => stressedColor;
    public bool IsGameRunning { get; set; }
    public bool StressEnabled { get; private set; } = true;
    public System.Action<PlantStress> ReachedCriticalStress;

    private void Awake()
    {
        propertyBlock = new MaterialPropertyBlock();
    }

    private void Update()
    {
        if (!IsGameRunning || !StressEnabled) return;
        stress = Mathf.Clamp(stress + increasePerSecond * Time.deltaTime, 0f, 100f);
        UpdateIndicator();
        if (stress >= 100f) ReachedCriticalStress?.Invoke(this);
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (careType != PlantCareType.Feed || collision.collider.GetComponent<FeedableFood>() == null)
            return;

        ApplyCare(PlantCareType.Feed, 30f / careReductionPerSecond);
        Destroy(collision.collider.attachedRigidbody != null
            ? collision.collider.attachedRigidbody.gameObject
            : collision.collider.gameObject);
    }

    public void ApplyCare(PlantCareType type, float seconds = 1f)
    {
        if (type != careType)
            return;

        stress = Mathf.Clamp(stress - careReductionPerSecond * seconds, 0f, 100f);
        UpdateIndicator();
    }

    /// <summary>Lowers stress by a fixed number of percent points (care zones, flashlight, lamp).</summary>
    public void ReduceStress(float amount)
    {
        if (amount <= 0f) return;
        stress = Mathf.Clamp(stress - amount, 0f, 100f);
        UpdateIndicator();
    }

    /// <summary>World bounds of the plant's visual parts (its indicator renderers, or its children).</summary>
    public bool TryGetVisualBounds(out Bounds bounds)
    {
        bounds = default;
        var has = false;
        if (indicators != null)
        {
            foreach (var renderer in indicators)
            {
                if (renderer == null) continue;
                if (!has) { bounds = renderer.bounds; has = true; }
                else bounds.Encapsulate(renderer.bounds);
            }
        }
        if (has) return true;

        foreach (var renderer in GetComponentsInChildren<Renderer>(true))
        {
            if (renderer == null || !renderer.enabled) continue;
            if (!has) { bounds = renderer.bounds; has = true; }
            else bounds.Encapsulate(renderer.bounds);
        }
        return has;
    }

    public void ResetStress(float value) { stress = Mathf.Clamp(value, 0f, 100f); UpdateIndicator(); }
    public void SetStressRate(float value) { increasePerSecond = value; }
    public void SetStressEnabled(bool enabled)
    {
        StressEnabled = enabled;
        if (enabled && stress >= 100f) stress = 95f;
        Debug.Log($"[PlantStress] Stress {(enabled ? "enabled" : "disabled")} for {name}.");
    }

    private void UpdateIndicator()
    {
        var color = Color.Lerp(calmColor, stressedColor, stress / 100f);
        foreach (var renderer in indicators)
        {
            if (renderer == null) continue;
            renderer.GetPropertyBlock(propertyBlock);
            propertyBlock.SetColor("_BaseColor", color);
            propertyBlock.SetColor("_Color", color);
            renderer.SetPropertyBlock(propertyBlock);
        }
    }
}
