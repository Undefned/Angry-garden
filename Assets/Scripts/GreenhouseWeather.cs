using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Gradual sunny-to-storm-to-dawn transition for a small URP mobile scene.</summary>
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

    private enum WeatherPhase { Clear, Storm, Dawn }
    private WeatherPhase phase = WeatherPhase.Clear;
    private float progress;
    private float stormDuration = 300f;
    private float thunderCooldown;
    private Color originalSkyColor;
    private bool hasSkyColor;
    private float originalSkyExposure = 1f;
    private Color originalSunColor;
    private AmbientMode originalAmbientMode;
    private float originalAmbientIntensity;
    private Material runtimeRainMaterial;

    private void Awake()
    {
        originalAmbientMode = RenderSettings.ambientMode;
        originalAmbientIntensity = RenderSettings.ambientIntensity;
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
        SetRain(0f);
        ApplyClear(1f);
    }

    private void Update()
    {
        thunderCooldown -= Time.deltaTime;
        if (phase == WeatherPhase.Storm)
        {
            progress = Mathf.Clamp01(progress + Time.deltaTime / stormDuration);
            ApplyStorm(progress);
            if (progress > 0.2f && thunderCooldown <= 0f && Random.value < Time.deltaTime * 0.08f)
                LightningFlash();
        }
        else if (phase == WeatherPhase.Dawn)
        {
            progress = Mathf.Clamp01(progress + Time.deltaTime / 35f);
            ApplyDawn(progress);
        }
    }

    public void BeginStorm(float duration)
    {
        phase = WeatherPhase.Storm;
        progress = 0f;
        stormDuration = Mathf.Max(1f, duration);
        SetRain(0f);
        Debug.Log($"[Weather] Storm transition started; duration={stormDuration:0}s.");
    }

    public void EndStorm(bool victory)
    {
        if (!victory)
        {
            phase = WeatherPhase.Storm;
            progress = Mathf.Max(progress, 0.75f);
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
        StopAllCoroutines();
        SetRain(0f);
        if (windDebris != null) windDebris.Stop();
        ApplyClear(1f);
        Debug.Log("[Weather] Reset to clear conditions.");
    }

    public void LightningFlash()
    {
        if (phase != WeatherPhase.Storm || thunderCooldown > 0f || sun == null) return;
        thunderCooldown = Random.Range(8f, 18f);
        StartCoroutine(Flash());
    }

    private System.Collections.IEnumerator Flash()
    {
        var baseIntensity = sun.intensity;
        sun.intensity = Mathf.Max(baseIntensity, 1.8f);
        yield return new WaitForSeconds(0.08f);
        sun.intensity = baseIntensity;
        yield return new WaitForSeconds(0.12f);
        sun.intensity = Mathf.Max(baseIntensity, 1.2f);
        yield return new WaitForSeconds(0.06f);
        sun.intensity = baseIntensity;
    }

    private void ApplyStorm(float t)
    {
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientIntensity = Mathf.Lerp(originalAmbientIntensity, 0.45f, t);
        if (sun != null)
            sun.color = Color.Lerp(new Color(1f, 0.91f, 0.76f), new Color(0.52f, 0.63f, 0.82f), t);
        RenderSettings.ambientLight = Color.Lerp(clearAmbient, stormAmbient, t);
        if (sun != null) sun.intensity = Mathf.Lerp(clearSunIntensity, stormSunIntensity, t);
        if (hasSkyColor) skyMaterial.SetColor("_SkyTint", Color.Lerp(originalSkyColor, stormAmbient, t));
        if (skyMaterial != null && skyMaterial.HasProperty("_Exposure"))
            skyMaterial.SetFloat("_Exposure", Mathf.Lerp(originalSkyExposure, 0.25f, t));
        SetRain(Mathf.SmoothStep(0f, 1f, t));
        if (windDebris != null)
        {
            var emission = windDebris.emission;
            emission.rateOverTime = Mathf.Lerp(0f, 18f, t);
            if (t > 0.15f && !windDebris.isPlaying) windDebris.Play();
        }
    }

    private void ApplyDawn(float t)
    {
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientIntensity = Mathf.Lerp(0.45f, originalAmbientIntensity, t);
        if (sun != null)
            sun.color = Color.Lerp(new Color(0.52f, 0.63f, 0.82f), new Color(1f, 0.72f, 0.48f), t);
        RenderSettings.ambientLight = Color.Lerp(stormAmbient, dawnAmbient, t);
        if (sun != null) sun.intensity = Mathf.Lerp(stormSunIntensity, dawnSunIntensity, t);
        if (hasSkyColor) skyMaterial.SetColor("_SkyTint", Color.Lerp(stormAmbient, dawnAmbient, t));
        if (skyMaterial != null && skyMaterial.HasProperty("_Exposure"))
            skyMaterial.SetFloat("_Exposure", Mathf.Lerp(0.25f, originalSkyExposure, t));
        SetRain(1f - t);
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
        RenderSettings.ambientLight = Color.Lerp(stormAmbient, clearAmbient, t);
        if (sun != null) sun.intensity = Mathf.Lerp(stormSunIntensity, clearSunIntensity, t);
        if (sun != null) sun.color = Color.Lerp(new Color(0.52f, 0.63f, 0.82f), originalSunColor, t);
        if (hasSkyColor) skyMaterial.SetColor("_SkyTint", Color.Lerp(stormAmbient, originalSkyColor, t));
        if (skyMaterial != null && skyMaterial.HasProperty("_Exposure"))
            skyMaterial.SetFloat("_Exposure", originalSkyExposure);
    }

    private void SetRain(float intensity)
    {
        if (rain == null) return;
        var emission = rain.emission;
        emission.rateOverTime = Mathf.Lerp(0f, 420f, intensity);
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
