using UnityEngine;

public sealed class WaterSpawner : MonoBehaviour
{
    [SerializeField] private bool emitting;
    [SerializeField, Min(0.02f)] private float dropInterval = 0.18f;
    [SerializeField, Min(0.03f)] private float dropWidth = 0.16f;
    [SerializeField, Min(0f)] private float initialDownSpeed = 0.5f;
    [SerializeField] private Color waterColor = new(0.18f, 0.58f, 1f, 0.9f);
    private float nextDrop;
    private Material dropMaterial;

    private void Awake()
    {
        dropMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        dropMaterial.color = waterColor;
    }

    private void Update()
    {
        if (!emitting || Time.time < nextDrop) return;
        nextDrop = Time.time + dropInterval;
        SpawnDrop();
    }

    [ContextMenu("Spawn one water drop")]
    public void SpawnDrop()
    {
        var drop = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        drop.name = "Water Drop";
        drop.transform.position = transform.position;
        var sourceCollider = GetComponent<Collider>();
        var widthFromSource = sourceCollider != null ? sourceCollider.bounds.size.x : dropWidth;
        widthFromSource = Mathf.Max(0.03f, widthFromSource);
        var width = Mathf.Max(dropWidth, widthFromSource);
        drop.transform.localScale = new Vector3(width, width * 1.45f, width);
        drop.GetComponent<Renderer>().sharedMaterial = dropMaterial;
        var body = drop.AddComponent<Rigidbody>();
        body.mass = 0.03f;
        body.linearDamping = 0.05f;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        body.linearVelocity = Vector3.down * initialDownSpeed;
        drop.AddComponent<WaterDrop>();
        Destroy(drop, 8f);
        Debug.Log("[Water] Drop spawned.");
    }

    public void ToggleEmission()
    {
        emitting = !emitting;
        Debug.Log($"[Water] Continuous emission {(emitting ? "ON" : "OFF")}.");
    }
}
