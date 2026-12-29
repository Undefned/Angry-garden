using System.Collections.Generic;
using System.Net;
using System.Text;
using System.Threading;
using UnityEngine;

/// <summary>
/// In-game developer console served over HTTP on localhost, so parameters can be changed live
/// while the game runs (Editor or headset build). Opened in a browser: http://localhost:8787/
/// This is a development tool; it is not shown inside the game UI.
/// Endpoints: / (page), /api/state, /api/probe, /api/set?key=value, /api/start, /api/pause, /api/reset, /api/input?mode=desktop|vr
/// </summary>
public sealed class DebugConsoleServer : MonoBehaviour
{
    [SerializeField] private int port = 8787;
    [SerializeField] private bool startOnAwake = true;
    [SerializeField] private GameObject waterSpawner;
    [SerializeField] private GameObject rainParticles;

    private HttpListener listener;
    private Thread thread;
    private volatile bool running;
    private readonly object sync = new();

    private void Awake()
    {
        if (startOnAwake)
            StartServer();
        EnsureDesktopMode();
    }

    /// <summary>Guarantees the desktop input-mode selector exists in the scene (Editor/PC dev builds).</summary>
    private static void EnsureDesktopMode()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        return;
#else
        if (DesktopInputMode.Instance != null || FindAnyObjectByType<DesktopInputMode>() != null)
            return;
        var go = new GameObject("Desktop Input Mode");
        go.AddComponent<DesktopInputMode>();
        go.AddComponent<DesktopCrosshair>();
        go.AddComponent<DesktopUiRaycaster>();
#endif
    }

    private void OnDestroy() => StopServer();
    private void OnApplicationQuit() => StopServer();

    public void StartServer()
    {
        if (running)
            return;

        try
        {
            listener = new HttpListener();
            listener.Prefixes.Add($"http://localhost:{port}/");
            listener.Start();
        }
        catch (System.Exception exception)
        {
            Debug.LogWarning($"[DebugConsole] Не удалось запустить http://localhost:{port}/ — {exception.Message}");
            return;
        }

        running = true;
        thread = new Thread(Loop) { IsBackground = true, Name = "DebugConsoleServer" };
        thread.Start();
        Debug.Log($"[DebugConsole] Открой в браузере http://localhost:{port}/");
    }

    public void StopServer()
    {
        running = false;
        try { listener?.Stop(); listener?.Close(); } catch { /* shutting down */ }
        listener = null;
    }

    private void Loop()
    {
        while (running)
        {
            HttpListenerContext context;
            try { context = listener.GetContext(); }
            catch { break; }

            try { Handle(context); }
            catch (System.Exception exception) { Debug.LogWarning($"[DebugConsole] {exception.Message}"); }
            finally { try { context.Response.Close(); } catch { /* ignored */ } }
        }
    }

    private void Handle(HttpListenerContext context)
    {
        var request = context.Request;
        var path = request.Url.AbsolutePath;

        if (path == "/" || path == "/index.html")
        {
            Write(context, Page());
            return;
        }

        if (path == "/api/state")
        {
            Write(context, cachedState, "application/json; charset=utf-8");
            return;
        }

        if (path == "/api/probe")
        {
            Write(context, cachedProbe, "text/plain; charset=utf-8");
            return;
        }

        if (path == "/api/set")
        {
            var query = request.QueryString;
            foreach (var key in query.AllKeys)
                EnqueueSet(key, query[key]);
            Write(context, cachedState, "application/json; charset=utf-8");
            return;
        }

        if (path == "/api/start" || path == "/api/reset" || path == "/api/pause")
        {
            EnqueueSet(path == "/api/start" ? "start" : path == "/api/pause" ? "pause" : "reset", "1");
            Write(context, "{\"ok\":true}", "application/json; charset=utf-8");
            return;
        }

        if (path == "/api/input")
        {
            EnqueueSet("input", request.QueryString["mode"] ?? "desktop");
            Write(context, "{\"ok\":true}", "application/json; charset=utf-8");
            return;
        }

        context.Response.StatusCode = 404;
    }

    private static void Write(HttpListenerContext context, string body, string contentType = "text/html; charset=utf-8")
    {
        var bytes = Encoding.UTF8.GetBytes(body);
        context.Response.Headers["Cache-Control"] = "no-store";
        context.Response.ContentType = contentType;
        context.Response.ContentLength64 = bytes.Length;
        context.Response.OutputStream.Write(bytes, 0, bytes.Length);
    }

    // ---- commands -------------------------------------------------------
    // Web requests arrive on the server thread; Unity objects are only touched on the main thread.

    private readonly Queue<(string key, string value)> pending = new();
    private string cachedState = "{}";
    private string cachedProbe = "";
    private float nextStateRefresh;

    private void EnqueueSet(string key, string value)
    {
        lock (sync)
            pending.Enqueue((key, value));
    }

    private void Update()
    {
        // Keep a ready-to-send snapshot: the HTTP thread never touches Unity objects.
        if (Time.unscaledTime >= nextStateRefresh)
        {
            nextStateRefresh = Time.unscaledTime + 0.5f;
            cachedState = BuildStateJson();
            cachedProbe = BuildProbeText();
        }

        (string key, string value)[] commands;
        lock (sync)
        {
            if (pending.Count == 0)
                return;
            commands = pending.ToArray();
            pending.Clear();
        }

        foreach (var command in commands)
            Apply(command.key, command.value);

        cachedState = BuildStateJson();
        cachedProbe = BuildProbeText();
    }

    private static bool TryFloat(string value, out float result) =>
        float.TryParse(value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out result);

    private static bool TryInt(string value, out int result) =>
        int.TryParse(value, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out result);

    private void Apply(string key, string value)
    {
        var game = GreenhouseGameManager.Instance;
        var flash = GardenRuntime.Flashlight;
        var lever = GardenRuntime.Lever;
        var cats = GardenRuntime.Caterpillars;
        var water = waterSpawner != null ? waterSpawner.GetComponent<WaterSpawner>() : null;

        switch (key)
        {
            // ---- game ----
            case "stress":
                foreach (var plant in FindPlants())
                    plant.SetStressEnabled(value == "1");
                break;
            case "stressRate":
                if (game != null && TryFloat(value, out var rate))
                    game.SetStressRate(rate);
                break;
            case "timer":
                if (game != null && TryFloat(value, out var seconds))
                    game.SetTimeRemaining(seconds);
                break;
            case "difficulty":
                if (game != null && TryInt(value, out var diff))
                    game.SetDifficulty(diff);
                break;
            case "rain":
                if (rainParticles != null)
                    rainParticles.SetActive(value == "1");
                break;
            case "start":
                game?.StartRound();
                break;
            case "pause":
                game?.TogglePause();
                break;
            case "reset":
                game?.ResetRound();
                break;
            case "input":
                var mode = DesktopInputMode.Instance;
                if (mode != null)
                    mode.SetDesktopControls(value == "desktop");
                else
                    Debug.Log("[DebugConsole] DesktopInputMode не найден в сцене.");
                break;

            // ---- plants ----
            case "stressAll":
                if (TryFloat(value, out var allStress))
                    foreach (var plant in FindPlants())
                        plant.ResetStress(allStress);
                break;
            case "stressFeed":
                SetPlantStress(PlantCareType.Feed, value);
                break;
            case "stressWater":
                SetPlantStress(PlantCareType.Water, value);
                break;
            case "stressConsole":
                SetPlantStress(PlantCareType.Console, value);
                break;
            case "feedReduction":
                if (TryFloat(value, out var feedReduction))
                    foreach (var zone in FindZones(PlantCareType.Feed))
                        zone.SetStressReduction(feedReduction);
                break;
            case "waterReduction":
                if (TryFloat(value, out var waterReduction))
                    foreach (var zone in FindZones(PlantCareType.Water))
                        zone.SetWaterReduction(waterReduction);
                break;

            // ---- flashlight ----
            case "flashOn":
                flash?.SetOn(value == "1");
                break;
            case "flashCharge":
                if (flash != null && TryFloat(value, out var charge))
                    flash.SetCharge(charge);
                break;
            case "flashBattery":
                if (flash != null && TryFloat(value, out var battery))
                    flash.SetBatteryOverride(battery);
                break;
            case "flashNeonCare":
                if (flash != null && TryFloat(value, out var flashCare))
                    flash.SetNeonCare(flashCare);
                break;
            case "flashAngle":
                if (flash != null && TryFloat(value, out var angle))
                    flash.SetBeamShape(angle, -1f, -1f);
                break;
            case "flashRange":
                if (flash != null && TryFloat(value, out var range))
                    flash.SetBeamShape(-1f, range, -1f);
                break;
            case "flashIntensity":
                if (flash != null && TryFloat(value, out var intensity))
                    flash.SetBeamShape(-1f, -1f, intensity);
                break;
            case "flashHome":
                flash?.ResetToHome("консоль");
                break;

            // ---- lamp / lever ----
            case "lampOn":
                lever?.SetLamp(value == "1");
                break;
            case "lampDuration":
                if (lever != null && TryFloat(value, out var lampDuration))
                    lever.SetDuration(lampDuration);
                break;
            case "lampNeonCare":
                if (lever != null && TryFloat(value, out var lampCare))
                    lever.SetNeonCare(lampCare);
                break;
            case "lampIntensity":
                if (lever != null && TryFloat(value, out var lampIntensity))
                    lever.SetIntensity(lampIntensity);
                break;
            case "lampPullAngle":
                if (lever != null && TryFloat(value, out var pullAngle))
                    lever.SetPullAngle(pullAngle);
                break;

            // ---- drop / weather / atmosphere / flytrap ----
            case "dropSpeed":
                if (TryFloat(value, out var dropSpeed)) GardenUtil.DropSpeed = Mathf.Max(0.05f, dropSpeed);
                break;
            case "dropAccel":
                if (TryFloat(value, out var dropAccel)) GardenUtil.DropAcceleration = Mathf.Max(0.01f, dropAccel);
                break;
            case "stormStart":
                var weatherForStart = FindAnyObjectByType<GreenhouseWeather>();
                if (weatherForStart != null && TryFloat(value, out var stormStart)) weatherForStart.StormStartLevel = stormStart;
                break;
            case "stormRain":
                var weatherForRain = FindAnyObjectByType<GreenhouseWeather>();
                if (weatherForRain != null && TryFloat(value, out var stormRain)) weatherForRain.RainRateMax = stormRain;
                break;
            case "stormFog":
                var weatherForFog = FindAnyObjectByType<GreenhouseWeather>();
                if (weatherForFog != null && TryFloat(value, out var stormFog)) weatherForFog.StormFogDensity = stormFog;
                break;
            case "stormBoost":
                var weatherForBoost = FindAnyObjectByType<GreenhouseWeather>();
                if (weatherForBoost != null && TryFloat(value, out var stormBoost)) weatherForBoost.LightningBoost = stormBoost;
                break;
            case "stormLightning":
                FindAnyObjectByType<GreenhouseWeather>()?.TriggerLightning();
                break;
            case "atmoBloom":
                if (GardenRuntime.Atmosphere != null && TryFloat(value, out var atmoBloom)) GardenRuntime.Atmosphere.BloomIntensity = atmoBloom;
                break;
            case "atmoMoon":
                if (GardenRuntime.Atmosphere != null && TryFloat(value, out var atmoMoon)) GardenRuntime.Atmosphere.MoonIntensity = atmoMoon;
                break;
            case "atmoVignette":
                if (GardenRuntime.Atmosphere != null && TryFloat(value, out var atmoVignette)) GardenRuntime.Atmosphere.VignetteStorm = atmoVignette;
                break;
            case "hoseOverhang":
                if (GardenRuntime.Hose != null && TryFloat(value, out var hoseOverhang))
                    GardenRuntime.Hose.SetTipOverhang(hoseOverhang < 0f ? -1f : hoseOverhang);
                break;
            case "lampCooldown":
                if (lever != null && TryFloat(value, out var lampCooldown))
                    lever.SetCooldown(lampCooldown);
                break;
            case "flytrapChew":
                GardenRuntime.Flytrap?.PlayChew();
                break;
            case "flytrapSway":
                GardenRuntime.Flytrap?.SetSway(value == "1");
                break;

            // ---- water ----
            case "water":
                if (waterSpawner != null)
                    waterSpawner.SetActive(value == "1");
                break;
            case "waterEmit":
                water?.SetEmission(value == "1");
                break;
            case "waterInterval":
                if (water != null && TryFloat(value, out var interval))
                    water.SetInterval(interval);
                break;
            case "waterSpeed":
                if (water != null && TryFloat(value, out var waterSpeed))
                    water.SetFlowSpeed(waterSpeed);
                break;
            case "waterDownSpeed":
                if (water != null && TryFloat(value, out var downSpeed))
                    water.SetDownSpeed(downSpeed);
                break;
            case "waterDropWidth":
                if (water != null && TryFloat(value, out var dropWidth))
                    water.SetDropWidth(dropWidth);
                break;
            case "waterDrop":
                water?.SpawnDrop();
                break;

            // ---- caterpillars ----
            case "catSpawn":
                if (cats != null && TryInt(value, out var catCount))
                    cats.SpawnNow(catCount);
                break;
            case "catRespawn":
                if (cats != null && TryFloat(value, out var catRespawn))
                    cats.SetRespawnInterval(catRespawn);
                break;
            case "catMax":
                if (cats != null && TryInt(value, out var catMax))
                    cats.SetMaxAlive(catMax);
                break;
            case "catRespawnAll":
                cats?.RespawnAll();
                break;
        }

        Debug.Log($"[DebugConsole] {key} = {value}");
    }

    private static void SetPlantStress(PlantCareType careType, string value)
    {
        if (!TryFloat(value, out var stress)) return;
        var plant = GardenRuntime.FindPlant(careType);
        if (plant != null) plant.ResetStress(stress);
    }

    private static PlantStress[] FindPlants() =>
        UnityEngine.Object.FindObjectsByType<PlantStress>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);

    private static List<PlantCareZone> FindZones(PlantCareType careType)
    {
        var result = new List<PlantCareZone>();
        foreach (var zone in UnityEngine.Object.FindObjectsByType<PlantCareZone>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            if (zone != null && zone.CareType == careType) result.Add(zone);
        return result;
    }

    private static string F(float value) => value.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
    private static string B(bool value) => value ? "true" : "false";

    private string BuildStateJson()
    {
        var game = GreenhouseGameManager.Instance;
        var plants = FindPlants();
        var stress = string.Join(",", System.Array.ConvertAll(plants, plant =>
            $"{{name:\"{Escape(plant.name)}\",value:{F(plant.Stress)},care:\"{plant.CareType}\"}}"));
        var flash = GardenRuntime.Flashlight;
        var lever = GardenRuntime.Lever;
        var cats = GardenRuntime.Caterpillars;
        var water = waterSpawner != null ? waterSpawner.GetComponent<WaterSpawner>() : null;
        var feedZone = FindZones(PlantCareType.Feed);
        var waterZone = FindZones(PlantCareType.Water);

        return "{" +
               $"\"running\":{B(game != null && game.IsRunning)}," +
               $"\"paused\":{B(game != null && game.IsPaused)}," +
               $"\"desktopMode\":{B(DesktopInputMode.IsDesktopMode)}," +
               $"\"difficulty\":{(game != null ? (int)game.Difficulty : 1)}," +
               $"\"remaining\":{F(game != null ? game.RemainingSeconds : 0f)}," +
               $"\"stressRate\":{F(game != null ? game.CurrentStressRate : 0f)}," +
               $"\"stressRamp\":{F(game != null ? game.StressRamp : 1f)}," +
               $"\"stressEnabled\":{B(plants.Length > 0 && plants[0].StressEnabled)}," +
               $"\"water\":{B(waterSpawner != null && waterSpawner.activeSelf)}," +
               $"\"rain\":{B(rainParticles != null && rainParticles.activeSelf)}," +
               $"\"plants\":[{stress}]," +
               $"\"flashlight\":{{\"on\":{B(flash != null && flash.IsOn)},\"charge\":{F(flash != null ? flash.Charge : 0f)},\"battery\":{F(flash != null ? flash.BatterySecondsNow : 0f)},\"neonCare\":{F(flash != null ? flash.NeonCarePerSecond : 0f)},\"angle\":{F(flash != null ? flash.LightAngle : 0f)},\"range\":{F(flash != null ? flash.LightRange : 0f)},\"intensity\":{F(flash != null ? flash.LightIntensity : 0f)}}}," +
               $"\"lamp\":{{\"on\":{B(lever != null && lever.LampOn)},\"left\":{F(lever != null ? lever.LampSecondsLeft : 0f)},\"duration\":{F(lever != null ? lever.LampDuration : 0f)},\"neonCare\":{F(lever != null ? lever.NeonCarePerSecond : 0f)},\"intensity\":{F(lever != null ? lever.LampIntensity : 0f)},\"pullAngle\":{F(lever != null ? lever.PullAngle : 0f)},\"cooldown\":{F(lever != null ? lever.LampCooldownNow : 0f)},\"cooldownLeft\":{F(lever != null ? lever.CooldownLeft : 0f)}}}," +
               $"\"hose\":{{\"emit\":{B(water != null && water.Emitting)},\"interval\":{F(water != null ? water.DropInterval : 0f)},\"speed\":{F(water != null ? water.ForwardSpeed : 0f)},\"downSpeed\":{F(water != null ? water.DownSpeed : 0f)},\"dropWidth\":{F(water != null ? water.DropWidth : 0f)},\"overhang\":{F(GardenRuntime.Hose != null ? GardenRuntime.Hose.TipOverhang : 0f)}}}," +
               $"\"caterpillars\":{{\"alive\":{(cats != null ? cats.AliveCount : 0)},\"respawn\":{F(cats != null ? cats.RespawnInterval : 0f)},\"max\":{(cats != null ? cats.MaxAlive : 0)}}}," +
               $"\"feedReduction\":{F(feedZone.Count > 0 ? feedZone[0].StressReduction : 0f)}," +
               $"\"waterReduction\":{F(waterZone.Count > 0 ? waterZone[0].WaterReductionPerDrop : 0f)}," +
               $"\"drop\":{{\"speed\":{F(GardenUtil.DropSpeed)},\"accel\":{F(GardenUtil.DropAcceleration)}}}," +
               $"\"weather\":{{{WeatherStateJson()}}}," +
               $"\"atmosphere\":{{{AtmosphereStateJson()}}}," +
               $"\"flytrap\":{{\"chew\":{B(GardenRuntime.Flytrap != null && GardenRuntime.Flytrap.HasChew)},\"sway\":{B(GardenRuntime.Flytrap != null && GardenRuntime.Flytrap.SwayOn)},\"chewClip\":\"{Escape(GardenRuntime.Flytrap != null ? GardenRuntime.Flytrap.ChewClipName : "-")}\",\"swayClip\":\"{Escape(GardenRuntime.Flytrap != null ? GardenRuntime.Flytrap.SwayClipName : "-")}\"}}" +
               "}";
    }

    private static string WeatherStateJson()
    {
        var weather = FindAnyObjectByType<GreenhouseWeather>();
        if (weather == null) return "\"present\":false";
        return $"\"present\":true,\"storm\":{B(weather.IsStorm)},\"level\":{F(weather.StormLevel)},\"stormStart\":{F(weather.StormStartLevel)},\"rainRate\":{F(weather.RainRateMax)},\"fog\":{F(weather.StormFogDensity)},\"lightningBoost\":{F(weather.LightningBoost)}";
    }

    private static string AtmosphereStateJson()
    {
        var atmosphere = GardenRuntime.Atmosphere;
        if (atmosphere == null) return "\"present\":false";
        return $"\"present\":true,\"storm\":{F(atmosphere.StormLevel)},\"bloom\":{F(atmosphere.BloomIntensity)},\"moon\":{F(atmosphere.MoonIntensity)},\"vignetteStorm\":{F(atmosphere.VignetteStorm)}";
    }

    private string BuildProbeText()
    {
        var sb = new StringBuilder();
        foreach (var line in GardenRuntime.ProbeLines)
            sb.AppendLine(line);

        var camera = Camera.main;
        sb.AppendLine("---- live ----");
        sb.AppendLine($"lookDir={(camera != null ? camera.transform.forward.ToString("F3") : "-")} camera={(camera != null ? GardenUtil.PathOf(camera.transform) + " pos=" + camera.transform.position.ToString("F2") : "NULL")}");

        var spawner = waterSpawner != null ? waterSpawner.transform : null;
        if (spawner != null) sb.AppendLine($"waterSpawner pos={spawner.position.ToString("F2")} fwd={spawner.forward.ToString("F3")} parent={(spawner.parent != null ? GardenUtil.PathOf(spawner.parent) : "-")}");

        foreach (var name in new[] { "Hose | Lance", "Hose | Flexible", "Hose | Follow", "Hose_Tail", "Hose | Path", "Hose | Adapter & dock", "Flashlight", "Flashlight_Beam", "SW_MainLight", "Pendant | Diffuser", "Feed | Plain rim" })
        {
            var t = GardenUtil.Find(name);
            if (t != null) sb.AppendLine($"{name}: pos={t.position.ToString("F2")} rot={t.eulerAngles.ToString("F0")} lossy={t.lossyScale.ToString("F2")} parent={(t.parent != null ? t.parent.name : "-")} {GardenUtil.DescribeBounds(t)}");
        }

        var flash = GardenRuntime.Flashlight;
        if (flash != null) sb.AppendLine($"flashlight: on={flash.IsOn} charge={F(flash.Charge)} battery={F(flash.BatterySecondsNow)} pos={flash.transform.position.ToString("F2")}");
        var lever = GardenRuntime.Lever;
        if (lever != null) sb.AppendLine($"lever: lampOn={lever.LampOn} left={F(lever.LampSecondsLeft)}");
        var cats = GardenRuntime.Caterpillars;
        if (cats != null) sb.AppendLine($"caterpillars: alive={cats.AliveCount}");

        foreach (var zone in FindObjectsByType<PlantCareZone>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            if (zone != null) sb.AppendLine($"zone {zone.CareType}: pos={zone.transform.position.ToString("F2")} plant={(zone.Plant != null ? zone.Plant.name : "NULL")} bounds={(zone.GetComponent<Collider>() is BoxCollider box ? "box=" + box.size.ToString("F2") : "-")}");

        foreach (var plant in FindPlants())
        {
            var boundsText = plant.TryGetVisualBounds(out var b) ? $"center={b.center.ToString("F2")} size={b.size.ToString("F2")}" : "bounds=-";
            sb.AppendLine($"plant {plant.CareType}: stress={F(plant.Stress)} pos={plant.transform.position.ToString("F2")} {boundsText}");
        }

        return sb.ToString();
    }

    private static string Escape(string text) => text.Replace("\\", "\\\\").Replace("\"", "\\\"");

    private static string Num(string id, string label, string step = "any") =>
        "<div class=\"row\">" + label + " <input type=\"number\" id=\"" + id + "\" step=\"" + step + "\"><button onclick=\"setv('" + id + "')\">OK</button></div>";

    private static string Page() =>
        "<!doctype html><html lang=\"ru\"><head><meta charset=\"utf-8\"><title>Angry Garden - Debug</title>" +
        "<style>" +
        "body{font:14px/1.4 system-ui,sans-serif;background:#14181c;color:#e6edf3;margin:24px;max-width:900px}" +
        "h1{font-size:18px;margin:0 0 16px}h2{font-size:14px;margin:0 0 8px;color:#7ee2a8}" +
        "section{background:#1c2228;border:1px solid #2b333b;border-radius:8px;padding:12px 16px;margin-bottom:12px}" +
        "label{display:flex;align-items:center;gap:8px;margin:6px 0}" +
        "input[type=number]{width:110px;background:#0f1316;color:#e6edf3;border:1px solid #333c45;border-radius:4px;padding:4px 6px}" +
        "button{background:#2d6a4f;color:#fff;border:0;border-radius:5px;padding:6px 12px;cursor:pointer;margin:2px}" +
        "button:hover{background:#357a5b}" +
        ".row{display:flex;gap:8px;flex-wrap:wrap;align-items:center;margin:4px 0}" +
        ".plant{display:flex;justify-content:space-between;border-bottom:1px solid #262e36;padding:4px 0}" +
        ".val{color:#7ee2a8;font-variant-numeric:tabular-nums}" +
        ".err{color:#ff7b72}" +
        "pre{white-space:pre-wrap;font:12px/1.35 ui-monospace,Consolas,monospace;color:#c9d4de;max-height:420px;overflow:auto;background:#0f1316;padding:10px;border-radius:6px}" +
        "</style></head><body>" +
        "<h1>Angry Garden - отладка (только локально)</h1>" +
        "<section><h2>Раунд</h2><div class=\"row\">" +
        "<button onclick=\"fetch('/api/start',{method:'POST',cache:'no-store'}).then(refresh)\">Старт</button>" +
        "<button onclick=\"fetch('/api/pause',{method:'POST',cache:'no-store'}).then(refresh)\">Пауза</button>" +
        "<button onclick=\"fetch('/api/reset',{method:'POST',cache:'no-store'}).then(refresh)\">Сброс</button>" +
        "<span id=\"status\">...</span></div>" +
        "<div class=\"row\"><b>Сложность:</b>" +
        "<button onclick=\"setv('difficulty',0)\">Лёгкая</button>" +
        "<button onclick=\"setv('difficulty',1)\">Средняя</button>" +
        "<button onclick=\"setv('difficulty',2)\">Тяжёлая</button>" +
        "<span id=\"diff\"></span></div>" +
        Num("timer", "Осталось секунд") +
        Num("stressRate", "Скорость роста стресса, %/с") +
        "</section>" +
        "<section><h2>Управление</h2><div class=\"row\">" +
        "<button onclick=\"fetch('/api/input?mode=desktop',{method:'POST',cache:'no-store'}).then(refresh)\">Мышь+WASD</button>" +
        "<button onclick=\"fetch('/api/input?mode=vr',{method:'POST',cache:'no-store'}).then(refresh)\">VR-контроллеры</button>" +
        "<span id=\"input\"></span></div></section>" +
        "<section><h2>Растения и стресс</h2>" +
        "<label><input type=\"checkbox\" id=\"stress\" onchange=\"setv('stress', this.checked?1:0)\"> Стресс растений включён</label>" +
        "<div id=\"plants\"></div>" +
        Num("stressAll", "Стресс всем, %") +
        Num("stressFeed", "Стресс мухоловки, %") +
        Num("stressWater", "Стресс кувшиночника, %") +
        Num("stressConsole", "Стресс неонового цветка, %") +
        Num("feedReduction", "Кормление: -% за личинку") +
        Num("waterReduction", "Полив: -% за каплю") +
        "</section>" +
        "<section><h2>Фонарик</h2>" +
        "<div class=\"row\"><label><input type=\"checkbox\" id=\"flashOn\" onchange=\"setv('flashOn', this.checked?1:0)\"> Включён</label><span id=\"flashInfo\"></span></div>" +
        Num("flashCharge", "Заряд 0..1") +
        Num("flashBattery", "Ресурс, с (0 = по сложности)") +
        Num("flashNeonCare", "Успокоение неона, %/с") +
        Num("flashAngle", "Угол луча, °") +
        Num("flashRange", "Дальность, м") +
        Num("flashIntensity", "Яркость") +
        "</section>" +
        "<section><h2>Лампа и рычаг</h2>" +
        "<div class=\"row\"><label><input type=\"checkbox\" id=\"lampOn\" onchange=\"setv('lampOn', this.checked?1:0)\"> Лампа горит</label><span id=\"lampInfo\"></span></div>" +
        Num("lampDuration", "Длительность, с") +
        Num("lampNeonCare", "Успокоение неона, %/с") +
        Num("lampIntensity", "Яркость лампы") +
        Num("lampPullAngle", "Угол рычага, °") +
        Num("lampCooldown", "Перезарядка лампы, с") +
        "</section>" +
        "<section><h2>Вода</h2>" +
        "<label><input type=\"checkbox\" id=\"water\" onchange=\"setv('water', this.checked?1:0)\"> Water_Spawner активен</label>" +
        "<label><input type=\"checkbox\" id=\"waterEmit\" onchange=\"setv('waterEmit', this.checked?1:0)\"> Поток включён</label>" +
        Num("waterInterval", "Интервал капель, с") +
        Num("waterSpeed", "Скорость вперёд, м/с") +
        Num("waterDownSpeed", "Скорость вниз, м/с") +
        Num("waterDropWidth", "Размер капли, м") +
        Num("hoseOverhang", "Шланг: выступ за хвост, м (-1 = авто)") +
        "<div class=\"row\"><button onclick=\"setv('waterDrop',1)\">Выпустить каплю</button></div>" +
        "</section>" +
        "<section><h2>Личинки</h2>" +
        Num("catSpawn", "Заспавнить сейчас, шт") +
        Num("catRespawn", "Интервал респавна, с") +
        Num("catMax", "Максимум живых") +
        "<div class=\"row\"><button onclick=\"setv('catRespawnAll',1)\">Переспавнить все</button><span id=\"catInfo\"></span></div>" +
        "</section>" +
        "<section><h2>Погода и атмосфера</h2>" +
        "<label><input type=\"checkbox\" id=\"rain\" onchange=\"setv('rain', this.checked?1:0)\"> Дождь активен</label>" +
        Num("stormStart", "Шторм со старта, 0..1") +
        Num("stormRain", "Дождь на пике, капель/с") +
        Num("stormFog", "Туман на пике") +
        Num("stormBoost", "Яркость молнии") +
        "<div class=\"row\"><button onclick=\"setv('stormLightning',1)\">Молния сейчас</button><span id=\"weatherInfo\"></span></div>" +
        Num("atmoBloom", "Bloom (свечение)") +
        Num("atmoMoon", "Луна / холодный свет") +
        Num("atmoVignette", "Виньетка в шторм, 0..1") +
        "</section>" +
        "<section><h2>Анимация мухоловки и опускание предметов</h2>" +
        "<div class=\"row\"><button onclick=\"setv('flytrapChew',1)\">Укус / жевание</button><label><input type=\"checkbox\" id=\"flytrapSway\" onchange=\"setv('flytrapSway', this.checked?1:0)\"> Покачивание</label><span id=\"flytrapInfo\"></span></div>" +
        Num("dropSpeed", "Скорость опускания, м/с") +
        Num("dropAccel", "Ускорение опускания, м/с²") +
        "</section>" +
        "<section><h2>Диагностика (probe)</h2><div class=\"row\"><button onclick=\"loadProbe()\">Обновить</button></div><pre id=\"probe\">...</pre></section>" +
        "<script>" +
        "const $ = id => document.getElementById(id);" +
        "async function setv(k, v){ try{ if(v===undefined){ const el=$(k); v = el.type==='checkbox' ? (el.checked?1:0) : el.value; } await fetch('/api/set?'+k+'='+encodeURIComponent(v),{cache:'no-store'}); refresh(); }catch(e){ $('status').textContent='нет связи с игрой'; } }" +
        "function fill(id, v){ const el=$(id); if(!el) return; if(el.type==='checkbox'){ el.checked=!!v; } else if(document.activeElement!==el){ el.value=(v===undefined||v===null)?'':v; } }" +
        "async function loadProbe(){ try{ $('probe').textContent = await (await fetch('/api/probe',{cache:'no-store'})).text(); }catch(e){ $('probe').textContent='нет связи с игрой'; } }" +
        "async function refresh(){" +
        "  try{" +
        "    const s = await (await fetch('/api/state',{cache:'no-store'})).json();" +
        "    if(!s.flashlight){ return; }" +
        "    $('status').textContent = s.running ? (s.paused ? 'пауза' : 'раунд идёт') : 'раунд не запущен';" +
        "    $('diff').textContent = 'сейчас: ' + ['Лёгкая','Средняя','Тяжёлая'][s.difficulty];" +
        "    $('input').textContent = 'сейчас: ' + (s.desktopMode ? 'мышь+WASD' : 'VR-контроллеры');" +
        "    fill('timer', Math.round(s.remaining));" +
        "    fill('stress', s.stressEnabled);" +
        "    fill('rain', s.rain);" +
        "    fill('water', s.water);" +
        "    fill('waterEmit', s.hose.emit);" +
        "    fill('waterInterval', s.hose.interval); fill('waterSpeed', s.hose.speed); fill('waterDownSpeed', s.hose.downSpeed); fill('waterDropWidth', s.hose.dropWidth); fill('hoseOverhang', s.hose.overhang);" +
        "    fill('flashOn', s.flashlight.on); fill('flashCharge', s.flashlight.charge); fill('flashBattery', s.flashlight.battery); fill('flashNeonCare', s.flashlight.neonCare);" +
        "    fill('flashAngle', s.flashlight.angle); fill('flashRange', s.flashlight.range); fill('flashIntensity', s.flashlight.intensity);" +
        "    $('flashInfo').textContent = 'заряд ' + Math.round(s.flashlight.charge*100) + '%, ресурс ' + s.flashlight.battery + ' с';" +
        "    fill('lampOn', s.lamp.on); fill('lampDuration', s.lamp.duration); fill('lampNeonCare', s.lamp.neonCare); fill('lampIntensity', s.lamp.intensity); fill('lampPullAngle', s.lamp.pullAngle); fill('lampCooldown', s.lamp.cooldown);" +
        "    $('lampInfo').textContent = s.lamp.on ? ('осталось ' + s.lamp.left.toFixed(1) + ' с') : (s.lamp.cooldownLeft > 0 ? ('остывает ' + s.lamp.cooldownLeft.toFixed(1) + ' с') : 'выключена');" +
        "    fill('feedReduction', s.feedReduction); fill('waterReduction', s.waterReduction);" +
        "    fill('catRespawn', s.caterpillars.respawn); fill('catMax', s.caterpillars.max);" +
        "    $('catInfo').textContent = 'живых: ' + s.caterpillars.alive;" +
        "    if(s.weather){ fill('stormStart', s.weather.stormStart); fill('stormRain', s.weather.rainRate); fill('stormFog', s.weather.fog); fill('stormBoost', s.weather.lightningBoost); $('weatherInfo').textContent = s.weather.present ? ('шторм: ' + Math.round(s.weather.level*100) + '%') : 'нет'; }" +
        "    if(s.atmosphere){ fill('atmoBloom', s.atmosphere.bloom); fill('atmoMoon', s.atmosphere.moon); fill('atmoVignette', s.atmosphere.vignetteStorm); }" +
        "    if(s.flytrap){ fill('flytrapSway', s.flytrap.sway); $('flytrapInfo').textContent = (s.flytrap.chew ? ('клип: ' + s.flytrap.chewClip) : 'клипов нет'); }" +
        "    if(s.drop){ fill('dropSpeed', s.drop.speed); fill('dropAccel', s.drop.accel); }" +
        "    $('plants').innerHTML = s.plants.map(p => '<div class=\"plant\"><span>'+p.name+'</span><span class=\"val\">'+p.value.toFixed(1)+'%</span></div>').join('');" +
        "  }catch(e){ $('status').textContent='нет связи с игрой'; $('status').className='err'; }" +
        "}" +
        "setInterval(refresh, 1000); refresh();" +
        "</script></body></html>";
}
