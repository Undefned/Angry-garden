using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Desktop PC crosshair: a small dot in the center of the screen, shown only in the desktop
/// control mode while playing. Purely visual; hit-testing is done by DesktopUiRaycaster.
/// </summary>
public sealed class DesktopCrosshair : MonoBehaviour
{
    [SerializeField] private Image dot;
    [SerializeField] private Color color = new(1f, 1f, 1f, 0.85f);
    [SerializeField] private float size = 6f;

    private RectTransform root;

    private void Awake()
    {
        if (dot == null)
        {
            var canvasObject = new GameObject("Desktop Crosshair Canvas");
            var canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 5000;

            // AddComponent<Image>() gives the GameObject a RectTransform (CanvasRenderer + Graphic
            // require it), so the dot is created directly as Image instead of a bare GameObject.
            var dotObject = new GameObject("Dot");
            dot = dotObject.AddComponent<Image>();
            dot.raycastTarget = false;
            root = dot.rectTransform;
            root.SetParent(canvasObject.transform, false);
            root.anchorMin = root.anchorMax = new Vector2(0.5f, 0.5f);
            root.anchoredPosition = Vector2.zero;
            root.sizeDelta = new Vector2(size, size);
        }
        else
        {
            root = dot.rectTransform;
        }
        dot.color = color;
        dot.enabled = false;
    }

    private void Update()
    {
        if (dot == null)
            return;
        var game = GreenhouseGameManager.Instance;
        var show = DesktopInputMode.IsDesktopMode && game != null && game.IsRunning && !game.IsPaused;
        if (dot.enabled != show)
            dot.enabled = show;
    }
}
