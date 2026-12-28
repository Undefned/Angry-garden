using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Weather of the greenhouse: the round starts in the middle of a heavy storm (dense slanted rain,
/// fog, dark sky, frequent lightning) that keeps building up to a peak, then turns into dawn on
/// victory. Between rounds the original clear sky is restored.
/// </summary>
public sealed class GreenhouseWeather : MonoBehaviour
{
    [SerializeField] private Light sun;
    [SerializeField] private ParticleSystem rain;
    [SerializeField] private ParticleSystem windDebris;
    [SerializeField] private Material skyMaterial;
    [SerializeField] private Color clearAmbient = new(0.48f, 0.56f, 0.68f);
    [SerializeField] private Color stormAmbient = new(0.12f, 0.16f, 0.24f);
    [SerializeField] private Color dawnAmbient = new(0.72f, 0.48f, 0.34f);
    [SerializeField] private float clearSunIntensity = 1.1f;
    [SerializeField] private float stormSunIntensity = 0.18f;
    [SerializeField] private float dawnSunIntensity = 0.8f;

    [Header("Шторм со старта")]
    [Tooltip("Уровень шторма в первую секунду раунда (0..1). 0.75 — дождь, туман и молнии уже вовсю идут.")]
    [SerializeField, Range(0f, 1f)] private float stormStartLevel = 0.75f;
    [Tooltip("Яркость солнца на пике шторма (почти тьма, свет держится на лампе, фонаре и неоне).")]
    [SerializeField] private float stormSunIntensityPeak = 0.07f;
    [Tooltip("Сколько капель в секунду даёт дождь на пике шторма.")]
    [SerializeField] private float rainRateMax = 1400f;
    [SerializeField] private int rainMaxParticles = 3500;
    [Tooltip("Наклон дождя от ветра, градусы.")]
    [SerializeField] private float rainSlant = 16f;
    [SerializeField] private float lightningMinInterval = 3.5f;
    [SerializeField] private float lightningMaxInterval = 8f;
    [Tooltip("Насколько вспышка молнии поднимает яркость солнца.")]
    [SerializeField] private float lightningBoost = 3.2f;
    [Tooltip("Плотность постоянного тумана (как в Silent Hill): не рассеивается ни в меню, ни в шторме, ни после победы.")]
    [SerializeField] private float clearFogDensity = 0.11f;
    [SerializeField] private float stormFogDensity = 0.15f;

    private enum WeatherPhase { Clear, Storm, Dawn }
    private WeatherPhase phase = WeatherPhase.Clear;
    private float progress;
    private float stormDuration = 300f;
    private float thunderCooldown;
    private float flash; // 0..1 lightning brightness added on top of the storm look
    private Coroutine flashRoutine;
    private Color originalSkyColor;
    private bool hasSkyColor;
    private float originalSkyExposure = 1f;
    private Color originalSunColor;
    private AmbientMode originalAmbientMode;
    private float originalAmbientIntensity;
    private Color originalAmbientSky;
    private Color originalAmbientEquator;
    private Color originalAmbientGround;
    private bool originalFog;
    private FogMode originalFogMode;
    private Color originalFogColor;
    private float originalFogDensity;
    private Quaternion rainBaseRotation = Quaternion.identity;
    private Material runtimeRainMaterial;

    private static readonly Color StormSunColor = new(0.55f, 0.66f, 0.86f);
    private static readonly Color ClearSunColor = new(1f, 0.91f, 0.76f);
    private static readonly Color DawnSunColor = new(1f, 0.72f, 0.48f);
    private static readonly Color ClearFogColor = new(0.32f, 0.36f, 0.44f);
    private static readonly Color StormFogColor = new(0.10f, 0.13f, 0.19f);
    private static readonly Color DawnFogColor = new(0.72f, 0.52f, 0.42f);
    private static readonly Color FlashAmbient = new(0.62f, 0.68f, 0.85f);

    /// <summary>0 = clear, 1 = peak storm. Used by GardenAtmosphere for the post-processing grade.</summary>
    public float StormLevel => phase == WeatherPhase.Storm ? progress : (phase == WeatherPhase.Dawn ? Mathf.Clamp01(1f - progress) : 0f);
    public float StormStartLevel { get => stormStartLevel; set => stormStartLevel = Mathf.Clamp01(value); }
    public float RainRateMax { get => rainRateMax; set => rainRateMax = Mathf.Max(0f, value); }
    public float LightningBoost { get => lightningBoost; set => lightningBoost = Mathf.Max(0f, value); }
    public float LightningMinInterval { get => lightningMinInterval; set => lightningMinInterval = Mathf.Max(0.5f, value); }
    public float LightningMaxInterval { get => lightningMaxInterval; set => lightningMaxInterval = Mathf.Max(lightningMinInterval, value); }
    public float StormFogDensity { get => stormFogDensity; set => stormFogDensity = Mathf.Max(0f, value); }
    public bool IsStorm => phase == WeatherPhase.Storm;

    private void Awake()
    {
        originalAmbientMode = RenderSettings.ambientMode;
        originalAmbientIntensity = RenderSettings.ambientIntensity;
        originalAmbientSky = RenderSettings.ambientSkyColor;
        originalAmbientEquator = RenderSettings.ambientEquatorColor;
        originalAmbientGround = RenderSettings.ambientGroundColor;
        originalFog = RenderSettings.fog;
        originalFogMode = RenderSettings.fogMode;
        originalFogColor = RenderSettings.fogColor;
        originalFogDensity = RenderSettings.fogDensity;
        if (sun == null) sun = FindAnyObjectByType<Light>();
        if (sun != null && sun.type != LightType.Directional) sun = null;
        if (sun != null) originalSunColor = sun.color;
        if (skyMaterial != null && skyMaterial.HasProperty("_SkyTint"))
        {
            originalSkyColor = skyMaterial.GetColor("_SkyTint");
            hasSkyColor = true;
        }
        if (skyMaterial != null && skyMaterial.HasProperty("_Exposure"))
            originalSkyExposure = skyMaterial.GetFloat("_Exposure");
        if (rain != null) rainBaseRotation = rain.transform.rotation;
        SetRain(0f);
        ApplyClear(1f);
    }

    private void Update()
    {
        thunderCooldown -= Time.deltaTime;
        if (phase == WeatherPhase.Storm)
        {
            progress = Mathf.Clamp01(progress + Time.deltaTime / stormDuration);
            flash = Mathf.MoveTowards(flash, 0f, Time.deltaTime * 5f);
            ApplyStorm(progress);
            if (thunderCooldown <= 0f && Random.value < Time.deltaTime * 0.35f)
                LightningFlash();
        }
        else if (phase == WeatherPhase.Dawn)
        {
            progress = Mathf.Clamp01(progress + Time.deltaTime / 35f);
            flash = Mathf.MoveTowards(flash, 0f, Time.deltaTime * 5f);
            ApplyDawn(progress);
        }
    }

    /// <summary>Starts the storm already strong (stormStartLevel) and lets it build up to the peak.</summary>
    public void BeginStorm(float duration)
    {
        phase = WeatherPhase.Storm;
        progress = Mathf.Clamp(stormStartLevel, 0.05f, 0.95f);
        stormDuration = Mathf.Max(1f, duration);
        thunderCooldown = 1.5f; // first lightning strikes almost immediately
        flash = 0f;
        ApplyStorm(progress);
        Debug.Log($"[Weather] Шторм со старта: уровень={progress:0.00}, дождь≈{rainRateMax * Mathf.Lerp(0.7f, 1f, progress):0} капель/с, молнии каждые {lightningMinInterval:0.#}-{lightningMaxInterval:0.#} с, туман={RenderSettings.fogDensity:0.000}.");
    }

    public void EndStorm(bool victory)
    {
        if (!victory)
        {
            phase = WeatherPhase.Storm;
            progress = 1f;
            ApplyStorm(progress);
            Debug.Log("[Weather] Loss: storm remains at peak until restart/menu.");
            return;
        }

        phase = WeatherPhase.Dawn;
        progress = 0f;
        Debug.Log("[Weather] Victory: gradual dawn transition started.");
    }

    public void ResetWeather()
    {
        phase = WeatherPhase.Clear;
        progress = 0f;
        flash = 0f;
        thunderCooldown = 0f;
        flashRoutine = null;
        StopAllCoroutines();
        SetRain(0f);
        if (windDebris != null) windDebris.Stop();
        ApplyClear(1f);
        Debug.Log("[Weather] Reset to clear conditions.");
    }

    public void LightningFlash()
    {
        if (phase != WeatherPhase.Storm || thunderCooldown > 0f) return;
        thunderCooldown = Random.Range(lightningMinInterval, lightningMaxInterval);
        if (flashRoutine != null) StopCoroutine(flashRoutine);
        flashRoutine = StartCoroutine(Flash());
    }

    /// <summary>Debug console: strike right now regardless of the cooldown.</summary>
    public void TriggerLightning()
    {
        if (phase != WeatherPhase.Storm) return;
        thunderCooldown = Random.Range(lightningMinInterval, lightningMaxInterval);
        if (flashRoutine != null) StopCoroutine(flashRoutine);
        flashRoutine = StartCoroutine(Flash());
    }

    private System.Collections.IEnumerator Flash()
    {
        flash = 1f;
        yield return new WaitForSeconds(0.07f);
        flash = 0.25f;
        yield return new WaitForSeconds(0.09f);
        flash = 0.95f;
        yield return new WaitForSeconds(0.05f);
        flash = 0.2f;
        yield return new WaitForSeconds(0.07f);
        flash = 0f;
    }

    private void ApplyStorm(float t)
    {
        var s = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));
        var lit = Mathf.Clamp01(flash);

        var ambient = Color.Lerp(clearAmbient, stormAmbient, s) + FlashAmbient * (lit * 0.75f);
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = ambient;
        RenderSettings.ambientEquatorColor = ambient * 0.72f;
        RenderSettings.ambientGroundColor = ambient * 0.38f;
        RenderSettings.ambientLight = ambient;

        if (sun != null)
        {
            sun.color = Color.Lerp(ClearSunColor, StormSunColor, s);
            sun.intensity = Mathf.Lerp(clearSunIntensity, stormSunIntensityPeak, s) + lit * lightningBoost;
        }
        if (hasSkyColor)
            skyMaterial.SetColor("_SkyTint", Color.Lerp(originalSkyColor, stormAmbient, s) + FlashAmbient * (lit * 0.5f));
        if (skyMaterial != null && skyMaterial.HasProperty("_Exposure"))
            skyMaterial.SetFloat("_Exposure", Mathf.Lerp(originalSkyExposure, 0.14f, s) + lit * 0.9f);

        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = Color.Lerp(ClearFogColor, StormFogColor, s) + FlashAmbient * (lit * 0.45f);
        RenderSettings.fogDensity = Mathf.Lerp(clearFogDensity, stormFogDensity, s) + lit * 0.01f;

        // Even at the very start of the round the rain is already heavy (70% -> 100% at the peak).
        SetRain(Mathf.Lerp(0.7f, 1f, s));
        if (windDebris != null)
        {
            var emission = windDebris.emission;
            emission.rateOverTime = Mathf.Lerp(6f, 32f, s);
            if (!windDebris.isPlaying) windDebris.Play();
        }
    }

    private void ApplyDawn(float t)
    {
        var s = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));
        var ambient = Color.Lerp(stormAmbient, dawnAmbient, s);
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = ambient;
        RenderSettings.ambientEquatorColor = ambient * 0.75f;
        RenderSettings.ambientGroundColor = ambient * 0.45f;
        RenderSettings.ambientLight = ambient;

        if (sun != null)
        {
            sun.color = Color.Lerp(StormSunColor, DawnSunColor, s);
            sun.intensity = Mathf.Lerp(stormSunIntensityPeak, dawnSunIntensity, s);
        }
        if (hasSkyColor) skyMaterial.SetColor("_SkyTint", Color.Lerp(stormAmbient, dawnAmbient, s));
        if (skyMaterial != null && skyMaterial.HasProperty("_Exposure"))
            skyMaterial.SetFloat("_Exposure", Mathf.Lerp(0.14f, originalSkyExposure, s));

        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = Color.Lerp(StormFogColor, DawnFogColor, s);
        RenderSettings.fogDensity = Mathf.Lerp(stormFogDensity, clearFogDensity, s);

        SetRain(1f - s);
        if (t >= 1f)
        {
            phase = WeatherPhase.Clear;
            Debug.Log("[Weather] Dawn transition complete.");
        }
    }

    private void ApplyClear(float t)
    {
        RenderSettings.ambientMode = originalAmbientMode;
        RenderSettings.ambientIntensity = originalAmbientIntensity;
        RenderSettings.ambientSkyColor = originalAmbientSky;
        RenderSettings.ambientEquatorColor = originalAmbientEquator;
        RenderSettings.ambientGroundColor = originalAmbientGround;
        RenderSettings.ambientLight = Color.Lerp(stormAmbient, clearAmbient, t);
        // The fog is permanent: thick grey haze outside the greenhouse hides everything beyond it
        // and makes even the walls inside only barely visible. It never clears to the original fog.
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = Color.Lerp(StormFogColor, ClearFogColor, Mathf.Clamp01(t));
        RenderSettings.fogDensity = Mathf.Lerp(stormFogDensity, clearFogDensity, Mathf.Clamp01(t));
        if (sun != null)
        {
            sun.intensity = Mathf.Lerp(stormSunIntensityPeak, clearSunIntensity, t);
            sun.color = Color.Lerp(StormSunColor, originalSunColor, t);
        }
        if (hasSkyColor) skyMaterial.SetColor("_SkyTint", Color.Lerp(stormAmbient, originalSkyColor, t));
        if (skyMaterial != null && skyMaterial.HasProperty("_Exposure"))
            skyMaterial.SetFloat("_Exposure", originalSkyExposure);
        if (rain != null) rain.transform.rotation = rainBaseRotation;
    }

    private void SetRain(float intensity)
    {
        if (rain == null) return;
        var main = rain.main;
        main.maxParticles = Mathf.RoundToInt(Mathf.Lerp(1200f, Mathf.Max(1200, rainMaxParticles), Mathf.Clamp01(intensity)));
        var emission = rain.emission;
        emission.rateOverTime = Mathf.Lerp(0f, rainRateMax, Mathf.Clamp01(intensity));
        // Wind slants the falling drops (the rain root is rotated; gravity still pulls them down).
        rain.transform.rotation = Quaternion.Euler(rainSlant * intensity, 0f, -rainSlant * 0.6f * intensity) * rainBaseRotation;
        var particleRenderer = rain.GetComponent<ParticleSystemRenderer>();
        if (particleRenderer != null)
        {
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) shader = Shader.Find("Particles/Standard Unlit");
            if (shader != null)
            {
                if (runtimeRainMaterial == null)
                {
                    runtimeRainMaterial = new Material(shader);
                    runtimeRainMaterial.color = new Color(0.58f, 0.74f, 0.92f, 0.55f);
                    if (runtimeRainMaterial.HasProperty("_BaseColor")) runtimeRainMaterial.SetColor("_BaseColor", runtimeRainMaterial.color);
                }
                particleRenderer.sharedMaterial = runtimeRainMaterial;
            }
            else Debug.LogError("[Weather] No URP-compatible particle shader found; rain material cannot be created.");
        }
        if (intensity > 0.01f && !rain.isPlaying) rain.Play();
        if (intensity <= 0.01f && rain.isPlaying) rain.Stop();
    }
}
