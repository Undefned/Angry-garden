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
    [SerializeField] private float pullAngle = 50f;
    [Tooltip("Ось вращения рычага в локальных координатах объекта (Y = третья ось; знак меняется знаком pullAngle).")]
    [SerializeField] private Vector3 pullAxisLocal = Vector3.up;

    [Header("Лампа")]
    [SerializeField] private Color lampColor = new(1f, 0.84f, 0.62f);
    [SerializeField] private float lampIntensity = 6f;
    [SerializeField] private float lampRange = 10f;

    private PlantStress neonPlant;
    private Light lampLight;
    private Quaternion restLocalRotation;
    private float lampTimer;
    private bool lampOn;
    private float pull; // 0 = rest, 1 = pulled
    private bool ready;

    public bool LampOn => lampOn;
    public float LampSecondsLeft => lampOn ? lampTimer : 0f;
    public float LampDuration => lampDuration;
    public float NeonCarePerSecond => neonCarePerSecond;
    public float LampIntensity => lampIntensity;
    public float PullAngle => pullAngle;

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
        lampOn = true;
        lampTimer = lampDuration;
        if (lampLight != null)
        {
            lampLight.enabled = true;
            lampLight.intensity = lampIntensity;
        }
        Debug.Log($"[Lamp] Рычаг дёрнут: лампа включена на {lampDuration:0} с.");
    }

    // ---- debug console hooks -------------------------------------------

    public void SetLamp(bool value)
    {
        lampOn = value;
        if (value && lampTimer <= 0f) lampTimer = lampDuration;
        if (lampLight != null) lampLight.enabled = value;
    }

    public void SetDuration(float seconds) => lampDuration = Mathf.Max(0.1f, seconds);
    public void SetNeonCare(float percentPerSecond) => neonCarePerSecond = Mathf.Max(0f, percentPerSecond);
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
                neonPlant.ReduceStress(neonCarePerSecond * Time.deltaTime);
            // Subtle warm flicker, like a real filament lamp in a storm.
            if (lampLight != null)
                lampLight.intensity = lampIntensity * (0.92f + 0.08f * Mathf.PerlinNoise(Time.time * 11f, 3.7f));
            if (lampTimer <= 0f)
            {
                lampOn = false;
                if (lampLight != null) lampLight.enabled = false;
                Debug.Log("[Lamp] Лампа погасла, рычаг возвращается.");
            }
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
