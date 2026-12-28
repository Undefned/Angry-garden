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

    public PlantStress Plant => plant;
    public PlantCareType CareType => careType;
    public float StressReduction => stressReduction;
    public float WaterReductionPerDrop => waterReductionPerDrop;

    public void SetStressReduction(float value) => stressReduction = Mathf.Clamp(value, 0f, 100f);
    public void SetWaterReduction(float value) => waterReductionPerDrop = Mathf.Clamp(value, 0f, 100f);

    private void Reset() => GetComponent<Collider>().isTrigger = true;

    private void OnTriggerEnter(Collider other)
    {
        if (plant == null || !plant.IsGameRunning) return;

        if (careType == PlantCareType.Feed)
        {
            var food = other.GetComponentInParent<FeedableFood>();
            if (food == null) return;
            plant.ReduceStress(stressReduction);
            Debug.Log($"[Care] {plant.name}: кормление, стресс {plant.Stress:0}%.");
            if (GardenRuntime.Flytrap != null) GardenRuntime.Flytrap.PlayChew();
            Destroy(food.gameObject);
            return;
        }

        if (careType == PlantCareType.Water)
        {
            var drop = other.GetComponentInParent<WaterDrop>();
            if (drop == null) return;
            plant.ReduceStress(waterReductionPerDrop);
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
