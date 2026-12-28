using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Caterpillars (Food_Caterpillar.prefab): at round start five are placed around the rim
/// "Feed | Plain rim"; afterwards one more is spawned every respawnInterval seconds while fewer
/// than maxAlive are alive. They are grabbable/throwable; entering the flytrap feed zone eats
/// them (PlantCareZone) and they are destroyed. Missed ones stay on the floor until the round ends.
/// The static Food_Caterpillar_01..05 models from vr.blend are hidden and replaced by these.
/// </summary>
public sealed class CaterpillarSpawner : MonoBehaviour
{
    [SerializeField] private int initialCount = 5;
    [SerializeField] private int maxAlive = 5;
    [SerializeField] private float respawnInterval = 30f;
    [SerializeField, Range(0.1f, 1.2f)] private float rimRadiusFactor = 0.85f;
    [SerializeField] private float spawnHeight = 0.03f;

    private GameObject template;
    private Vector3 templateScale = Vector3.one;
    private Transform rim;
    private Bounds rimBounds;
    private bool hasRim;
    private readonly List<GameObject> alive = new();
    private float nextSpawn;
    private bool wasRunning;
    private float angleCursor;

    public void Init()
    {
        var all = FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        Transform templateTransform = null;
        foreach (var t in all)
        {
            if (t == null || !t.name.StartsWith("Food_Caterpillar")) continue;
            if (t.name == "Food_Caterpillar") { templateTransform = t; break; }
            if (templateTransform == null && !t.name.StartsWith("Food_Caterpillar_0")) templateTransform = t;
        }

        // Static caterpillars baked into vr.blend are replaced by the runtime spawns.
        foreach (var t in all)
        {
            if (t == null || !t.name.StartsWith("Food_Caterpillar_0")) continue;
            if (t.gameObject.activeSelf) t.gameObject.SetActive(false);
        }

        if (templateTransform != null)
        {
            template = templateTransform.gameObject;
            templateScale = templateTransform.lossyScale;
            if (template.activeSelf) template.SetActive(false);
        }

        rim = GardenUtil.Find("Feed | Plain rim");
        if (rim != null) hasRim = GardenUtil.TryGetBounds(rim, out rimBounds);

        Debug.Log($"[Food] Готов: template={(template != null ? GardenUtil.PathOf(template.transform) : "НЕ НАЙДЕН")} rim={(rim != null ? GardenUtil.PathOf(rim) : "НЕ НАЙДЕН")} rimCenter={(hasRim ? rimBounds.center.ToString("F2") : "-")} rimSize={(hasRim ? rimBounds.size.ToString("F2") : "-")}.");
    }

    private void Update()
    {
        var game = GreenhouseGameManager.Instance;
        var running = game != null && game.IsRunning;

        if (running && !wasRunning)
        {
            DespawnAll();
            for (var i = 0; i < initialCount; i++)
            {
                var angle = i * (360f / Mathf.Max(1, initialCount)) + Random.Range(0f, 30f);
                SpawnAt(angle);
            }
            angleCursor = Random.Range(0f, 360f);
            nextSpawn = Time.time + respawnInterval;
            Debug.Log($"[Food] Старт раунда: заспавнено {alive.Count} личинок на обруче, следующая через {respawnInterval:0} с.");
        }
        else if (!running && wasRunning)
        {
            DespawnAll();
        }
        wasRunning = running;

        if (!running || game.IsPaused) return;
        Prune();
        if (Time.time >= nextSpawn)
        {
            nextSpawn = Time.time + respawnInterval;
            if (alive.Count < maxAlive)
            {
                angleCursor += 137.5f + Random.Range(-20f, 20f);
                SpawnAt(angleCursor);
            }
        }
    }

    private Vector3 RimPoint(float angleDegrees)
    {
        if (!hasRim) return transform.position + Vector3.up * 1.2f;
        var radius = (rimBounds.extents.x + rimBounds.extents.z) * 0.5f * rimRadiusFactor;
        var angle = angleDegrees * Mathf.Deg2Rad;
        return new Vector3(
            rimBounds.center.x + Mathf.Cos(angle) * radius,
            rimBounds.max.y + spawnHeight,
            rimBounds.center.z + Mathf.Sin(angle) * radius);
    }

    private void SpawnAt(float angleDegrees)
    {
        if (template == null) return;
        var position = RimPoint(angleDegrees);
        var go = Instantiate(template, position, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
        go.name = "Food_Caterpillar";
        go.transform.localScale = templateScale;
        go.SetActive(true);

        GardenUtil.AddBoxColliderFromRenderers(go);
        GardenUtil.EnsureRigidbody(go, false, 0.05f);
        GardenUtil.EnsureGrab(go);
        if (go.GetComponent<FeedableFood>() == null) go.AddComponent<FeedableFood>();
        alive.Add(go);
    }

    private void Prune()
    {
        for (var i = alive.Count - 1; i >= 0; i--)
            if (alive[i] == null) alive.RemoveAt(i);
    }

    private void DespawnAll()
    {
        foreach (var go in alive)
            if (go != null) Destroy(go);
        alive.Clear();
    }
}
