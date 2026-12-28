using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Caterpillars (Food_Caterpillar.prefab): five are placed around the rim "Feed | Plain rim" as
/// soon as the scene loads (so they are on the plate in the menu too) and they stay kinematic on
/// the rim until grabbed. During a round, one more is spawned every respawnInterval seconds while
/// fewer than maxAlive are alive. Entering the flytrap feed zone eats a caterpillar (PlantCareZone)
/// and destroys it; missed ones stay on the floor until the round ends. The static
/// Food_Caterpillar_01..05 models from vr.blend are hidden and replaced by these.
/// </summary>
public sealed class CaterpillarSpawner : MonoBehaviour
{
    [SerializeField] private int initialCount = 5;
    [SerializeField] private int maxAlive = 5;
    [SerializeField] private float respawnInterval = 30f;
    [Header("Интервал респавна по сложности, с (Лёгкая / Средняя / Тяжёлая)")]
    [SerializeField] private float[] respawnByDifficulty = { 30f, 25f, 15f };
    [SerializeField, Range(0.1f, 1.2f)] private float rimRadiusFactor = 0.75f;
    [SerializeField] private float spawnHeight = -0.02f;

    private GameObject template;
    private Vector3 templateScale = Vector3.one;
    private Transform rim;
    private Bounds rimBounds;
    private bool hasRim;
    private readonly List<GameObject> alive = new();
    private float nextSpawn;
    private bool wasRunning;
    private float angleCursor;
    private float respawnOverride = -1f;

    public float RespawnInterval
    {
        get
        {
            if (respawnOverride > 0f) return respawnOverride;
            var game = GreenhouseGameManager.Instance;
            if (respawnByDifficulty == null || respawnByDifficulty.Length == 0) return respawnInterval;
            var index = Mathf.Clamp((int)(game != null ? game.Difficulty : GameDifficulty.Normal), 0, respawnByDifficulty.Length - 1);
            return Mathf.Max(0.5f, respawnByDifficulty[index]);
        }
    }
    public int MaxAlive => maxAlive;

    public int AliveCount
    {
        get
        {
            Prune();
            return alive.Count;
        }
    }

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
        hasRim = rim != null && GardenUtil.TryGetBounds(rim, out rimBounds);

        Debug.Log($"[Food] Готов: template={(template != null ? GardenUtil.PathOf(template.transform) + " scale=" + templateScale.ToString("F2") : "НЕ НАЙДЕН")} rim={(rim != null ? GardenUtil.PathOf(rim) : "НЕ НАЙДЕН")} rimCenter={(hasRim ? rimBounds.center.ToString("F2") : "-")} rimSize={(hasRim ? rimBounds.size.ToString("F2") : "-")}.");

        // Caterpillars are on the plate from the very start (menu included).
        SpawnInitial();
    }

    private void Update()
    {
        var game = GreenhouseGameManager.Instance;
        var running = game != null && game.IsRunning;

        if (running && !wasRunning)
        {
            DespawnAll();
            SpawnInitial();
            angleCursor = Random.Range(0f, 360f);
            nextSpawn = Time.time + RespawnInterval;
            Debug.Log($"[Food] Старт раунда: {alive.Count} личинок на обруче, следующая через {RespawnInterval:0.#} с.");
        }
        else if (!running && wasRunning)
        {
            DespawnAll();
            SpawnInitial();
        }
        wasRunning = running;

        if (!running || game.IsPaused) return;
        Prune();
        if (Time.time >= nextSpawn)
        {
            nextSpawn = Time.time + RespawnInterval;
            if (alive.Count < maxAlive)
            {
                angleCursor += 137.5f + Random.Range(-20f, 20f);
                SpawnAt(angleCursor);
            }
        }
    }

    private void SpawnInitial()
    {
        for (var i = 0; i < initialCount; i++)
        {
            var angle = i * (360f / Mathf.Max(1, initialCount)) + Random.Range(0f, 30f);
            SpawnAt(angle);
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
        // Kinematic until grabbed: stays exactly on the rim and never falls through geometry.
        var body = GardenUtil.EnsureRigidbody(go, true, 0.05f);
        var grab = GardenUtil.EnsureGrab(go);
        grab.selectEntered.AddListener(_ =>
        {
            if (body == null) return;
            body.isKinematic = false;
            body.useGravity = true;
        });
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

    // ---- debug console hooks -------------------------------------------

    public void SetRespawnInterval(float seconds) => respawnOverride = Mathf.Max(0.5f, seconds);
    public void SetMaxAlive(int value) => maxAlive = Mathf.Max(0, value);

    public void SpawnNow(int count)
    {
        for (var i = 0; i < count; i++)
        {
            angleCursor += 137.5f + Random.Range(-20f, 20f);
            SpawnAt(angleCursor);
        }
    }

    public void RespawnAll()
    {
        DespawnAll();
        SpawnInitial();
    }
}
