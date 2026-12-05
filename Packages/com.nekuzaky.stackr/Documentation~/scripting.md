# Scripting

Everything is in the `Nekuzaky.Stackr` namespace, through the static `Stackr` class. Add `using Nekuzaky.Stackr;` at the
top of your scripts. In the snippets below, `level`, `menu` and `set` are `SceneSet` fields of your script, assigned
in the Inspector; complete scripts are in [Examples](examples.md). Every member is listed in the
[API reference](api.md).

## Requests

```csharp
StackrOperation Stackr.Load(SceneSet set);
StackrOperation Stackr.Unload(SceneSet set);
StackrOperation Stackr.Switch(SceneSet from, SceneSet to);
StackrOperation Stackr.SwitchTo(SceneSet to);              // every non-persistent set goes, `to` comes
StackrOperation Stackr.UnloadAll(bool includePersistent = false);
StackrOperation Stackr.LoadScene(string path);              // one scene, reference counted with the sets
StackrOperation Stackr.UnloadScene(string path);

StackrOperation Stackr.Load(SceneSet set, LoadPriority priority);   // High loads before the others
StackrOperation Stackr.Preload(SceneSet set);                         // into memory, not activated
StackrOperation Stackr.Activate(SceneSet set);                        // finish a preload (or load)
StackrOperation Stackr.CancelPreload(SceneSet set);

TransitionOperation Stackr.SwitchTo(SceneSet to, StackrTransition transition);
TransitionOperation Stackr.Load(SceneSet set, StackrTransition transition);
TransitionOperation Stackr.Transition(StackrTransition transition, Func<StackrOperation> request);
```

See [Transitions and preloading](transitions.md).

Requests never block and never load anything themselves: they change how many holders each scene has, and Stackr
moves the scenes on the next frames. So you can call them freely, in any order:

- loading a set twice and unloading it once keeps it loaded;
- loading then unloading a set in the same frame does nothing at all;
- unloading a set that is still loading unloads it once the load is over.

Unloading a set that was never loaded through Stackr logs a warning and changes nothing, so it cannot take scenes
away from another set.

What a Streaming Zone or a Scene Set Loader (Additive mode) holds belongs to that component: `Unload`, `SwitchTo`,
`UnloadAll` and saves leave it alone. It goes when the zone or the loader gives it back.

## Operations

A `StackrOperation` is done when every scene it asked for reached its goal, or when a later request changed that goal.

```csharp
// async / await (continues on the main thread)
await Stackr.Load(level);

// Coroutine
yield return Stackr.Load(level);

// Callback (runs right away if the operation is already done)
Stackr.Switch(menu, level).Completed += operation =>
{
    if (operation.HasFailed) Debug.LogError("A scene of the level could not be loaded.");
};

// Loading bar
slider.value = operation.Progress;

// How long it took, in seconds
Debug.Log($"Level ready in {operation.Duration:0.00} s");

// What failed
foreach (var path in operation.FailedScenes) Debug.LogError($"Missing: {path}");
Stackr.SceneFailed += path => Debug.LogError($"Could not load {path}");

// The built-in loading screen, only for this request
LoadingScreen.Track(Stackr.SwitchTo(level));
```

## Waiting for your own work

A level that builds itself (procedural content, a warm-up, a download) can hold its load back: the request is not
done, and a transition stays covered, until the gate is released.

```csharp
void Awake() => _gate = Stackr.DelayReady(gameObject.scene);
void OnBuilt() => _gate.Release();
```

The other way round, `Stackr.DelayUnload(scene)` from `Stackr.SceneUnloading` keeps a scene until you are done (an
async save, a music fade). Gates on scenes Stackr does not track are already open.

## Awaitable, cancellation and timeouts

```csharp
await Stackr.Load(level).AsAwaitable(destroyCancellationToken);   // stops waiting if this object is destroyed
await Stackr.Load(level).WithTimeout(10f);                        // TimeoutException after 10 s
```

Cancelling stops the wait, not the load: unload the set to undo it.

## Loaded content

```csharp
var boss = Stackr.FindInSet<Boss>(level);         // first one, inactive objects included
Stackr.FindAllInSet(level, enemies);                // List<Enemy>
Stackr.GetScenes(level, scenes);                    // List<Scene>, the loaded scenes of the set
Stackr.GetRootObjects(level, roots);                // List<GameObject>
Stackr.MoveToSet(Instantiate(pickup), level);       // unloads with the level
```

## State and events

```csharp
bool Stackr.IsBusy;                    // a scene moves, or unused assets are being released
float Stackr.Progress;                 // average of the requests in flight, 1 when idle
bool Stackr.IsLoaded(SceneSet set);                     // requested (its scenes may still be loading)
bool Stackr.IsReady(SceneSet set);                      // every scene of the set and its includes is in
bool Stackr.IsPreloaded(SceneSet set);
bool Stackr.IsTransitioning;
void Stackr.GetLoadedSets(List<SceneSet> result);
SceneSet Stackr.Find(string idOrName);                   // sets in memory, then the catalog
SceneState Stackr.GetState(string path);
void Stackr.GetScenes(List<(string path, SceneState state, int references)> result);

StackrStats Stackr.Stats;                // loads, unloads, failures, durations, recent events (null before the first request)

event Action<string> Stackr.SceneLoaded;
event Action<string> Stackr.SceneUnloading;              // right before an unload, objects still there
event Action<SceneSet> Stackr.SetLoaded;                 // every scene of the set (and includes) is loaded
event Action<SceneSet> Stackr.SetUnloaded;
event Action<string> Stackr.SceneUnloaded;
event Action<bool> Stackr.BusyChanged;
```

`Stackr.Stats` is what the Live tab of Stackr Studio shows: counters (`Loads`, `Unloads`, `Failures`, `Cleanups`,
`PeakLoaded`), durations in milliseconds (`AverageLoadMilliseconds`, `LastRequestMilliseconds`,
`LastCleanupMilliseconds`), `LightProbeMerges` and `CopyLog(list)` for the last 64 events, newest first. Recording
allocates nothing.

## Settings

```csharp
Stackr.Settings.m_maxConcurrentLoads = 2;                 // scene loads in flight at once
Stackr.Settings.m_unloadBeforeLoad = true;                // old level out before the new one comes in
Stackr.Settings.m_unloadUnusedAssets = true;              // one Resources.UnloadUnusedAssets per batch of unloads
Stackr.Settings.m_loadingPriority = ThreadPriority.High;  // while busy, restored afterwards
Stackr.Settings.m_zonesPerFrame = 16;                     // streaming checks per frame
Stackr.Settings.m_maxStreamedZones = 0;                   // zones holding their set at once, 0: no limit
Stackr.Settings.m_mergeLightProbes = true;                // merge the probes of additive scenes after each batch
```

## Scene Sets from code

```csharp
var set = SceneSet.Create("Arena", "Assets/Arena/SC_Arena.unity", "Assets/Arena/SC_Arena_Lighting.unity");
yield return Stackr.Load(set);
```

## Saves

A saved state lists the sets and scenes your code (or a loader in Replace mode) asked for, and the active scene. A set
made by `SceneSet.Create` is found again by its name.

```csharp
string json = Stackr.CaptureState().ToJson();
Stackr.RestoreState(StackrState.FromJson(json));
```

See [Project settings and startup](settings.md).

## Addressables

Stackr ships an Addressables backend, compiled when the Addressables package is installed. Mark your scenes
Addressable (their default address is their path, which is what Scene Sets use) and install it before the first
request:

```csharp
Stackr.SetBackend(new AddressablesSceneBackend());
```

Scenes that are not Addressable still load from the build's scene list (`m_fallbackToBuildScenes`). Preloading works
through `activateOnLoad: false`. The backend compiles with any Addressables version from 1.0; it is not yet tested
with real Addressable content: report anything odd.

## Custom backends: asset bundles, your own loader

Stackr loads through an `ISceneBackend`. The default one uses `SceneManager` in additive mode, and Stackr ships the
Addressables one above. For anything else (asset bundles, a custom streaming system), implement the interface and
install it before the first request:

```csharp
public sealed class BundleSceneBackend : ISceneBackend
{
    public int LoadedSceneCount => SceneManager.loadedSceneCount;
    public bool IsLoaded(string key) => SceneManager.GetSceneByPath(key).isLoaded;
    public ISceneHandle Load(string key) => ...;      // load the bundle, then SceneManager.LoadSceneAsync(key, Additive)
    public ISceneHandle Unload(string key) => ...;    // SceneManager.UnloadSceneAsync(key), then unload the bundle
    public bool SetActive(string key) => SceneManager.SetActiveScene(SceneManager.GetSceneByPath(key));
    public ISceneHandle UnloadUnusedAssets() => ...;  // Resources.UnloadUnusedAssets(), or null to skip
}

Stackr.SetBackend(new BundleSceneBackend());
```

`ISceneHandle` wraps your asynchronous work: `IsDone` and `Progress`. With a custom backend, the path of a scene
reference is just a key, passed to your backend as it is.

To support preloading, implement `IPreloadSceneBackend` instead: it adds `Preload(key)`, returning an
`IPreloadHandle` that stops before activation (`IsReady`) until Stackr calls `Activate()`. A backend with only
`ISceneBackend` still works, but preloads then load fully.
