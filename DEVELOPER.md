# Angry garden — для разработчика

## 1. Как всё устроено

Сцена `Assets/Scenes/main.unity` почти не содержит игровых компонентов: она авторится вручную (модель `vr.blend`, World Canvas, XR Origin, вода, погода, менеджер). Почти все механики «приклеиваются» в рантайме к объектам, найденным по имени:

- `GardenRuntime` (`[RuntimeInitializeOnLoadMethod(AfterSceneLoad)]`) создаёт объект `Garden Runtime` и в `Awake()` вызывает:
  `SetupMarks` → `SetupPitcherMouth` → `SetupFlashlight` → `SetupLampLever` → `SetupHose` → `SetupCaterpillars` → `SetupAtmosphere` → `SetupFlytrapAnimation`.
- `UiRuntimeAdditions` (`RuntimeInitializeOnLoadMethod(AfterSceneLoad)`) сразу обрабатывает активную сцену (важно: `AfterSceneLoad` срабатывает уже ПОСЛЕ `sceneLoaded` первой сцены) и добавляет в `Shift HUD` кнопку **ПАУЗА**, а в `Pause Menu` переподключает **ПРОДОЛЖИТЬ**.
- `DesktopLocomotionController` и `DesktopUiRaycaster` — ПК-режим (WASD + мышь + клик по центру). Включается, только если `DesktopInputMode.IsDesktopMode` (в редакторе без активного XR-устройства; на `UNITY_ANDROID` всегда выключен).
- Если в редакторе виден шлем (Quest Link / Air Link), `XRSettings.isDeviceActive == true` → `IsDesktopMode == false`, включается VR-путь (XR Interaction Toolkit). **XR Device Simulator при этом выключен** (`useSimulator = !desktopMode && !HasRealHeadset`), иначе он добавил бы симулированные HMD/контроллеры и убрал бы реальный HMD из InputSystem. Симулятор включается только при `desktopControls = false` без шлема (консольный `/api/input?mode=vr`).

Ключевые точки входа:

| Файл | Что делает |
|---|---|
| `GardenRuntime.cs` | бутстрап, поиск объектов, probe-отчёт (`/api/probe`) |
| `GreenhouseGameManager.cs` | меню, раунд, таймер, сложности, стресс-рейт, пауза (`F1`), финиш |
| `PlantStress.cs` | модель стресса одного растения (0–100), `ReduceStress` |
| `PlantCareZone.cs` | trigger-зоны: кормление (`Feed`) и капля воды (`Water`) |
| `WaterSpawner.cs` | спавн капель (интервал, скорость, ширина) |
| `HoseController.cs` | шланг: захват, змеиный изгиб по костям, `Hose_Tail`, «дом» при запуске, возврат, вода только в руке |
| `FlashlightController.cs` | фонарик: заряд, луч, попадание в неон, успокоение, «только в руке» |
| `LampLever.cs` | рычаг `SW_MainLight`, лампа-подвес, кулдаун, случайное мерцание, успокоение неона |
| `CaterpillarSpawner.cs` | 5 личинок на обруче, респавн по сложности |
| `FeedableFood.cs` | маркер «это еда» для личинки |
| `GreenhouseWeather.cs` | шторм и постоянный туман: дождь, туман, молнии, солнце, ambient |
| `GardenAtmosphere.cs` | Volume (Bloom/Vignette/ColorAdjustments), луна, подсветка неона |
| `FlytrapAnimator.cs` + `Assets/Editor/ModelAnimationExtractor.cs` | анимация мухоловки из `Resources/Animations/Scene.anim` |
| `SlowDrop.cs` + `GardenUtil.cs` | плавное опускание предметов (`DropSpeed` и др.), коллайдеры, `EnsureGrab` |
| `DesktopLocomotionController.cs` | ПК: движение, обзор, захват/бросок, вкл/выкл симулятора |
| `DesktopUiRaycaster.cs` | ПК: клик по UI центром экрана (без GraphicRaycaster) |
| `DesktopInputMode.cs` | переключатель ПК/VR (`/api/input?mode=desktop|vr`), `HasRealHeadset` |
| `UiRuntimeAdditions.cs` | кнопка ПАУЗА в HUD, ПРОДОЛЖИТЬ в паузе |
| `DebugConsoleServer.cs` | веб-консоль `http://localhost:8787/` |

## 2. Где что подкрутить руками

> **Важно:** значения `[SerializeField]` в компонентах, которые лежат в сцене (`GreenhouseGameManager`, `PlantCareZone`, `WaterSpawner`, `GreenhouseWeather`, `PlantStress`, `DesktopLocomotionController`, `DebugConsoleServer`), берутся из **сцены**, а не из кода. Меняй их в Inspector (сцена `main.unity`) или в YAML сцены. Компоненты, которые добавляются в рантайме (`FlashlightController`, `LampLever`, `HoseController`, `CaterpillarSpawner`, `GardenAtmosphere`), берут значения из кода (дефолты полей).

### Фонарик (чаще всего)

`Assets/Scripts/FlashlightController.cs`:

| Что | Поле | Строка | Сейчас |
|---|---|---|---|
| Сила успокоения неона, %/с (Лёгкая / Средняя / Тяжёлая) | `neonCareByDifficulty` | 31 | `{ 5.5f, 4.8f, 4.2f }` |
| Множитель при разряженной батарее | `lowChargeCareFactor` | 32 | `0.7f` |
| Время работы батареи, с | `batterySecondsByDifficulty` | 20 | `{ 150f, 105f, 75f }` |
| Угол конуса | `lightAngle` | 24 | `42f` |
| Дальность | `lightRange` | 23 | `10f` |
| Яркость | `lightIntensity` | 25 | `7f` |

Попадание считается в `HitsNeon(out reason)` (строка ~346): конус + радиус растения + проверка перекрытий. Если луч упирается в декор рядом с цветком — смотри строку `[Flashlight] луч: попадает=False (перекрыто '...' на X м из Y м (радиус растения R м))` в логе; перекрытие ближе `distance - R - 0.05` блокирует. Лог пишется раз в секунду и сразу в момент смены попадание/промах.

### Сложность и темп

- `GreenhouseGameManager.cs`: `roundDuration` (19), `stressRateByDifficulty` (22), `stressRampByDifficulty` (24) — в сцене у объекта с менеджером.
- `PlantCareZone.cs`: `feedReductionByDifficulty` (17), `waterReductionByDifficulty` (18) — **в сцене** (обе зоны; для воды используется зона с `careType: 1`).
- `WaterSpawner.cs`: `dropInterval` (13), `forwardSpeed` (15), `initialDownSpeed` (16), `dropWidth` (14) — в сцене (сейчас `dropInterval: 0.07`).
- `LampLever.cs`: `lampDuration` (13), `neonCareByDifficulty` (17), `cooldownByDifficulty` (19), `pullAngle` (20), `lampIntensity` (26); мерцание: `flickerMinInterval` (31), `flickerMaxInterval` (32), `flickerMinDuration` (33), `flickerMaxDuration` (34), `flickerMaxDip` (36).
- `CaterpillarSpawner.cs`: `initialCount`, `maxAlive`, `respawnByDifficulty` (18).
- `HoseController.cs`: `flowSpeed` (18), `maxDroop` (24), `returnSpeed` (28), `returnTurnSpeed` (29).
- `GardenUtil.cs`: скорость/ускорение/старт плавного опускания `DropSpeed = 1.05`, `DropAcceleration = 2.25`, `DropStartSpeed = 0.12` (94–100).
- `GreenhouseWeather.cs`: `stormStartLevel` (24), `rainRateMax` (28), `lightningMinInterval/MaxInterval/Boost` (32–35), `clearFogDensity` (37), `stormFogDensity` (38) — в сцене.
- `GardenAtmosphere.cs`: `moonIntensity` (19), `neonAccentIntensity` (24), `bloomIntensity` (29) и др.
- `DesktopLocomotionController.cs`: `moveSpeed` (22), `lookSensitivity` (23), `grabDistance` (24), `grabHoldDistance` (25) — в сцене.

### Быстро, без перекомпиляции

Пока идёт Play, открой `http://localhost:8787/` — там поля для всех параметров и кнопки Старт / Пауза / Сброс / ПК / VR. Те же значения можно слать запросом: `curl "http://localhost:8787/api/set?flashNeonCare=10"`.

## 3. Отладочная консоль

`http://localhost:8787/` (`DebugConsoleServer`, порт 8787, стартует в `Awake`).

- `GET /api/state` — JSON: `running`, `paused`, `desktopMode`, `difficulty`, `remaining`, `stressRate`, `plants[]`, `flashlight{}`, `lamp{}`, `hose{}`, `caterpillars{}`, `weather{}`, `atmosphere{}`, `flytrap{}` и др.
- `GET /api/probe` — текстовый отчёт о найденных объектах (позиции, границы, компоненты, кости).
- `POST /api/start`, `/api/pause`, `/api/reset`.
- `POST /api/input?mode=desktop|vr` — переключить режим ввода в редакторе (на Android всегда VR; без шлема в режиме `vr` включается XR Device Simulator).
- `GET/POST /api/set?ключ=значение`:

| Группа | Ключи |
|---|---|
| Игра | `start`, `pause`, `reset`, `input`, `difficulty`, `timer`, `stressRate` |
| Стресс | `stressAll`, `stressFeed`, `stressWater`, `stressConsole` |
| Кормление / вода | `feedReduction`, `waterReduction` |
| Фонарик | `flashOn`, `flashCharge`, `flashBattery`, `flashNeonCare`, `flashAngle`, `flashRange`, `flashIntensity` |
| Лампа | `lampOn`, `lampDuration`, `lampNeonCare`, `lampIntensity`, `lampPullAngle`, `lampCooldown` |
| Шланг / вода | `hoseOverhang`, `water`, `waterEmit`, `waterInterval`, `waterSpeed`, `waterDownSpeed`, `waterDropWidth`, `waterDrop` |
| Личинки | `catSpawn`, `catRespawn`, `catMax`, `catRespawnAll` |
| Шторм / атмосфера | `stormStart`, `stormRain`, `stormFog`, `stormBoost`, `stormLightning`, `atmoBloom`, `atmoMoon`, `atmoVignette` |
| Прочее | `dropSpeed`, `dropAccel`, `rain`, `flytrapChew`, `flytrapSway` |

Примечание: `waterEmit`/`water` из консоли перебиваются `HoseController.Update` каждый кадр — эмиссия капель теперь следует правилу «идёт только пока шланг в руке» (`running && IsHeld`). Для теста воды без рук используй `water=1` (SetActive самого спавнера) или `waterDrop`.

## 4. Логи

`Logs/Editor.log` (кириллица в PowerShell выглядит кракозябрами — фильтруй по ASCII-префиксам):

- `[GameFlow]` — старт раунда, сложность, пауза, финиш, таймер.
- `[Flashlight]` — инициализация (включая центр и радиус неона), заряд, `ВКЛ/ВЫКЛ`, `луч: попадает=True/False (причина), успокоение X%/с, стресс неона N%`.
- `[Hose]` — параметры змеи, `кончик меша от кости Hose_31`, `Исходная позиция шланга запомнена (при запуске игры)`, `Старт раунда: шланг не на месте — возвращается...`, `вернулся на исходную позицию`.
- `[UI]` — `Кнопка 'ПАУЗА' создана в HUD 'Shift HUD'...` (если этой строки нет — кнопки в HUD не будет).
- `[Lamp]`, `[Care]`, `[Food]`, `[Weather]`, `[Atmosphere]`, `[Flytrap]`, `[Grab]`, `[DesktopUI]`.

## 5. VR в редакторе (Quest Link)

1. В `Assets/XR/XRGeneralSettingsPerBuildTarget.asset` у Standalone-настроек включён `m_InitManagerOnStart: 1` — OpenXR стартует при нажатии Play, если в системе активен OpenXR-runtime (Meta Quest Link).
2. `DesktopInputMode.IsDesktopMode` возвращает `false`, если `XRSettings.isDeviceActive` — поэтому при подключённом шлеме автоматически используется VR-путь, а XR Device Simulator остаётся выключенным.
3. XR Origin (XR Rig) стоит в `(-1.105, 0, -1.76)`, World Canvas — в `(-1.11, 1.55, 0.25)`, то есть в 2 м прямо перед игроком (лицом к +Z). На World Canvas есть `TrackedDeviceGraphicRaycaster`, на EventSystem — `XRUIInputModule`, у контроллеров рига есть Ray/NearFar/Direct-интеракторы, так что кнопки UI кликаются лучом и курком.
4. Требования к ПК: Meta Quest Link (Meta Horizon Link), активный OpenXR Runtime = Meta Quest Link, шлем в режиме разработчика, включён Link/Air Link.
5. Сборка APK (альтернатива): *File → Build Profiles → Android*; в проекте уже есть `Assets/Settings/Project Configuration/Android Preset.asset` (URP, `postProcessData`), OpenXR Meta Quest Support, `vr.blend` с `isReadable: 1`.

## 6. Подводные камни

- **Сцена меняется пользователем вручную.** Не пересоздавай UI и не трогай `ProjectAutoSetup.cs`, активный `XR Origin (XR Rig)`, `Assets/Models/vr.blend` без необходимости. Сцена `main.unity` и `vr.blend` — в Git LFS (`*.blend`). Если правишь `main.unity` снаружи, пока Unity открыта, Unity предложит перезагрузить сцену — это нормально.
- **`vr.blend.meta`:** `isReadable: 1` нужен для чтения скин-весов шланга (`MeasureTipOffsetLocal`). Если сбросить — в логе будет `[Hose] Меш шланга не читаемый...`, кончик перестанет точно попадать в `Hose_Tail`.
- **`Scene.anim`** (`Assets/Resources/Animations/Scene.anim`) — извлечённый клип мухоловки; Unity при реимпорте может менять `m_WrapMode` (1↔2) — это шум, не коммить. `GreenhouseSkybox.mat` Unity тоже иногда переписывает на float-шум — откатывать.
- **Кнопка паузы:** `Image` и `Text` — оба UI-графика, на одном GameObject их быть не может (`Can't add 'Image' ... because a 'Text' is already added`). Поэтому кнопка — новый объект с `Image + Button`, а подпись — дочерний объект `Label` с `Text`.
- **Кириллица в исходниках** — файлы в UTF-8; в PowerShell 5.1 читай через `-Encoding UTF8` или инструментом `read`.
- **Пауза:** `Time.timeScale = 0`; UI работает, т.к. EventSystem/XRUIInputModule не зависят от `timeScale`.
- **Шланг:** «дом» фиксируется в `HoseController.Init` (запуск игры) и больше не перезаписывается; на старте раунда, если шланг не на месте, включается возврат. Не вызывай `CancelReturn()` при захвате посторонних предметов.
- **Вода:** эмиссия управляется в `HoseController.Update` (`running && IsHeld`); `IsHeld` — ПК: `DesktopLocomotionController.IsHolding`, VR: `XRGrabInteractable.isSelected`.
- **Туман:** `GreenhouseWeather.ApplyClear/ApplyStorm/ApplyDawn` всегда держат `fog = true`, `ExponentialSquared`, плотность 0.11–0.15; `ResetWeather` больше не возвращает исходный «без тумана».
- **XR Device Simulator:** не включай его при активном шлеме; условие в `DesktopLocomotionController.Update` — `!desktopMode && !DesktopInputMode.HasRealHeadset`.
- **Дублирование `SetDifficulty`** (две кнопки-моста `SelectEasy` и `DifficultyButtonBridge.SelectEasy`) безвредно, но в логе видно два раза.
- **«Area light Light not baked»** — лампа-подвес в сцене Rectangle; `LampLever.Init` переводит её в Point при старте.
- **World Canvas** стоит в мире (`(-1.11, 1.55, 0.25)`), `facingCam=False` — это нормально для мировой доски; в VR она висит в 2 м перед игроком.
- **Сборка проверки компиляции без Unity:** `dotnet build "$env:TEMP\agcheck\check.csproj"` (проект-заглушка со ссылками на UnityEngine.dll из установленного редактора и URP/Core).
