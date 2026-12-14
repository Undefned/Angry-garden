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
        var instance = FindAnyObjectByType<DesktopUiRaycaster>();
        if (instance == null)
            return false;
        if (instance.viewCamera == null) instance.viewCamera = Camera.main;
        if (instance.viewCamera == null)
        {
            Debug.Log("[DesktopUI] Нет камеры (viewCamera) — клик невозможен.");
            return false;
        }

        var center = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
        var button = instance.FindButton(center);
        if (button == null)
        {
            Debug.Log($"[DesktopUI] Клик в центре {center}: кнопки под точкой нет.");
            return false;
        }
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
        var canvasesChecked = 0;
        var buttonsChecked = 0;
        Button nearest = null;
        var nearestScore = float.MaxValue;

        foreach (var canvas in canvases)
        {
            if (canvas.renderMode == RenderMode.ScreenSpaceOverlay) continue;
            if (!canvas.isActiveAndEnabled) continue;
            canvasesChecked++;

            if (viewCamera == null) continue;
            var ray = viewCamera.ScreenPointToRay(screenPosition);
            foreach (var button in canvas.GetComponentsInChildren<Button>(true))
            {
                buttonsChecked++;
                if (!button.interactable || !button.gameObject.activeInHierarchy) continue;
                if (button.transform is not RectTransform rect) continue;

                var group = button.GetComponentInParent<CanvasGroup>();
                if (group != null && (!group.interactable || !group.blocksRaycasts)) continue;

                var plane = new Plane(rect.forward, rect.position);
                if (!plane.Raycast(ray, out var distance) || distance <= 0f) continue;
                if (Vector3.Dot(ray.direction, rect.forward) >= 0f) continue; // back side of the canvas

                var local = rect.InverseTransformPoint(ray.GetPoint(distance));
                var point = new Vector2(local.x, local.y);
                if (rect.rect.Contains(point))
                {
                    if (distance < bestDistance)
                    {
                        bestDistance = distance;
                        best = button;
                    }
                    continue;
                }

                // Remember the closest miss for diagnostics (distance to the button rectangle, local units).
                var dx = Mathf.Max(rect.rect.xMin - point.x, 0f, point.x - rect.rect.xMax);
                var dy = Mathf.Max(rect.rect.yMin - point.y, 0f, point.y - rect.rect.yMax);
                var score = dx * dx + dy * dy;
                if (score < nearestScore)
                {
                    nearestScore = score;
                    nearest = button;
                }
            }
        }

        if (best == null)
        {
            var nearestText = nearest != null
                ? $"ближайшая '{nearest.name}' на {Mathf.Sqrt(nearestScore):0.0} ед. в стороне"
                : "ни одна кнопка не попадает в луч (позади/вне плоскости)";
            Debug.Log($"[DesktopUI] Промах: канвасов {canvasesChecked}, кнопок {buttonsChecked}, {nearestText}.");
        }

        return best;
    }
}
