using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Input mode selector for development builds (Editor / desktop):
/// - desktopControls = true: mouse + WASD, crosshair dot, no controllers (default in Editor);
/// - desktopControls = false: VR controller path (XR Device Simulator / headset controllers).
/// The browser console (localhost) switches it live: /api/input?mode=desktop|vr
/// On Quest (UNITY_ANDROID, built player) desktop mode always stays off: real controllers only.
/// In the Editor Play mode the PC path is allowed even with the Android build target selected
/// (Play runs on Windows; Android only matters when building the APK).
/// </summary>
public sealed class DesktopInputMode : MonoBehaviour
{
    public static DesktopInputMode Instance { get; private set; }

    [SerializeField] private bool desktopControls = true;

    public bool DesktopControls => desktopControls;
    public static bool HasRealHeadset => UnityEngine.XR.XRSettings.isDeviceActive;

    private void Awake()
    {
        Instance = this;
#if UNITY_ANDROID && !UNITY_EDITOR
        desktopControls = false;
#endif
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    private void Update()
    {
        // F2 is never used: Q/E stay snap turn in desktop mode; switch via the browser console.
    }

    public void SetDesktopControls(bool enabled)
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        if (enabled) return;
#endif
        if (desktopControls == enabled)
            return;
        desktopControls = enabled;
        Debug.Log($"[Locomotion] Режим ввода: {(desktopControls ? "ПК (мышь+WASD)" : "VR-контроллеры")}.");
    }

    /// <summary>True when the PC (mouse + WASD) path should own input.</summary>
    public static bool IsDesktopMode
    {
        get
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            return false;
#else
            // Editor: desktop unless a real XR device is active (then the VR path takes over)
            // or the developer flips the mode via the console.
            var mode = Instance != null && Instance.desktopControls;
            return mode && !UnityEngine.XR.XRSettings.isDeviceActive;
#endif
        }
    }
}
