using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Water hose (vr.blend):
/// - the lance "Hose | Lance" is grabbable (tight colliders, always kinematic — NoPhysicsGrab);
/// - the skinned hose "Hose | Flexible" (bone chain Hose_00..Hose_31) is driven procedurally like a
///   snake: it always connects the dock end (fixed at its rest position) with the lance, sagging
///   under its own weight; when the lance is moved, the hose bends after it;
/// - the existing Water_Spawner keeps the position the scene author gave it at the nozzle (relative
///   to the lance) so it follows the hose;
/// - desktop: water flies where the player looks (camera forward); VR: along the lance axis (hand aim);
/// - water flows constantly while the round is running (no tap).
/// </summary>
public sealed class HoseController : MonoBehaviour
{
    [Tooltip("Дополнительная скорость капель вдоль направления потока, м/с (гравитация действует сама).")]
    [SerializeField] private float flowSpeed = 0.8f;

    [Tooltip("Если Water_Spawner в сцене стоит не дальше этого расстояния от шланга, его позиция считается соплом.")]
    [SerializeField] private float authoredSpawnerSnapDistance = 0.8f;

    [Tooltip("Максимальная провислость шланга, м.")]
    [SerializeField] private float maxDroop = 0.9f;

    [Header("Возврат на место после отпускания")]
    [Tooltip("Скорость, с которой шланг возвращается на позицию, запомненную в начале раунда, м/с.")]
    [SerializeField] private float returnSpeed = 2.5f;
    [SerializeField] private float returnTurnSpeed = 540f;

    private Transform lance;
    private Transform flexible;
    private Transform grabRoot;
    private Transform anchor;
    private WaterSpawner spawner;
    private UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable grabInteractable;
    private Rigidbody body;
    private Vector3 localSpawnOffset;
    private bool ready;
    private bool logged;

    // Snake hose: bone chain driven along a quadratic Bezier from the dock to the lance.
    private Transform[] hoseChain;
    private Vector3[] restPositions;
    private Quaternion[] restRotations;
    private Vector3[] restDirections;
    private float[] cumulativeLengths;
    private float hoseLength;
    private Vector3 dockPoint;
    private Vector3 attachLocal;
    private Transform attachPoint; // "Hose_Tail" (moves with the lance) or null -> lance.TransformPoint(attachLocal)
    private Vector3 tipOffsetLocal; // offset of the mesh tip from the last bone (Hose_31) in the bone's local space
    private float tipOverhangOverride = -1f; // debug console: >= 0 replaces the measured tip (shortens along the tangent)
    private readonly List<Vector3> curvePoints = new();

    // Return-to-home: the lance position is remembered when a round starts and the hose goes back there on release.
    private Vector3 homePosition;
    private Quaternion homeRotation = Quaternion.identity;
    private bool hasHome;
    private bool returning;
    private bool wasRunning;

    /// <summary>True while the hose lance is actually carried by the player (desktop carry or VR grab).</summary>
    public bool IsHeld
    {
        get
        {
            if (grabRoot == null) return false;
            if (DesktopInputMode.IsDesktopMode)
            {
                var desktop = DesktopLocomotionController.Instance;
                return desktop != null && desktop.IsHolding(grabRoot.gameObject);
            }
            return grabInteractable != null && grabInteractable.isSelected;
        }
    }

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

        // Must be done before the lance is detached: rest pose of the bone chain is captured here.
        SetupSnakeHose();

        if (grabRoot != null)
        {
            // Grab support: tight colliders, always kinematic.
            GardenUtil.DetachToRoot(grabRoot);
            GardenUtil.AddBoxColliderFromRenderers(grabRoot.gameObject);
            body = GardenUtil.EnsureRigidbody(grabRoot.gameObject, true, 0.5f);
            if (grabRoot.GetComponent<NoPhysicsGrab>() == null) grabRoot.gameObject.AddComponent<NoPhysicsGrab>();
            var grab = GardenUtil.EnsureGrab(grabRoot.gameObject);
            grabInteractable = grab;
            grab.throwOnDetach = false;
            grab.selectEntered.AddListener(OnGrabbed);
            grab.selectExited.AddListener(OnReleased);
        }
        else
        {
            Debug.LogWarning("[Hose] У 'Hose | Lance' и 'Hose | Flexible' нет мешей — шланг нельзя взять в руку, вода идёт из позиции Water_Spawner.");
        }

        // Home is the hose position at GAME launch (not at round start): parking the hose on the pitcher
        // in the menu and pressing Start must not turn the hose into a self-watering sprinkler.
        CaptureHome("при запуске игры");

        // If the hose is a plain mesh (not skinned), it can only follow the lance rigidly.
        if (hoseChain == null) AttachFlexibleRigidly();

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

    // ---- snake hose -----------------------------------------------------

    private void SetupSnakeHose()
    {
        if (flexible == null) return;
        var skinned = flexible.GetComponent<SkinnedMeshRenderer>();
        if (skinned == null) skinned = flexible.GetComponentInChildren<SkinnedMeshRenderer>(true);
        if (skinned == null || skinned.bones == null || skinned.bones.Length < 2) return;

        var boneSet = new HashSet<Transform>(skinned.bones);
        var root = skinned.rootBone != null ? skinned.rootBone : skinned.bones[0];
        if (root == null) return;

        var chain = new List<Transform> { root };
        while (chain.Count < 128)
        {
            Transform next = null;
            foreach (Transform child in chain[chain.Count - 1])
            {
                if (boneSet.Contains(child)) { next = child; break; }
            }
            if (next == null) break;
            chain.Add(next);
        }
        if (chain.Count < 2) return;

        hoseChain = chain.ToArray();
        var count = hoseChain.Length;
        restPositions = new Vector3[count];
        restRotations = new Quaternion[count];
        restDirections = new Vector3[count];
        cumulativeLengths = new float[count];
        for (var i = 0; i < count; i++)
        {
            restPositions[i] = hoseChain[i].position;
            restRotations[i] = hoseChain[i].rotation;
        }
        hoseLength = 0f;
        for (var i = 0; i < count; i++)
        {
            cumulativeLengths[i] = hoseLength;
            if (i < count - 1)
            {
                var delta = restPositions[i + 1] - restPositions[i];
                restDirections[i] = delta.sqrMagnitude > 1e-8f ? delta.normalized : Vector3.down;
                hoseLength += delta.magnitude;
            }
        }
        restDirections[count - 1] = restDirections[count - 2];
        dockPoint = restPositions[0];
        // The skinned hose mesh sticks out past its last bone (Hose_31). Measure the offset of the mesh
        // tip in the last bone's local frame, so the snake curve can end where the visible tip lands
        // exactly on Hose_Tail.
        tipOffsetLocal = MeasureTipOffsetLocal(skinned, hoseChain[count - 1], restRotations[count - 1], restPositions[count - 1], restDirections[count - 2]);
        if (tipOffsetLocal.magnitude > 0.5f) tipOffsetLocal = tipOffsetLocal.normalized * 0.5f;

        // The free end of the hose is attached to "Hose_Tail" (the tail marker on the lance, placed in
        // the scene). It is parented to the lance so it travels with it; fallback is "Hose | Follow".
        var tail = GardenUtil.Find("Hose_Tail");
        if (tail != null)
        {
            if (lance != null && !tail.IsChildOf(lance) && !lance.IsChildOf(tail))
                tail.SetParent(lance, true);
            attachPoint = tail;
            attachLocal = lance != null ? lance.InverseTransformPoint(tail.position) : Vector3.zero;
            Debug.Log($"[Hose] Змея: костей={count}, длина={hoseLength:0.00} м, док={dockPoint.ToString("F2")}, крепление к 'Hose_Tail' (world={tail.position.ToString("F2")}, local на наконечнике={attachLocal.ToString("F3")}), кончик меша от кости {hoseChain[count - 1].name}: {tipOffsetLocal.magnitude:0.000} м (local={tipOffsetLocal.ToString("F3")}), кость0='{hoseChain[0].name}', костьN='{hoseChain[count - 1].name}'.");
        }
        else
        {
            var follow = GardenUtil.Find("Hose | Follow");
            var attachWorld = follow != null ? follow.position : restPositions[count - 1];
            attachLocal = lance != null ? lance.InverseTransformPoint(attachWorld) : Vector3.zero;
            Debug.Log($"[Hose] Змея: костей={count}, длина={hoseLength:0.00} м, док={dockPoint.ToString("F2")}, 'Hose_Tail' не найден — крепление к 'Hose | Follow' local={attachLocal.ToString("F3")}, кость0='{hoseChain[0].name}', костьN='{hoseChain[count - 1].name}'.");
        }

        skinned.updateWhenOffscreen = true;
    }

    /// <summary>
    /// Finds the end of the hose tube: among the vertices whose dominant skin weight belongs to the
    /// last bone (Hose_31), takes the one farthest along the last bone direction in the rest pose,
    /// and returns its offset from the bone in the bone's local frame (needs Read/Write on vr.blend).
    /// </summary>
    private static Vector3 MeasureTipOffsetLocal(SkinnedMeshRenderer skinned, Transform lastBone, Quaternion lastBoneRestRotation, Vector3 lastBoneRestPosition, Vector3 endDirection)
    {
        if (skinned == null || skinned.sharedMesh == null || skinned.bones == null || lastBone == null) return Vector3.zero;
        var mesh = skinned.sharedMesh;
        if (!mesh.isReadable)
        {
            Debug.LogWarning("[Hose] Меш шланга не читаемый (Read/Write выключен у vr.blend) — кончик шланга не измерен.");
            return Vector3.zero;
        }
        var bones = skinned.bones;
        var lastIndex = -1;
        for (var i = 0; i < bones.Length; i++)
        {
            if (bones[i] == lastBone) { lastIndex = i; break; }
        }
        if (lastIndex < 0) return Vector3.zero;

        var vertices = mesh.vertices;
        var weights = mesh.boneWeights;
        var bindposes = mesh.bindposes;
        if (vertices == null || weights == null || bindposes == null) return Vector3.zero;
        if (weights.Length != vertices.Length || lastIndex >= bindposes.Length) return Vector3.zero;

        // rest world position of a vertex bound to the last bone = bone.localToWorld * bindpose * vertex
        var boneMatrix = bones[lastIndex].localToWorldMatrix * bindposes[lastIndex];
        var found = false;
        var bestAlong = float.NegativeInfinity;
        var tipWorld = Vector3.zero;
        for (var v = 0; v < vertices.Length; v++)
        {
            var w = weights[v];
            var dominant = w.weight0;
            var dominantIndex = w.boneIndex0;
            if (w.weight1 > dominant) { dominant = w.weight1; dominantIndex = w.boneIndex1; }
            if (w.weight2 > dominant) { dominant = w.weight2; dominantIndex = w.boneIndex2; }
            if (w.weight3 > dominant) { dominant = w.weight3; dominantIndex = w.boneIndex3; }
            if (dominantIndex != lastIndex || dominant < 0.5f) continue;
            var world = boneMatrix.MultiplyPoint3x4(vertices[v]);
            var along = Vector3.Dot(world - lastBoneRestPosition, endDirection);
            if (along > bestAlong)
            {
                bestAlong = along;
                tipWorld = world;
                found = true;
            }
        }
        if (!found)
        {
            Debug.LogWarning($"[Hose] У кости {lastBone.name} нет вершин с доминирующим весом — кончик шланга не измерен.");
            return Vector3.zero;
        }
        return Quaternion.Inverse(lastBoneRestRotation) * (tipWorld - lastBoneRestPosition);
    }

    /// <summary>Debug console: value >= 0 overrides the measured tip (shortens the curve along the end tangent), negative = automatic.</summary>
    public void SetTipOverhang(float value) => tipOverhangOverride = value;

    /// <summary>Current distance from the last bone to the visible tip of the hose mesh.</summary>
    public float TipOverhang => tipOverhangOverride >= 0f ? tipOverhangOverride : tipOffsetLocal.magnitude;

    private void UpdateSnakeHose()
    {
        if (hoseChain == null || lance == null) return;
        var count = hoseChain.Length;
        var start = dockPoint;
        var end = attachPoint != null ? attachPoint.position : lance.TransformPoint(attachLocal);
        var distance = Vector3.Distance(start, end);
        if (distance < 0.001f) return;

        // A slack rope sags: the more free length, the lower the curve dips (quadratic Bezier).
        var slack = Mathf.Max(0f, hoseLength - distance);
        var droop = Mathf.Min(slack * 0.45f + 0.06f, maxDroop);
        var control = (start + end) * 0.5f + Vector3.down * (droop * 2f);

        var curveEnd = end;
        var last = count - 1;
        if (tipOverhangOverride >= 0f)
        {
            // Manual override: shorten the curve along the end tangent by a fixed distance.
            var endTangent = end - control;
            if (tipOverhangOverride > 0.0001f && endTangent.sqrMagnitude > 1e-8f)
            {
                curveEnd = end - endTangent.normalized * Mathf.Min(tipOverhangOverride, distance * 0.9f);
                control = (start + curveEnd) * 0.5f + Vector3.down * (droop * 2f);
            }
        }
        else if (tipOffsetLocal.sqrMagnitude > 1e-8f)
        {
            // The mesh tip is rigidly bound to the last bone: its world offset is boneRotation * tipOffsetLocal.
            // Solve bonePosition + offset = end for the curve end (the bone rotation depends on the end tangent).
            for (var iteration = 0; iteration < 4; iteration++)
            {
                var endTangent = curveEnd - control;
                if (endTangent.sqrMagnitude < 1e-8f) break;
                endTangent.Normalize();
                var boneRotation = Quaternion.FromToRotation(restDirections[last], endTangent) * restRotations[last];
                var tipWorldOffset = boneRotation * tipOffsetLocal;
                var newEnd = end - tipWorldOffset;
                if (Vector3.Distance(start, newEnd) < 0.05f) break;
                var moved = (newEnd - curveEnd).sqrMagnitude;
                curveEnd = newEnd;
                control = (start + curveEnd) * 0.5f + Vector3.down * (droop * 2f);
                if (moved < 1e-7f) break;
            }
        }

        const int samples = 48;
        curvePoints.Clear();
        var lengths = new float[samples + 1];
        for (var i = 0; i <= samples; i++)
        {
            var t = i / (float)samples;
            var a = Vector3.Lerp(start, control, t);
            var b = Vector3.Lerp(control, curveEnd, t);
            var point = Vector3.Lerp(a, b, t);
            curvePoints.Add(point);
            lengths[i] = i == 0 ? 0f : lengths[i - 1] + Vector3.Distance(curvePoints[i - 1], point);
        }
        var curveLength = Mathf.Max(0.0001f, lengths[samples]);

        var cursor = 0;
        for (var i = 0; i < count; i++)
        {
            var targetLength = cumulativeLengths[i] / Mathf.Max(0.0001f, hoseLength) * curveLength;
            while (cursor < samples - 1 && lengths[cursor + 1] < targetLength) cursor++;
            var segment = Mathf.Max(0.00001f, lengths[cursor + 1] - lengths[cursor]);
            var fraction = Mathf.Clamp01((targetLength - lengths[cursor]) / segment);
            var position = Vector3.Lerp(curvePoints[cursor], curvePoints[cursor + 1], fraction);
            var tangent = curvePoints[cursor + 1] - curvePoints[cursor];
            tangent = tangent.sqrMagnitude > 1e-10f ? tangent.normalized : (end - start).normalized;
            var rotation = Quaternion.FromToRotation(restDirections[i], tangent) * restRotations[i];
            hoseChain[i].SetPositionAndRotation(position, rotation);
        }
    }

    /// <summary>Fallback for a non-skinned hose: reparent it to the grabbed part so it moves rigidly.</summary>
    private void AttachFlexibleRigidly()
    {
        if (flexible == null || grabRoot == null) return;
        if (!flexible.IsChildOf(grabRoot) && !grabRoot.IsChildOf(flexible))
        {
            flexible.SetParent(grabRoot, true);
            Debug.Log($"[Hose] '{flexible.name}' привязан к '{grabRoot.name}' (мировая поза сохранена).");
        }
    }

    private void Update()
    {
        if (!ready) return;
        var game = GreenhouseGameManager.Instance;
        var running = game != null && game.IsRunning;
        // Home was captured at game launch. If the hose was parked somewhere during the menu
        // (for example left on the pitcher), the round starts by sending it back home.
        if (running && !wasRunning && hasHome && grabRoot != null)
        {
            var away = (grabRoot.position - homePosition).sqrMagnitude > 0.0025f || Quaternion.Angle(grabRoot.rotation, homeRotation) > 2f;
            if (away)
            {
                Debug.Log($"[Hose] Старт раунда: шланг не на месте ({grabRoot.position.ToString("F2")}) — возвращается на исходную позицию {homePosition.ToString("F2")}.");
                returning = true;
            }
        }
        wasRunning = running;

        // Water flows only while the hose is in the player's hand: no tap needed, but a hose lying
        // at home (or returning there after release) does not water anything by itself.
        var emit = running && IsHeld;
        if (spawner != null && spawner.Emitting != emit) spawner.SetEmission(emit);

        if (!returning || grabRoot == null) return;
        // Still held in desktop mode (e.g. Start was clicked while carrying the hose): do not pull it out of the hand.
        if (DesktopInputMode.IsDesktopMode && DesktopLocomotionController.Instance != null && DesktopLocomotionController.Instance.IsHolding(grabRoot.gameObject))
        {
            returning = false;
            return;
        }
        var position = Vector3.MoveTowards(grabRoot.position, homePosition, returnSpeed * Time.deltaTime);
        var rotation = Quaternion.RotateTowards(grabRoot.rotation, homeRotation, returnTurnSpeed * Time.deltaTime);
        grabRoot.SetPositionAndRotation(position, rotation);
        if ((position - homePosition).sqrMagnitude < 0.0001f && Quaternion.Angle(rotation, homeRotation) < 0.5f)
        {
            returning = false;
            Debug.Log($"[Hose] Шланг вернулся на исходную позицию {homePosition.ToString("F2")}.");
        }
    }

    private void CaptureHome(string reason)
    {
        if (grabRoot == null) return;
        homePosition = grabRoot.position;
        homeRotation = grabRoot.rotation;
        hasHome = true;
        returning = false;
        Debug.Log($"[Hose] Исходная позиция шланга запомнена ({reason}): {homePosition.ToString("F2")} rot={homeRotation.eulerAngles.ToString("F0")}.");
    }

    /// <summary>
    /// Desktop release: if this object is the hose lance, send it back to the position remembered at
    /// game launch (so the hose cannot be left lying in a flower and watering it on its own).
    /// </summary>
    public bool TryReturnHome(GameObject released)
    {
        if (grabRoot == null || released != grabRoot.gameObject || !hasHome) return false;
        BeginReturnHome();
        return true;
    }

    public void CancelReturn() => returning = false;

    private void BeginReturnHome()
    {
        if (grabRoot == null || !hasHome) return;
        returning = true;
        Debug.Log($"[Hose] Отпущен — возвращается на исходную позицию {homePosition.ToString("F2")}.");
    }

    private void OnGrabbed(UnityEngine.XR.Interaction.Toolkit.SelectEnterEventArgs args)
    {
        // Grabbed again while it was returning / settling down: stop both.
        returning = false;
        if (grabRoot != null) GardenUtil.StopDrop(grabRoot.gameObject);
    }

    private void OnReleased(UnityEngine.XR.Interaction.Toolkit.SelectExitEventArgs args)
    {
        // Released in VR: the hose returns to where it was at the start of the round.
        BeginReturnHome();
    }

    private void OnDestroy()
    {
        if (grabRoot != null)
        {
            var grab = grabRoot.GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>();
            if (grab != null)
            {
                grab.selectEntered.RemoveListener(OnGrabbed);
                grab.selectExited.RemoveListener(OnReleased);
            }
        }
    }

    /// <summary>
    /// Desktop: the stream follows where the player looks (camera forward). VR: the lance is held in
    /// the hand, so water goes along the lance axis (hand aim).
    /// </summary>
    private Vector3 FlowDirection()
    {
        if (DesktopInputMode.IsDesktopMode)
        {
            var camera = Camera.main;
            if (camera != null && camera.isActiveAndEnabled)
            {
                var forward = camera.transform.forward;
                if (forward.sqrMagnitude > 0.0001f) return forward.normalized;
            }
        }
        if (lance != null)
        {
            var own = lance.forward;
            if (own.sqrMagnitude > 0.0001f) return own.normalized;
        }
        return Vector3.down;
    }

    private void LateUpdate()
    {
        if (!ready) return;

        UpdateSnakeHose();

        if (anchor == null || spawner == null) return;
        var spawnPosition = anchor.TransformPoint(localSpawnOffset);
        var direction = FlowDirection();

        spawner.transform.position = spawnPosition;
        var up = Mathf.Abs(Vector3.Dot(direction, Vector3.up)) > 0.98f ? Vector3.forward : Vector3.up;
        spawner.transform.rotation = Quaternion.LookRotation(direction, up);

        if (!logged && Time.time > 1f)
        {
            logged = true;
            Debug.Log($"[Hose] Поток: spawn={spawnPosition.ToString("F2")} dir={direction.ToString("F3")} anchorPos={anchor.position.ToString("F2")} flexiblePos={(flexible != null ? flexible.position.ToString("F2") : "-")}.");
        }
    }
}
