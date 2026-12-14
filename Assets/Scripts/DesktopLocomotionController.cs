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
    [SerializeField] private float moveSpeed = 2.5f;

    private void Update()
    {
        if (UnityEngine.XR.XRSettings.isDeviceActive || moveProvider == null)
            return;

        var keyboard = Keyboard.current;
        if (keyboard == null)
            return;

        // Desktop walking mirrors the left stick: relative to the head direction, on the floor.
        var x = (keyboard.dKey.isPressed ? 1f : 0f) - (keyboard.aKey.isPressed ? 1f : 0f);
        var y = (keyboard.wKey.isPressed ? 1f : 0f) - (keyboard.sKey.isPressed ? 1f : 0f);
        var input = new Vector2(x, y);
        if (input.sqrMagnitude > 1f)
            input.Normalize();

        var camera = moveProvider.forwardSource;
        if (camera == null)
            return;

        var forward = Vector3.ProjectOnPlane(camera.forward, Vector3.up).normalized;
        var right = Vector3.ProjectOnPlane(camera.right, Vector3.up).normalized;
        var direction = right * input.x + forward * input.y;

        // Feed the provider's own input so gravity/step handling stays identical to the headset.
        var move = moveProvider.leftHandMoveInput;
        move.manualValue = input;
        moveProvider.leftHandMoveInput = move;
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
