using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Desktop input mode helper:
/// - playing: the center dot is the pointer; LMB hits world-space UI through a camera ray;
/// - menu/pause/results: the free mouse cursor clicks UI (same world-space canvases).
/// Disabled when DesktopInputMode is off (VR controllers) or on a real headset.
/// </summary>
public sealed class DesktopUiRaycaster : MonoBehaviour
{
    [SerializeField] private Camera viewCamera;

    private readonly List<Canvas> canvases = new();

    private void Start()
    {
        if (viewCamera == null) viewCamera = Camera.main;
    }

    private void Update()
    {
        if (!DesktopInputMode.IsDesktopMode || Mouse.current == null || EventSystem.current == null)
            return;
        if (!Mouse.current.leftButton.wasPressedThisFrame)
            return;

        if (viewCamera == null) viewCamera = Camera.main;
        if (viewCamera == null)
            return;

        var game = GreenhouseGameManager.Instance;
        var playing = game != null && game.IsRunning && !game.IsPaused;
        var screenPosition = playing
            ? new Vector2(Screen.width * 0.5f, Screen.height * 0.5f)
            : Mouse.current.position.ReadValue();

        var button = FindButton(screenPosition);
        if (button == null)
            return;
        button.onClick.Invoke();
        Debug.Log($"[DesktopUI] Click -> {button.name}");
    }

    private Button FindButton(Vector2 screenPosition)
    {
        canvases.Clear();
        canvases.AddRange(FindObjectsByType<Canvas>(FindObjectsInactive.Exclude));

        foreach (var canvas in canvases)
        {
            if (canvas.renderMode == RenderMode.ScreenSpaceOverlay) continue;
            if (canvas.worldCamera == null) canvas.worldCamera = viewCamera;

            // Build the ray from the gameplay camera through the screen point and test every
            // raycast target on the canvas that this ray hits inside the button rectangle.
            var ray = viewCamera.ScreenPointToRay(screenPosition);
            var buttons = canvas.GetComponentsInChildren<Button>(true);
            Button best = null;
            var bestDistance = float.MaxValue;
            foreach (var button in buttons)
            {
                if (!button.interactable || !button.gameObject.activeInHierarchy) continue;
                var rect = button.transform as RectTransform;
                if (rect == null) continue;
                var plane = new Plane(rect.forward, rect.position);
                if (!plane.Raycast(ray, out var distance) || distance <= 0f) continue;
                var worldPoint = ray.GetPoint(distance);
                var localPoint = rect.InverseTransformPoint(worldPoint);
                var bounds = rect.rect;
                if (!bounds.Contains(new Vector2(localPoint.x, localPoint.y))) continue;
                // The canvas faces the camera (forward points away from the viewer), skip back-side hits.
                if (Vector3.Dot(ray.direction, rect.forward) >= 0f) continue;
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = button;
                }
            }

            if (best != null)
                return best;
        }

        return null;
    }
}
