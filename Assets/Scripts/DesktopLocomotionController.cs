using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;

/// <summary>
/// Desktop PC controls (default in the Editor, optional in a desktop build via the browser console):
/// WASD = move on the floor relative to where you look, mouse = look (yaw + pitch).
/// Moves the player directly, not through the XR providers: those stay untouched for VR controllers
/// and cannot fight with the mouse or block movement. Disabled in the VR controller path or on a
/// real headset.
/// </summary>
[DefaultExecutionOrder(100)]
public sealed class DesktopLocomotionController : MonoBehaviour
{
    [SerializeField] private ContinuousMoveProvider moveProvider;
    [SerializeField] private float moveSpeed = 2.5f;
    [SerializeField] private float lookSensitivity = 0.12f;

    private Transform headTransform;
    private GameObject simulator;
    private CharacterController characterController;
    private float verticalSpeed;
    private float yaw;
    private float pitch;
    private bool lookInitialised;

    private void Awake()
    {
        simulator = GameObject.Find("XR Device Simulator");
        if (simulator != null)
            simulator.SetActive(false);
    }

    private void Start()
    {
        characterController = GetComponent<CharacterController>();
        if (characterController == null)
            characterController = GetComponentInChildren<CharacterController>(true);
        headTransform = ResolveHead();
    }

    private Transform ResolveHead()
    {
        if (moveProvider != null && moveProvider.forwardSource != null)
            return moveProvider.forwardSource;
        var camera = GetComponentInChildren<Camera>(true);
        return camera != null ? camera.transform : null;
    }

    private void Update()
    {
        var desktopMode = DesktopInputMode.IsDesktopMode;
        if (simulator != null && simulator.activeSelf == desktopMode)
            simulator.SetActive(!desktopMode);

        if (!desktopMode || moveProvider == null)
        {
            LockCursor(false);
            return;
        }

        var keyboard = Keyboard.current;
        var mouse = Mouse.current;
        if (keyboard == null || mouse == null)
            return;

        if (headTransform == null) headTransform = ResolveHead();
        if (headTransform != null && !lookInitialised)
        {
            lookInitialised = true;
            yaw = transform.eulerAngles.y;
            pitch = Mathf.DeltaAngle(0f, headTransform.localEulerAngles.x);
        }

        var playing = GreenhouseGameManager.Instance != null &&
                      GreenhouseGameManager.Instance.IsRunning && !GreenhouseGameManager.Instance.IsPaused;
        LockCursor(playing);

        var x = (keyboard.dKey.isPressed ? 1f : 0f) - (keyboard.aKey.isPressed ? 1f : 0f);
        var z = (keyboard.wKey.isPressed ? 1f : 0f) - (keyboard.sKey.isPressed ? 1f : 0f);
        var input = new Vector2(x, z);
        if (input.sqrMagnitude > 1f)
            input.Normalize();

        if (playing)
            Look(mouse);

        // Movement only while playing the round. (Before the round the player only looks around; the
        // mouse cursor is free and clicks the menu directly.)
        if (playing && input.sqrMagnitude > 0.0001f && headTransform != null)
        {
            var forward = Vector3.ProjectOnPlane(headTransform.forward, Vector3.up).normalized;
            var right = Vector3.ProjectOnPlane(headTransform.right, Vector3.up).normalized;
            var direction = right * input.x + forward * input.y;
            Move(direction);
        }
        else if (characterController != null && characterController.isGrounded && verticalSpeed < 0f)
        {
            verticalSpeed = -1f;
        }
    }

    private void Move(Vector3 direction)
    {
        if (characterController != null)
        {
            if (characterController.isGrounded && verticalSpeed < 0f)
                verticalSpeed = -1f;
            verticalSpeed += -9.81f * Time.deltaTime;
            characterController.Move((direction * moveSpeed + Vector3.up * verticalSpeed) * Time.deltaTime);
        }
        else
        {
            transform.position += direction * moveSpeed * Time.deltaTime;
        }
    }

    private void Look(Mouse mouse)
    {
        if (headTransform == null)
            return;
        var delta = mouse.delta.ReadValue();
        yaw += delta.x * lookSensitivity;
        pitch = Mathf.Clamp(pitch - delta.y * lookSensitivity, -80f, 80f);
        transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        headTransform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
    }

    private void LockCursor(bool locked)
    {
        if (locked)
        {
            if (Cursor.lockState != CursorLockMode.Locked) Cursor.lockState = CursorLockMode.Locked;
            if (Cursor.visible) Cursor.visible = false;
        }
        else
        {
            if (Cursor.lockState != CursorLockMode.None) Cursor.lockState = CursorLockMode.None;
            if (!Cursor.visible) Cursor.visible = true;
        }
    }

    private void OnDisable()
    {
        LockCursor(false);
    }
}
