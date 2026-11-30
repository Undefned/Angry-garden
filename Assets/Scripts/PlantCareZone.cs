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
            plant.ApplyCare(careType, stressReduction / 18f);

        if (careType == PlantCareType.Feed)
            Destroy(food.gameObject);
    }
}
