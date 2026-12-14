using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Input mode selector for development builds (Editor / desktop):
/// - desktopControls = true: mouse + WASD, crosshair dot, no controllers (default in Editor);
/// - desktopControls = false: VR controller path (XR Device Simulator / headset controllers).
/// The browser console (localhost) switches it live: /api/input?mode=desktop|vr
/// On Quest (UNITY_ANDROID) desktop mode always stays off: real controllers only.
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
#if UNITY_ANDROID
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
#if UNITY_ANDROID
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
#if UNITY_ANDROID
            return false;
#else
            // Editor: always desktop unless the developer flips it via the console.
            var mode = Instance != null && Instance.desktopControls;
            return mode && !UnityEngine.XR.XRSettings.isDeviceActive;
#endif
        }
    }
}
