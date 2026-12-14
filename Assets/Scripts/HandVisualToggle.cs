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

    private void Awake()
    {
        // Hidden until the runtime reports actual hand tracking (Editor simulator included).
        Apply(ref leftVisible, leftHandVisual, false);
        Apply(ref rightVisible, rightHandVisual, false);
    }

    // Visual-only: shows the hands while the headset reports hand tracking (visible hands) and hides
    // them when controllers are used. No interaction logic here; the rig keeps its controller interactors.
    private void Update()
    {
        var hands = HasHand(XRNode.LeftHand) || HasHand(XRNode.RightHand);
        if (hands != handsOn)
        {
            handsOn = hands;
            Debug.Log($"[Hands] Hands mode {(hands ? "ON" : "OFF")}.");
        }

        Apply(ref leftVisible, leftHandVisual, hands);
        Apply(ref rightVisible, rightHandVisual, hands);

        // Controller models are shown when they are tracked and the player is not in hands mode.
        Apply(ref leftControllerVisible, leftControllerVisual, !hands && HasController(XRNode.LeftHand));
        Apply(ref rightControllerVisible, rightControllerVisual, !hands && HasController(XRNode.RightHand));
    }

    private bool? leftControllerVisible;
    private bool? rightControllerVisible;

    private bool HasHand(XRNode node)
    {
        devices.Clear();
        SubsystemManager.GetDevices(devices);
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
