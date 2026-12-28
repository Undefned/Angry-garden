using UnityEngine;

/// <summary>
/// Trigger zone of a plant's "mouth":
/// - Feed: a caterpillar (FeedableFood) entering the zone is eaten: stress drops once and it is destroyed;
/// - Water: a water drop (WaterDrop) entering the zone is a real hit: stress drops once per drop and
///   the drop is destroyed. Stress never changes while no drop is inside the zone.
/// </summary>
[RequireComponent(typeof(Collider))]
public sealed class PlantCareZone : MonoBehaviour
{
    [SerializeField] private PlantStress plant;
    [SerializeField] private PlantCareType careType;
    [SerializeField, Range(0f, 100f)] private float stressReduction = 30f;
    [SerializeField, Range(0f, 100f)] private float waterReductionPerDrop = 3f;
    [Header("По сложности: Лёгкая / Средняя / Тяжёлая (пусто = общее значение выше)")]
    [SerializeField] private float[] feedReductionByDifficulty = { 30f, 30f, 30f };
    [SerializeField] private float[] waterReductionByDifficulty = { 0.6f, 0.45f, 0.36f };

    private float stressReductionOverride = -1f;
    private float waterReductionOverride = -1f;

    public PlantStress Plant => plant;
    public PlantCareType CareType => careType;
    public float StressReduction => stressReductionOverride >= 0f ? stressReductionOverride : PickByDifficulty(feedReductionByDifficulty, stressReduction);
    public float WaterReductionPerDrop => waterReductionOverride >= 0f ? waterReductionOverride : PickByDifficulty(waterReductionByDifficulty, waterReductionPerDrop);

    public void SetStressReduction(float value)
    {
        stressReductionOverride = Mathf.Clamp(value, 0f, 100f);
        stressReduction = stressReductionOverride;
    }

    public void SetWaterReduction(float value)
    {
        waterReductionOverride = Mathf.Clamp(value, 0f, 100f);
        waterReductionPerDrop = waterReductionOverride;
    }

    private static float PickByDifficulty(float[] values, float fallback)
    {
        if (values == null || values.Length == 0) return fallback;
        var game = GreenhouseGameManager.Instance;
        var index = Mathf.Clamp((int)(game != null ? game.Difficulty : GameDifficulty.Normal), 0, values.Length - 1);
        return values[index];
    }

    private void Reset() => GetComponent<Collider>().isTrigger = true;

    private void OnTriggerEnter(Collider other)
    {
        if (plant == null || !plant.IsGameRunning) return;

        if (careType == PlantCareType.Feed)
        {
            var food = other.GetComponentInParent<FeedableFood>();
            if (food == null) return;
            plant.ReduceStress(StressReduction);
            Debug.Log($"[Care] {plant.name}: кормление -{StressReduction:0.#}%, стресс {plant.Stress:0}%.");
            if (GardenRuntime.Flytrap != null) GardenRuntime.Flytrap.PlayChew();
            Destroy(food.gameObject);
            return;
        }

        if (careType == PlantCareType.Water)
        {
            var drop = other.GetComponentInParent<WaterDrop>();
            if (drop == null) return;
            plant.ReduceStress(WaterReductionPerDrop);
            Destroy(drop.gameObject);
        }
    }
}

public sealed class WaterDrop : MonoBehaviour
{
    private void OnCollisionEnter(Collision collision)
    {
        if (collision.collider.GetComponentInParent<PlantStress>() == null)
            Destroy(gameObject, 1f);
    }
}
