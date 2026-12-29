using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Hand-held flashlight (the "Flashlight" model from vr.blend):
/// - F on desktop / primary button (A/X) on a VR controller toggles the beam;
/// - the light source is the model's "Flashlight_Beam" and it always points where the player looks
///   (camera forward), not along the model's own axis;
/// - battery drains only while the beam is on; the charge lasts batterySecondsByDifficulty[difficulty];
/// - beam color/intensity and the lens glow go from bright warm white (full) to dim red (empty);
/// - while the beam hits the Neon flower it slowly lowers that flower's stress (full charge helps a bit more).
/// The body stays kinematic where the scene placed it until it is grabbed, so it never gets pushed
/// out of the table by physics.
/// </summary>
public sealed class FlashlightController : MonoBehaviour
{
    [Header("Заряд: секунды свечения для ЛЁГКАЯ / СРЕДНЯЯ / ТЯЖЁЛАЯ")]
    [SerializeField] private float[] batterySecondsByDifficulty = { 150f, 105f, 75f };

    [Header("Луч")]
    [SerializeField] private float lightRange = 10f;
    [SerializeField] private float lightAngle = 42f;
    [SerializeField] private float lightIntensity = 7f;
    [SerializeField] private float lowChargeIntensityFactor = 0.2f;
    [SerializeField] private Color fullChargeColor = new(1f, 0.96f, 0.86f);
    [SerializeField] private Color lowChargeColor = new(1f, 0.28f, 0.12f);

    [Header("Влияние на неоновый цветок, % стресса в секунду (Лёгкая / Средняя / Тяжёлая)")]
    [SerializeField] private float[] neonCareByDifficulty = { 5.5f, 4.8f, 4.2f };
    [SerializeField] private float lowChargeCareFactor = 0.7f;

    private PlantStress neonPlant;
    private Rigidbody body;
    private XRGrabInteractable grabInteractable;
    private Transform beamPivot;
    private Light beam;
    private Renderer[] lensRenderers;
    private MaterialPropertyBlock block;
    private float charge = 1f;
    private bool on;
    private bool wasRunning;
    private bool ready;
    private float batteryOverride; // debug console: > 0 replaces the difficulty value
    private float neonCareOverride = -1f; // debug console: >= 0 replaces the difficulty value
    private bool debugForcedOn; // debug console "flashOn": keeps the beam on even when not held
    private float nextAimLogTime;
    private bool? lastHits; // last HitsNeon result, for logging the moment the beam starts/stops hitting
    private Vector3 homePosition;
    private Quaternion homeRotation;
    private bool hasHome;

    public bool IsOn => on;
    public float Charge => charge;

    /// <summary>
    /// True while the flashlight is actually in the player's hand: carried in desktop mode
    /// (DesktopLocomotionController) or grabbed by a VR interactor (XRGrabInteractable.isSelected).
    /// </summary>
    public bool IsHeld
    {
        get
        {
            if (DesktopInputMode.IsDesktopMode)
            {
                var desktop = DesktopLocomotionController.Instance;
                return desktop != null && desktop.IsHolding(gameObject);
            }
            return grabInteractable != null && grabInteractable.isSelected;
        }
    }
    public float NeonCarePerSecond
    {
        get
        {
            if (neonCareOverride >= 0f) return neonCareOverride;
            var game = GreenhouseGameManager.Instance;
            if (neonCareByDifficulty == null || neonCareByDifficulty.Length == 0) return 2f;
            var index = Mathf.Clamp((int)(game != null ? game.Difficulty : GameDifficulty.Normal), 0, neonCareByDifficulty.Length - 1);
            return neonCareByDifficulty[index];
        }
    }
    public float LightAngle => lightAngle;
    public float LightRange => lightRange;
    public float LightIntensity => lightIntensity;
    public float BatterySecondsNow
    {
        get
        {
            if (batteryOverride > 0f) return batteryOverride;
            var game = GreenhouseGameManager.Instance;
            if (batterySecondsByDifficulty == null || batterySecondsByDifficulty.Length == 0) return 120f;
            var index = Mathf.Clamp((int)(game != null ? game.Difficulty : GameDifficulty.Normal), 0, batterySecondsByDifficulty.Length - 1);
            return batterySecondsByDifficulty[index];
        }
    }

    public void Init(PlantStress plant)
    {
        neonPlant = plant;
        block = new MaterialPropertyBlock();

        var lens = FindDeep(transform, "Flashlight_Lens") ?? FindDeep(transform, "Lens");
        if (lens != null) lensRenderers = lens.GetComponentsInChildren<Renderer>(true);

        // The beam origin is the model's own "Flashlight_Beam"; if it is not under the flashlight,
        // a child pivot is created at its position (or at the body center as a fallback).
        var beamSource = FindDeep(transform, "Flashlight_Beam");
        if (beamSource == null) beamSource = GardenUtil.Find("Flashlight_Beam");
        if (beamSource != null && beamSource.IsChildOf(transform))
        {
            beamPivot = beamSource;
        }
        else
        {
            var pivot = new GameObject("Flashlight Beam");
            beamPivot = pivot.transform;
            beamPivot.SetParent(transform, false);
            if (beamSource != null) beamPivot.position = beamSource.position;
            else if (GardenUtil.TryGetBounds(transform, out var bodyBounds)) beamPivot.position = bodyBounds.center;
            else beamPivot.localPosition = Vector3.zero;
        }

        beam = beamPivot.GetComponent<Light>();
        if (beam == null) beam = beamPivot.gameObject.AddComponent<Light>();
        beam.type = LightType.Spot;
        beam.range = lightRange;
        beam.spotAngle = lightAngle;
        beam.innerSpotAngle = lightAngle * 0.55f;
        beam.color = fullChargeColor;
        beam.intensity = lightIntensity;
        beam.shadows = LightShadows.None;
        beam.enabled = false;

        // Holdable in the VR path (XRGrabInteractable) and in the desktop path (center-ray + LMB).
        GardenUtil.DetachToRoot(transform);
        homePosition = transform.position;
        homeRotation = transform.rotation;
        hasHome = true;
        GardenUtil.AddBoxColliderFromRenderers(gameObject);
        body = GardenUtil.EnsureRigidbody(gameObject, true, 0.25f); // always kinematic: no bounce, no falling through
        if (GetComponent<NoPhysicsGrab>() == null) gameObject.AddComponent<NoPhysicsGrab>();
        var grab = GardenUtil.EnsureGrab(gameObject);
        grabInteractable = grab;
        grab.throwOnDetach = false;
        grab.selectEntered.AddListener(OnGrabbed);
        grab.selectExited.AddListener(OnReleased);

        if (neonPlant != null && neonPlant.TryGetVisualBounds(out var neonBounds))
            Debug.Log($"[Flashlight] Неоновый цветок '{neonPlant.name}': центр {neonBounds.center.ToString("F2")}, радиус {neonBounds.extents.magnitude:0.00} м, успокоение {NeonCarePerSecond:0.#}%/с.");
        ready = true;
        Debug.Log($"[Flashlight] Готов: '{GardenUtil.PathOf(transform)}' pos={transform.position.ToString("F2")} beam='{(beamPivot != null ? GardenUtil.PathOf(beamPivot) : "нет")}' beamPos={(beamPivot != null ? beamPivot.position.ToString("F2") : "-")} lens={(lens != null ? lens.name : "нет")} bounds={GardenUtil.DescribeBounds(transform)}.");
    }

    private void Update()
    {
        if (!ready) return;
        var game = GreenhouseGameManager.Instance;
        var running = game != null && game.IsRunning;

        if (running && !wasRunning)
        {
            charge = 1f;
            on = false;
            lastHits = null;
            nextAimLogTime = 0f;
            if (!IsHeld) ResetToHome("новый раунд");
            Debug.Log($"[Flashlight] Новый раунд: заряд 100%, ресурс {BatterySecondsNow:0} с (сложность {(game != null ? game.Difficulty.ToString() : "-")}).");
        }
        wasRunning = running;

        // Never lose the flashlight forever: if it somehow fell out of the scene, bring it back home.
        if (hasHome && !IsHeld && transform.position.y < homePosition.y - 2f)
            ResetToHome("упал ниже сцены");

        if (!running)
        {
            debugForcedOn = false;
            if (on) on = false;
            ApplyVisual();
            return;
        }

        // The flashlight only works in the player's hand: F / the VR primary button do nothing while
        // it lies on the table, and letting go of a lit flashlight switches it off.
        var held = IsHeld;
        if (on && !held && !debugForcedOn)
        {
            on = false;
            Debug.Log("[Flashlight] ВЫКЛ: фонарик не в руке.");
        }
        if (held && TogglePressed(DesktopInputMode.IsDesktopMode))
            Toggle();

        if (on)
        {
            var seconds = Mathf.Max(1f, BatterySecondsNow);
            charge = Mathf.Max(0f, charge - Time.deltaTime / seconds);
            if (charge <= 0f)
            {
                on = false;
                Debug.Log("[Flashlight] Заряд сел — фонарик погас.");
            }
            else if (neonPlant != null && neonPlant.IsGameRunning)
            {
                var hits = HitsNeon(out var reason);
                if (hits)
                {
                    var factor = Mathf.Lerp(lowChargeCareFactor, 1f, charge);
                    neonPlant.ReduceStress(NeonCarePerSecond * factor * Time.deltaTime);
                }
                if (Time.time >= nextAimLogTime || lastHits != hits)
                {
                    lastHits = hits;
                    nextAimLogTime = Time.time + 1f;
                    Debug.Log($"[Flashlight] луч: попадает={hits} ({reason}), успокоение {NeonCarePerSecond * Mathf.Lerp(lowChargeCareFactor, 1f, charge):0.0}%/с, стресс неона {neonPlant.Stress:0}%.");
                }
            }
        }

        ApplyVisual();
    }

    private void OnGrabbed(UnityEngine.XR.Interaction.Toolkit.SelectEnterEventArgs args)
    {
        // Grabbed again while it was still settling down: stop the slow drop.
        GardenUtil.StopDrop(gameObject);
    }

    private void OnReleased(UnityEngine.XR.Interaction.Toolkit.SelectExitEventArgs args)
    {
        // Letting go switches the beam off and lowers the flashlight slowly onto the surface below.
        if (on && !debugForcedOn)
        {
            on = false;
            Debug.Log("[Flashlight] ВЫКЛ: фонарик отпущен.");
        }
        if (!GardenUtil.DropToGround(transform))
            ResetToHome("не найдена поверхность под фонариком");
    }

    /// <summary>Returns the flashlight to where it lay at game launch (round start / lost in geometry).</summary>
    public void ResetToHome(string reason = null)
    {
        if (!hasHome) return;
        GardenUtil.StopDrop(gameObject);
        transform.SetPositionAndRotation(homePosition, homeRotation);
        if (on && !debugForcedOn) on = false;
        Debug.Log($"[Flashlight] Возвращён на место ({reason ?? "сброс"}): {homePosition.ToString("F2")}.");
    }

    private void OnDestroy()
    {
        var grab = GetComponent<XRGrabInteractable>();
        if (grab != null)
        {
            grab.selectEntered.RemoveListener(OnGrabbed);
            grab.selectExited.RemoveListener(OnReleased);
        }
    }

    // ---- debug console hooks -------------------------------------------

    public void SetOn(bool value)
    {
        if (value && charge <= 0f) charge = 1f;
        on = value;
        debugForcedOn = value;
        ApplyVisual();
    }

    public void SetCharge(float value) => charge = Mathf.Clamp01(value);
    public void SetBatteryOverride(float seconds) => batteryOverride = Mathf.Max(0f, seconds);
    public void SetNeonCare(float percentPerSecond) => neonCareOverride = Mathf.Max(0f, percentPerSecond);
    public void SetBeamShape(float angle, float range, float intensity)
    {
        if (angle > 0f) { lightAngle = angle; if (beam != null) beam.spotAngle = angle; }
        if (range > 0f) { lightRange = range; if (beam != null) beam.range = range; }
        if (intensity > 0f) { lightIntensity = intensity; }
    }

    private void Toggle()
    {
        debugForcedOn = false;
        if (on)
        {
            on = false;
        }
        else if (charge > 0f)
        {
            on = true;
        }
        else
        {
            Debug.Log("[Flashlight] Заряд 0% — фонарик не включить.");
            return;
        }
        Debug.Log($"[Flashlight] {(on ? "ВКЛ" : "ВЫКЛ")}, заряд {charge * 100f:0}%.");
    }

    private static bool TogglePressed(bool desktop)
    {
        if (desktop)
        {
            var keyboard = Keyboard.current;
            return keyboard != null && keyboard.fKey.wasPressedThisFrame;
        }

        var devices = new List<UnityEngine.XR.InputDevice>();
        UnityEngine.XR.InputDevices.GetDevicesWithCharacteristics(
            UnityEngine.XR.InputDeviceCharacteristics.Controller | UnityEngine.XR.InputDeviceCharacteristics.HeldInHand, devices);
        foreach (var device in devices)
            if (device.TryGetFeatureValue(UnityEngine.XR.CommonUsages.primaryButton, out var pressed) && pressed)
                return true;
        return false;
    }

    /// <summary>
    /// Desktop: the beam follows where the player looks (camera forward). VR: the flashlight is held
    /// in the hand and shines along its own lens axis (the hand aims it, like a real flashlight).
    /// </summary>
    private Vector3 LookDirection()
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
        var own = transform.forward;
        return own.sqrMagnitude > 0.0001f ? own.normalized : Vector3.forward;
    }

    private void ApplyVisual()
    {
        var show = on && charge > 0f;
        if (beam != null)
        {
            beam.enabled = show;
            if (show && beamPivot != null)
            {
                var dir = LookDirection();
                var up = Mathf.Abs(Vector3.Dot(dir, Vector3.up)) > 0.98f ? Vector3.forward : Vector3.up;
                beamPivot.rotation = Quaternion.LookRotation(dir, up);
                beam.color = Color.Lerp(lowChargeColor, fullChargeColor, charge);
                beam.intensity = lightIntensity * Mathf.Lerp(lowChargeIntensityFactor, 1f, charge);
            }
        }

        if (lensRenderers == null || block == null) return;
        var glow = show ? Color.Lerp(lowChargeColor, fullChargeColor, charge) * Mathf.Lerp(0.45f, 1f, charge) : new Color(0.06f, 0.06f, 0.06f);
        glow.a = 1f;
        foreach (var renderer in lensRenderers)
        {
            if (renderer == null) continue;
            renderer.GetPropertyBlock(block);
            block.SetColor("_BaseColor", glow);
            block.SetColor("_Color", glow);
            block.SetColor("_EmissionColor", show ? glow * 2f : Color.black);
            renderer.SetPropertyBlock(block);
        }
    }

    /// <summary>
    /// True when the beam cone reaches the Neon flower and nothing blocks it. `reason` describes the
    /// result in Russian for the once-per-second debug log.
    /// </summary>
    private bool HitsNeon(out string reason)
    {
        reason = "";
        if (neonPlant == null || beamPivot == null)
        {
            reason = "нет растения или луча";
            return false;
        }
        if (!neonPlant.TryGetVisualBounds(out var bounds))
        {
            reason = "нет границ растения";
            return false;
        }
        var origin = beamPivot.position;
        var direction = LookDirection();
        var toCenter = bounds.center - origin;
        var distance = toCenter.magnitude;
        if (distance < 0.01f)
        {
            reason = "внутри растения";
            return true;
        }
        if (distance > lightRange + bounds.extents.magnitude)
        {
            reason = $"далеко: {distance:0.0} м";
            return false;
        }

        var angle = Vector3.Angle(direction, toCenter);
        var allowedAngle = lightAngle * 0.5f + Mathf.Atan2(bounds.extents.magnitude, Mathf.Max(0.1f, distance)) * Mathf.Rad2Deg;
        if (angle > allowedAngle)
        {
            reason = $"мимо: угол {angle:0}° > {allowedAngle:0}°";
            return false;
        }

        var radius = Mathf.Max(0.05f, bounds.extents.magnitude);
        var nearestBlocker = float.MaxValue;
        var blockerName = "";
        var hits = Physics.RaycastAll(origin, toCenter / distance, distance, ~0, QueryTriggerInteraction.Ignore);
        foreach (var hit in hits)
        {
            if (hit.collider == null) continue;
            if (hit.collider.transform.IsChildOf(transform)) continue;
            if (hit.collider.GetComponentInParent<CharacterController>() != null) continue;
            if (hit.collider.GetComponentInParent<PlantStress>() == neonPlant)
            {
                reason = $"попадание, {distance:0.0} м";
                return true;
            }
            if (hit.distance < nearestBlocker)
            {
                nearestBlocker = hit.distance;
                blockerName = hit.collider.name;
            }
        }
        // The flower has no colliders of its own, and part of its model (pot / stem / nearby decor) may
        // sit outside its PlantStress hierarchy. Anything closer than the plant's own bounding sphere
        // counts as part of the plant, not as an obstacle in front of it.
        if (nearestBlocker >= distance - radius - 0.05f)
        {
            reason = $"попадание, {distance:0.0} м";
            return true;
        }
        reason = $"перекрыто '{blockerName}' на {nearestBlocker:0.00} м из {distance:0.00} м (радиус растения {radius:0.00} м)";
        return false;
    }

    private static Transform FindDeep(Transform root, string name)
    {
        if (root == null) return null;
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == name) return t;
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name.StartsWith(name)) return t;
        return null;
    }
}
