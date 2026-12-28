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
    [SerializeField] private float[] batterySecondsByDifficulty = { 180f, 120f, 80f };

    [Header("Луч")]
    [SerializeField] private float lightRange = 10f;
    [SerializeField] private float lightAngle = 42f;
    [SerializeField] private float lightIntensity = 7f;
    [SerializeField] private float lowChargeIntensityFactor = 0.2f;
    [SerializeField] private Color fullChargeColor = new(1f, 0.96f, 0.86f);
    [SerializeField] private Color lowChargeColor = new(1f, 0.28f, 0.12f);

    [Header("Влияние на неоновый цветок, % стресса в секунду (Лёгкая / Средняя / Тяжёлая)")]
    [SerializeField] private float[] neonCareByDifficulty = { 2.5f, 2.0f, 1.5f };
    [SerializeField] private float lowChargeCareFactor = 0.6f;

    private PlantStress neonPlant;
    private Rigidbody body;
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

    public bool IsOn => on;
    public float Charge => charge;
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
        GardenUtil.AddBoxColliderFromRenderers(gameObject);
        body = GardenUtil.EnsureRigidbody(gameObject, true, 0.25f); // always kinematic: no bounce, no falling through
        if (GetComponent<NoPhysicsGrab>() == null) gameObject.AddComponent<NoPhysicsGrab>();
        var grab = GardenUtil.EnsureGrab(gameObject);
        grab.throwOnDetach = false;
        grab.selectEntered.AddListener(OnGrabbed);
        grab.selectExited.AddListener(OnReleased);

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
            Debug.Log($"[Flashlight] Новый раунд: заряд 100%, ресурс {BatterySecondsNow:0} с (сложность {(game != null ? game.Difficulty.ToString() : "-")}).");
        }
        wasRunning = running;

        if (!running)
        {
            if (on) on = false;
            ApplyVisual();
            return;
        }

        if (TogglePressed(DesktopInputMode.IsDesktopMode))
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
            else if (neonPlant != null && neonPlant.IsGameRunning && HitsNeon())
            {
                var factor = Mathf.Lerp(lowChargeCareFactor, 1f, charge);
                neonPlant.ReduceStress(NeonCarePerSecond * factor * Time.deltaTime);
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
        // Released in VR: lower slowly onto the surface below instead of falling / flying away.
        GardenUtil.DropToGround(transform);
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

    /// <summary>True when the beam cone reaches the Neon flower and nothing blocks it.</summary>
    private bool HitsNeon()
    {
        if (neonPlant == null || beamPivot == null) return false;
        if (!neonPlant.TryGetVisualBounds(out var bounds)) return false;
        var origin = beamPivot.position;
        var direction = LookDirection();
        var toCenter = bounds.center - origin;
        var distance = toCenter.magnitude;
        if (distance < 0.01f) return true;
        if (distance > lightRange + bounds.extents.magnitude) return false;

        var allowedAngle = lightAngle * 0.5f + Mathf.Atan2(bounds.extents.magnitude, Mathf.Max(0.1f, distance)) * Mathf.Rad2Deg;
        if (Vector3.Angle(direction, toCenter) > allowedAngle) return false;

        var nearestBlocker = float.MaxValue;
        var hits = Physics.RaycastAll(origin, toCenter / distance, distance, ~0, QueryTriggerInteraction.Ignore);
        foreach (var hit in hits)
        {
            if (hit.collider == null) continue;
            if (hit.collider.transform.IsChildOf(transform)) continue;
            if (hit.collider.GetComponentInParent<PlantStress>() == neonPlant) return true;
            if (hit.distance < nearestBlocker) nearestBlocker = hit.distance;
        }
        return nearestBlocker >= distance - 0.25f;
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
