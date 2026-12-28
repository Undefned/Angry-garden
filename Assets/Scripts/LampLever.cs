using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Wall lever SW_MainLight: pull it (grab in VR, click in desktop) and the ceiling pendant lamp
/// (Pendant | Diffuser) lights up for lampDuration seconds; the lever returns back when the lamp
/// goes out. While the lamp is on it lowers the Neon flower's stress. Pulling again while the lamp
/// is already on is ignored.
/// </summary>
public sealed class LampLever : MonoBehaviour
{
    [SerializeField] private float lampDuration = 10f;
    [SerializeField] private float neonCarePerSecond = 12f;
    [Header("По сложности: Лёгкая / Средняя / Тяжёлая")]
    [Tooltip("Успокоение неонового цветка, % стресса в секунду, пока лампа горит.")]
    [SerializeField] private float[] neonCareByDifficulty = { 10f, 7f, 5.5f };
    [Tooltip("Пауза после того, как лампа погасла, прежде чем рычаг можно дёрнуть снова, с.")]
    [SerializeField] private float[] cooldownByDifficulty = { 8f, 14f, 20f };
    [SerializeField] private float pullAngle = 50f;
    [Tooltip("Ось вращения рычага в локальных координатах объекта (Y = третья ось; знак меняется знаком pullAngle).")]
    [SerializeField] private Vector3 pullAxisLocal = Vector3.up;

    [Header("Лампа")]
    [SerializeField] private Color lampColor = new(1f, 0.84f, 0.62f);
    [SerializeField] private float lampIntensity = 6f;
    [SerializeField] private float lampRange = 10f;

    [Header("Случайное мерцание (чисто атмосфера: на успокоение не влияет)")]
    [Tooltip("Пауза между случайными проседаниями яркости, с (от / до).")]
    [SerializeField] private float flickerMinInterval = 3f;
    [SerializeField] private float flickerMaxInterval = 8f;
    [SerializeField] private float flickerMinDuration = 0.08f;
    [SerializeField] private float flickerMaxDuration = 0.45f;
    [Tooltip("Насколько сильно проседает яркость в худшем случае (0..1).")]
    [SerializeField, Range(0f, 1f)] private float flickerMaxDip = 0.85f;

    private float nextFlickerTime;
    private float flickerEndTime;
    private float flickerDip;

    private PlantStress neonPlant;
    private Light lampLight;
    private Quaternion restLocalRotation;
    private float lampTimer;
    private float cooldownTimer;
    private bool lampOn;
    private float pull; // 0 = rest, 1 = pulled
    private bool ready;
    private float neonCareOverride = -1f;
    private float cooldownOverride = -1f;

    public bool LampOn => lampOn;
    public float LampSecondsLeft => lampOn ? lampTimer : 0f;
    public float LampDuration => lampDuration;
    public float NeonCarePerSecond => neonCareOverride >= 0f ? neonCareOverride : PickByDifficulty(neonCareByDifficulty, neonCarePerSecond);
    public float LampIntensity => lampIntensity;
    public float PullAngle => pullAngle;
    public float LampCooldownNow => cooldownOverride >= 0f ? cooldownOverride : PickByDifficulty(cooldownByDifficulty, 0f);
    public float CooldownLeft => cooldownTimer;

    private static float PickByDifficulty(float[] values, float fallback)
    {
        if (values == null || values.Length == 0) return fallback;
        var game = GreenhouseGameManager.Instance;
        var index = Mathf.Clamp((int)(game != null ? game.Difficulty : GameDifficulty.Normal), 0, values.Length - 1);
        return values[index];
    }

    public void Init(PlantStress plant, Transform lampObject)
    {
        neonPlant = plant;

        if (lampObject != null)
        {
            lampLight = lampObject.GetComponentInChildren<Light>(true);
            if (lampLight == null) lampLight = lampObject.gameObject.AddComponent<Light>();
            // The prefab ships with an area (Rectangle) light, which URP does not render as a lamp:
            // switch it to a regular point light at the same place.
            lampLight.type = LightType.Point;
            lampLight.color = lampColor;
            lampLight.intensity = lampIntensity;
            lampLight.range = lampRange;
            lampLight.shadows = LightShadows.None;
            lampLight.enabled = false;
        }

        GardenUtil.DetachToRoot(transform);
        restLocalRotation = transform.localRotation;
        GardenUtil.AddBoxColliderFromRenderers(gameObject);
        GardenUtil.EnsureRigidbody(gameObject, true, 1f);
        var grab = GardenUtil.EnsureGrab(gameObject);
        grab.trackPosition = false;
        grab.trackRotation = false;
        grab.throwOnDetach = false;
        grab.selectEntered.AddListener(OnGrabbed);

        ready = true;
        Debug.Log($"[Lamp] Рычаг '{GardenUtil.PathOf(transform)}' готов: лампа={(lampObject != null ? GardenUtil.PathOf(lampObject) : "НЕ НАЙДЕНА")} light={(lampLight != null ? GardenUtil.PathOf(lampLight.transform) : "нет")} bounds={GardenUtil.DescribeBounds(transform)}.");
    }

    private void OnGrabbed(SelectEnterEventArgs args) => Activate();

    public void Activate()
    {
        if (!ready) return;
        var game = GreenhouseGameManager.Instance;
        if (game != null && !game.IsRunning)
        {
            Debug.Log("[Lamp] Рычаг: раунд не идёт.");
            return;
        }
        if (lampOn)
        {
            Debug.Log("[Lamp] Лампа уже горит.");
            return;
        }
        if (cooldownTimer > 0f)
        {
            Debug.Log($"[Lamp] Лампа остывает: осталось {cooldownTimer:0.0} с.");
            return;
        }
        lampOn = true;
        lampTimer = lampDuration;
        nextFlickerTime = Time.time + Random.Range(flickerMinInterval, flickerMaxInterval);
        flickerEndTime = 0f;
        if (lampLight != null)
        {
            lampLight.enabled = true;
            lampLight.intensity = lampIntensity;
        }
        Debug.Log($"[Lamp] Рычаг дёрнут: лампа включена на {lampDuration:0} с (успокоение {NeonCarePerSecond:0.#}%/с).");
    }

    // ---- debug console hooks -------------------------------------------

    public void SetLamp(bool value)
    {
        lampOn = value;
        if (value && lampTimer <= 0f) lampTimer = lampDuration;
        if (lampLight != null) lampLight.enabled = value;
    }

    public void SetDuration(float seconds) => lampDuration = Mathf.Max(0.1f, seconds);
    public void SetNeonCare(float percentPerSecond) => neonCareOverride = Mathf.Max(0f, percentPerSecond);
    public void SetCooldown(float seconds) => cooldownOverride = seconds < 0f ? -1f : seconds;
    public void SetPullAngle(float degrees) => pullAngle = degrees;
    public void SetIntensity(float intensity)
    {
        lampIntensity = Mathf.Max(0f, intensity);
        if (lampLight != null) lampLight.intensity = lampIntensity;
    }

    public void SetLampColor(float r, float g, float b)
    {
        lampColor = new Color(r, g, b);
        if (lampLight != null) lampLight.color = lampColor;
    }

    private void Update()
    {
        if (!ready) return;
        var game = GreenhouseGameManager.Instance;
        var running = game != null && game.IsRunning;

        if (!running)
        {
            cooldownTimer = 0f;
            if (lampOn)
            {
                lampOn = false;
                if (lampLight != null) lampLight.enabled = false;
            }
        }
        else if (lampOn)
        {
            lampTimer -= Time.deltaTime;
            if (neonPlant != null && neonPlant.IsGameRunning)
                neonPlant.ReduceStress(NeonCarePerSecond * Time.deltaTime);
            // Subtle warm flicker, like a real filament lamp in a storm, plus occasional random
            // dips. This is visual only: the care rate above does not depend on the flicker.
            if (lampLight != null)
            {
                var flicker = 0.92f + 0.08f * Mathf.PerlinNoise(Time.time * 11f, 3.7f);
                if (Time.time >= nextFlickerTime)
                {
                    flickerEndTime = Time.time + Random.Range(flickerMinDuration, flickerMaxDuration);
                    nextFlickerTime = flickerEndTime + Random.Range(flickerMinInterval, flickerMaxInterval);
                    flickerDip = Random.Range(0.35f, 1f);
                }
                if (Time.time < flickerEndTime)
                {
                    var wobble = 0.45f + 0.55f * Mathf.PerlinNoise(Time.time * 47f, 1.7f);
                    flicker *= 1f - flickerMaxDip * flickerDip * wobble;
                }
                lampLight.intensity = lampIntensity * flicker;
            }
            if (lampTimer <= 0f)
            {
                lampOn = false;
                flickerEndTime = 0f;
                if (lampLight != null) lampLight.enabled = false;
                cooldownTimer = LampCooldownNow;
                Debug.Log($"[Lamp] Лампа погасла, рычаг возвращается. Перезарядка {cooldownTimer:0.#} с.");
            }
        }
        else if (cooldownTimer > 0f)
        {
            cooldownTimer = Mathf.Max(0f, cooldownTimer - Time.deltaTime);
            if (cooldownTimer <= 0f) Debug.Log("[Lamp] Лампа остыла — рычаг можно дёрнуть снова.");
        }

        var target = lampOn ? 1f : 0f;
        var speed = lampOn ? 4f : 2f;
        if (!Mathf.Approximately(pull, target))
        {
            pull = Mathf.MoveTowards(pull, target, Time.unscaledDeltaTime * speed);
            transform.localRotation = restLocalRotation * Quaternion.AngleAxis(pullAngle * pull, pullAxisLocal);
        }
    }

    private void OnDestroy()
    {
        var grab = GetComponent<XRGrabInteractable>();
        if (grab != null) grab.selectEntered.RemoveListener(OnGrabbed);
    }
}
