using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.XR;

/// <summary>Mouse fallback for testing the world-space menu in Editor without an XR pointer.</summary>
public sealed class EditorWorldMenuMouse : MonoBehaviour
{
    [SerializeField] private Camera viewCamera;
    [SerializeField] private GraphicRaycaster raycaster;
    [SerializeField] private Canvas canvas;

    private void Awake()
    {
        if (viewCamera == null) viewCamera = Camera.main;
        if (raycaster == null) raycaster = GetComponent<GraphicRaycaster>();
        if (canvas == null) canvas = GetComponent<Canvas>();
    }

    private void Update()
    {
        if (viewCamera == null || raycaster == null || canvas == null || Mouse.current == null || EventSystem.current == null)
            return;
        if (!Mouse.current.leftButton.wasPressedThisFrame)
            return;

        // Desktop crosshair/PC mode is handled by DesktopUiRaycaster; this legacy fallback only
        // runs when the desktop input mode is not present (e.g. old scenes).
        if (DesktopInputMode.Instance != null)
            return;

        var ray = viewCamera.ScreenPointToRay(Mouse.current.position.ReadValue());
        var eventData = new PointerEventData(EventSystem.current);
        eventData.position = Mouse.current.position.ReadValue();
        var results = new System.Collections.Generic.List<RaycastResult>();
        raycaster.Raycast(eventData, results);
        if (results.Count > 0)
        {
            Button button = null;
            foreach (var result in results)
            {
                button = result.gameObject.GetComponentInParent<Button>();
                if (button != null && button.interactable) break;
                button = null;
            }

            if (button != null)
            {
                button.onClick.Invoke();
                Debug.Log($"[WorldMenu] Click -> {button.name}");
            }
            else Debug.Log($"[WorldMenu] Hit UI but no button at {eventData.position}.");
        }
        else Debug.Log($"[WorldMenu] No UI hit at {eventData.position}.");
    }
}
