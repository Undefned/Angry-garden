using UnityEngine;

/// <summary>
/// Placeholder "thermometer" above a plant: a vertical bar that rises from the base toward the
/// top as stress grows and shifts color from green (calm) to red (critical). No 3D model yet —
/// the bar is drawn with simple quads. Works in world space, no canvas needed.
/// </summary>
public sealed class PlantStressBar : MonoBehaviour
{
    [SerializeField] private PlantStress plant;
    [SerializeField] private float width = 0.06f;
    [SerializeField] private float height = 0.42f;
    [SerializeField] private Vector3 worldOffset = new(0f, 0.55f, 0f);
    [SerializeField] private Color calmColor = new(0.15f, 0.9f, 0.3f);
    [SerializeField] private Color hotColor = new(1f, 0.12f, 0.08f);
    [SerializeField] private Material baseMaterial;
    [SerializeField] private Material fillMaterial;

    private Transform root;
    private Transform fill;
    private Material baseMat;
    private Material fillMat;
    private float lastStress = -1f;

    private void Start()
    {
        if (plant == null) plant = GetComponentInParent<PlantStress>();
        if (plant == null) return;

        baseMat = baseMaterial != null ? baseMaterial : MakeMaterial(new Color(0.05f, 0.07f, 0.08f, 0.85f));
        fillMat = fillMaterial != null ? fillMaterial : MakeMaterial(calmColor);

        // The bar lives in world space (not under the plant's scaled parent), so its size and
        // offset in metres are predictable no matter how the imported model is scaled.
        root = new GameObject("Stress Bar").transform;
        root.position = ResolveTargetPosition() + worldOffset;
        root.rotation = Quaternion.identity;

        var back = GameObject.CreatePrimitive(PrimitiveType.Quad);
        back.name = "Back";
        back.transform.SetParent(root, false);
        back.transform.localScale = new Vector3(width, height, 1f);
        back.GetComponent<Renderer>().sharedMaterial = baseMat;
        Destroy(back.GetComponent<Collider>());

        fill = new GameObject("Fill").transform;
        fill.SetParent(root, false);
        fill.localPosition = new Vector3(0f, 0f, 0.002f);
        var fillQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        fillQuad.name = "Fill Quad";
        fillQuad.transform.SetParent(fill, false);
        fillQuad.GetComponent<Renderer>().sharedMaterial = fillMat;
        Destroy(fillQuad.GetComponent<Collider>());
        fillQuad.transform.localPosition = new Vector3(0f, 0.5f, 0f);
        fillQuad.transform.localScale = new Vector3(width, 1f, 1f);

        UpdateFill();
    }

    private Vector3 ResolveTargetPosition()
    {
        // Prefer the plant's own renderers so the bar sits right above the plant geometry.
        var renderers = plant.GetComponentsInChildren<Renderer>(true);
        var hasBounds = false;
        var bounds = new Bounds(plant.transform.position, Vector3.zero);
        foreach (var renderer in renderers)
        {
            if (renderer == null) continue;
            if (!hasBounds) { bounds = renderer.bounds; hasBounds = true; }
            else bounds.Encapsulate(renderer.bounds);
        }

        if (!hasBounds)
            return plant.transform.position;

        return new Vector3(bounds.center.x, bounds.max.y, bounds.center.z);
    }

    private void LateUpdate()
    {
        if (plant == null || root == null) return;
        if (!Mathf.Approximately(plant.Stress, lastStress))
            UpdateFill();

        // Always face the camera around the vertical axis (billboard).
        var camera = Camera.main;
        if (camera != null)
        {
            var forward = camera.transform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude > 0.001f)
                root.rotation = Quaternion.LookRotation(-forward.normalized, Vector3.up);
        }
    }

    private void UpdateFill()
    {
        lastStress = plant.Stress;
        var normalized = Mathf.Clamp01(plant.Stress / 100f);
        // Grow from the bottom up: quad pivot is centered, so shift and scale.
        if (fill != null)
        {
            fill.localPosition = new Vector3(0f, -height * 0.5f + (height * normalized) * 0.5f, 0.002f);
            fill.localScale = new Vector3(1f, Mathf.Max(0.001f, height * normalized), 1f);
        }

        if (fillMat != null)
            fillMat.color = Color.Lerp(calmColor, hotColor, normalized);
    }

    private static Material MakeMaterial(Color color)
    {
        var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
        var material = new Material(shader);
        material.color = color;
        return material;
    }
}
