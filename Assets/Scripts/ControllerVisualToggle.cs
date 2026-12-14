using UnityEngine;
using UnityEngine.XR;

/// <summary>
/// Visual-only helper for the Quest controller models: keeps them visible while the device is
/// reported by XR and disables them otherwise (e.g. when the player switches to hand tracking).
/// </summary>
public sealed class ControllerVisualToggle : MonoBehaviour
{
    [SerializeField] private GameObject leftControllerVisual;
    [SerializeField] private GameObject rightControllerVisual;

    private bool leftVisible;
    private bool rightVisible;

    private void Awake()
    {
        SetVisible(ref leftVisible, leftControllerVisual, false);
        SetVisible(ref rightVisible, rightControllerVisual, false);
    }

    private void Update()
    {
        SetVisible(ref leftVisible, leftControllerVisual, IsPresent(XRNode.LeftHand));
        SetVisible(ref rightVisible, rightControllerVisual, IsPresent(XRNode.RightHand));
    }

    private static bool IsPresent(XRNode node)
    {
        var device = InputDevices.GetDeviceAtXRNode(node);
        return device.isValid && (device.characteristics & InputDeviceCharacteristics.Controller) != 0;
    }

    private static void SetVisible(ref bool state, GameObject visual, bool visible)
    {
        if (visual == null || state == visible)
            return;
        state = visible;
        visual.SetActive(visible);
    }
}
