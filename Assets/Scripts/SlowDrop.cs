using UnityEngine;

/// <summary>
/// Lowers a kinematic object smoothly onto the surface below it (instead of snapping there in one
/// frame): the object starts slowly, accelerates gently like a heavy weight and settles softly.
/// Used for the flashlight and the hose (NoPhysicsGrab), which never become dynamic rigidbodies.
/// </summary>
public sealed class SlowDrop : MonoBehaviour
{
    private Vector3 targetPosition;
    private float maxSpeed = 0.7f;
    private float acceleration = 1.5f;
    private float speed;
    private bool active;

    public bool IsDropping => active;
    public Vector3 TargetPosition => targetPosition;

    /// <summary>Start (or restart) a slow descent to target. Only the vertical axis is animated.</summary>
    public void Begin(Vector3 target, float speedLimit, float accel, float startSpeed)
    {
        targetPosition = target;
        maxSpeed = Mathf.Max(0.05f, speedLimit);
        acceleration = Mathf.Max(0.01f, accel);
        speed = Mathf.Clamp(startSpeed, 0f, maxSpeed);
        active = true;
        enabled = true;
    }

    /// <summary>Stop where the object currently is (e.g. it was grabbed again mid-fall).</summary>
    public void Cancel()
    {
        active = false;
    }

    private void Update()
    {
        if (!active) return;

        var t = transform;
        var current = t.position;
        var remaining = targetPosition.y - current.y;
        var distance = Mathf.Abs(remaining);
        if (distance <= 0.0005f)
        {
            current.y = targetPosition.y;
            t.position = current;
            active = false;
            return;
        }

        speed = Mathf.Min(maxSpeed, speed + acceleration * Time.deltaTime);
        var step = Mathf.Min(speed * Time.deltaTime, distance);
        // The last few centimetres are covered at a decreasing speed so the object settles softly.
        if (distance < 0.08f)
            step = Mathf.Min(step, Mathf.Max(0.002f, distance * 0.35f));
        current.y += Mathf.Sign(remaining) * step;
        t.position = current;

        if (Mathf.Abs(targetPosition.y - current.y) <= 0.0005f)
            active = false;
    }
}
