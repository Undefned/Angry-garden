using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Desktop clicks on the world-space UI: always the CENTER of the screen (crosshair dot), never the
/// cursor. Buttons are hit-tested by their rectangle on the camera-facing canvas plane, which is
/// immune to screen-resolution scaling and GraphicRaycaster/EventSystem quirks.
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
        // Camera handles both UI and grab in one place; this component only supplies the hit test.
        if (DesktopLocomotionController.Instance != null)
            return;
        TryClickCenter(EventSystem.current);
    }

    /// <summary>Clicks the UI button under the center of the screen. Returns true if a button was clicked.</summary>
    public static bool TryClickCenter(EventSystem eventSystem)
    {
        var instance = FindFirstObjectByType<DesktopUiRaycaster>();
        if (instance == null)
            return false;
        if (instance.viewCamera == null) instance.viewCamera = Camera.main;
        if (instance.viewCamera == null)
            return false;

        var center = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
        var button = instance.FindButton(center);
        if (button == null)
            return false;
        Debug.Log($"[DesktopUI] Click -> {button.name}");
        button.onClick.Invoke();
        // A UI button always wins over world grab: suppress the grab click in this frame.
        DesktopLocomotionController.SuppressGrabClickThisFrame();
        return true;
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

                var group = button.GetComponentInParent<CanvasGroup>();
                if (group != null && (!group.interactable || !group.blocksRaycasts)) continue;

                var rect = button.transform as RectTransform;
                if (rect == null) continue;

                var plane = new Plane(rect.forward, rect.position);
                if (!plane.Raycast(ray, out var distance) || distance <= 0f) continue;
                if (Vector3.Dot(ray.direction, rect.forward) >= 0f) continue; // back side of the canvas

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
