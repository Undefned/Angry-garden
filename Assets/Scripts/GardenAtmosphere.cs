using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Lighting mood of the greenhouse, built at runtime (no scene edits):
/// - turns post-processing on for all cameras and adds a global Volume with Bloom (the pendant lamp,
///   the flashlight lens and the Neon flower glow), Vignette and colour grading;
/// - adds a cool moon/fill directional light so the storm has depth and rim light instead of a flat
///   dim scene;
/// - adds a soft violet accent light at the Neon flower;
/// - follows GreenhouseWeather.StormLevel: colder, more desaturated grade, stronger vignette and a
///   bit less exposure as the storm builds up; returns to a warm clear look in the menu / at dawn.
/// </summary>
public sealed class GardenAtmosphere : MonoBehaviour
{
    [Header("Луна / холодная подсветка (направленный свет)")]
    [SerializeField] private Color moonColor = new(0.55f, 0.68f, 0.95f);
    [SerializeField] private float moonIntensity = 0.28f;
    [SerializeField] private Vector3 moonEuler = new(30f, 150f, 0f);

    [Header("Акцентный свет у неонового цветка")]
    [SerializeField] private Color neonAccentColor = new(0.72f, 0.38f, 1f);
    [SerializeField] private float neonAccentIntensity = 1.6f;
    [SerializeField] private float neonAccentRange = 4f;

    [Header("Пост-обработка")]
    [SerializeField] private float bloomThreshold = 0.82f;
    [SerializeField] private float bloomIntensity = 0.55f;
    [SerializeField] private float bloomScatter = 0.62f;
    [SerializeField] private float contrast = 12f;
    [SerializeField] private float vignetteClear = 0.24f;
    [SerializeField] private float vignetteStorm = 0.42f;
    [SerializeField] private float temperatureClear = -4f;
    [SerializeField] private float temperatureStorm = -16f;
    [SerializeField] private float saturationClear = 8f;
    [SerializeField] private float saturationStorm = -6f;
    [SerializeField] private float postExposureClear = 0.08f;
    [SerializeField] private float postExposureStorm = -0.1f;

    private GreenhouseWeather weather;
    private Light moon;
    private Light neonAccent;
    private Volume volume;
    private Bloom bloom;
    private Vignette vignette;
    private ColorAdjustments colorAdjustments;
    private WhiteBalance whiteBalance;
    private float appliedStorm = -1f;
    private float nextCameraScan;
    private bool ready;

    public float StormLevel { get; private set; }
    public bool Ready => ready;

    public float BloomIntensity
    {
        get => bloomIntensity;
        set
        {
            bloomIntensity = Mathf.Max(0f, value);
            if (bloom != null) bloom.intensity.Override(bloomIntensity);
        }
    }

    public float MoonIntensity
    {
        get => moonIntensity;
        set
        {
            moonIntensity = Mathf.Max(0f, value);
            if (moon != null) moon.intensity = moonIntensity * Mathf.Lerp(0.75f, 1.35f, Mathf.Clamp01(StormLevel));
        }
    }

    public float VignetteStorm
    {
        get => vignetteStorm;
        set { vignetteStorm = Mathf.Clamp(value, 0f, 1f); appliedStorm = -1f; }
    }

    public void Init(Transform vrRoot, PlantStress neonPlant)
    {
        weather = FindAnyObjectByType<GreenhouseWeather>();
        BuildVolume();
        BuildMoon();
        BuildNeonAccent(neonPlant);
        EnablePostProcessing();
        appliedStorm = -1f;
        Apply(0f);
        ready = true;
        Debug.Log($"[Atmosphere] Готово: volume={(volume != null ? "да" : "нет")} moon={moonIntensity:0.00} neonLight={neonAccentIntensity:0.00} weather={(weather != null ? "есть" : "нет")} postFx={(volume != null && volume.sharedProfile != null ? "вкл" : "нет")}.");
    }

    private void BuildVolume()
    {
        var go = new GameObject("Garden Atmosphere Volume");
        go.transform.SetParent(transform, false);
        volume = go.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 100f;
        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        volume.sharedProfile = profile;

        bloom = profile.Add<Bloom>(true);
        bloom.threshold.Override(bloomThreshold);
        bloom.intensity.Override(bloomIntensity);
        bloom.scatter.Override(bloomScatter);
        bloom.tint.Override(new Color(1f, 0.92f, 0.82f));
        bloom.highQualityFiltering.Override(false);

        vignette = profile.Add<Vignette>(true);
        vignette.color.Override(new Color(0.02f, 0.04f, 0.09f));
        vignette.center.Override(new Vector2(0.5f, 0.5f));
        vignette.intensity.Override(vignetteClear);
        vignette.smoothness.Override(0.42f);
        vignette.rounded.Override(false);

        colorAdjustments = profile.Add<ColorAdjustments>(true);
        colorAdjustments.postExposure.Override(postExposureClear);
        colorAdjustments.contrast.Override(contrast);
        colorAdjustments.saturation.Override(saturationClear);
        colorAdjustments.colorFilter.Override(Color.white);

        whiteBalance = profile.Add<WhiteBalance>(true);
        whiteBalance.temperature.Override(temperatureClear);
        whiteBalance.tint.Override(0f);
    }

    private void BuildMoon()
    {
        var go = new GameObject("Garden Moon Fill");
        go.transform.SetParent(transform, false);
        go.transform.rotation = Quaternion.Euler(moonEuler);
        moon = go.AddComponent<Light>();
        moon.type = LightType.Directional;
        moon.color = moonColor;
        moon.intensity = moonIntensity;
        moon.shadows = LightShadows.None;
    }

    private void BuildNeonAccent(PlantStress neonPlant)
    {
        if (neonPlant == null || !neonPlant.TryGetVisualBounds(out var bounds)) return;
        var go = new GameObject("Garden Neon Accent Light");
        go.transform.SetParent(transform, false);
        go.transform.position = new Vector3(bounds.center.x, bounds.center.y + bounds.size.y * 0.18f, bounds.center.z);
        neonAccent = go.AddComponent<Light>();
        neonAccent.type = LightType.Point;
        neonAccent.color = neonAccentColor;
        neonAccent.intensity = neonAccentIntensity;
        neonAccent.range = neonAccentRange;
        neonAccent.shadows = LightShadows.None;
    }

    /// <summary>URP only runs the post-processing stack for cameras that have it enabled.</summary>
    private void EnablePostProcessing()
    {
        foreach (var camera in FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (camera == null) continue;
            var data = camera.GetUniversalAdditionalCameraData();
            if (data != null && !data.renderPostProcessing) data.renderPostProcessing = true;
        }
    }

    private void Update()
    {
        if (!ready) return;
        if (weather == null) weather = FindAnyObjectByType<GreenhouseWeather>();
        var storm = weather != null ? weather.StormLevel : 0f;
        StormLevel = storm;
        if (Mathf.Abs(storm - appliedStorm) > 0.0005f) Apply(storm);

        // Gentle breathing of the neon accent so it feels alive.
        if (neonAccent != null)
            neonAccent.intensity = neonAccentIntensity * (0.86f + 0.14f * Mathf.Sin(Time.time * 1.7f));

        nextCameraScan -= Time.unscaledDeltaTime;
        if (nextCameraScan <= 0f)
        {
            nextCameraScan = 2f;
            EnablePostProcessing();
        }
    }

    private void Apply(float storm)
    {
        appliedStorm = storm;
        var s = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(storm));
        if (vignette != null) vignette.intensity.Override(Mathf.Lerp(vignetteClear, vignetteStorm, s));
        if (colorAdjustments != null)
        {
            colorAdjustments.postExposure.Override(Mathf.Lerp(postExposureClear, postExposureStorm, s));
            colorAdjustments.saturation.Override(Mathf.Lerp(saturationClear, saturationStorm, s));
            colorAdjustments.colorFilter.Override(Color.Lerp(Color.white, new Color(0.82f, 0.9f, 1f), s));
        }
        if (whiteBalance != null) whiteBalance.temperature.Override(Mathf.Lerp(temperatureClear, temperatureStorm, s));
        if (moon != null) moon.intensity = moonIntensity * Mathf.Lerp(0.75f, 1.35f, s);
        if (bloom != null) bloom.intensity.Override(bloomIntensity * Mathf.Lerp(1f, 1.25f, s));
    }
}
