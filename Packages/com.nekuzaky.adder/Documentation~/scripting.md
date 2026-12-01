# Scripting

Everything is in the `Nekuzaky.Adder` namespace, through the static `Adder` class. Add `using Nekuzaky.Adder;` at the
top of your scripts. In the snippets below, `level`, `menu` and `set` are `SceneSet` fields of your script, assigned
in the Inspector; complete scripts are in [Examples](examples.md). Every member is listed in the
[API reference](api.md).

## Requests

```csharp
AdderOperation Adder.Load(SceneSet set);
AdderOperation Adder.Unload(SceneSet set);
AdderOperation Adder.Switch(SceneSet from, SceneSet to);
AdderOperation Adder.SwitchTo(SceneSet to);              // every non-persistent set goes, `to` comes
AdderOperation Adder.UnloadAll(bool includePersistent = false);
AdderOperation Adder.LoadScene(string path);              // one scene, reference counted with the sets
AdderOperation Adder.UnloadScene(string path);

AdderOperation Adder.Load(SceneSet set, LoadPriority priority);   // High loads before the others
AdderOperation Adder.Preload(SceneSet set);                         // into memory, not activated
AdderOperation Adder.Activate(SceneSet set);                        // finish a preload (or load)
AdderOperation Adder.CancelPreload(SceneSet set);

TransitionOperation Adder.SwitchTo(SceneSet to, AdderTransition transition);
TransitionOperation Adder.Load(SceneSet set, AdderTransition transition);
TransitionOperation Adder.Transition(AdderTransition transition, Func<AdderOperation> request);
```

See [Transitions and preloading](transitions.md).

Requests never block and never load anything themselves: they change how many holders each scene has, and Adder
moves the scenes on the next frames. So you can call them freely, in any order:

- loading a set twice and unloading it once keeps it loaded;
- loading then unloading a set in the same frame does nothing at all;
- unloading a set that is still loading unloads it once the load is over.

Unloading a set that was never loaded through Adder logs a warning and changes nothing, so it cannot take scenes
away from another set.

## Operations

A `AdderOperation` is done when every scene it asked for reached its goal, or when a later request changed that goal.

```csharp
// async / await (continues on the main thread)
await Adder.Load(level);

// Coroutine
yield return Adder.Load(level);

// Callback (runs right away if the operation is already done)
Adder.Switch(menu, level).Completed += operation =>
{
    if (operation.HasFailed) Debug.LogError("A scene of the level could not be loaded.");
};

// Loading bar
slider.value = operation.Progress;

// How long it took, in seconds
Debug.Log($"Level ready in {operation.Duration:0.00} s");

// The built-in loading screen, only for this request
LoadingScreen.Track(Adder.SwitchTo(level));
```

## State and events

```csharp
bool Adder.IsBusy;                    // a scene moves, or unused assets are being released
float Adder.Progress;                 // average of the requests in flight, 1 when idle
bool Adder.IsLoaded(SceneSet set);                     // requested (its scenes may still be loading)
bool Adder.IsReady(SceneSet set);                      // every scene of the set and its includes is in
bool Adder.IsPreloaded(SceneSet set);
bool Adder.IsTransitioning;
void Adder.GetLoadedSets(List<SceneSet> result);
SceneSet Adder.Find(string idOrName);                   // sets in memory, then the catalog
SceneState Adder.GetState(string path);
void Adder.GetScenes(List<(string path, SceneState state, int references)> result);

AdderStats Adder.Stats;                // loads, unloads, failures, durations, recent events (null before the first request)

event Action<string> Adder.SceneLoaded;
event Action<string> Adder.SceneUnloading;              // right before an unload, objects still there
event Action<SceneSet> Adder.SetLoaded;                 // every scene of the set (and includes) is loaded
event Action<SceneSet> Adder.SetUnloaded;
event Action<string> Adder.SceneUnloaded;
event Action<bool> Adder.BusyChanged;
```

`Adder.Stats` is what the Live tab of Adder Studio shows: counters (`Loads`, `Unloads`, `Failures`, `Cleanups`,
`PeakLoaded`), durations in milliseconds (`AverageLoadMilliseconds`, `LastRequestMilliseconds`,
`LastCleanupMilliseconds`), `LightProbeMerges` and `CopyLog(list)` for the last 64 events, newest first. Recording
allocates nothing.

## Settings

```csharp
Adder.Settings.m_maxConcurrentLoads = 2;                 // scene loads in flight at once
Adder.Settings.m_unloadBeforeLoad = true;                // old level out before the new one comes in
Adder.Settings.m_unloadUnusedAssets = true;              // one Resources.UnloadUnusedAssets per batch of unloads
Adder.Settings.m_loadingPriority = ThreadPriority.High;  // while busy, restored afterwards
Adder.Settings.m_zonesPerFrame = 16;                     // streaming checks per frame
Adder.Settings.m_maxStreamedZones = 0;                   // zones holding their set at once, 0: no limit
Adder.Settings.m_mergeLightProbes = true;                // merge the probes of additive scenes after each batch
```

## Scene Sets from code

```csharp
var set = SceneSet.Create("Arena", "Assets/Arena/SC_Arena.unity", "Assets/Arena/SC_Arena_Lighting.unity");
yield return Adder.Load(set);
```

## Saves

```csharp
string json = Adder.CaptureState().ToJson();
Adder.RestoreState(AdderState.FromJson(json));
```

See [Project settings and startup](settings.md).

## Addressables

Adder ships an Addressables backend, compiled when the Addressables package is installed. Mark your scenes
Addressable (their default address is their path, which is what Scene Sets use) and install it before the first
request:

```csharp
Adder.SetBackend(new AddressablesSceneBackend());
```

Scenes that are not Addressable still load from the build's scene list (`m_fallbackToBuildScenes`). Preloading works
through `activateOnLoad: false`. The backend compiles with any Addressables version from 1.0; it is not yet tested
with real Addressable content: report anything odd.

## Custom backends: asset bundles, your own loader

Adder loads through an `ISceneBackend`. The default one uses `SceneManager` in additive mode, and Adder ships the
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

Adder.SetBackend(new BundleSceneBackend());
```

`ISceneHandle` wraps your asynchronous work: `IsDone` and `Progress`. With a custom backend, the path of a scene
reference is just a key, passed to your backend as it is.

To support preloading, implement `IPreloadSceneBackend` instead: it adds `Preload(key)`, returning an
`IPreloadHandle` that stops before activation (`IsReady`) until Adder calls `Activate()`. A backend with only
`ISceneBackend` still works, but preloads then load fully.
