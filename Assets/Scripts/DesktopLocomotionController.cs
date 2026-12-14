using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning;

/// <summary>
/// Desktop input bridge: drives the XR rig's own locomotion providers with the keyboard, so PC
/// testing moves the player exactly like the headset (same Move/Turn providers, same rig).
/// Inactive while a real XR device is running.
/// </summary>
[DefaultExecutionOrder(100)]
public sealed class DesktopLocomotionController : MonoBehaviour
{
    [SerializeField] private ContinuousMoveProvider moveProvider;
    [SerializeField] private SnapTurnProvider snapTurnProvider;
    [SerializeField] private float snapTurnCooldown = 0.4f;

    private float lastTurnTime;
    private bool logged;

    private void Update()
    {
        // On PC no headset is connected, so XRSettings.isDeviceActive stays false; in the Editor the
        // device simulator (if enabled) fakes controllers through the same providers, so keep out of its way.
        if (UnityEngine.XR.XRSettings.isDeviceActive || SimulatorActive() || moveProvider == null)
            return;

        var keyboard = Keyboard.current;
        if (keyboard == null)
            return;

        if (!logged)
        {
            logged = true;
            Debug.Log("[Locomotion] Клавиатура: WASD — ходьба, Q/E — поворот.");
        }

        // Desktop walking mirrors the left stick: relative to the head direction, on the floor.
        var x = (keyboard.dKey.isPressed ? 1f : 0f) - (keyboard.aKey.isPressed ? 1f : 0f);
        var y = (keyboard.wKey.isPressed ? 1f : 0f) - (keyboard.sKey.isPressed ? 1f : 0f);
        var input = new Vector2(x, y);
        if (input.sqrMagnitude > 1f)
            input.Normalize();

        // Feed the provider's own input so gravity/step handling stays identical to the headset.
        var move = moveProvider.leftHandMoveInput;
        move.manualValue = input;
        moveProvider.leftHandMoveInput = move;

        SnapTurn(keyboard);
    }

    private static bool SimulatorActive()
    {
        var simulator = GameObject.Find("XR Device Simulator");
        return simulator != null && simulator.activeInHierarchy;
    }

    private void SnapTurn(Keyboard keyboard)
    {
        if (snapTurnProvider == null || Time.time - lastTurnTime < snapTurnCooldown)
            return;

        var turn = (keyboard.eKey.isPressed ? 1f : 0f) - (keyboard.qKey.isPressed ? 1f : 0f);
        if (turn == 0f)
            return;

        var camera = moveProvider.forwardSource;
        if (camera == null)
            return;

        // Same snap as the right stick: rotate the rig around the head, not around the floor pivot.
        var origin = moveProvider.GetComponentInParent<Unity.XR.CoreUtils.XROrigin>();
        var head = origin != null && origin.Camera != null ? origin.Camera.transform : camera;
        var pivot = new Vector3(head.position.x, transform.position.y, head.position.z);
        transform.RotateAround(pivot, Vector3.up, snapTurnProvider.turnAmount * Mathf.Sign(turn));
        lastTurnTime = Time.time;
    }

    private void OnDisable()
    {
        if (moveProvider == null)
            return;
        var move = moveProvider.leftHandMoveInput;
        move.manualValue = Vector2.zero;
        moveProvider.leftHandMoveInput = move;
    }
}
