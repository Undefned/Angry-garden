using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>
/// Runtime glue for the new vr.blend content (no scene edits, everything is found by inspector name):
/// - stress marks Mark_Neon / Mark_Flytrap / Mark_Pitcher follow their plants' stress color;
/// - the pitcher water zone is moved to the pitcher mouth (top of the plant's visuals);
/// - Flashlight: grab + toggle + battery + slow care of the Neon flower (beam goes where the player looks);
/// - SW_MainLight lever + Pendant | Diffuser lamp: 10 s of light that calms the Neon flower;
/// - hose: grabbable lance, flexible hose follows it, Water_Spawner streams from the nozzle where the player looks;
/// - caterpillars around "Feed | Plain rim".
/// Also collects a one-time [Garden][Probe] report (also served by the debug console at /api/probe).
/// </summary>
public sealed class GardenRuntime : MonoBehaviour
{
    public static readonly List<string> ProbeLines = new();

    public static FlashlightController Flashlight { get; private set; }
    public static LampLever Lever { get; private set; }
    public static HoseController Hose { get; private set; }
    public static CaterpillarSpawner Caterpillars { get; private set; }
    public static GardenAtmosphere Atmosphere { get; private set; }
    public static FlytrapAnimator Flytrap { get; private set; }

    private static readonly string[] ProbeNames =
    {
        "vr", "Flashlight", "Flashlight_Lens", "Flashlight_Beam", "Flashlight_Grab",
        "SW_MainLight", "MainLight_Switch", "MainLight_Grab", "MainLight_Housing", "MainLight_Pendant",
        "Pendant | Diffuser", "Pendant | Enamel reflector", "Pendant | Ceiling suspension", "Pendant | Safety cage",
        "Hose | Lance", "Hose | Flexible", "Hose | Follow", "Hose_Tail", "Hose | Path", "Hose | Adapter & dock",
        "Feed | Plain rim", "Feed | Moss", "Mark_Neon", "Mark_Flytrap", "Mark_Pitcher",
        "Food_Caterpillar", "Food_Caterpillar_01", "Food_Caterpillar_02", "Food_Caterpillar_03", "Food_Caterpillar_04", "Food_Caterpillar_05"
    };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (FindAnyObjectByType<GardenRuntime>() != null) return;
        var go = new GameObject("Garden Runtime");
        go.AddComponent<GardenRuntime>();
    }

    private void Awake()
    {
        ProbeLines.Clear();
        LogProbe();
        SetupMarks();
        SetupPitcherMouth();
        SetupFlashlight();
        SetupLampLever();
        SetupHose();
        SetupCaterpillars();
        SetupAtmosphere();
        SetupFlytrapAnimation();
    }

    public static PlantStress FindPlant(PlantCareType careType)
    {
        foreach (var plant in FindObjectsByType<PlantStress>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            if (plant != null && plant.CareType == careType) return plant;
        return null;
    }

    private static void Probe(string line)
    {
        ProbeLines.Add(line);
        Debug.Log(line);
    }

    private void SetupMarks()
    {
        BindMark("Mark_Neon", PlantCareType.Console);
        BindMark("Mark_Flytrap", PlantCareType.Feed);
        BindMark("Mark_Pitcher", PlantCareType.Water);
    }

    private static void BindMark(string markName, PlantCareType careType)
    {
        var mark = GardenUtil.Find(markName);
        var plant = FindPlant(careType);
        if (mark == null || plant == null)
        {
            Debug.LogWarning($"[Garden] Метка '{markName}': mark={(mark != null)} plant={(plant != null ? plant.name : "NULL")}");
            return;
        }
        var component = mark.GetComponent<PlantMark>();
        if (component == null) component = mark.gameObject.AddComponent<PlantMark>();
        component.Bind(plant);
        Debug.Log($"[Garden] Метка '{mark.name}' привязана к '{plant.name}'.");
    }

    private void SetupPitcherMouth()
    {
        // The mark Mark_Pitcher sits at the flower itself, so the water zone is placed on it.
        var mark = GardenUtil.Find("Mark_Pitcher");
        var markBounds = default(Bounds);
        var hasMark = mark != null && GardenUtil.TryGetBounds(mark, out markBounds);
        foreach (var zone in FindObjectsByType<PlantCareZone>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (zone == null || zone.CareType != PlantCareType.Water) continue;
            var plant = zone.Plant;
            Vector3 mouth;
            if (hasMark)
            {
                mouth = markBounds.center;
            }
            else if (plant != null && plant.TryGetVisualBounds(out var bounds))
            {
                mouth = new Vector3(bounds.center.x, bounds.max.y - bounds.size.y * 0.12f, bounds.center.z);
            }
            else
            {
                Debug.LogWarning("[Garden] Зона полива: не удалось вычислить место кувшиночника (нет Mark_Pitcher и границ растения).");
                continue;
            }
            var oldPosition = zone.transform.position;
            zone.transform.position = mouth;
            zone.transform.rotation = Quaternion.identity;
            if (zone.GetComponent<Collider>() is BoxCollider box)
            {
                box.center = Vector3.zero;
                box.size = new Vector3(0.7f, 0.7f, 0.7f);
            }
            Debug.Log($"[Garden] Зона полива перенесена к кувшиночнику ({(hasMark ? "по Mark_Pitcher" : "верх растения")}): {oldPosition.ToString("F2")} -> {mouth.ToString("F2")}.");
        }
    }

    private void SetupFlashlight()
    {
        var flashlight = GardenUtil.Find("Flashlight");
        if (flashlight == null)
        {
            Debug.LogWarning("[Garden] 'Flashlight' не найден в сцене.");
            return;
        }
        var controller = flashlight.GetComponent<FlashlightController>();
        if (controller == null) controller = flashlight.gameObject.AddComponent<FlashlightController>();
        controller.Init(FindPlant(PlantCareType.Console));
        Flashlight = controller;
    }

    private void SetupLampLever()
    {
        var lever = GardenUtil.Find("SW_MainLight");
        if (lever == null)
        {
            Debug.LogWarning("[Garden] 'SW_MainLight' не найден в сцене.");
            return;
        }
        // Prefer the pendant root: its child "Light" is the lamp's own light source.
        var lamp = GardenUtil.Find("MainLight_Pendant") ?? GardenUtil.Find("Pendant | Diffuser");
        var controller = lever.GetComponent<LampLever>();
        if (controller == null) controller = lever.gameObject.AddComponent<LampLever>();
        controller.Init(FindPlant(PlantCareType.Console), lamp);
        Lever = controller;
    }

    private void SetupHose()
    {
        var lance = GardenUtil.Find("Hose | Lance");
        var flexible = GardenUtil.Find("Hose | Flexible");
        var spawner = FindAnyObjectByType<WaterSpawner>(FindObjectsInactive.Include);
        if (spawner == null)
        {
            Debug.LogWarning("[Garden] WaterSpawner не найден в сцене — вода не пойдёт.");
            return;
        }
        var controller = spawner.GetComponent<HoseController>();
        if (controller == null) controller = spawner.gameObject.AddComponent<HoseController>();
        controller.Init(lance, flexible, spawner);
        Hose = controller;
    }

    private void SetupCaterpillars()
    {
        var go = new GameObject("Caterpillar Spawner");
        var spawner = go.AddComponent<CaterpillarSpawner>();
        spawner.Init();
        Caterpillars = spawner;
    }

    private void SetupAtmosphere()
    {
        var go = new GameObject("Garden Atmosphere");
        var atmosphere = go.AddComponent<GardenAtmosphere>();
        atmosphere.Init(GardenUtil.Find("vr"), FindPlant(PlantCareType.Console));
        Atmosphere = atmosphere;
    }

    private void SetupFlytrapAnimation()
    {
        var animator = gameObject.AddComponent<FlytrapAnimator>();
        animator.Init(GardenUtil.Find("vr"));
        Flytrap = animator;
    }

    private static void LogProbe()
    {
        foreach (var name in ProbeNames)
        {
            var found = GardenUtil.FindAll(name);
            if (found.Count == 0)
            {
                Probe($"[Garden][Probe] '{name}': НЕ НАЙДЕН");
                continue;
            }
            foreach (var t in found)
            {
                var parentScale = t.parent != null ? t.parent.lossyScale : Vector3.one;
                var children = new StringBuilder();
                foreach (Transform child in t)
                {
                    if (children.Length > 0) children.Append(", ");
                    children.Append(child.name);
                }
                var skinnedInfo = "";
                foreach (var skinned in t.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    var bone = skinned.rootBone != null ? GardenUtil.PathOf(skinned.rootBone) : "NULL";
                    var bones = skinned.bones != null ? skinned.bones.Length : 0;
                    var last = skinned.bones != null && skinned.bones.Length > 0 && skinned.bones[skinned.bones.Length - 1] != null
                        ? GardenUtil.PathOf(skinned.bones[skinned.bones.Length - 1]) : "-";
                    skinnedInfo += $" skinned(rootBone={bone}, bones={bones}, last={last})";
                }
                Probe($"[Garden][Probe] '{t.name}' path={GardenUtil.PathOf(t)} active={t.gameObject.activeInHierarchy} pos={t.position.ToString("F2")} rot={t.eulerAngles.ToString("F0")} fwd={t.forward.ToString("F2")} up={t.up.ToString("F2")} lossy={t.lossyScale.ToString("F2")} parentLossy={parentScale.ToString("F2")} {GardenUtil.DescribeBounds(t)} comps={GardenUtil.DescribeComponents(t.gameObject)} children=[{children}]{skinnedInfo}");
            }
        }

        foreach (var light in FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (light == null) continue;
            Probe($"[Garden][Probe] Light '{GardenUtil.PathOf(light.transform)}' type={light.type} enabled={light.enabled} active={light.gameObject.activeInHierarchy} intensity={light.intensity:0.0} range={light.range:0.0} color={light.color}");
        }
    }
}
