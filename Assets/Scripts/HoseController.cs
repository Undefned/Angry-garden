using UnityEngine;

/// <summary>
/// Water hose (vr.blend):
/// - the lance/hose is grabbable (tight colliders, kinematic until grabbed so it never bounces off
///   the table or floats);
/// - the flexible hose is parented to the grabbed part (and, for a skinned hose, its skeleton root
///   too) so the nozzle and the hose move together;
/// - the existing Water_Spawner keeps the position the scene author gave it at the nozzle, but is
///   expressed relative to the grabbed part so it follows the hose;
/// - water always flies where the player looks (camera forward), not along the model axis;
/// - water flows constantly while the round is running (no tap).
/// </summary>
public sealed class HoseController : MonoBehaviour
{
    [Tooltip("Дополнительная скорость капель вдоль взгляда игрока, м/с (гравитация действует сама).")]
    [SerializeField] private float flowSpeed = 0.8f;

    [Tooltip("Если Water_Spawner в сцене стоит не дальше этого расстояния от шланга, его позиция считается соплом.")]
    [SerializeField] private float authoredSpawnerSnapDistance = 0.8f;

    private Transform lance;
    private Transform flexible;
    private Transform grabRoot;
    private Transform anchor;
    private WaterSpawner spawner;
    private Rigidbody body;
    private Vector3 localSpawnOffset;
    private bool ready;
    private bool logged;

    public void Init(Transform lanceTransform, Transform flexibleHose, WaterSpawner waterSpawner)
    {
        lance = lanceTransform;
        flexible = flexibleHose;
        spawner = waterSpawner != null ? waterSpawner : GetComponent<WaterSpawner>();

        if (spawner == null)
        {
            Debug.LogWarning("[Hose] WaterSpawner не найден — вода не пойдёт.");
            return;
        }

        // The visible mesh may be on the lance itself or on the flexible hose. Only those objects
        // are ever detached/grabbed (never the whole "vr" model root).
        var lanceHasMesh = HasMesh(lance);
        var flexibleHasMesh = HasMesh(flexible);
        grabRoot = lanceHasMesh ? lance : (flexibleHasMesh ? flexible : null);
        anchor = grabRoot != null ? grabRoot : (lance != null ? lance : (flexible != null ? flexible : GardenUtil.Find("Hose | Follow")));
        if (anchor == null)
        {
            Debug.LogWarning($"[Hose] Не найден объект шланга (lance={(lance != null ? lance.name : "NULL")}, flexible={(flexible != null ? flexible.name : "NULL")}).");
            return;
        }

        var authoredSpawnerPosition = spawner.transform.position;

        if (grabRoot != null)
        {
            // Grab support: tight colliders, kinematic until grabbed.
            GardenUtil.DetachToRoot(grabRoot);
            GardenUtil.AddBoxColliderFromRenderers(grabRoot.gameObject);
            body = GardenUtil.EnsureRigidbody(grabRoot.gameObject, true, 0.5f);
            if (grabRoot.GetComponent<NoPhysicsGrab>() == null) grabRoot.gameObject.AddComponent<NoPhysicsGrab>();
            var grab = GardenUtil.EnsureGrab(grabRoot.gameObject);
            grab.throwOnDetach = false;
            grab.selectExited.AddListener(OnReleased);
            AttachFlexible();
        }
        else
        {
            Debug.LogWarning($"[Hose] У 'Hose | Lance' и 'Hose | Flexible' нет мешей — шланг нельзя взять в руку, вода идёт из позиции Water_Spawner.");
        }

        WaterSpawner.IgnoredRoots.Add(anchor);
        var rig = GameObject.Find("XR Origin (XR Rig)");
        if (rig != null) WaterSpawner.IgnoredRoots.Add(rig.transform);
        spawner.SetFlowSpeed(flowSpeed);

        // Spawn point: the Water_Spawner position authored in the scene (the nozzle), kept relative
        // to the hose anchor so it moves together with the hose.
        var boundsRoot = grabRoot != null ? grabRoot : (lance != null ? lance : anchor);
        if (GardenUtil.TryGetBounds(boundsRoot, out var bounds))
        {
            var closest = bounds.ClosestPoint(authoredSpawnerPosition);
            var distanceToHose = Vector3.Distance(authoredSpawnerPosition, closest);
            if (distanceToHose <= authoredSpawnerSnapDistance)
            {
                localSpawnOffset = anchor.InverseTransformPoint(authoredSpawnerPosition);
                Debug.Log($"[Hose] Сопло = позиция Water_Spawner из сцены {authoredSpawnerPosition.ToString("F2")} (до шланга {distanceToHose:0.00} м).");
            }
            else
            {
                var follow = GardenUtil.Find("Hose | Follow");
                var source = follow != null ? follow.position : bounds.center;
                localSpawnOffset = anchor.InverseTransformPoint(source);
                Debug.Log($"[Hose] Water_Spawner далеко от шланга ({distanceToHose:0.00} м), сопло взято из {(follow != null ? "'Hose | Follow'" : "центра шланга")}: {source.ToString("F2")}.");
            }
        }
        else
        {
            localSpawnOffset = anchor.InverseTransformPoint(authoredSpawnerPosition);
        }

        ready = true;
        Debug.Log($"[Hose] Готов: anchor='{GardenUtil.PathOf(anchor)}' grabRoot={(grabRoot != null ? GardenUtil.PathOf(grabRoot) : "НЕТ")} pos={anchor.position.ToString("F2")} bounds={GardenUtil.DescribeBounds(boundsRoot)} flexible={(flexible != null ? GardenUtil.PathOf(flexible) + " pos=" + flexible.position.ToString("F2") : "нет")} spawner={GardenUtil.PathOf(spawner.transform)} authoredPos={authoredSpawnerPosition.ToString("F2")}.");
    }

    private static bool HasMesh(Transform t)
    {
        if (t == null) return false;
        return t.GetComponentsInChildren<MeshRenderer>(true).Length > 0 ||
               t.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length > 0;
    }

    private void AttachFlexible()
    {
        if (flexible == null || grabRoot == null) return;

        if (!flexible.IsChildOf(grabRoot) && !grabRoot.IsChildOf(flexible))
        {
            flexible.SetParent(grabRoot, true);
            Debug.Log($"[Hose] '{flexible.name}' привязан к '{grabRoot.name}' (мировая поза сохранена).");
        }

        // Skinned hose: vertices follow bones, not the renderer transform, so the skeleton root
        // has to move with the grabbed part as well.
        foreach (var skinned in flexible.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            var bone = skinned.rootBone != null ? skinned.rootBone : (skinned.bones != null && skinned.bones.Length > 0 ? skinned.bones[0] : null);
            if (bone == null) continue;
            if (bone.IsChildOf(grabRoot) || grabRoot.IsChildOf(bone)) continue;
            bone.SetParent(grabRoot, true);
            Debug.Log($"[Hose] Кости шланга: '{bone.name}' привязан к '{grabRoot.name}' (мировая поза сохранена).");
        }
    }

    private void OnReleased(UnityEngine.XR.Interaction.Toolkit.SelectExitEventArgs args)
    {
        // Released in VR: settle on the surface below instead of flying away / falling through.
        if (grabRoot != null) GardenUtil.DropToGround(grabRoot);
    }

    private void OnDestroy()
    {
        if (grabRoot != null)
        {
            var grab = grabRoot.GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>();
            if (grab != null) grab.selectExited.RemoveListener(OnReleased);
        }
    }

    private static Vector3 LookDirection()
    {
        var camera = Camera.main;
        if (camera != null && camera.isActiveAndEnabled)
        {
            var forward = camera.transform.forward;
            if (forward.sqrMagnitude > 0.0001f) return forward.normalized;
        }
        return Vector3.down;
    }

    private void LateUpdate()
    {
        if (!ready || anchor == null || spawner == null) return;
        var spawnPosition = anchor.TransformPoint(localSpawnOffset);
        var direction = LookDirection();

        spawner.transform.position = spawnPosition;
        var up = Mathf.Abs(Vector3.Dot(direction, Vector3.up)) > 0.98f ? Vector3.forward : Vector3.up;
        spawner.transform.rotation = Quaternion.LookRotation(direction, up);

        if (!logged && Time.time > 1f)
        {
            logged = true;
            Debug.Log($"[Hose] Поток: spawn={spawnPosition.ToString("F2")} lookDir={direction.ToString("F3")} anchorPos={anchor.position.ToString("F2")} flexiblePos={(flexible != null ? flexible.position.ToString("F2") : "-")}.");
        }
    }
}
