using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Water source of the hose. HoseController places this object at the lance nozzle and aims its
/// forward axis along the nozzle; drops spawn there and fly forward while gravity pulls them down.
/// Water flows constantly while the round is running (the object can still be switched off by the
/// debug console via SetActive). The "ВЫПУСТИТЬ КАПЛЮ" debug button spawns one drop on demand.
/// </summary>
public sealed class WaterSpawner : MonoBehaviour
{
    [SerializeField] private bool emitting = true;
    [SerializeField, Min(0.02f)] private float dropInterval = 0.07f;
    [SerializeField, Min(0.03f)] private float dropWidth = 0.16f;
    [SerializeField, Min(0f)] private float forwardSpeed = 0.8f;
    [SerializeField, Min(0f)] private float initialDownSpeed = 0.2f;
    [SerializeField, Min(0f)] private float spawnOffset = 0.12f;
    [SerializeField] private Color waterColor = new(0.18f, 0.58f, 1f, 0.9f);

    /// <summary>Roots whose colliders newly spawned drops ignore (lance, player rig).</summary>
    public static readonly List<Transform> IgnoredRoots = new();

    private float nextDrop;
    private Material dropMaterial;

    private void Awake()
    {
        dropMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        dropMaterial.color = waterColor;
    }

    private void Start()
    {
        emitting = true; // no tap: water flows all the time during the round
    }

    public float DropInterval => dropInterval;
    public float ForwardSpeed => forwardSpeed;
    public float DownSpeed => initialDownSpeed;
    public float DropWidth => dropWidth;
    public bool Emitting => emitting;

    public void SetFlowSpeed(float speed)
    {
        forwardSpeed = Mathf.Max(0f, speed);
    }

    public void SetInterval(float seconds) => dropInterval = Mathf.Max(0.02f, seconds);
    public void SetDownSpeed(float speed) => initialDownSpeed = Mathf.Max(0f, speed);
    public void SetDropWidth(float width) => dropWidth = Mathf.Max(0.03f, width);
    public void SetEmission(bool value) => emitting = value;

    private void Update()
    {
        if (!emitting || Time.time < nextDrop) return;
        var game = GreenhouseGameManager.Instance;
        if (game != null && !game.IsRunning) return;
        nextDrop = Time.time + dropInterval;
        SpawnDrop();
    }

    [ContextMenu("Spawn one water drop")]
    public void SpawnDrop()
    {
        var direction = transform.forward;
        if (direction.sqrMagnitude < 0.0001f) direction = Vector3.down;
        direction.Normalize();

        var drop = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        drop.name = "Water Drop";
        drop.transform.position = transform.position + direction * spawnOffset;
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
        body.linearVelocity = direction * forwardSpeed + Vector3.down * initialDownSpeed;

        drop.AddComponent<WaterDrop>();

        var dropCollider = drop.GetComponent<Collider>();
        if (dropCollider != null)
        {
            foreach (var root in IgnoredRoots)
            {
                if (root == null) continue;
                foreach (var other in root.GetComponentsInChildren<Collider>(true))
                    if (other != null) Physics.IgnoreCollision(dropCollider, other, true);
            }
        }

        Destroy(drop, 8f);
    }

    public void ToggleEmission()
    {
        emitting = !emitting;
        Debug.Log($"[Water] Continuous emission {(emitting ? "ON" : "OFF")}.");
    }
}
