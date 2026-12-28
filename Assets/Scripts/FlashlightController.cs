using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Hand-held flashlight (the "Flashlight" model from vr.blend):
/// - F on desktop / primary button (A/X) on a VR controller toggles the beam;
/// - battery drains only while the beam is on; the charge lasts batterySecondsByDifficulty[difficulty];
/// - the beam color/intensity and the lens glow go from bright warm white (full) to dim red (empty);
/// - while the beam hits the Neon flower it slowly lowers that flower's stress (full charge helps a bit more).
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

    [Header("Влияние на неоновый цветок, % стресса в секунду")]
    [SerializeField] private float neonCarePerSecond = 2.5f;
    [SerializeField] private float lowChargeCareFactor = 0.6f;

    private PlantStress neonPlant;
    private Rigidbody body;
    private Transform beamPivot;
    private Light beam;
    private Renderer[] lensRenderers;
    private MaterialPropertyBlock block;
    private Vector3 beamLocalOrigin;
    private Vector3 beamLocalDirection = Vector3.forward;
    private float charge = 1f;
    private bool on;
    private bool wasRunning;
    private bool ready;

    public bool IsOn => on;
    public float Charge => charge;

    public void Init(PlantStress plant)
    {
        neonPlant = plant;
        block = new MaterialPropertyBlock();

        var hasBody = GardenUtil.TryGetBounds(transform, out var bodyBounds);
        var lens = FindDeep(transform, "Flashlight_Lens") ?? FindDeep(transform, "Lens") ?? FindDeep(transform, "Flashlight_Beam");
        var lensBounds = default(Bounds);
        var hasLens = lens != null && GardenUtil.TryGetBounds(lens, out lensBounds);

        if (hasLens && hasBody)
        {
            beamLocalOrigin = transform.InverseTransformPoint(lensBounds.center);
            var worldDirection = lensBounds.center - bodyBounds.center;
            if (worldDirection.sqrMagnitude > 0.0001f)
                beamLocalDirection = transform.InverseTransformDirection(worldDirection.normalized).normalized;
            lensRenderers = lens.GetComponentsInChildren<Renderer>(true);
        }
        else if (hasBody)
        {
            beamLocalOrigin = transform.InverseTransformPoint(bodyBounds.center);
            lensRenderers = GetComponentsInChildren<Renderer>(true);
        }

        var pivot = new GameObject("Flashlight Beam");
        beamPivot = pivot.transform;
        beamPivot.SetParent(transform, false);
        beamPivot.localPosition = beamLocalOrigin;
        beamPivot.localRotation = Quaternion.LookRotation(beamLocalDirection, Vector3.up);
        beam = pivot.AddComponent<Light>();
        beam.type = LightType.Spot;
        beam.range = lightRange;
        beam.spotAngle = lightAngle;
        beam.innerSpotAngle = lightAngle * 0.55f;
        beam.color = fullChargeColor;
        beam.intensity = lightIntensity;
        beam.shadows = LightShadows.None;
        beam.enabled = false;

        // It must be holdable in the VR path and in the desktop (center-ray) path.
        GardenUtil.DetachToRoot(transform);
        GardenUtil.AddBoxColliderFromRenderers(gameObject);
        body = GardenUtil.EnsureRigidbody(gameObject, false, 0.25f);
        body.useGravity = false; // stays where the scene placed it until the first grab
        var grab = GardenUtil.EnsureGrab(gameObject);
        grab.throwOnDetach = true;
        grab.selectEntered.AddListener(OnGrabbed);

        ready = true;
        Debug.Log($"[Flashlight] Готов: '{GardenUtil.PathOf(transform)}' pos={transform.position.ToString("F2")} fwd={transform.forward.ToString("F2")} beamOriginLocal={beamLocalOrigin.ToString("F3")} beamDirLocal={beamLocalDirection.ToString("F3")} lens={(lens != null ? lens.name : "нет")} {(hasBody ? $"bounds={bodyBounds.center.ToString("F2")}/{bodyBounds.size.ToString("F2")}" : "bounds=-")}.");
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
            Debug.Log($"[Flashlight] Новый раунд: заряд 100%, ресурс {BatterySeconds(game):0} с (сложность {game.Difficulty}).");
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
            var seconds = Mathf.Max(1f, BatterySeconds(game));
            charge = Mathf.Max(0f, charge - Time.deltaTime / seconds);
            if (charge <= 0f)
            {
                on = false;
                Debug.Log("[Flashlight] Заряд сел — фонарик погас.");
            }
            else if (neonPlant != null && neonPlant.IsGameRunning && HitsNeon())
            {
                var factor = Mathf.Lerp(lowChargeCareFactor, 1f, charge);
                neonPlant.ReduceStress(neonCarePerSecond * factor * Time.deltaTime);
            }
        }

        ApplyVisual();
    }

    private void OnGrabbed(UnityEngine.XR.Interaction.Toolkit.SelectEnterEventArgs args)
    {
        if (body != null) body.useGravity = true;
    }

    private void OnDestroy()
    {
        var grab = GetComponent<XRGrabInteractable>();
        if (grab != null) grab.selectEntered.RemoveListener(OnGrabbed);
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

    private float BatterySeconds(GreenhouseGameManager game)
    {
        if (batterySecondsByDifficulty == null || batterySecondsByDifficulty.Length == 0) return 120f;
        var index = Mathf.Clamp((int)(game != null ? game.Difficulty : GameDifficulty.Normal), 0, batterySecondsByDifficulty.Length - 1);
        return batterySecondsByDifficulty[index];
    }

    private Vector3 BeamDirection()
    {
        var dir = transform.TransformDirection(beamLocalDirection);
        return dir.sqrMagnitude > 0.0001f ? dir.normalized : transform.forward;
    }

    private void ApplyVisual()
    {
        var show = on && charge > 0f;
        if (beam != null)
        {
            beam.enabled = show;
            if (show && beamPivot != null)
            {
                var dir = BeamDirection();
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
        var direction = BeamDirection();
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
