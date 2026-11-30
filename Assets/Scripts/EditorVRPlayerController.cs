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

    private void Start()
    {
        if (head == null)
            head = GetComponentInChildren<Camera>(true)?.transform;

        characterController = GetComponent<CharacterController>();

        if (head != null)
            pitch = head.localEulerAngles.x;
    }

    private void Update()
    {
        if (head == null)
            return;

        if (XRSettings.isDeviceActive)
            return;

        var mouse = Mouse.current;
        var keyboard = Keyboard.current;
        if (mouse == null || keyboard == null)
            return;

        if (mouse.rightButton.wasPressedThisFrame)
            Cursor.lockState = CursorLockMode.Locked;
        if (keyboard.escapeKey.wasPressedThisFrame || mouse.rightButton.wasReleasedThisFrame)
            Cursor.lockState = CursorLockMode.None;

        if (mouse.rightButton.isPressed)
        {
            var delta = mouse.delta.ReadValue();
            transform.Rotate(Vector3.up, delta.x * lookSensitivity * 0.02f, Space.World);
            pitch = Mathf.Clamp(pitch - delta.y * lookSensitivity * 0.02f, -80f, 80f);
            head.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        var x = (keyboard.dKey.isPressed ? 1f : 0f) - (keyboard.aKey.isPressed ? 1f : 0f);
        var z = (keyboard.wKey.isPressed ? 1f : 0f) - (keyboard.sKey.isPressed ? 1f : 0f);
        // Follow the player's view direction, including mouse-look in the desktop simulator,
        // while keeping locomotion horizontal so looking up does not move the player upward.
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
}
