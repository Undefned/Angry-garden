using UnityEditor;
using UnityEngine;

/// <summary>
/// Project menu under Tools/Angry Garden. Everything here is one-off development work;
/// the game itself never depends on it, and debug switches live in the localhost console.
/// The old "setup stages" (Stage 1-4, VR scene setup) are removed for good: they rebuilt scene objects.
/// </summary>
public static class AngryGardenMenu
{
    [MenuItem("Tools/Angry Garden/Игрок: включить XR Origin с камерой", priority = 0)]
    public static void FixRig() => FixPlayerRig.Run();

    [MenuItem("Tools/Angry Garden/Игрок: убрать лишнюю локомоцию (телепорт/прыжок/подъём)", priority = 1)]
    public static void TrimLocomotion() => TrimPlayerLocomotion.Run();

    [MenuItem("Tools/Angry Garden/Игрок: ходьба на клавиатуре (как в шлеме)", priority = 2)]
    public static void DesktopWalk() => DesktopLocomotion.Run();

    [MenuItem("Tools/Angry Garden/Игрок: руки (hand tracking)", priority = 3)]
    public static void Hands() => AddHandsRig.Run();

    [MenuItem("Tools/Angry Garden/Игрок: визуальные контроллеры", priority = 4)]
    public static void ControllerVisuals() => AddControllerVisuals.Run();

    [MenuItem("Tools/Angry Garden/XR: OpenXR для ПК (Standalone)", priority = 20)]
    public static void EnableOpenXR() => EnableOpenXRStandalone.Run();

    [MenuItem("Tools/Angry Garden/Отладка: добавить локальную консоль (localhost:8787)", priority = 21)]
    public static void DebugConsole() => AddDebugConsole.Run();

    [MenuItem("Tools/Angry Garden/Игрок: включить XR Origin с камерой", true)]
    [MenuItem("Tools/Angry Garden/Игрок: убрать лишнюю локомоцию (телепорт/прыжок/подъём)", true)]
    [MenuItem("Tools/Angry Garden/Игрок: ходьба на клавиатуре (как в шлеме)", true)]
    [MenuItem("Tools/Angry Garden/Игрок: руки (hand tracking)", true)]
    [MenuItem("Tools/Angry Garden/Игрок: визуальные контроллеры", true)]
    [MenuItem("Tools/Angry Garden/XR: OpenXR для ПК (Standalone)", true)]
    [MenuItem("Tools/Angry Garden/Отладка: добавить локальную консоль (localhost:8787)", true)]
    [MenuItem("Tools/Angry Garden/Применить авто-настройку к сцене", true)]
    private static bool NotPlaying() => !EditorApplication.isPlaying;
}
