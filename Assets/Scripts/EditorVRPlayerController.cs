using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

/// <summary>Desktop-only fallback so the player rig can be tested without an XR runtime.</summary>
public sealed class EditorVRPlayerController : MonoBehaviour
{
    [SerializeField] private Transform head;
    [SerializeField] private float moveSpeed = 2.5f;
    [SerializeField] private float lookSensitivity = 2f;
    [SerializeField] private float gravity = -9.81f;
    private float pitch;
    private CharacterController characterController;
    private float verticalSpeed;
    private Behaviour simulatedMoveProvider;

    private void Start()
    {
        if (head == null)
            head = GetComponentInChildren<Camera>(true)?.transform;

        characterController = GetComponent<CharacterController>();
        simulatedMoveProvider = GetComponentInChildren<UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement.ContinuousMoveProvider>(true);

        if (head != null)
            pitch = head.localEulerAngles.x;
    }

    private void Update()
    {
        if (head == null)
            return;

        var mouse = Mouse.current;
        var keyboard = Keyboard.current;
        if (mouse == null || keyboard == null)
            return;

        // XR (headset) is driven by XROrigin + ContinuousMoveProvider. On desktop the XR Device
        // Simulator feeds that same provider through simulated controllers, so WASD here is only a
        // fallback for when the simulator is not driving the rig (e.g. plain desktop).
        if (XRSettings.isDeviceActive || simulatedMoveProvider != null && simulatedMoveProvider.enabled)
            return;

        var x = (keyboard.dKey.isPressed ? 1f : 0f) - (keyboard.aKey.isPressed ? 1f : 0f);
        var z = (keyboard.wKey.isPressed ? 1f : 0f) - (keyboard.sKey.isPressed ? 1f : 0f);
        if (x == 0f && z == 0f && characterController != null && characterController.isGrounded)
            return;

        // Follow the player's view direction, keeping locomotion horizontal so looking up
        // does not move the player upward.
        var forward = Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized;
        var right = Vector3.ProjectOnPlane(head.right, Vector3.up).normalized;
        var movement = (right * x + forward * z).normalized;
        if (characterController != null)
        {
            if (characterController.isGrounded && verticalSpeed < 0f)
                verticalSpeed = -1f;
            verticalSpeed += gravity * Time.deltaTime;
            characterController.Move((movement * moveSpeed + Vector3.up * verticalSpeed) * Time.deltaTime);
        }
        else
        {
            transform.position += movement * moveSpeed * Time.deltaTime;
        }
    }

    private void OnGUI()
    {
        // Temporary diagnostic: shows which rig's controller is running and whether OpenXR/Quest is active.
        var text = $"[Desktop] active rig: {name}\nXRSettings.isDeviceActive: {XRSettings.isDeviceActive}\n" +
                   $"loadedDeviceName: {XRSettings.loadedDeviceName}";
        GUI.Label(new Rect(10f, 10f, 600f, 80f), text);
    }
}
