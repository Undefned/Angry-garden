using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

/// <summary>
/// Shows the official Quest controller models on the XR controllers, and swaps them for
/// hand meshes when the player puts the controllers down and uses hands.
/// Visual-only: no interaction logic is touched.
/// </summary>
public sealed class HandVisualToggle : MonoBehaviour
{
    [SerializeField] private GameObject leftControllerVisual;
    [SerializeField] private GameObject rightControllerVisual;
    [SerializeField] private GameObject leftHandVisual;
    [SerializeField] private GameObject rightHandVisual;

    private bool handsMode;
    private bool logged;
    private bool leftVisible;
    private bool rightVisible;
    private readonly System.Collections.Generic.List<InputDevice> devices = new();

    private void Awake()
    {
        // Hide the hands until tracking actually reports hand data.
        if (leftHandVisual != null) leftHandVisual.SetActive(false);
        if (rightHandVisual != null) rightHandVisual.SetActive(false);
    }

    private void Update()
    {
        var hands = HasHand(XRNode.LeftHand) || HasHand(XRNode.RightHand);
        if (hands != handsMode)
        {
            handsMode = hands;
            if (leftHandVisual != null) leftHandVisual.SetActive(hands);
            if (rightHandVisual != null) rightHandVisual.SetActive(hands);
            if (!logged) { Debug.Log($"[Hands] Hands mode {(hands ? "ON" : "OFF")}."); logged = true; }
        }

        // Controllers are usually put down in hands mode; keep their models off while not tracked.
        SetVisible(ref leftVisible, leftControllerVisual, !hands || HasController(XRNode.LeftHand));
        SetVisible(ref rightVisible, rightControllerVisual, !hands || HasController(XRNode.RightHand));
    }

    private bool HasHand(XRNode node)
    {
        devices.Clear();
        SubsystemManager.GetDevices(devices);
        foreach (var device in devices)
        {
            if (!device.isValid)
                continue;
            if ((device.characteristics & InputDeviceCharacteristics.HandTracking) == 0)
                continue;
            var isLeft = (device.characteristics & InputDeviceCharacteristics.Left) != 0;
            if ((isLeft && node == XRNode.LeftHand) || (!isLeft && node == XRNode.RightHand))
                return true;
        }

        return false;
    }

    private static bool HasController(XRNode node)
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
