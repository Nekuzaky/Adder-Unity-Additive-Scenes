# API reference

Every public type of the `Nekuzaky.Stackr` namespace. Generated from the code by `Tools/make_api_docs.py`;
the guides ([Scripting](scripting.md), [Streaming](streaming.md)...) show how they fit together.

- [Loading scenes](#loading-scenes)
- [Components](#components)
- [Transitions](#transitions)
- [Cross-scene references](#cross-scene-references)
- [World state](#world-state)
- [Saves, settings and diagnostics](#saves-settings-and-diagnostics)
- [Custom loaders](#custom-loaders)

## Loading scenes

### Stackr

Additive scene loading. Every scene is reference counted: sets that share a scene load it once, switching between two sets only touches the scenes that differ, and unloads run before loads. await Stackr.Load(forest); Stackr.Switch(forest, cave).Completed += _ => Debug.Log("In the cave");

```csharp
public static partial class Stackr
```

| Member | Description |
|---|---|
| `public static StackrSettings Settings` | Scheduling options. Changes apply from the next frame. Defaults come from Project Settings > Stackr. |
| `public static bool IsBusy` | True while a scene loads or unloads, or unused assets are released. |
| `public static float Progress` | Average progress of the requests in flight, 1 when idle. Drive a loading bar with it. |
| `public static StackrStats Stats` | Counters and the recent event log. Null until the first request. |
| `public static event Action<string> SceneLoaded` | Raised with the scene's path when Stackr finished loading it. |
| `public static event Action<string> SceneUnloading` | Raised with the scene's path right before Stackr unloads it: its objects still exist. |
| `public static event Action<string> SceneUnloaded` | Raised with the scene's path when Stackr finished unloading it. |
| `public static event Action<SceneSet> SetLoaded` | Raised when a load or switch request completes: every scene of the set (and its includes) is loaded. |
| `public static event Action<SceneSet> SetUnloaded` | Raised when an unload request completes and nothing holds the set any more. |
| `public static event Action<bool> BusyChanged` | Raised when Stackr starts working (true) and when everything is settled (false). |
| `public static event Action<string> SceneFailed` | Raised when a scene cannot be loaded (missing, not in the build, or the backend failed). Gives its path. |
| `public static StackrOperation Load(SceneSet set)` | Loads every scene of the set (includes first) that is not loaded yet, then makes its active scene active. |
| `public static StackrOperation Load(SceneSet set, LoadPriority priority)` | Loads the set with a priority other than its own: high priority scenes load before the others. |
| `public static StackrOperation Unload(SceneSet set)` | Unloads the scenes of the set that no other loaded set uses. |
| `public static StackrOperation Switch(SceneSet from, SceneSet to)` | Replaces `from` with `to`. Scenes in both sets stay loaded. |
| `public static StackrOperation SwitchTo(SceneSet to)` | Unloads every set and scene loaded through Stackr, except persistent sets and preloads, and loads `to`. What Streaming Zones and Scene Set Loaders hold stays theirs. |
| `public static StackrOperation UnloadAll(bool includePersistent = false)` | Unloads every set, scene and preload of Stackr. Persistent sets stay unless `includePersistent`. |
| `public static StackrOperation Preload(SceneSet set)` | Loads the set into memory without creating its objects, so `Activate` shows it almost at once: the next level behind a menu, the room behind a door. While a preload waits, Unity queues other scene loads behind it: preload one set at a time, shortly before you need it. |
| `public static StackrOperation Activate(SceneSet set)` | Loads a set for real. If it was preloaded, only the activation is left. |
| `public static StackrOperation CancelPreload(SceneSet set)` | Drops a preload. Unity cannot cancel a load, so its scenes are activated then unloaded. |
| `public static StackrOperation LoadScene(string path)` | Loads one scene by path, reference counted like the scenes of a set. |
| `public static StackrOperation UnloadScene(string path)` | Releases one scene loaded with `LoadScene`. |
| `public static bool IsLoaded(SceneSet set)` | True if the set was loaded through Stackr and not unloaded since (its scenes may still be loading). |
| `public static bool IsReady(SceneSet set)` | True if the set is loaded through Stackr and every one of its scenes (includes too) is in. |
| `public static bool IsPreloaded(SceneSet set)` | True if the set is preloaded (or being preloaded) and not activated yet. |
| `public static SceneState GetState(string path)` | The state of a scene, as Stackr tracks it. Scenes Stackr never touched report `Unloaded`. |
| `public static void GetScenes(List<(string path, SceneState state, int references)> result)` | Every scene Stackr tracks, with its state and how many requests hold it. |
| `public static void GetLoadedSets(List<SceneSet> result)` | Every set loaded through Stackr. |
| `public static void SetBackend(ISceneBackend backend)` | Replaces the scene loader, for Addressables or asset bundles. Call it before the first request. |
| `public static bool IsOverMemoryBudget` | True while streaming holds zones back because memory is over the budget of the settings. |
| `public static SceneGate DelayReady(Scene scene)` | Keeps the requests that load `scene` from finishing, and transitions covered, until the gate is released: call it in `Awake` to finish a procedural build, a warm-up or a download first. |
| `public static SceneGate DelayUnload(Scene scene)` | Keeps `scene` loaded once Stackr wants it gone, until the gate is released: call it from `SceneUnloading` to save, fade the music out or send a last message first. |
| `public static Awaitable<StackrOperation> AsAwaitable(this StackrOperation operation, CancellationToken token = default)` | The operation as a Unity `Awaitable{T}`. Cancelling `token` stops the wait (with an `OperationCanceledException`), not the load: unload the set to undo it. |
| `public static async Awaitable<StackrOperation> WithTimeout(this StackrOperation operation, float seconds, CancellationToken token = default)` | Waits for the operation, giving up after `seconds` of real time with a `TimeoutException`. The load goes on. |
| `public static void GetScenes(SceneSet set, List<Scene> result)` | The loaded scenes of the set (includes first). Scenes still loading are left out. |
| `public static void GetRootObjects(SceneSet set, List<GameObject> result)` | The root objects of every loaded scene of the set. |
| `public static T FindInSet<T>(SceneSet set) where T : Component` | The first component of type in the loaded scenes of the set, inactive objects included. Null if none. |
| `public static void FindAllInSet<T>(SceneSet set, List<T> result) where T : Component` | Every component of type in the loaded scenes of the set, inactive objects included. |
| `public static bool MoveToSet(GameObject target, SceneSet set)` | Moves a root object into the set's active scene (or its first loaded scene), so it unloads with the set. Returns false if no scene of the set is loaded. |
| `public static WorldState WorldState` | What changed in the world and survives streaming: the state of every `PersistentObject` whose scene was unloaded, the objects destroyed during play, and your own values by key. In memory only: write it to a save file with `CaptureWorldState`. |
| `public static string CaptureWorldState()` | Stores the state of every `PersistentObject` in the loaded scenes, then returns the whole world state as JSON, for a save file next to `StackrState`. |
| `public static void RestoreWorldState(string json)` | Replaces the world state with one written by `CaptureWorldState` and applies it to the persistent objects of the loaded scenes at once; scenes loaded later pick it up as they load. Call it before `RestoreState`: an object destroyed by the previous state cannot come back once its scene loaded. |
| `public static StackrState CaptureState(bool includePersistent = false)` | Captures the loaded sets and scenes, for a save file. Persistent sets are left out unless `includePersistent`: they are loaded at start anyway. |
| `public static StackrOperation RestoreState(StackrState state)` | Makes the loaded sets and scenes match a saved state: what the save does not list is unloaded (except persistent sets), what it lists is loaded, and what both share does not move. Unknown set ids are reported and skipped. |
| `public static SceneSet Find(string idOrName)` | Finds a Scene Set by id or by name: sets in memory first, then the catalog of Project Settings > Stackr. |
| `public static TransitionOperation SwitchTo(SceneSet to, StackrTransition transition)` | Fades out, replaces every non-persistent set with `to` (showing the Loading Screen if the transition asks for it), then fades back in. A null transition uses the default of Project Settings > Stackr. |
| `public static TransitionOperation Load(SceneSet set, StackrTransition transition)` | Fades out, loads the set, then fades back in. |
| `public static TransitionOperation Transition(StackrTransition transition, Func<StackrOperation> request)` | Wraps any request in a transition: `request` runs once the screen is covered. |
| `public static bool IsTransitioning` | True while a transition plays. |

### SceneSet

A group of scenes loaded and unloaded together, additively: a level split into geometry, lighting, gameplay and audio, a menu and its background, a streamed chunk of the world. A set can include other sets (a shared terrain, the level's audio), loaded with it and reference counted like its own scenes.

```csharp
public sealed class SceneSet : ScriptableObject
```

| Member | Description |
|---|---|
| `public const int MaxIncludes` | Most sets a set and its includes may reach, a guard against include cycles. |
| `public SceneReference[] m_scenes` | The scenes of the set. They load in this order, and scenes shared with another loaded set are never loaded twice. |
| `public int m_activeScene` | Index of the scene made active once the set is loaded (lighting, new objects). -1 keeps the current active scene. |
| `public SceneSet[] m_includes` | Other sets loaded with this one, before its own scenes: a shared terrain, the level's audio, a lighting set. Shared includes load once. |
| `public bool m_persistent` | Persistent sets (a core scene with the player, managers and UI) are kept loaded by Stackr.SwitchTo and Stackr.UnloadAll. |
| `public LoadPriority m_priority` | Scenes of high priority sets load before the others when several wait. |
| `public int Count` | Number of scene slots in the set. |
| `public string Id` | A stable identifier, used to save which sets are loaded. Survives renames. |
| `public static IReadOnlyCollection<SceneSet> Loaded` | Every Scene Set in memory (loaded assets and sets made by code), for `Find`. |
| `public SceneReference ActiveScene` | The scene made active after loading, or null. |
| `public bool Contains(string path)` | True if the set lists the scene at `path` (its includes not counted). |
| `public void CollectScenes(List<string> result)` | Every scene path the set loads, includes first (deepest first), without duplicates. Include cycles are ignored and at most `MaxIncludes` sets are visited. |
| `public List<SceneSet> CollectSets()` | This set and every set it includes, directly or not, in discovery order. |
| `public static SceneSet Create(string name, params string[] scenePaths)` | Builds a set at runtime, for scenes chosen by code. Its name is its id, so saves find it again. |

### SceneReference

A reference to a scene asset that survives renames and moves. The editor stores the scene's GUID and keeps its path up to date; players use the path, refreshed before every build.

```csharp
public sealed class SceneReference : IEquatable<SceneReference>, ISerializationCallbackReceiver
```

| Member | Description |
|---|---|
| `public string Guid` | The GUID of the scene asset, empty when nothing is assigned. |
| `public string Path` | The project path of the scene, such as `Assets/Levels/Forest.unity`. |
| `public string Name` | The scene's file name without extension. |
| `public bool IsValid` | True when a scene is assigned. |
| `public SceneReference()` | An empty reference, for serialization. |
| `public SceneReference(string path, string guid = null)` | A reference to the scene at `path`; the GUID lets it follow the scene when it moves. |
| `public bool Refresh()` | Replaces the stored path with the one the editor resolves from the GUID. Returns true if it changed. |
| `public bool Equals(SceneReference other)` | True if both point to the same scene path. |
| `public static implicit operator string(SceneReference reference)` | The scene's path, so a reference can be passed where a path is expected. |

### StackrOperation

A request made to Stackr: load, unload, preload or switch scene sets. Yield it in a coroutine, `await` it, subscribe to `Completed`, or poll `Progress` for a loading bar.

```csharp
public sealed class StackrOperation : CustomYieldInstruction
```

| Member | Description |
|---|---|
| `public bool IsDone` | True once every scene of the request reached its goal, or a later request changed that goal. |
| `public float Duration` | Seconds from the request to its completion (or until now while it runs). |
| `public bool HasFailed` | True if a scene could not be loaded (missing, or not in the build). |
| `public IReadOnlyList<string> FailedScenes` | The scenes that could not be loaded, once the operation is done. |
| `public float Progress` | From 0 to 1. |
| `public SceneSet Set` | The set this request loads (or preloads), if any. |
| `public SceneSet ReleasedSet` | The set this request unloads, if any. |
| `public event Action<StackrOperation> Completed` | Raised once, when the operation is done. Subscribing to a done operation calls the handler right away. |

### SceneGate

Holds a scene back: its load does not count as done (and transitions stay covered) until every ready gate is released, and it does not unload until every unload gate is released. Get one from `DelayReady` or `DelayUnload`; release it once, with `Release` or `using`.

```csharp
public sealed class SceneGate : IDisposable
```

| Member | Description |
|---|---|
| `public bool IsReleased` | True once released (or if the scene was not tracked by Stackr). |
| `public void Release()` | Lets the scene go on. Calling it again does nothing. |
| `public void Dispose()` | Same as `Release`. |

### LoadPriority

Which scenes load first when several wait. Scenes of the same priority load in request order.

```csharp
public enum LoadPriority
```

| Member | Description |
|---|---|
| `Low` | Loads after the others: far proxies, decoration. |
| `Normal` | The default. |
| `High` | Loads first: the zone the player stands in, the level behind a loading screen. |

### SceneState

Where a scene is in its life, as Stackr sees it.

```csharp
public enum SceneState
```

| Member | Description |
|---|---|
| `Unloaded` | Not in memory. |
| `Loading` | Being loaded. |
| `Ready` | Preloaded: in memory, its objects not created yet. Activating it is almost instant. |
| `Loaded` | In memory, its objects created. |
| `Unloading` | Being unloaded. |

### StackrSettings

How Stackr schedules loads and unloads. Change them through `Settings`.

```csharp
public sealed class StackrSettings
```

| Member | Description |
|---|---|
| `public int m_maxConcurrentLoads` | Scene loads in flight at the same time. Unity integrates scenes one by one on the main thread, so more than 2 rarely helps. |
| `public bool m_unloadBeforeLoad` | Wait for unloads to finish before loading new scenes, so the old and the new level are never in memory together. |
| `public bool m_unloadUnusedAssets` | Release textures, meshes and clips nothing uses any more once a batch of unloads is over (one pass, not one per scene). |
| `public ThreadPriority m_loadingPriority` | Application.backgroundLoadingPriority while Stackr is busy. High loads faster but costs more frame time: use it behind a loading screen. |
| `public int m_zonesPerFrame` | Streaming Zones checked per frame. Zones are checked in turn, so the cost stays flat however many there are. |
| `public int m_maxStreamedZones` | Most Streaming Zones holding their set at once (0: no limit). Past it, the zones closest to a source win: memory stays bounded however the player moves. |
| `public int m_memoryBudgetMB` | Memory Unity may use before streaming gives back the farthest zones, in MB (0: no limit). Zones a source stands in always stay. Checked twice a second. |
| `public bool m_mergeLightProbes` | Merge the light probes of the loaded scenes once a batch of loads and unloads is over (LightProbes.TetrahedralizeAsync). Without it, moving objects are lit by the probes of the first scene only. |

## Components

### SceneSetLoader

Loads a Scene Set without code: from a boot scene on start, from a door trigger, from a UI button.

```csharp
public sealed class SceneSetLoader : MonoBehaviour
```

| Member | Description |
|---|---|
| `public SceneSet m_sceneSet` | The set to load. |
| `public Timing m_timing` | When the set loads. |
| `public string m_triggerTag` | Only colliders with this tag start the load (On Trigger Enter). Empty: any collider. |
| `public Mode m_mode` | Add the set to what is loaded, or replace every non-persistent set with it. |
| `public bool m_unloadOnDisable` | Unload the set when this component is disabled or destroyed (Additive mode). |
| `public bool m_showLoadingScreen` | Show the Loading Screen (a Loading Screen component must be enabled) until the set is loaded. |
| `public StackrTransition m_transition` | Fade out, load, fade back in. Empty: no transition. The transition's own option decides whether the Loading Screen shows. |
| `public UnityEvent m_onLoaded` | Raised once every scene of the set is loaded. |
| `public StackrOperation Operation` | The request in flight or done, null before the first load (and until the screen is covered with a transition). |
| `public TransitionOperation Transition` | The transition in flight or done, when the loader uses one. |
| `public void Load()` | Loads the set (once: calling it again while the set is held does nothing). |
| `public void Unload()` | Releases the set loaded by this component. |

**SceneSetLoader.Timing** (enum):  `OnStart`, `OnEnable`, `OnTriggerEnter`, `Manual`

**SceneSetLoader.Mode** (enum):  `Additive`, `Replace`

### StreamingZone

Loads a Scene Set while a `StreamingSource` is near a box, and unloads it once the source is far enough. The unload distance is larger than the load distance so walking along the edge never makes the set load and unload over and over. An optional proxy set (low detail stand-in) is shown from farther away; the swap never leaves a hole: each side stays until the other is fully loaded.

```csharp
public sealed class StreamingZone : MonoBehaviour
```

| Member | Description |
|---|---|
| `public SceneSet m_sceneSet` | The set loaded while a Streaming Source is in range. |
| `public Vector3 m_center` | Centre of the box, in local space. |
| `public Vector3 m_size` | Size of the box, in local space. Usually the bounds of the scenes it loads. |
| `public float m_loadDistance` | The set loads when a source comes this close to the box (0: only inside it). |
| `public float m_unloadDistance` | The set unloads when every source is farther than this from the box. Keep it above the load distance. |
| `public float m_minimumLoadedTime` | Keep the set loaded at least this long, in seconds, even if the source leaves at once: no load and unload over and over. |
| `public StreamingLayer m_layer` | Optional shared distances. When set, the layer's distances replace the four above. |
| `public float m_retryDelay` | After a load fails, try again this many seconds later while a source is in range. 0: never again. |
| `public SceneSet m_proxySet` | Optional light stand-in of the zone (low detail meshes, impostors) shown from afar: loaded while a source is within Proxy Distance and the zone itself is not. |
| `public float m_proxyDistance` | The proxy loads when a source comes this close to the box, and unloads past it plus the gap between the load and unload distances. At least the unload distance. |
| `public UnityEvent m_onLoaded` | Raised once the zone's set is loaded. |
| `public UnityEvent m_onUnloaded` | Raised when the zone gives its set back. |
| `public static bool ShowAllGizmos` | Draw every zone's gizmos, not only the selected ones (the Stackr overlay of the Scene view). |
| `public bool IsInRange` | True while a source is in range: the zone wants its set (see `HoldsSet`). |
| `public bool HoldsSet` | True while the zone holds a load of its set (it may wait for its proxy to come in before releasing it). |
| `public bool HoldsProxy` | True while the zone holds a load of its proxy set. |
| `public float LoadDistance` | The load distance in use: the layer's if the zone has one, its own otherwise. |
| `public float UnloadDistance` | The unload distance in use. |
| `public float ProxyDistance` | The proxy distance in use. |
| `public float MinimumLoadedTime` | The minimum loaded time in use, in seconds. |
| `public Bounds WorldBounds` | The box in world space, including rotation and scale. |

### StreamingSource

Marks what the world streams around: the player, the camera, every player in split screen. Zones also load ahead of where the source is going, `m_lookahead` seconds ahead at its current speed.

```csharp
public sealed class StreamingSource : MonoBehaviour
```

| Member | Description |
|---|---|
| `public float m_lookahead` | Load zones where the source will be in this many seconds at its current speed, so a fast vehicle never outruns the streaming. 0: only where it is. |
| `public float m_maximumSpeed` | Ignore speeds above this (teleports, respawns), in metres per second. |
| `public Vector3 Position` | Where the source is, in world space. |
| `public Vector3 Velocity` | Smoothed velocity, in metres per second. |
| `public Vector3 PredictedPosition` | Where the source will be after `m_lookahead` seconds. |

### StreamingLayer

Distances shared by many Streaming Zones: terrain loads from far, props from near. A zone with a layer uses the layer's distances instead of its own, so changing the layer retunes every zone on it.

```csharp
public sealed class StreamingLayer : ScriptableObject
```

| Member | Description |
|---|---|
| `public float m_loadDistance` | Zones load when a source comes this close to their box. |
| `public float m_unloadDistance` | Zones unload when every source is farther than this. Keep it above the load distance. |
| `public float m_proxyDistance` | Far proxies load within this distance. At least the unload distance. |
| `public float m_minimumLoadedTime` | Zones stay loaded at least this long, in seconds. |

### LoadingScreen

A ready-made loading screen, drawn with UI Toolkit: a title, a progress bar, the percentage and a tip. It shows for the requests given to `Track` (or a Scene Set Loader with Show Loading Screen), so streaming in the background never brings it up. It fades in and out, stays a minimum time, and can wait for a key press once loading is over.

```csharp
public sealed class LoadingScreen : MonoBehaviour
```

| Member | Description |
|---|---|
| `public PanelSettings m_panelSettings` | UI Toolkit panel the screen is drawn on. Stackr's default panel is assigned when the component is added. |
| `public string m_title` | The text above the bar. |
| `public string[] m_tips` | One of these is shown under the bar, picked at random every time the screen appears. |
| `public float m_tipInterval` | Show another tip every this many unscaled seconds while the screen is up. 0: one tip per load. |
| `public Color m_background` | The colour of the screen. |
| `public Texture2D m_backgroundImage` | Optional picture behind the screen, scaled to fill it (cropped to keep its aspect). |
| `public Color m_accent` | The colour of the progress bar. |
| `public Trigger m_trigger` | Which requests show the screen. |
| `public float m_minimumDuration` | Keep the screen at least this long, in unscaled seconds, so a fast load does not flash it. |
| `public float m_fadeDuration` | Fade in and out time, in unscaled seconds. |
| `public bool m_waitForInput` | Once loading is over, keep the screen until a key, a click, a touch or a gamepad button is pressed. Transitions wait too. |
| `public string m_continueText` | The text shown once loading is over, while waiting for a key press. |
| `public bool m_dontDestroyOnLoad` | Keep this object (and the screen) alive when scenes are unloaded. Needs the object to be at the root of its scene. |
| `public bool IsVisible` | True while the screen is visible, fading in or out. |
| `public float Progress` | The progress shown, from 0 to 1. |
| `public bool IsWaitingForInput` | True once loading is over while the screen waits for a key press (Wait For Input). |
| `public static LoadingScreen Current` | The enabled loading screen, if any. |
| `public static StackrOperation Track(StackrOperation operation)` | Shows the current loading screen until `operation` is done. Returns the operation. |
| `public void Show(StackrOperation operation)` | Shows this screen until `operation` is done. |
| `public void HideImmediately()` | Hides the screen at once, without fading (a transition covers it first). |

**LoadingScreen.Trigger** (enum):  `TrackedRequests`, `EveryLoad`

### LoadingProgress

Connects a loading screen to Stackr without code: shows it while scenes load, fills a bar with the progress, hides it once everything is settled.

```csharp
public sealed class LoadingProgress : MonoBehaviour
```

| Member | Description |
|---|---|
| `public UnityEvent m_onStarted` | Called when Stackr starts loading or unloading. Show the loading screen here. |
| `public ProgressEvent m_onProgress` | Called every frame while busy, with the progress from 0 to 1. Connect a Slider or an Image fill amount. |
| `public UnityEvent m_onFinished` | Called once every scene is settled. Hide the loading screen here. |
| `public float m_minimumDuration` | Keep the screen at least this long, in unscaled seconds, so a fast load does not flash it. |

### SceneEvents

Unity Events for the scene this object is in: when Stackr finished loading a set that contains it (every scene of the set is there, cross-scene references resolve), and right before Stackr unloads it (its objects still exist: save their state, stop sounds).

```csharp
public sealed class SceneEvents : MonoBehaviour
```

| Member | Description |
|---|---|
| `public UnityEvent m_onSetLoaded` | Stackr finished loading a set that contains this scene: every scene of the set is loaded. |
| `public UnityEvent m_onSceneUnloading` | Stackr is about to unload this scene. Its objects still exist. |

### StackrDebugOverlay

A small panel over the game with what Stackr is doing: the scenes and their states, the streaming zones, the counters and the memory in use. For development builds and consoles, where Stackr Studio is not there. Toggle it with a key or `Visible`.

```csharp
public sealed class StackrDebugOverlay : MonoBehaviour
```

| Member | Description |
|---|---|
| `public PanelSettings m_panelSettings` | UI Toolkit panel the overlay is drawn on. Stackr's default panel is assigned when the component is added. |
| `public bool m_visible` | Shown when the game starts. The toggle key shows and hides it afterwards. |
| `public Corner m_corner` | The corner of the screen the overlay sits in. |
| `public ToggleKey m_toggleKey` | Key that shows and hides the overlay. |
| `public int m_maxScenes` | Most scenes listed; the others are counted. |
| `public float m_refreshInterval` | Seconds between two refreshes of the text. |
| `public bool m_developmentBuildsOnly` | Remove the overlay from release builds: it only runs in the editor and in development builds. |
| `public bool m_dontDestroyOnLoad` | Keep the overlay alive when scenes are unloaded. Needs the object to be at the root of its scene. |
| `public bool Visible` | Shows or hides the overlay. |
| `public string Text` | The text shown, refreshed every `m_refreshInterval` seconds while visible. |
| `public void Refresh()` | Rebuilds the text now. |

**StackrDebugOverlay.Corner** (enum):  `TopLeft`, `TopRight`, `BottomLeft`, `BottomRight`

**StackrDebugOverlay.ToggleKey** (enum):  `None`, `F1, F2, F3, F4, F5, F6, F7, F8, F9, F10, F11, F12`, `BackQuote`

## Transitions

### StackrTransition

How a scene change looks: cover the screen (a fade, a wipe or a closing circle), optionally show the Loading Screen while the scenes load, then uncover it. Create one with Assets > Create > Stackr > Transition, or `Fade`, `Wipe` and `Circle` from code.

```csharp
public sealed class StackrTransition : ScriptableObject
```

| Member | Description |
|---|---|
| `public Style m_style` | How the screen is covered: a fade, a wipe or a closing circle. |
| `public WipeDirection m_direction` | For a wipe: the way the colour moves across the screen. |
| `public Color m_color` | The colour that covers the screen. |
| `public Texture2D m_image` | Optional picture shown at the centre of the cover, a logo for instance. |
| `public float m_imageSize` | The largest share of the screen the picture may take, keeping its aspect. |
| `public VisualTreeAsset m_content` | Optional UXML drawn over the cover, for a spinner or a custom layout. |
| `public float m_fadeOutDuration` | Seconds to cover the screen, in unscaled time. |
| `public float m_fadeInDuration` | Seconds to uncover the screen, in unscaled time. |
| `public bool m_smooth` | Smooth the motion (ease in and out) instead of a linear one. |
| `public bool m_showLoadingScreen` | Show the enabled Loading Screen while covered. Without one, the screen stays covered. |
| `public float m_minimumDuration` | Stay covered at least this long, in unscaled seconds, even if the scenes load faster. |
| `public bool m_pauseTime` | Pause the game (Time.timeScale = 0) while the screen is covered. |
| `public static StackrTransition Fade(float fadeOut = 0.35f, float fadeIn = 0.35f, Color? color = null, bool showLoadingScreen = true)` | A fade made by code. |
| `public static StackrTransition Wipe(WipeDirection direction = WipeDirection.Right, float wipeOut = 0.4f, float wipeIn = 0.4f, Color? color = null, bool showLoadingScreen = true)` | A wipe made by code: the colour slides across the screen towards `direction`, then slides away. |
| `public static StackrTransition Circle(float close = 0.5f, float open = 0.5f, Color? color = null, bool showLoadingScreen = true)` | A circle made by code: it closes on the centre of the screen, then opens again. |
| `public float Ease(float t)` | Eased cover amount for a linear `t` between 0 and 1. |

**StackrTransition.Style** (enum):  `Fade`, `Wipe`, `Circle`

**StackrTransition.WipeDirection** (enum):  `Left`, `Right`, `Up`, `Down`

### TransitionOperation

A scene change wrapped in a transition: fade out, run the request (with the Loading Screen if asked), fade back in. Yield or `await` it; `Request` is the scene request once it started.

```csharp
public sealed class TransitionOperation : CustomYieldInstruction
```

| Member | Description |
|---|---|
| `public Phase CurrentPhase` | Where the transition is: fading out, changing the scenes, fading in, done. |
| `public bool IsDone` | True once the screen is uncovered again. |
| `public StackrOperation Request` | The scene request, null until the screen is covered. |
| `public StackrTransition Transition` | The transition asset played. |
| `public float Progress` | Progress of the scene request, from 0 to 1 (1 once it is done, while fading back in). |
| `public float Cover` | How covered the screen is, from 0 (game visible) to 1 (fully covered), whatever the style. |
| `public event Action<TransitionOperation> Completed` | Raised once the transition is over. Subscribing to a finished transition calls the handler right away. |

**TransitionOperation.Phase** (enum):  `Waiting`, `FadingOut`, `Loading`, `RevealingScreen`, `CoveringScreen`, `FadingIn`, `Done`

## Cross-scene references

### CrossSceneReference

A reference to an object that may live in another scene. Unity cannot serialize those, so the reference stores the target's `SceneObjectId` and resolves it while the target's scene is loaded. In the inspector it is an object field: drag any object from any open scene. public CrossSceneReference<Door> m_exitDoor; if (m_exitDoor.TryGet(out var door)) door.Open(); m_exitDoor.WhenAvailable(door => door.Open());

```csharp
public class CrossSceneReference : ISerializationCallbackReceiver
```

| Member | Description |
|---|---|
| `public string Id` | The target's `SceneObjectId`, empty when nothing is assigned. |
| `public string ScenePath` | Path of the scene the target was in when it was assigned, to tell what to load. |
| `public bool IsAssigned` | True when a target is assigned (its scene may not be loaded). |
| `public bool IsAvailable` | True when the target's scene is loaded and the target is enabled. |
| `public GameObject GameObject` | The target GameObject, or null while its scene is not loaded. |
| `public CrossSceneReference()` | An empty reference, for serialization. |
| `public CrossSceneReference(string id, string scenePath = null)` | A reference to the object with the Scene Object Id `id`, in the scene at `scenePath`. |
| `public bool TryGet<T>(out T value) where T : UnityEngine.Object` | The target's component of type (or the GameObject itself), if available. |
| `public void WhenAvailable<T>(Action<T> callback) where T : UnityEngine.Object` | Calls `callback` now if the target is available, or as soon as its scene loads. |

### CrossSceneReference<T>

A cross-scene reference typed to a component (or GameObject) type.

```csharp
public class CrossSceneReference<T> : CrossSceneReference where T : UnityEngine.Object
```

| Member | Description |
|---|---|
| `public T Value` | The target, or null while its scene is not loaded. |
| `public CrossSceneReference()` | An empty reference, for serialization. |
| `public CrossSceneReference(string id, string scenePath = null) : base(id, scenePath)` | A reference to the object with the Scene Object Id `id`, in the scene at `scenePath`. |
| `public bool TryGet(out T value)` | Gets the object if its scene is loaded. Returns false otherwise. |
| `public void WhenAvailable(Action<T> callback)` | Calls `callback` with the object now if it is there, or as soon as its scene loads. |

### SceneObjectId

A stable identifier on a GameObject, so objects in other scenes can reference it through a `CrossSceneReference{T}`. Added automatically when you drag an object from another scene into a cross-scene reference field.

```csharp
public sealed class SceneObjectId : MonoBehaviour
```

| Member | Description |
|---|---|
| `public string Id` | The identifier, unique in the project. |
| `public void Regenerate()` | Gives the object a new identifier (tools; references to the old one stop resolving). |

### SceneObjects

Every `SceneObjectId` of the loaded scenes, by id: what cross-scene references resolve against.

```csharp
public static class SceneObjects
```

| Member | Description |
|---|---|
| `public static event Action<SceneObjectId> Registered` | Raised when an object with an id becomes available (its scene loaded, or it was enabled). |
| `public static event Action<SceneObjectId> Unregistered` | Raised when an object with an id goes away (its scene unloaded, or it was disabled). |
| `public static int Count` | The number of objects with a Scene Object Id in the loaded scenes. |
| `public static GameObject Find(string id)` | The GameObject with this id, if its scene is loaded. |
| `public static bool TryGet(string id, out SceneObjectId found)` | Finds the object with the id `id` in the loaded scenes. Returns false if none has it. |
| `public static void WhenAvailable(string id, Action<GameObject> callback)` | Calls `callback` with the object now if it is available, or as soon as it is. |

## World state

### WorldState

What changed in the world, kept in memory while scenes stream in and out: the state of every `PersistentObject` whose scene was unloaded, the objects destroyed during play, and your own values by key. Reach it with `WorldState`. Stackr.WorldState.Set("quest.bridge", new BridgeQuest { m_step = 2 }); if (Stackr.WorldState.TryGet<BridgeQuest>("quest.bridge", out var quest)) Debug.Log(quest.m_step);

```csharp
public sealed class WorldState
```

| Member | Description |
|---|---|
| `public int Count` | The number of values stored with `Set(string, string)`. |
| `public int ObjectCount` | The number of persistent objects whose state is remembered. |
| `public int DestroyedCount` | The number of objects remembered as destroyed. |
| `public event Action Changed` | Raised when the content changes (a value, an object's state, a destroyed object, a clear or a load). |
| `public void Set(string key, string value)` | Stores a text value under `key`, replacing the previous one. A null value removes it. |
| `public void Set<T>(string key, T value)` | Stores a [Serializable] class or struct under `key`, as JSON (JsonUtility). |
| `public string Get(string key)` | The text value stored under `key`, or null. |
| `public T Get<T>(string key, T fallback)` | The value stored under `key`, or `fallback` if there is none. |
| `public bool TryGet(string key, out string value)` | Finds the text value stored under `key`. |
| `public bool TryGet<T>(string key, out T value)` | Reads the value stored under `key` with `Set{T}(string, T)`. |
| `public bool Has(string key)` | True if a value is stored under `key`. |
| `public bool Remove(string key)` | Removes the value stored under `key`. Returns false if there was none. |
| `public bool IsDestroyed(string objectId)` | True if the object with this Scene Object Id was destroyed during play and stays destroyed. |
| `public bool HasObject(string objectId)` | True if the state of the object with this Scene Object Id is remembered. |
| `public void MarkDestroyed(string objectId)` | Remembers the object with this Scene Object Id as destroyed: it is destroyed again each time its scene loads. |
| `public bool Forget(string objectId)` | Forgets what is remembered about the object with this Scene Object Id (its state, or that it was destroyed): it comes back as the scene has it the next time its scene loads. |
| `public void Clear()` | Forgets everything: values, object states and destroyed objects. |
| `public void GetKeys(List<string> result)` | Every key stored with `Set(string, string)`. |
| `public string ToJson()` | The whole state as JSON, for a save file. |
| `public void FromJson(string json)` | Replaces the whole state with one written by `ToJson`. Null or empty clears it. |

### PersistentObject

Keeps this object as the player left it when its scene streams out and back in: active or not, where it is, destroyed or not, and the state of every `IPersistentState` on it. No code needed for opened doors (moved or hidden), picked-up items (hidden or destroyed) and killed enemies (destroyed).

```csharp
public sealed class PersistentObject : MonoBehaviour
```

| Member | Description |
|---|---|
| `public bool m_saveActive` | Remember whether the object is active (picked-up items, opened gates you hide). |
| `public bool m_saveTransform` | Remember the local position, rotation and scale (pushed crates, swung doors). |
| `public bool m_rememberDestroyed` | When the object is destroyed during play, destroy it again each time its scene loads. |
| `public bool m_saveComponents` | Capture and restore every component on this object that implements `IPersistentState`. |
| `public string Id` | The Scene Object Id the state is stored under. |
| `public void Capture()` | Stores the object's state now, without waiting for its scene to unload. |
| `public void Forget()` | Forgets what is remembered about this object: it comes back as the scene has it next time. |

### IPersistentState

Implement it on a MonoBehaviour next to a `PersistentObject` to keep your own state while its scene streams out and back in: a door's open state, a chest's content, an enemy's health. `CaptureState` runs right before the scene unloads; `RestoreState` runs when the scene loads again, after Awake and before Start. public string CaptureState() => JsonUtility.ToJson(new DoorState { m_open = _open }); public void RestoreState(string state) => SetOpen(JsonUtility.FromJson<DoorState>(state).m_open);

```csharp
public interface IPersistentState
```

| Member | Description |
|---|---|
| `string CaptureState()` | Returns the state to keep, as text (JSON with JsonUtility is a good fit). Null keeps nothing. |
| `void RestoreState(string state)` | Applies a state returned by `CaptureState`. |

## Saves, settings and diagnostics

### StackrState

Which sets and scenes are loaded, to write in a save file and restore later.

```csharp
public sealed class StackrState
```

| Member | Description |
|---|---|
| `public string[] m_sets` | Ids of the loaded sets (`Id`). |
| `public string[] m_scenes` | Paths of the single scenes loaded with `LoadScene`. |
| `public string m_activeScene` | Path of the active scene when the state was captured. |
| `public string ToJson()` | The state as JSON, for a save file. |
| `public static StackrState FromJson(string json)` | Reads a state written by `ToJson`. |

### StackrProjectSettings

Project-wide Stackr settings, edited in Project Settings > Stackr and stored in a Resources folder so players read them too: scheduling defaults, the boot set loaded at start, the panel transitions draw on, and the catalog of every Scene Set (so saves can find sets by id in a build).

```csharp
public sealed class StackrProjectSettings : ScriptableObject
```

| Member | Description |
|---|---|
| `public const string ResourceName` | The name the settings asset is loaded by, from a Resources folder. |
| `public const string DefaultAssetPath` | Where the editor creates the settings asset. |
| `public StackrSettings m_scheduling` | Defaults of Stackr.Settings when the game starts. |
| `public SceneSet m_bootSet` | The persistent set with the player, cameras, managers and UI. Loaded when the game starts if Load Boot Set On Start is on. |
| `public bool m_loadBootSetOnStart` | Load the boot set when the game starts, in players and in Play Mode. Press Play from any level scene: the boot set comes with it. |
| `public PanelSettings m_panelSettings` | UI Toolkit panel used by transitions (fades) and by default by Loading Screens. |
| `public StackrTransition m_defaultTransition` | Transition used by Scene Set Loaders and Stackr.SwitchTo(set, transition: null) when they ask for the default one. |
| `public SceneSet[] m_catalog` | Every Scene Set of the project, kept up to date by the editor. Lets Stackr.Find and saves resolve sets in a build. |
| `public static StackrProjectSettings Instance` | The settings asset, or null if the project has none (Project Settings > Stackr creates it). |
| `public static StackrSettings CreateRuntimeSettings()` | A copy of the project's scheduling defaults, or the built-in defaults. |

### StackrStats

Counters and the recent event log of the scheduler, shown in the Live tab of Stackr Studio. Recording allocates nothing: the log is a fixed ring of `LogCapacity` entries.

```csharp
public sealed class StackrStats
```

| Member | Description |
|---|---|
| `public const int LogCapacity` | The number of events the log keeps. |
| `public int Loads` | Scenes loaded since the start. |
| `public int Unloads` | Scenes unloaded since the start. |
| `public int Failures` | Scenes that could not be loaded. |
| `public int Cleanups` | Times unused assets were released. |
| `public int LightProbeMerges` | Light probe merges started (`m_mergeLightProbes`). |
| `public int PeakLoaded` | Most scenes held loaded through Stackr at the same time. |
| `public float LastLoadMilliseconds` | Duration of the last scene load, in milliseconds. |
| `public float AverageLoadMilliseconds` | Average duration of a scene load, in milliseconds. |
| `public float LastRequestMilliseconds` | Duration of the last completed request (load, unload or switch), in milliseconds. |
| `public float LastCleanupMilliseconds` | Duration of the last `Resources.UnloadUnusedAssets`, in milliseconds. |
| `public void CopyLog(List<StackrEvent> result)` | Copies the log, newest first. |

### StackrEvent

One entry of the event log: a scene loaded or unloaded, a failure, an asset cleanup.

```csharp
public readonly struct StackrEvent
```

| Member | Description |
|---|---|
| `public readonly double m_time` | When it finished, in `Time.realtimeSinceStartupAsDouble` seconds. |
| `public readonly StackrEventKind m_kind` | What happened. |
| `public readonly string m_path` | The scene's path, null for a cleanup or a light probe merge. |
| `public readonly float m_milliseconds` | How long it took, in milliseconds. |
| `public StackrEvent(double time, StackrEventKind kind, string path, float milliseconds)` | An entry of the log. |

### StackrEventKind

What happened to a scene, for the event log.

```csharp
public enum StackrEventKind
```

| Member | Description |
|---|---|
| `Loaded` | A scene finished loading. |
| `Unloaded` | A scene finished unloading. |
| `Failed` | A scene could not be loaded. |
| `Cleanup` | Unused assets were released. |
| `LightProbes` | The light probes of the loaded scenes were merged. |

## Custom loaders

### ISceneBackend

What Stackr uses to load and unload scenes. The default backend wraps `SceneManager`; implement this to load scenes from Addressables or asset bundles, and install it with `SetBackend`.

```csharp
public interface ISceneBackend
```

| Member | Description |
|---|---|
| `int LoadedSceneCount` | Scenes loaded right now, all sources included. Stackr never unloads the last one. |
| `bool IsLoaded(string path)` | True if the scene is loaded. |
| `ISceneHandle Load(string path)` | Starts loading a scene additively. Returns null if the scene cannot be loaded. |
| `ISceneHandle Unload(string path)` | Starts unloading a scene. Returns null if the scene is not loaded. |
| `bool SetActive(string path)` | Makes the scene active. Returns false if it cannot. |
| `ISceneHandle UnloadUnusedAssets()` | Starts releasing assets nothing references any more. May return null. |

### ISceneHandle

An asynchronous load or unload started by an `ISceneBackend`.

```csharp
public interface ISceneHandle
```

| Member | Description |
|---|---|
| `bool IsDone` | True once the load or unload is over. |
| `float Progress` | From 0 to 1. |

### IPreloadSceneBackend

A backend that can preload scenes (load them without activating them). Backends without it load preloaded scenes fully.

```csharp
public interface IPreloadSceneBackend : ISceneBackend
```

| Member | Description |
|---|---|
| `IPreloadHandle Preload(string path)` | Starts loading a scene additively, stopping before activation. Returns null if the scene cannot be loaded. |

### IPreloadHandle

A load started without activation: it stops when the scene is in memory, until `Activate`.

```csharp
public interface IPreloadHandle : ISceneHandle
```

| Member | Description |
|---|---|
| `bool IsReady` | True once the scene is in memory and waits for activation. |
| `void Activate()` | Lets the scene finish: its objects are created and it becomes loaded. |

### AddressablesSceneBackend

Loads scenes from Addressables. Mark your scenes Addressable (their default address is their path, which is what Scene Sets use), then install the backend before the first request: Stackr.SetBackend(new AddressablesSceneBackend()); Scenes that are not Addressable still load from the build's scene list.

```csharp
public sealed class AddressablesSceneBackend : IPreloadSceneBackend
```

| Member | Description |
|---|---|
| `public int LoadedSceneCount` | Implements `ISceneBackend`. |
| `public bool m_fallbackToBuildScenes` | Load scenes that are not Addressable from the build's scene list (on by default). |
| `public bool IsLoaded(string key)` | Implements `ISceneBackend`. |
| `public ISceneHandle Load(string key)` | Implements `ISceneBackend`. |
| `public IPreloadHandle Preload(string key)` | Implements `ISceneBackend`. |
| `public ISceneHandle Unload(string key)` | Implements `ISceneBackend`. |
| `public bool SetActive(string key)` | Implements `ISceneBackend`. |
| `public ISceneHandle UnloadUnusedAssets()` | Implements `ISceneBackend`. |
