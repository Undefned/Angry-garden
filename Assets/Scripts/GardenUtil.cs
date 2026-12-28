using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Small runtime helpers for the new vr.blend content: objects are found by their inspector names
/// (the models live inside the imported "vr" prefab, so nothing is wired in the scene file).
/// </summary>
public static class GardenUtil
{
    /// <summary>Exact name first, then Unity's duplicate suffix ("Name (1)").</summary>
    public static Transform Find(string name)
    {
        if (string.IsNullOrEmpty(name)) return null;
        var all = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        Transform prefixed = null;
        foreach (var t in all)
        {
            if (t == null) continue;
            if (t.name == name) return t;
            if (prefixed == null && t.name.StartsWith(name + " (") && t.name.EndsWith(")")) prefixed = t;
        }
        return prefixed;
    }

    public static List<Transform> FindAll(string name)
    {
        var result = new List<Transform>();
        if (string.IsNullOrEmpty(name)) return result;
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (t == null) continue;
            if (t.name == name || (t.name.StartsWith(name + " (") && t.name.EndsWith(")")))
                result.Add(t);
        }
        return result;
    }

    /// <summary>World-space bounds of every enabled Renderer under the root (including inactive children).</summary>
    public static bool TryGetBounds(Transform root, out Bounds bounds)
    {
        bounds = default;
        if (root == null) return false;
        var renderers = root.GetComponentsInChildren<Renderer>(true);
        var has = false;
        foreach (var renderer in renderers)
        {
            if (renderer == null || !renderer.enabled) continue;
            if (!has) { bounds = renderer.bounds; has = true; }
            else bounds.Encapsulate(renderer.bounds);
        }
        return has;
    }

    /// <summary>
    /// Adds a tight BoxCollider on every mesh renderer under the object (unless it already has
    /// colliders). Tight per-renderer boxes do not stick out of the model, so physics does not
    /// push a grabbed object out of the table it rests on.
    /// </summary>
    public static bool AddBoxColliderFromRenderers(GameObject go)
    {
        if (go == null) return false;
        var added = false;
        var hasCollider = false;
        foreach (var renderer in go.GetComponentsInChildren<Renderer>(true))
        {
            if (renderer == null) continue;
            // Skinned meshes (flexible hose) are animated and would give a huge, wrong box collider.
            if (!(renderer is MeshRenderer)) continue;
            // A collider that already sits on this renderer (e.g. a scene-authored one) is kept as is.
            if (renderer.GetComponent<Collider>() != null) { hasCollider = true; continue; }
            var box = renderer.gameObject.AddComponent<BoxCollider>();
            var filter = renderer.GetComponent<MeshFilter>();
            if (filter != null && filter.sharedMesh != null)
            {
                box.center = filter.sharedMesh.bounds.center;
                box.size = filter.sharedMesh.bounds.size;
            }
            else
            {
                var b = renderer.bounds;
                box.center = renderer.transform.InverseTransformPoint(b.center);
                var s = renderer.transform.InverseTransformVector(b.size);
                box.size = new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z));
            }
            added = true;
            hasCollider = true;
        }
        if (!hasCollider) Debug.LogWarning($"[Garden] '{GardenUtil.PathOf(go.transform)}': нет меш-рендереров — коллайдер не добавлен.");
        return added;
    }

    /// <summary>Скорость плавного опускания предметов на поверхность, м/с (настраивается из консоли).</summary>
    public static float DropSpeed { get; set; } = 1.05f;

    /// <summary>Ускорение при опускании, м/с² (объект начинает медленно и плавно разгоняется).</summary>
    public static float DropAcceleration { get; set; } = 2.25f;

    /// <summary>Начальная скорость в момент отпускания, м/с.</summary>
    public static float DropStartSpeed { get; set; } = 0.12f;

    /// <summary>
    /// Starts lowering a kinematic object straight down onto the first non-player collider below it
    /// (slowly, over time — see SlowDrop). Does nothing when there is no surface under the object.
    /// </summary>
    public static bool DropToGround(Transform target, float maxDistance = 15f, float gap = 0.01f)
    {
        if (target == null) return false;
        if (!TryGetBounds(target, out var bounds)) return false;

        var origin = new Vector3(bounds.center.x, bounds.min.y + 0.05f, bounds.center.z);
        var hits = Physics.RaycastAll(origin, Vector3.down, maxDistance, ~0, QueryTriggerInteraction.Ignore);
        var best = float.MaxValue;
        foreach (var hit in hits)
        {
            if (hit.collider == null) continue;
            if (hit.collider.transform.IsChildOf(target)) continue;
            if (hit.collider.GetComponentInParent<CharacterController>() != null) continue;
            if (hit.collider.GetComponentInParent<Camera>() != null) continue;
            if (hit.distance < best) best = hit.distance;
        }
        if (best == float.MaxValue)
        {
            Debug.LogWarning($"[Garden] Под '{target.name}' не найдена поверхность — объект остался на месте.");
            return false;
        }

        var surfaceY = origin.y - best;
        var delta = surfaceY + gap - bounds.min.y; // negative = must move down
        if (Mathf.Abs(delta) <= 0.0005f)
        {
            Debug.Log($"[Garden] '{target.name}' уже на поверхности y={surfaceY:F2}.");
            return true;
        }

        var dropTarget = target.position + Vector3.up * delta;
        var slow = target.GetComponent<SlowDrop>();
        if (slow == null) slow = target.gameObject.AddComponent<SlowDrop>();
        slow.Begin(dropTarget, DropSpeed, DropAcceleration, DropStartSpeed);
        Debug.Log($"[Garden] '{target.name}' плавно опускается на поверхность y={surfaceY:F2} (сейчас низ {bounds.min.y:F2}, скорость {DropSpeed:0.00} м/с, ускорение {DropAcceleration:0.00} м/с²).");
        return true;
    }

    /// <summary>Stops a SlowDrop that is still in progress (the object was grabbed again).</summary>
    public static void StopDrop(GameObject go)
    {
        if (go == null) return;
        var slow = go.GetComponent<SlowDrop>();
        if (slow != null) slow.Cancel();
    }

    public static Rigidbody EnsureRigidbody(GameObject go, bool kinematic, float mass)
    {
        var body = go.GetComponent<Rigidbody>();
        if (body == null) body = go.AddComponent<Rigidbody>();
        body.mass = mass;
        body.isKinematic = kinematic;
        body.useGravity = !kinematic;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.collisionDetectionMode = kinematic ? CollisionDetectionMode.Discrete : CollisionDetectionMode.ContinuousDynamic;
        return body;
    }

    public static XRGrabInteractable EnsureGrab(GameObject go)
    {
        var grab = go.GetComponent<XRGrabInteractable>();
        if (grab == null) grab = go.AddComponent<XRGrabInteractable>();
        return grab;
    }

    /// <summary>Moves the object to the scene root without changing its world pose (safe before adding a Rigidbody).</summary>
    public static void DetachToRoot(Transform t)
    {
        if (t != null && t.parent != null) t.SetParent(null, true);
    }

    public static string PathOf(Transform t)
    {
        if (t == null) return "-";
        var parts = new List<string>();
        for (var p = t; p != null; p = p.parent) parts.Add(p.name);
        parts.Reverse();
        return string.Join("/", parts);
    }

    public static string DescribeComponents(GameObject go)
    {
        if (go == null) return "-";
        var names = new List<string>();
        foreach (var c in go.GetComponents<Component>())
        {
            if (c == null) continue;
            names.Add(c.GetType().Name);
        }
        return string.Join(",", names);
    }

    public static string DescribeBounds(Transform t)
    {
        return TryGetBounds(t, out var b) ? $"c={b.center.ToString("F2")} s={b.size.ToString("F2")}" : "bounds=-";
    }
}
