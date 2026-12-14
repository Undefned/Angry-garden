using UnityEngine;

/// <summary>
/// Placeholder "thermometer" for a plant: a vertical bar that rises from the base toward the
/// top as stress grows and shifts color from green (calm) to red (critical). No 3D model yet —
/// the bar is drawn with simple world-space quads and per-renderer property blocks (no material
/// instances). Can be attached to any object later; until then it binds to the nearest PlantStress.
/// </summary>
public sealed class PlantStressBar : MonoBehaviour
{
    [SerializeField] private PlantStress plant;
    [SerializeField] private float width = 0.06f;
    [SerializeField] private float height = 0.42f;
    [SerializeField] private Vector3 worldOffset = new(0f, 0.55f, 0f);
    [SerializeField] private bool faceCamera = true;
    [SerializeField] private Color calmColor = new(0.15f, 0.9f, 0.3f);
    [SerializeField] private Color hotColor = new(1f, 0.12f, 0.08f);

    private Transform root;
    private Transform fill;
    private Renderer backRenderer;
    private Renderer fillRenderer;
    private MaterialPropertyBlock block;
    private static Material sharedUnlit;
    private float lastStress = -1f;
    private bool built;

    private void Awake()
    {
        TryBindPlant();
    }

    private void Start()
    {
        TryBindPlant();
        Build();
    }

    private void TryBindPlant()
    {
        if (plant != null) return;
        plant = GetComponentInParent<PlantStress>();
        if (plant != null) return;
        if (!Application.isPlaying) return;
        // Placeholder: attach to the nearest plant when no plant is assigned yet.
        var best = (PlantStress)null;
        var bestDistance = float.MaxValue;
        foreach (var candidate in FindObjectsByType<PlantStress>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var distance = (candidate.transform.position - transform.position).sqrMagnitude;
            if (distance < bestDistance) { bestDistance = distance; best = candidate; }
        }
        plant = best;
    }

    private void Build()
    {
        if (built) return;
        built = true;
        if (plant == null)
        {
            Debug.LogWarning($"[StressBar] '{name}': не найден PlantStress — шкала не создана.");
            return;
        }

        block = new MaterialPropertyBlock();
        root = new GameObject("Stress Bar").transform;
        var basePosition = ResolveBoundsTop() + worldOffset;
        root.position = basePosition;
        root.rotation = Quaternion.identity;

        backRenderer = CreateQuad(root, "Back", new Vector3(width, height, 1f), new Vector3(0f, 0f, 0f));
        fill = new GameObject("Fill").transform;
        fill.SetParent(root, false);
        fill.localPosition = new Vector3(0f, 0f, 0.002f);
        fillRenderer = CreateQuad(fill, "Fill Quad", new Vector3(width, height, 1f), Vector3.zero);

        UpdateFill();
        Debug.Log($"[StressBar] Шкала '{plant.name}': pos={root.position.ToString("F2")} size={width:0.00}x{height:0.00} shader={(backRenderer.sharedMaterial != null ? backRenderer.sharedMaterial.shader.name : "NULL")} boundsTop={ResolveBoundsTop().ToString("F2")}");
    }

    private static Renderer CreateQuad(Transform parent, string quadName, Vector3 localScale, Vector3 localPosition)
    {
        var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = quadName;
        quad.transform.SetParent(parent, false);
        quad.transform.localPosition = localPosition;
        quad.transform.localScale = localScale;
        var collider = quad.GetComponent<Collider>();
        if (collider != null) Destroy(collider);
        var renderer = quad.GetComponent<Renderer>();
        renderer.sharedMaterial = SharedUnlit;
        return renderer;
    }

    private static Material SharedUnlit
    {
        get
        {
            if (sharedUnlit != null) return sharedUnlit;
            var shader = Shader.Find("Universal Render Pipeline/Unlit")
                         ?? Shader.Find("Universal Render Pipeline/Lit")
                         ?? Shader.Find("Sprites/Default")
                         ?? Shader.Find("Unlit/Color");
            sharedUnlit = shader != null ? new Material(shader) : null;
            return sharedUnlit;
        }
    }

    private Vector3 ResolveBoundsTop()
    {
        if (plant == null) return transform.position;
        var renderers = plant.GetComponentsInChildren<Renderer>(true);
        var hasBounds = false;
        var bounds = new Bounds(plant.transform.position, Vector3.zero);
        foreach (var renderer in renderers)
        {
            if (renderer == null) continue;
            // Skip our own quads and other stress bars.
            if (renderer.GetComponentInParent<PlantStressBar>() != null) continue;
            if (!hasBounds) { bounds = renderer.bounds; hasBounds = true; }
            else bounds.Encapsulate(renderer.bounds);
        }
        if (!hasBounds)
        {
            // No geometry: use the plant's own position as the base.
            return plant.transform.position;
        }
        return new Vector3(bounds.center.x, bounds.max.y, bounds.center.z);
    }

    private void LateUpdate()
    {
        if (!built || plant == null || root == null) return;
        if (!Mathf.Approximately(plant.Stress, lastStress))
            UpdateFill();

        if (faceCamera)
        {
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
    }

    private void UpdateFill()
    {
        if (plant == null || fill == null) return;
        lastStress = plant.Stress;
        var normalized = Mathf.Clamp01(plant.Stress / 100f);
        // Grow from the bottom up: the quad pivot is centered, so shift the quad and scale it.
        fill.localPosition = new Vector3(0f, -height * 0.5f + (height * normalized) * 0.5f, 0.002f);
        fill.localScale = new Vector3(1f, Mathf.Max(0.001f, height * normalized), 1f);
    }

    private void OnValidate()
    {
        width = Mathf.Max(0.005f, width);
        height = Mathf.Max(0.05f, height);
    }

    private void OnDestroy()
    {
        // root/fill are runtime children of this object; Unity destroys them together with it.
        built = false;
    }
}
