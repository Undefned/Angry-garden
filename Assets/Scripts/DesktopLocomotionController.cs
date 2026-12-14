using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning;

/// <summary>
/// Desktop PC controls (default in the Editor, optional in a desktop build via the browser console):
/// WASD = left stick, mouse = look (head rotation), Q/E = snap turn, LMB = UI click (center dot).
/// No XR controllers are used; a crosshair dot is shown in the center. Disabled in the VR controller
/// path (DesktopInputMode off) or on a real headset.
/// </summary>
[DefaultExecutionOrder(100)]
public sealed class DesktopLocomotionController : MonoBehaviour
{
    [SerializeField] private ContinuousMoveProvider moveProvider;
    [SerializeField] private SnapTurnProvider snapTurnProvider;
    [SerializeField] private float snapTurnCooldown = 0.4f;
    [SerializeField] private float lookSensitivity = 0.12f;

    private Transform headTransform;
    private GameObject simulator;
    private float lastTurnTime;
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
        if (moveProvider == null)
            return;
        headTransform = moveProvider.forwardSource;
    }

    private void Update()
    {
        var desktopMode = DesktopInputMode.IsDesktopMode;
        if (simulator != null && simulator.activeSelf == desktopMode)
            simulator.SetActive(!desktopMode);

        if (moveProvider == null || !desktopMode)
        {
            LockCursor(false);
            ReleaseMoveInput();
            return;
        }

        var keyboard = Keyboard.current;
        var mouse = Mouse.current;
        if (keyboard == null || mouse == null)
            return;

        if (headTransform == null) headTransform = moveProvider.forwardSource;
        if (headTransform != null && !lookInitialised)
        {
            lookInitialised = true;
            yaw = transform.eulerAngles.y;
            pitch = Mathf.DeltaAngle(0f, headTransform.localEulerAngles.x);
        }

        var playing = GreenhouseGameManager.Instance != null &&
                      GreenhouseGameManager.Instance.IsRunning && !GreenhouseGameManager.Instance.IsPaused;
        // Cursor control stays neutral here: the crosshair (LMB on the dot) works while playing,
        // the free cursor (LMB anywhere) works in menu/pause/results.
        LockCursor(playing);

        var x = (keyboard.dKey.isPressed ? 1f : 0f) - (keyboard.aKey.isPressed ? 1f : 0f);
        var y = (keyboard.wKey.isPressed ? 1f : 0f) - (keyboard.sKey.isPressed ? 1f : 0f);
        var input = new Vector2(x, y);
        if (input.sqrMagnitude > 1f)
            input.Normalize();

        var move = moveProvider.leftHandMoveInput;
        move.manualValue = input;
        moveProvider.leftHandMoveInput = move;

        if (playing)
            Look(mouse);
        SnapTurn(keyboard);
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

    private void SnapTurn(Keyboard keyboard)
    {
        if (snapTurnProvider == null || Time.time - lastTurnTime < snapTurnCooldown)
            return;

        var turn = (keyboard.eKey.isPressed ? 1f : 0f) - (keyboard.qKey.isPressed ? 1f : 0f);
        if (turn == 0f || headTransform == null)
            return;

        var origin = moveProvider.GetComponentInParent<Unity.XR.CoreUtils.XROrigin>();
        var head = origin != null && origin.Camera != null ? origin.Camera.transform : headTransform;
        var pivot = new Vector3(head.position.x, transform.position.y, head.position.z);
        transform.RotateAround(pivot, Vector3.up, snapTurnProvider.turnAmount * Mathf.Sign(turn));
        yaw = transform.eulerAngles.y;
        lastTurnTime = Time.time;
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
        ReleaseMoveInput();
    }

    private void ReleaseMoveInput()
    {
        if (moveProvider == null)
            return;
        var move = moveProvider.leftHandMoveInput;
        if (move.manualValue == Vector2.zero)
            return;
        move.manualValue = Vector2.zero;
        moveProvider.leftHandMoveInput = move;
    }
}
