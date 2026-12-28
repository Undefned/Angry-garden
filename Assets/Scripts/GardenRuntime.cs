using UnityEngine;

/// <summary>
/// Runtime glue for the new vr.blend content (no scene edits, everything is found by inspector name):
/// - stress marks Mark_Neon / Mark_Flytrap / Mark_Pitcher follow their plants' stress color;
/// - the pitcher water zone is moved to the pitcher mouth (top of the plant's visuals);
/// - Flashlight: grab + toggle + battery + slow care of the Neon flower;
/// - SW_MainLight lever + Pendant | Diffuser lamp: 10 s of light that calms the Neon flower;
/// - hose: grabbable lance, flexible hose follows it, Water_Spawner streams from the nozzle;
/// - caterpillars spawn around "Feed | Plain rim".
/// Also prints a one-time [Garden][Probe] report of the found objects to tune directions/positions.
/// </summary>
public sealed class GardenRuntime : MonoBehaviour
{
    private static readonly string[] ProbeNames =
    {
        "vr", "Flashlight", "Flashlight_Lens", "Flashlight_Beam", "Flashlight_Grab",
        "SW_MainLight", "MainLight_Switch", "MainLight_Grab", "MainLight_Housing", "MainLight_Pendant",
        "Pendant | Diffuser", "Pendant | Enamel reflector", "Pendant | Ceiling suspension", "Pendant | Safety cage",
        "Hose | Lance", "Hose | Flexible", "Hose | Follow", "Hose | Path", "Hose | Adapter & dock",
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
        LogProbe();
        SetupMarks();
        SetupPitcherMouth();
        SetupFlashlight();
        SetupLampLever();
        SetupHose();
        SetupCaterpillars();
    }

    public static PlantStress FindPlant(PlantCareType careType)
    {
        foreach (var plant in FindObjectsByType<PlantStress>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            if (plant != null && plant.CareType == careType) return plant;
        return null;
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
        foreach (var zone in FindObjectsByType<PlantCareZone>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (zone == null || zone.CareType != PlantCareType.Water) continue;
            var plant = zone.Plant;
            if (plant == null || !plant.TryGetVisualBounds(out var bounds))
            {
                Debug.LogWarning("[Garden] Зона полива: не удалось вычислить пасть кувшиночника.");
                continue;
            }
            var mouth = new Vector3(bounds.center.x, bounds.max.y - bounds.size.y * 0.12f, bounds.center.z);
            var oldPosition = zone.transform.position;
            zone.transform.position = mouth;
            zone.transform.rotation = Quaternion.identity;
            if (zone.GetComponent<Collider>() is BoxCollider box)
            {
                box.center = Vector3.zero;
                box.size = new Vector3(0.36f, 0.36f, 0.36f);
            }
            Debug.Log($"[Garden] Зона полива перенесена к пасти: {oldPosition.ToString("F2")} -> {mouth.ToString("F2")} (границы растения center={bounds.center.ToString("F2")} size={bounds.size.ToString("F2")}).");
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
    }

    private void SetupLampLever()
    {
        var lever = GardenUtil.Find("SW_MainLight");
        if (lever == null)
        {
            Debug.LogWarning("[Garden] 'SW_MainLight' не найден в сцене.");
            return;
        }
        var lamp = GardenUtil.Find("Pendant | Diffuser") ?? GardenUtil.Find("MainLight_Pendant");
        var controller = lever.GetComponent<LampLever>();
        if (controller == null) controller = lever.gameObject.AddComponent<LampLever>();
        controller.Init(FindPlant(PlantCareType.Console), lamp);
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
    }

    private void SetupCaterpillars()
    {
        var go = new GameObject("Caterpillar Spawner");
        var spawner = go.AddComponent<CaterpillarSpawner>();
        spawner.Init();
    }

    private static void LogProbe()
    {
        foreach (var name in ProbeNames)
        {
            var found = GardenUtil.FindAll(name);
            if (found.Count == 0)
            {
                Debug.Log($"[Garden][Probe] '{name}': НЕ НАЙДЕН");
                continue;
            }
            foreach (var t in found)
            {
                var parentScale = t.parent != null ? t.parent.lossyScale : Vector3.one;
                Debug.Log($"[Garden][Probe] '{t.name}' path={GardenUtil.PathOf(t)} active={t.gameObject.activeInHierarchy} pos={t.position.ToString("F2")} rot={t.eulerAngles.ToString("F0")} fwd={t.forward.ToString("F2")} up={t.up.ToString("F2")} lossy={t.lossyScale.ToString("F2")} parentLossy={parentScale.ToString("F2")} {GardenUtil.DescribeBounds(t)} comps={GardenUtil.DescribeComponents(t.gameObject)}");
            }
        }

        foreach (var light in FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (light == null) continue;
            Debug.Log($"[Garden][Probe] Light '{GardenUtil.PathOf(light.transform)}' type={light.type} enabled={light.enabled} active={light.gameObject.activeInHierarchy} intensity={light.intensity:0.0} range={light.range:0.0} color={light.color}");
        }
    }
}
