using UnityEngine;

public sealed class WaterSpawnerButtonRelay : MonoBehaviour
{
    [SerializeField] private WaterSpawner spawner;
    public void SpawnDrop()
    {
        if (spawner != null) spawner.SpawnDrop();
    }
    public void ToggleEmission()
    {
        if (spawner != null) spawner.ToggleEmission();
    }
}
