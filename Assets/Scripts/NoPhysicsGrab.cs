using UnityEngine;

/// <summary>
/// Marker for grabbed objects that must never become dynamic physics bodies (flashlight, hose).
/// They stay kinematic while held and, when released, are simply lowered onto the surface below
/// (no throw impulse, no falling through the floor, no running away).
/// </summary>
public sealed class NoPhysicsGrab : MonoBehaviour
{
}
