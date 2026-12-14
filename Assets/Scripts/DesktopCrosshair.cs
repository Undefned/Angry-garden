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

            var dotObject = new GameObject("Dot");
            var dotTransform = dotObject.GetComponent<RectTransform>();
            dotTransform.SetParent(canvasObject.transform, false);
            dotTransform.anchorMin = dotTransform.anchorMax = new Vector2(0.5f, 0.5f);
            dotTransform.anchoredPosition = Vector2.zero;
            dotTransform.sizeDelta = new Vector2(size, size);
            dot = dotObject.AddComponent<Image>();
            dot.raycastTarget = false;
            root = dotTransform;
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
