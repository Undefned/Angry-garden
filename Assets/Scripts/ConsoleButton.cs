using UnityEngine;

/// <summary>
/// Placeholder console button for the Neon Flower: a physical button with a color that tells
/// whether it is the "calming" one right now (green) or wrong (red/gray). The rule is:
/// among all buttons of the console, exactly one (chosen by ConsolePuzzle) is calming;
/// pressing a calming button lowers the flower's stress, pressing a wrong one raises it.
/// </summary>
[RequireComponent(typeof(Collider))]
public sealed class ConsoleButton : MonoBehaviour
{
    [SerializeField] private int buttonIndex;
    [SerializeField] private Renderer buttonRenderer;
    [SerializeField] private Color calmingColor = new(0.2f, 1f, 0.35f);
    [SerializeField] private Color wrongColor = new(0.55f, 0.12f, 0.1f);
    [SerializeField] private Color pressedColor = new(1f, 0.95f, 0.4f);

    private ConsolePuzzle puzzle;
    private MaterialPropertyBlock block;

    public int ButtonIndex => buttonIndex;

    public void Setup(ConsolePuzzle owner, int index, Renderer renderer)
    {
        puzzle = owner;
        buttonIndex = index;
        buttonRenderer = renderer;
    }

    private void Awake()
    {
        if (buttonRenderer == null) buttonRenderer = GetComponentInChildren<Renderer>();
        block = new MaterialPropertyBlock();
    }

    public void SetCalming(bool calming)
    {
        if (buttonRenderer == null) return;
        buttonRenderer.GetPropertyBlock(block);
        block.SetColor("_BaseColor", calming ? calmingColor : wrongColor);
        block.SetColor("_Color", calming ? calmingColor : wrongColor);
        buttonRenderer.SetPropertyBlock(block);
    }

    private void OnTriggerEnter(Collider other)
    {
        var isPlayer = other.GetComponentInParent<UnityEngine.XR.Interaction.Toolkit.Interactors.IXRInteractor>() != null ||
                       other.CompareTag("MainCamera") || other.GetComponentInParent<Camera>() != null;
        if (!isPlayer) return;
        puzzle?.Press(this);
    }
}
