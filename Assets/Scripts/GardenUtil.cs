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

    /// <summary>Adds a BoxCollider on the object itself covering its renderers, if it has no colliders at all.</summary>
    public static bool AddBoxColliderFromRenderers(GameObject go)
    {
        if (go == null) return false;
        if (go.GetComponentInChildren<Collider>(true) != null) return false;
        if (!TryGetBounds(go.transform, out var b))
        {
            Debug.LogWarning($"[Garden] '{go.name}': нет рендереров — коллайдер не добавлен.");
            return false;
        }
        var box = go.AddComponent<BoxCollider>();
        box.center = go.transform.InverseTransformPoint(b.center);
        var size = go.transform.InverseTransformVector(b.size);
        box.size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
        return true;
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
