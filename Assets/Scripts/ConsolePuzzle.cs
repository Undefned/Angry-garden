using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Placeholder "console" for the Neon Flower: one calming button at a time among several.
/// Pressing the calming button reduces stress; pressing a wrong one adds stress.
/// Works with XR hands/controllers (trigger) and desktop via mouse click ray.
/// </summary>
public sealed class ConsolePuzzle : MonoBehaviour
{
    [SerializeField] private PlantStress plant;
    [SerializeField] private ConsoleButton[] buttons;
    [SerializeField] private float calmReduction = 15f;
    [SerializeField] private float wrongPenalty = 5f;

    private int calmingIndex;
    private Camera viewCamera;
    private RaycastHit[] hits = new RaycastHit[8];

    private void Start()
    {
        if (plant == null) plant = GetComponentInParent<PlantStress>();
        if (buttons == null || buttons.Length == 0)
            buttons = GetComponentsInChildren<ConsoleButton>(true);
        for (var i = 0; i < buttons.Length; i++)
            if (buttons[i] != null)
                buttons[i].Setup(this, i, buttons[i].GetComponentInChildren<Renderer>());
        PickCalming();
    }

    private void Update()
    {
        // Desktop: LMB ray press while playing (VR uses XR poke/trigger colliders via OnTriggerEnter).
        if (!DesktopInputMode.IsDesktopMode || plant == null || !plant.IsGameRunning) return;
        var mouse = UnityEngine.InputSystem.Mouse.current;
        if (mouse == null || !mouse.leftButton.wasPressedThisFrame) return;
        if (viewCamera == null) viewCamera = Camera.main;
        if (viewCamera == null) return;

        // Crosshair ray from screen center, then free cursor is not used while playing.
        var ray = viewCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        var count = Physics.RaycastNonAlloc(ray, hits, 10f);
        for (var i = 0; i < count; i++)
        {
            var button = hits[i].collider.GetComponentInParent<ConsoleButton>();
            if (button != null)
            {
                Press(button);
                return;
            }
        }
    }

    public void Press(ConsoleButton button)
    {
        if (button == null || plant == null) return;
        if (button.ButtonIndex == calmingIndex)
        {
            plant.ApplyCare(PlantCareType.Console, calmReduction / 30f);
            Debug.Log($"[Console] Calming button {button.ButtonIndex} pressed. Flower stress {plant.Stress:0}%.");
        }
        else
        {
            plant.ResetStress(Mathf.Clamp(plant.Stress + wrongPenalty, 0f, 100f));
            Debug.Log($"[Console] Wrong button {button.ButtonIndex}. Flower stress {plant.Stress:0}%.");
        }

        PickCalming();
    }

    private void PickCalming()
    {
        if (buttons == null || buttons.Length == 0) return;
        calmingIndex = Random.Range(0, buttons.Length);
        for (var i = 0; i < buttons.Length; i++)
            buttons[i]?.SetCalming(i == calmingIndex);
    }
}
