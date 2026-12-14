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
    private bool missLogged;

    private void Awake()
    {
        if (viewCamera == null) viewCamera = Camera.main;
    }

    private void Start()
    {
        if (viewCamera == null) viewCamera = ResolveViewCamera();
        Debug.Log($"[DesktopUI] Старт. viewCamera={(viewCamera != null ? viewCamera.name + " @" + viewCamera.transform.position.ToString("F2") : "NULL")} screen={Screen.width}x{Screen.height}");
        LogCameraSetup();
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

    /// <summary>One-line camera/canvas report at start.</summary>
    private void LogCameraSetup()
    {
        if (viewCamera == null) return;
        Debug.Log($"[DesktopUI] Камера '{viewCamera.name}' en={viewCamera.enabled} pos={viewCamera.transform.position.ToString("F2")} fwd={viewCamera.transform.forward.ToString("F2")} fov={viewCamera.fieldOfView} px={viewCamera.pixelRect}");
        foreach (var canvas in FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            var rt = canvas.transform as RectTransform;
            Debug.Log($"[DesktopUI] Canvas '{canvas.name}' mode={canvas.renderMode} actH={canvas.gameObject.activeInHierarchy} worldCam={(canvas.worldCamera != null ? canvas.worldCamera.name : "NULL")} wpos={canvas.transform.position.ToString("F2")} lossy={canvas.transform.lossyScale.ToString("F4")} rect={(rt != null ? rt.rect.ToString() : "-")}");
        }
    }

    private static Camera ResolveViewCamera()
    {
        var cam = Camera.main;
        if (cam != null && cam.isActiveAndEnabled) return cam;
        foreach (var c in FindObjectsByType<Camera>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            if (c.enabled && c.gameObject.activeInHierarchy) return c;
        return null;
    }

    /// <summary>Clicks the UI button under the center of the screen. Returns true if a button was clicked.</summary>
    public static bool TryClickCenter(EventSystem eventSystem)
    {
        var instance = FindAnyObjectByType<DesktopUiRaycaster>();
        if (instance == null)
            return false;
        if (instance.viewCamera == null) instance.viewCamera = ResolveViewCamera();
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
            if (!instance.missLogged)
            {
                instance.missLogged = true;
                instance.LogMiss(center);
            }
            return false;
        }
        instance.missLogged = false;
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

            if (viewCamera == null) continue;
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

    /// <summary>Diagnostics: why the center ray misses every button (logged once per run).</summary>
    private void LogMiss(Vector2 center)
    {
        var ray = viewCamera.ScreenPointToRay(center);
        Debug.Log($"[DesktopUI] Камера '{viewCamera.name}' en={viewCamera.enabled} pos={viewCamera.transform.position.ToString("F2")} fwd={viewCamera.transform.forward.ToString("F2")} fov={viewCamera.fieldOfView} px={viewCamera.pixelRect} ray={ray.origin.ToString("F2")}->{ray.direction.ToString("F2")}");
        foreach (var canvas in canvases)
        {
            var rt = canvas.transform as RectTransform;
            Debug.Log($"[DesktopUI] Canvas '{canvas.name}' mode={canvas.renderMode} en={canvas.enabled} actH={canvas.gameObject.activeInHierarchy} worldCam={(canvas.worldCamera != null ? canvas.worldCamera.name : "NULL")} wpos={canvas.transform.position.ToString("F2")} lossy={canvas.transform.lossyScale.ToString("F4")} rect={(rt != null ? rt.rect.ToString() : "-")}");
            foreach (var button in canvas.GetComponentsInChildren<Button>(true))
            {
                var rect = button.transform as RectTransform;
                if (rect == null) continue;
                var wp = rect.position;
                var vp = viewCamera.WorldToViewportPoint(wp);
                var sp = viewCamera.WorldToScreenPoint(wp);
                var facing = Vector3.Dot(rect.forward, viewCamera.transform.position - wp) > 0f;
                Debug.Log($"[DesktopUI]  btn '{button.name}' (parent {rect.parent.name}) actH={button.gameObject.activeInHierarchy} inter={button.interactable} wp={wp.ToString("F2")} vp={vp.ToString("F2")} sp={sp.ToString("F0")} facingCam={facing} rect={rect.rect}");
            }
        }
    }
}
