using UnityEngine;
using UnityEngine.UI;

public sealed class DifficultyButtonBridge : MonoBehaviour
{
    [SerializeField] private GreenhouseGameManager manager;
    [SerializeField] private Text label;

    public void SelectEasy() => Select(0);
    public void SelectNormal() => Select(1);
    public void SelectHard() => Select(2);

    private void Select(int difficulty)
    {
        if (manager == null) return;
        manager.SetDifficulty(difficulty);
        if (label != null)
            label.text = difficulty switch
            {
                0 => "СЛОЖНОСТЬ: ЛЁГКАЯ",
                1 => "СЛОЖНОСТЬ: СРЕДНЯЯ",
                _ => "СЛОЖНОСТЬ: ТЯЖЁЛАЯ"
            };
    }
}
