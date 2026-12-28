using UnityEngine;

/// <summary>
/// Water hose (vr.blend): the lance "Hose | Lance" is grabbable, the flexible hose
/// "Hose | Flexible" is parented to it so both move together, and the existing Water_Spawner is
/// moved to the nozzle tip every frame so drops fly along the lance direction.
/// Water itself flows constantly while the round is running (no tap).
/// </summary>
public sealed class HoseController : MonoBehaviour
{
    [Tooltip("Дополнительная скорость капель вдоль наконечника, м/с (гравитация действует сама).")]
    [SerializeField] private float flowSpeed = 0.8f;

    [Tooltip("Локальная ось потока относительно 'Hose | Lance'. (0,0,0) = автоопределение.")]
    [SerializeField] private Vector3 flowDirectionLocal = Vector3.zero;

    private Transform lance;
    private Transform flexible;
    private WaterSpawner spawner;
    private Rigidbody body;
    private Vector3 localTip;
    private Vector3 localDirection = Vector3.down;
    private bool ready;
    private bool logged;

    public void Init(Transform lanceTransform, Transform flexibleHose, WaterSpawner waterSpawner)
    {
        lance = lanceTransform;
        flexible = flexibleHose;
        spawner = waterSpawner != null ? waterSpawner : GetComponent<WaterSpawner>();
        if (lance == null)
        {
            Debug.LogWarning("[Hose] 'Hose | Lance' не найден в сцене.");
            return;
        }

        // Grab support for the lance.
        GardenUtil.DetachToRoot(lance);
        GardenUtil.AddBoxColliderFromRenderers(lance.gameObject);
        body = GardenUtil.EnsureRigidbody(lance.gameObject, false, 0.5f);
        body.useGravity = false; // stays in its holder until the first grab
        var grab = GardenUtil.EnsureGrab(lance.gameObject);
        grab.selectEntered.AddListener(OnLanceGrabbed);

        // The flexible hose follows the lance.
        if (flexible != null && !flexible.IsChildOf(lance))
        {
            flexible.SetParent(lance, true);
            Debug.Log($"[Hose] '{flexible.name}' привязан к '{lance.name}' (мировая поза сохранена: {flexible.position.ToString("F2")}).");
        }

        if (spawner != null)
        {
            WaterSpawner.IgnoredRoots.Add(lance);
            var rig = GameObject.Find("XR Origin (XR Rig)");
            if (rig != null) WaterSpawner.IgnoredRoots.Add(rig.transform);
            spawner.SetFlowSpeed(flowSpeed);
        }

        ComputeTipAndDirection();
        ready = true;
        Debug.Log($"[Hose] Готов: lance='{GardenUtil.PathOf(lance)}' pos={lance.position.ToString("F2")} rot={lance.eulerAngles.ToString("F0")} bounds={GardenUtil.DescribeBounds(lance)} tipLocal={localTip.ToString("F3")} dirLocal={localDirection.ToString("F3")} flexible={(flexible != null ? flexible.name + " pos=" + flexible.position.ToString("F2") + " bounds=" + GardenUtil.DescribeBounds(flexible) : "нет")}.");
    }

    private void OnLanceGrabbed(UnityEngine.XR.Interaction.Toolkit.SelectEnterEventArgs args)
    {
        if (body != null) body.useGravity = true;
    }

    private void ComputeTipAndDirection()
    {
        if (!GardenUtil.TryGetBounds(lance, out var bounds))
        {
            localTip = Vector3.zero;
            localDirection = Vector3.down;
            return;
        }

        var center = bounds.center;
        Vector3 directionWorld;
        if (flowDirectionLocal.sqrMagnitude > 0.001f)
        {
            directionWorld = lance.TransformDirection(flowDirectionLocal.normalized);
        }
        else
        {
            var follow = GardenUtil.Find("Hose | Follow");
            var dock = follow == null ? GardenUtil.Find("Hose | Adapter & dock") : null;
            if (follow != null && (center - follow.position).sqrMagnitude > 0.0001f)
                directionWorld = center - follow.position; // nozzle is the end away from the hose attach point
            else if (dock != null && (center - dock.position).sqrMagnitude > 0.0001f)
                directionWorld = center - dock.position; // nozzle is the end away from the wall dock
            else
                directionWorld = LongestAxisWorld(bounds) * -1f; // fallback: pour downwards
        }

        directionWorld.Normalize();
        var halfProjection = Mathf.Abs(Vector3.Dot(bounds.extents, directionWorld));
        var tipWorld = center + directionWorld * (halfProjection + 0.02f);
        localTip = lance.InverseTransformPoint(tipWorld);
        localDirection = lance.InverseTransformDirection(directionWorld).normalized;
    }

    private static Vector3 LongestAxisWorld(Bounds bounds)
    {
        var e = bounds.extents;
        if (e.x >= e.y && e.x >= e.z) return Vector3.right;
        return e.y >= e.z ? Vector3.up : Vector3.forward;
    }

    private void OnDestroy()
    {
        if (lance != null)
        {
            var grab = lance.GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>();
            if (grab != null) grab.selectEntered.RemoveListener(OnLanceGrabbed);
        }
    }

    private void LateUpdate()
    {
        if (!ready || lance == null || spawner == null) return;
        var tip = lance.TransformPoint(localTip);
        var direction = lance.TransformDirection(localDirection);
        if (direction.sqrMagnitude < 0.0001f) direction = Vector3.down;
        direction.Normalize();

        spawner.transform.position = tip;
        var up = Mathf.Abs(Vector3.Dot(direction, Vector3.up)) > 0.98f ? Vector3.forward : Vector3.up;
        spawner.transform.rotation = Quaternion.LookRotation(direction, up);

        if (!logged && Time.time > 1f)
        {
            logged = true;
            Debug.Log($"[Hose] Поток: tip={tip.ToString("F2")} dir={direction.ToString("F3")} lancePos={lance.position.ToString("F2")} lanceRot={lance.eulerAngles.ToString("F0")} flexiblePos={(flexible != null ? flexible.position.ToString("F2") : "-")}.");
        }
    }
}
