using UnityEngine;

[RequireComponent(typeof(Collider))]
public sealed class PlantCareZone : MonoBehaviour
{
    [SerializeField] private PlantStress plant;
    [SerializeField] private PlantCareType careType;
    [SerializeField, Range(0f, 100f)] private float stressReduction = 30f;

    private void Reset() => GetComponent<Collider>().isTrigger = true;

    private void OnTriggerEnter(Collider other)
    {
        var food = other.GetComponentInParent<FeedableFood>();
        if (food == null)
            return;

        if (plant != null)
        plant.ApplyCare(careType, stressReduction / 30f);

        if (careType == PlantCareType.Feed)
            Destroy(food.gameObject);
    }

    private void OnTriggerStay(Collider other)
    {
        if (careType != PlantCareType.Water || other.GetComponentInParent<WaterDrop>() == null || plant == null)
            return;
        plant.ApplyCare(PlantCareType.Water, Time.deltaTime);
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
