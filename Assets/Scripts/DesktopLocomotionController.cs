using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Gravity;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning;

/// <summary>
/// Desktop PC controls (Editor / desktop dev builds):
/// - WASD: walk on the floor relative to where you look, any time (menu and round);
/// - mouse: full look (yaw + pitch) applied to the rig + camera;
/// - LMB on the center dot: click UI buttons / grab-and-throw an item under the crosshair.
/// XR locomotion providers (Move/SnapTurn/Turn/Gravity) are DISABLED while desktop mode is active
/// and re-enabled for the VR controller path, so they cannot fight the mouse or block movement.
/// Disabled entirely in the VR controller path or on a real headset.
/// </summary>
[DefaultExecutionOrder(100)]
public sealed class DesktopLocomotionController : MonoBehaviour
{
    [SerializeField] private ContinuousMoveProvider moveProvider;
    [SerializeField] private float moveSpeed = 2.5f;
    [SerializeField] private float lookSensitivity = 0.12f;
    [SerializeField] private float grabDistance = 3.5f;
    [SerializeField] private float grabHoldDistance = 0.9f;

    private Transform headTransform;
    private Camera headCamera;
    private GameObject simulator;
    private CharacterController characterController;
    private readonly List<Behaviour> providers = new();
    private float verticalSpeed;
    private float yaw;
    private float pitch;
    private bool lookInitialised;
    private GameObject grabbed;
    private Rigidbody grabbedBody;
    private bool grabClickSuppressed;
    private bool modeLogged;
    private bool loggedDesktopMode;
    private bool loggedSimulator;

    public static DesktopLocomotionController Instance { get; private set; }

    /// <summary>Called by the UI click handler when a button consumed this frame's LMB press.</summary>
    public static void SuppressGrabClickThisFrame()
    {
        if (Instance != null) Instance.grabClickSuppressed = true;
    }

    /// <summary>True while this exact object is the one carried by the player (desktop mode).</summary>
    public bool IsHolding(GameObject go) => grabbed != null && grabbed == go;

    private void Awake()
    {
        Instance = this;
        simulator = GameObject.Find("XR Device Simulator");
        if (simulator != null)
            simulator.SetActive(false);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Start()
    {
        characterController = GetComponent<CharacterController>();
        if (characterController == null)
            characterController = GetComponentInChildren<CharacterController>(true);
        ResolveHead();

        providers.Clear();
        foreach (var provider in GetComponentsInChildren<Behaviour>(true))
        {
            if (provider is ContinuousMoveProvider || provider is SnapTurnProvider || provider is ContinuousTurnProvider ||
                provider is GravityProvider)
                providers.Add(provider);
        }
    }

    private void ResolveHead()
    {
        if (moveProvider != null && moveProvider.forwardSource != null)
        {
            headCamera = moveProvider.forwardSource.GetComponent<Camera>();
            headTransform = moveProvider.forwardSource;
        }

        if (headCamera == null)
            headCamera = GetComponentInChildren<Camera>(true);
        if (headCamera != null)
            headTransform = headCamera.transform;
    }

    private void Update()
    {
        var desktopMode = DesktopInputMode.IsDesktopMode;
        // XR Device Simulator is only for testing the VR path on a PC WITHOUT a headset. With a real
        // headset (Quest Link) it must stay off: otherwise it adds simulated HMD/controllers and
        // removes the real HMD device from InputSystem, breaking tracking and controller input.
        var useSimulator = !desktopMode && !DesktopInputMode.HasRealHeadset;
        if (simulator != null && simulator.activeSelf != useSimulator)
            simulator.SetActive(useSimulator);
        if (!modeLogged || loggedDesktopMode != desktopMode || loggedSimulator != useSimulator)
        {
            modeLogged = true;
            loggedDesktopMode = desktopMode;
            loggedSimulator = useSimulator;
            Debug.Log($"[Input] Режим={(desktopMode ? "ПК (мышь+WASD)" : "VR-контроллеры")}, шлем={(DesktopInputMode.HasRealHeadset ? "активен" : "не активен")}, XR Device Simulator={(useSimulator ? "вкл" : "выкл")}.");
        }
        SetProvidersEnabled(!desktopMode);

        if (grabbed != null && desktopMode)
            HoldGrabbed();

        if (!desktopMode)
        {
            ReleaseGrab();
            return;
        }

        var keyboard = Keyboard.current;
        var mouse = Mouse.current;
        if (keyboard == null || mouse == null)
            return;

        LockCursor(true);

        if (headTransform == null || headCamera == null)
            ResolveHead();
        if (headTransform != null && !lookInitialised)
        {
            lookInitialised = true;
            yaw = transform.eulerAngles.y;
            pitch = Mathf.DeltaAngle(0f, headTransform.localEulerAngles.x);
        }

        Look(mouse);

        var x = (keyboard.dKey.isPressed ? 1f : 0f) - (keyboard.aKey.isPressed ? 1f : 0f);
        var z = (keyboard.wKey.isPressed ? 1f : 0f) - (keyboard.sKey.isPressed ? 1f : 0f);
        var input = new Vector2(x, z);
        if (input.sqrMagnitude > 1f)
            input.Normalize();
        if (input.sqrMagnitude > 0.0001f && headTransform != null)
        {
            var forward = Vector3.ProjectOnPlane(headTransform.forward, Vector3.up).normalized;
            var right = Vector3.ProjectOnPlane(headTransform.right, Vector3.up).normalized;
            Move(right * input.x + forward * input.y);
        }
        else if (characterController != null && characterController.isGrounded && verticalSpeed < 0f)
        {
            verticalSpeed = -1f;
        }

        if (mouse.leftButton.wasPressedThisFrame)
            ClickOrGrab();
    }

    private void SetProvidersEnabled(bool enabled)
    {
        foreach (var provider in providers)
            if (provider != null && provider.enabled != enabled)
                provider.enabled = enabled;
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
        // Yaw on the rig root, pitch on the camera/head. Both axes, every frame.
        transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        headTransform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
    }

    // ---- grabbing -------------------------------------------------------

    private void ClickOrGrab()
    {
        grabClickSuppressed = false;
        if (DesktopUiRaycaster.TryClickCenter(EventSystem.current) || grabClickSuppressed)
            return;

        if (grabbed != null)
        {
            ReleaseGrab();
            return;
        }

        if (headCamera == null)
            return;

        var ray = new Ray(headCamera.transform.position, headCamera.transform.forward);
        if (!Physics.Raycast(ray, out var hit, grabDistance))
            return;

        var interactable = hit.collider.GetComponentInParent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>();
        if (interactable == null)
            return;

        // Levers are clicked, not carried: the click only pulls the lever.
        var lever = interactable.GetComponent<LampLever>();
        if (lever != null)
        {
            lever.Activate();
            Debug.Log($"[Grab] Рычаг {interactable.name} дёрнут.");
            return;
        }

        grabbed = interactable.gameObject;
        GardenUtil.StopDrop(grabbed); // grabbed again while it was still settling down
        // NOTE: do NOT cancel the hose return here: this grab may be another object (caterpillar,
        // flashlight...), and the hose must keep flying home on its own. HoseController cancels its
        // return itself when the hose (and only the hose) is actually held.
        grabbedBody = grabbed.GetComponent<Rigidbody>();
        if (grabbedBody != null)
        {
            grabbedBody.isKinematic = true;
            grabbedBody.useGravity = false;
        }

        Debug.Log($"[Grab] Взят {grabbed.name}.");
    }

    private void HoldGrabbed()
    {
        if (grabbed == null || headTransform == null)
            return;
        var target = headTransform.position + headTransform.forward * grabHoldDistance;
        grabbed.transform.position = Vector3.Lerp(grabbed.transform.position, target, 20f * Time.deltaTime);
        // Flashlight and hose are aimed: the model turns to face where the player looks.
        if (grabbed.GetComponent<NoPhysicsGrab>() != null)
        {
            var forward = headTransform.forward;
            var up = Mathf.Abs(Vector3.Dot(forward, Vector3.up)) > 0.98f ? Vector3.forward : Vector3.up;
            grabbed.transform.rotation = Quaternion.Slerp(grabbed.transform.rotation, Quaternion.LookRotation(forward, up), 15f * Time.deltaTime);
        }
    }

    private void ReleaseGrab()
    {
        if (grabbed == null)
            return;

        if (grabbed.GetComponent<NoPhysicsGrab>() != null)
        {
            // Flashlight / hose never become dynamic bodies: no throw impulse, no falling through
            // the floor. The hose returns to the position it had at the start of the round; the
            // flashlight is lowered slowly onto the surface below it.
            if (grabbedBody != null)
            {
                grabbedBody.isKinematic = true;
                grabbedBody.useGravity = false;
                grabbedBody.linearVelocity = Vector3.zero;
                grabbedBody.angularVelocity = Vector3.zero;
            }
            if (GardenRuntime.Hose != null && GardenRuntime.Hose.TryReturnHome(grabbed))
            {
                Debug.Log($"[Grab] Отпущен {grabbed.name} (возвращается на исходное место).");
            }
            else
            {
                GardenUtil.DropToGround(grabbed.transform);
                Debug.Log($"[Grab] Отпущен {grabbed.name} (плавно опускается на поверхность).");
            }
            grabbed = null;
            grabbedBody = null;
            return;
        }

        if (grabbedBody != null)
        {
            grabbedBody.isKinematic = false;
            grabbedBody.useGravity = true;
            if (headTransform != null)
                grabbedBody.linearVelocity = headTransform.forward * 3f;
        }

        Debug.Log($"[Grab] Отпущен {grabbed.name}.");
        grabbed = null;
        grabbedBody = null;
    }

    private void LockCursor(bool locked)
    {
        if (Cursor.lockState != (locked ? CursorLockMode.Locked : CursorLockMode.None))
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        if (Cursor.visible == locked)
            Cursor.visible = !locked;
    }

    private void OnDisable()
    {
        LockCursor(false);
        SetProvidersEnabled(true);
        ReleaseGrab();
    }
}
