using UnityEditor;
using UnityEngine;

/// <summary>
/// Safety net for the deprecated one-off setup steps: the Angry Garden setup stages must not run
/// anymore (they rebuild UI/scene objects and broke the project before). Debug tools live in the
/// in-game "Настройки / Отладка" panel instead.
/// </summary>
public static class LegacySetupGuard
{
    [MenuItem("Angry Garden/Настроить VR-сцену (main)")]
    public static void SetupVRScene() => Block("Настроить VR-сцену (main)");

    [MenuItem("Angry Garden/Этап 1 — коллайдеры ангара")]
    public static void Stage1() => Block("Этап 1 — коллайдеры ангара");

    [MenuItem("Angry Garden/Этап 2 — создать тестовый предмет для хвата")]
    public static void Stage2() => Block("Этап 2 — создать тестовый предмет для хвата");

    [MenuItem("Angry Garden/Stage 3 - Setup plants and feeding")]
    public static void Stage3() => Block("Stage 3 - Setup plants and feeding");

    [MenuItem("Angry Garden/Stage 4 - Create world menu and game loop")]
    public static void Stage4() => Block("Stage 4 - Create world menu and game loop");

    [MenuItem("Angry Garden/Debug - Add water spawner to selection")]
    public static void DebugWater() => Block("Debug - Add water spawner to selection");

    private static void Block(string item)
    {
        Debug.LogWarning($"[Setup] '{item}' отключён: этап пересоздаёт объекты сцены. " +
                         "Правки делаются в самой сцене, а отладочные переключатели — в меню 'Настройки / Отладка' в игре.");
        EditorUtility.DisplayDialog("Этап отключён",
            $"'{item}' больше не запускается: он пересоздаёт объекты и ломал сцену.\n\n" +
            "Отладочные переключатели живут в игровом меню 'Настройки / Отладка'.", "OK");
    }
}
