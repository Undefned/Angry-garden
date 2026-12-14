using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

/// <summary>
/// Visual-only: shows the hand meshes while the headset reports hand tracking, and hides them
/// when the player uses controllers. Never touches interaction logic.
/// </summary>
public sealed class HandVisualToggle : MonoBehaviour
{
    [SerializeField] private GameObject leftHandVisual;
    [SerializeField] private GameObject rightHandVisual;
    [SerializeField] private GameObject leftControllerVisual;
    [SerializeField] private GameObject rightControllerVisual;

    private readonly List<InputDevice> devices = new();
    private bool? handsOn;
    private bool? leftVisible;
    private bool? rightVisible;
    private bool? leftControllerVisible;
    private bool? rightControllerVisible;

    private void Awake()
    {
        // Hidden until the runtime reports actual hand tracking (Editor simulator included).
        Apply(ref leftVisible, leftHandVisual, false);
        Apply(ref rightVisible, rightHandVisual, false);
    }

    private void Update()
    {
        var hands = HasHand(XRNode.LeftHand) || HasHand(XRNode.RightHand);
        if (hands != handsOn)
        {
            handsOn = hands;
            Debug.Log($"[Hands] Hands mode {(hands ? "ON" : "OFF")}.");
        }

        // Hands are visible purely when tracked; desktop PC mode hides them too.
        Apply(ref leftVisible, leftHandVisual, hands && !DesktopInputMode.IsDesktopMode);
        Apply(ref rightVisible, rightHandVisual, hands && !DesktopInputMode.IsDesktopMode);

        // Controller models are shown when they are tracked and the player is not in hands mode.
        // Desktop PC mode never shows controllers (crosshair instead).
        var showControllers = !hands && !DesktopInputMode.IsDesktopMode;
        Apply(ref leftControllerVisible, leftControllerVisual, showControllers && HasController(XRNode.LeftHand));
        Apply(ref rightControllerVisible, rightControllerVisual, showControllers && HasController(XRNode.RightHand));
    }

    private bool HasHand(XRNode node)
    {
        devices.Clear();
        InputDevices.GetDevices(devices);
        foreach (var device in devices)
        {
            if (!device.isValid || (device.characteristics & InputDeviceCharacteristics.HandTracking) == 0)
                continue;
            var isLeft = (device.characteristics & InputDeviceCharacteristics.Left) != 0;
            if (isLeft == (node == XRNode.LeftHand))
                return true;
        }

        return false;
    }

    private static bool HasController(XRNode node)
    {
        var device = InputDevices.GetDeviceAtXRNode(node);
        return device.isValid && (device.characteristics & InputDeviceCharacteristics.Controller) != 0;
    }

    private static void Apply(ref bool? state, GameObject visual, bool visible)
    {
        if (visual == null || state == visible)
            return;
        state = visible;
        visual.SetActive(visible);
    }
}
