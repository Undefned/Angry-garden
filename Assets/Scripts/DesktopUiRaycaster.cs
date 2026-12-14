using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Desktop clicks on the world-space UI.
/// - In menu / pause / results: the free mouse cursor clicks buttons (the pointer is a ray from
///   the gameplay camera through the cursor position; buttons are checked by their rect on the
///   camera-facing canvas plane, so it works regardless of GraphicRaycaster setup).
/// - While playing: the center dot clicks the button under it.
/// Disabled in the VR controller path and on a real headset.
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
        if (!DesktopInputMode.IsDesktopMode || Mouse.current == null)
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

        // While playing the point is on the crosshair; in menus pause/results the cursor is used.
        var button = FindButton(screenPosition);
        if (button == null)
            return;
        Debug.Log($"[DesktopUI] Click -> {button.name}");
        button.onClick.Invoke();
    }

    private Button FindButton(Vector2 screenPosition)
    {
        canvases.Clear();
        canvases.AddRange(FindObjectsByType<Canvas>(FindObjectsInactive.Exclude));

        var best = (Button)null;
        var bestDistance = float.MaxValue;

        foreach (var canvas in canvases)
        {
            if (canvas.renderMode == RenderMode.ScreenSpaceOverlay) continue;
            if (!canvas.isActiveAndEnabled) continue;

            var ray = viewCamera.ScreenPointToRay(screenPosition);
            foreach (var button in canvas.GetComponentsInChildren<Button>(true))
            {
                if (!button.interactable || !button.gameObject.activeInHierarchy) continue;
                if (button.GetComponentInParent<CanvasGroup>() is { blocksRaycasts: false }) continue;

                var rect = button.transform as RectTransform;
                if (rect == null) continue;

                var plane = new Plane(rect.forward, rect.position);
                if (!plane.Raycast(ray, out var distance) || distance <= 0f) continue;
                if (Vector3.Dot(ray.direction, rect.forward) >= 0f) continue; // back side

                var local = rect.InverseTransformPoint(ray.GetPoint(distance));
                if (!rect.rect.Contains(new Vector2(local.x, local.y))) continue;

                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = button;
                }
            }
        }

        return best;
    }
}
