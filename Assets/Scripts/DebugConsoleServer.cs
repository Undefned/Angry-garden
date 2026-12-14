using System.Collections.Generic;
using System.Net;
using System.Text;
using System.Threading;
using UnityEngine;

/// <summary>
/// In-game developer console served over HTTP on localhost, so parameters can be changed live
/// while the game runs (Editor or headset build). Opened in a browser: http://localhost:8787/
/// This is a development tool; it is not shown inside the game UI.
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
        AttachStressBars();
    }

    /// <summary>Adds a placeholder thermometer bar above every plant (runtime only, no scene edits).</summary>
    private static void AttachStressBars()
    {
        foreach (var plant in FindObjectsByType<PlantStress>(FindObjectsInactive.Include))
        {
            if (plant == null) continue;
            if (plant.GetComponent<PlantStressBar>() != null) continue;
            var bar = plant.gameObject.AddComponent<PlantStressBar>();
            // The bar offset is in the plant's local space; place it slightly above the plant.
            var serialized = new UnityEditor.SerializedObject(bar);
            serialized.FindProperty("plant").objectReferenceValue = plant;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            Debug.Log($"[StressBar] Добавлена шкала над '{plant.name}'.");
        }
    }

    /// <summary>Guarantees the desktop input-mode selector exists in the scene (Editor/PC dev builds).</summary>
    private static void EnsureDesktopMode()
    {
#if UNITY_ANDROID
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
    private string cachedState = "{\"running\":false,\"paused\":false,\"remaining\":0,\"stressEnabled\":false,\"water\":false,\"rain\":false,\"plants\":[]}";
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
    }

    private void Apply(string key, string value)
    {
        var game = GreenhouseGameManager.Instance;
        switch (key)
        {
            case "stress":
                foreach (var plant in FindPlants())
                    plant.SetStressEnabled(value == "1");
                break;
            case "stressRate":
                if (game != null && float.TryParse(value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var rate))
                    game.SetStressRate(rate);
                break;
            case "timer":
                if (game != null && float.TryParse(value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var seconds))
                    game.SetTimeRemaining(seconds);
                break;
            case "water":
                if (waterSpawner != null)
                    waterSpawner.SetActive(value == "1");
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
        }

        Debug.Log($"[DebugConsole] {key} = {value}");
    }

    private static PlantStress[] FindPlants() =>
        UnityEngine.Object.FindObjectsByType<PlantStress>(FindObjectsInactive.Exclude);

    private string BuildStateJson()
    {
        var game = GreenhouseGameManager.Instance;
        var plants = FindPlants();
        var stress = string.Join(",", System.Array.ConvertAll(plants, plant =>
            $"{{name:\"{Escape(plant.name)}\",value:{plant.Stress.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)}}}"));
        return "{" +
               $"\"running\":{(game != null && game.IsRunning ? "true" : "false")}," +
               $"\"paused\":{(game != null && game.IsPaused ? "true" : "false")}," +
               $"\"desktopMode\":{(DesktopInputMode.IsDesktopMode ? "true" : "false")}," +
               $"\"remaining\":{(game != null ? game.RemainingSeconds.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) : "0")}," +
               $"\"stressEnabled\":{(plants.Length > 0 && plants[0].StressEnabled ? "true" : "false")}," +
               $"\"water\":{(waterSpawner != null && waterSpawner.activeSelf ? "true" : "false")}," +
               $"\"rain\":{(rainParticles != null && rainParticles.activeSelf ? "true" : "false")}," +
               $"\"plants\":[{stress}]" +
               "}";
    }

    private static string Escape(string text) => text.Replace("\\", "\\\\").Replace("\"", "\\\"");

    private static string Page() =>
        "<!doctype html><html lang=\"ru\"><head><meta charset=\"utf-8\"><title>Angry Garden - Debug</title>" +
        "<style>" +
        "body{font:14px/1.4 system-ui,sans-serif;background:#14181c;color:#e6edf3;margin:24px;max-width:760px}" +
        "h1{font-size:18px;margin:0 0 16px}" +
        "section{background:#1c2228;border:1px solid #2b333b;border-radius:8px;padding:12px 16px;margin-bottom:12px}" +
        "label{display:flex;align-items:center;gap:8px;margin:6px 0}" +
        "input[type=number]{width:110px;background:#0f1316;color:#e6edf3;border:1px solid #333c45;border-radius:4px;padding:4px 6px}" +
        "button{background:#2d6a4f;color:#fff;border:0;border-radius:5px;padding:6px 12px;cursor:pointer}" +
        "button:hover{background:#357a5b}" +
        ".row{display:flex;gap:8px;flex-wrap:wrap;align-items:center}" +
        ".plant{display:flex;justify-content:space-between;border-bottom:1px solid #262e36;padding:4px 0}" +
        ".val{color:#7ee2a8;font-variant-numeric:tabular-nums}" +
        ".err{color:#ff7b72}" +
        "</style></head><body>" +
        "<h1>Angry Garden - отладка (только локально)</h1>" +
        "<section><div class=\"row\">" +
        "<button onclick=\"fetch('/api/start',{method:'POST',cache:'no-store'}).then(refresh)\">Старт</button>" +
        "<button onclick=\"fetch('/api/pause',{method:'POST',cache:'no-store'}).then(refresh)\">Пауза</button>" +
        "<button onclick=\"fetch('/api/reset',{method:'POST',cache:'no-store'}).then(refresh)\">Сброс</button>" +
        "<span id=\"status\">...</span>" +
        "</div></section>" +
        "<section><div class=\"row\"><b>Управление (ПК, редактор):</b>" +
        "<button onclick=\"fetch('/api/input?mode=desktop',{method:'POST',cache:'no-store'}).then(refresh)\">Мышь+WASD</button>" +
        "<button onclick=\"fetch('/api/input?mode=vr',{method:'POST',cache:'no-store'}).then(refresh)\">VR-контроллеры</button>" +
        "<span id=\"input\"></span></div></section>" +
        "<section>" +
        "<label><input type=\"checkbox\" id=\"stress\" onchange=\"cmd('stress='+(this.checked?1:0))\"> Стресс растений включён</label>" +
        "<div class=\"row\">Скорость роста стресса, %/с <input type=\"number\" id=\"rate\" step=\"0.1\" min=\"0\" value=\"1\">" +
        "<button onclick=\"cmd('stressRate='+document.getElementById('rate').value)\">Применить</button></div>" +
        "<div class=\"row\">Осталось секунд <input type=\"number\" id=\"timer\" step=\"1\" min=\"0\" value=\"300\">" +
        "<button onclick=\"cmd('timer='+document.getElementById('timer').value)\">Выставить</button></div>" +
        "</section>" +
        "<section>" +
        "<label><input type=\"checkbox\" id=\"water\" onchange=\"cmd('water='+(this.checked?1:0))\"> Water_Spawner активен</label>" +
        "<label><input type=\"checkbox\" id=\"rain\" onchange=\"cmd('rain='+(this.checked?1:0))\"> Дождь активен</label>" +
        "</section>" +
        "<section><div id=\"plants\"></div></section>" +
        "<script>" +
        "const $ = id => document.getElementById(id);" +
        "async function cmd(q){ try{ await fetch('/api/set?'+q,{cache:'no-store'}); refresh(); }catch(e){ $('status').textContent='нет связи с игрой'; } }" +
        "async function refresh(){" +
        "  try{" +
        "    const s = await (await fetch('/api/state',{cache:'no-store'})).json();" +
        "    $('status').textContent = s.running ? (s.paused ? 'пауза' : 'раунд идёт') : 'раунд не запущен';" +
        "    $('input').textContent = 'сейчас: ' + (s.desktopMode ? 'мышь+WASD' : 'VR-контроллеры');" +
        "    $('timer').value = Math.round(s.remaining);" +
        "    $('stress').checked = s.stressEnabled;" +
        "    $('water').checked = s.water;" +
        "    $('rain').checked = s.rain;" +
        "    $('plants').innerHTML = s.plants.map(p => '<div class=\"plant\"><span>'+p.name+'</span><span class=\"val\">'+p.value+'%</span></div>').join('');" +
        "  }catch(e){ $('status').textContent='нет связи с игрой'; $('status').className='err'; }" +
        "}" +
        "setInterval(refresh, 1000); refresh();" +
        "</script></body></html>";
}
