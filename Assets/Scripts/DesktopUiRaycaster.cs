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
    [Tooltip("Допуск клика вокруг кнопки в пикселях экрана: центр экрана может быть чуть мимо кнопки.")]
    [SerializeField] private float clickTolerancePixels = 80f;

    private readonly List<Canvas> canvases = new();
    private bool missLogged;

    private void Awake()
    {
        if (viewCamera == null) viewCamera = Camera.main;
    }

    private void Start()
    {
        if (viewCamera == null) viewCamera = ResolveViewCamera();
        LogCameraSetup();

        // Proves whether the center ray reaches the visible canvas at all (one shot at start).
        if (viewCamera != null)
        {
            var center = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            var ray = viewCamera.ScreenPointToRay(center);
            if (Physics.Raycast(ray, out var hit, 30f, ~0, QueryTriggerInteraction.Ignore))
                Debug.Log($"[DesktopUI] Старт: физический луч центра попал в '{hit.collider.name}' (родитель '{hit.collider.transform.parent?.name}') на {hit.distance:0.00} м.");
            else
                Debug.Log("[DesktopUI] Старт: физический луч центра ни во что не попал (иначе UI без коллайдеров).");
            var c = FindButton(center);
            Debug.Log($"[DesktopUI] Старт: кнопка под центром {(c != null ? c.name : "не найдена")}.");
        }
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
        if (viewCamera == null)
        {
            Debug.Log("[DesktopUI] Нет камеры (viewCamera) — клик невозможен.");
            return;
        }
        Debug.Log($"[DesktopUI] Старт. viewCamera={viewCamera.name} screen={Screen.width}x{Screen.height}");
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
                // World-space UI is visible when the ray looks along the canvas forward axis
                // (the World Canvas here has identity rotation and is read from the camera side).
                if (Vector3.Dot(ray.direction, rect.forward) <= 0f) continue;

                var local = rect.InverseTransformPoint(ray.GetPoint(distance));
                var hitRect = rect.rect;
                if (clickTolerancePixels > 0f)
                {
                    var p0 = viewCamera.WorldToScreenPoint(rect.position);
                    var p1 = viewCamera.WorldToScreenPoint(rect.position + rect.up * hitRect.height);
                    var pixelsPerUnit = Vector2.Distance(p0, p1) / Mathf.Max(0.0001f, hitRect.height);
                    if (pixelsPerUnit > 0.0001f)
                    {
                        var tolerance = clickTolerancePixels / pixelsPerUnit;
                        hitRect.xMin -= tolerance;
                        hitRect.xMax += tolerance;
                        hitRect.yMin -= tolerance;
                        hitRect.yMax += tolerance;
                    }
                }
                if (!hitRect.Contains(new Vector2(local.x, local.y))) continue;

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
