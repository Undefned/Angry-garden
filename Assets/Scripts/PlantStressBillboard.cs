using UnityEngine;
using UnityEngine.UI;

public sealed class PlantStressBillboard : MonoBehaviour
{
    [SerializeField] private PlantStress plant;
    [SerializeField] private Image fill;
    [SerializeField] private Text percent;
    [SerializeField] private bool faceCamera = true;
    private Camera viewCamera;

    private void Start()
    {
        if (plant == null) plant = GetComponentInParent<PlantStress>();
        viewCamera = Camera.main;
    }

    private void LateUpdate()
    {
        if (plant == null) return;
        var normalized = plant.Stress / 100f;
        if (fill != null)
        {
            fill.fillAmount = normalized;
            fill.color = Color.Lerp(new Color(0.1f, 0.9f, 0.25f), new Color(1f, 0.1f, 0.05f), normalized);
        }
        if (percent != null) percent.text = $"{Mathf.RoundToInt(plant.Stress)}%";
        if (faceCamera && viewCamera != null)
            transform.rotation = Quaternion.LookRotation(transform.position - viewCamera.transform.position);
    }
}
