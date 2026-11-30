# Scripting

Everything is in the `Nekuzaky.Strata` namespace, through the static `Strata` class.

## Requests

```csharp
StrataOperation Strata.Load(SceneSet set);
StrataOperation Strata.Unload(SceneSet set);
StrataOperation Strata.Switch(SceneSet from, SceneSet to);
StrataOperation Strata.SwitchTo(SceneSet to);              // every non-persistent set goes, `to` comes
StrataOperation Strata.UnloadAll(bool includePersistent = false);
StrataOperation Strata.LoadScene(string path);              // one scene, reference counted with the sets
StrataOperation Strata.UnloadScene(string path);
```

Requests never block and never load anything themselves: they change how many holders each scene has, and Strata
moves the scenes on the next frames. So you can call them freely, in any order:

- loading a set twice and unloading it once keeps it loaded;
- loading then unloading a set in the same frame does nothing at all;
- unloading a set that is still loading unloads it once the load is over.

Unloading a set that was never loaded through Strata logs a warning and changes nothing, so it cannot take scenes
away from another set.

## Operations

A `StrataOperation` is done when every scene it asked for reached its goal, or when a later request changed that goal.

```csharp
// Coroutine
yield return Strata.Load(level);

// Callback (runs right away if the operation is already done)
Strata.Switch(menu, level).Completed += operation =>
{
    if (operation.HasFailed) Debug.LogError("A scene of the level could not be loaded.");
};

// Loading bar
slider.value = operation.Progress;
```

## State and events

```csharp
bool Strata.IsBusy;                    // a scene moves, or unused assets are being released
float Strata.Progress;                 // average of the requests in flight, 1 when idle
bool Strata.IsLoaded(SceneSet set);
SceneState Strata.GetState(string path);
void Strata.GetScenes(List<(string path, SceneState state, int references)> result);

event Action<string> Strata.SceneLoaded;
event Action<string> Strata.SceneUnloaded;
event Action<bool> Strata.BusyChanged;
```

## Settings

```csharp
Strata.Settings.m_maxConcurrentLoads = 2;                 // scene loads in flight at once
Strata.Settings.m_unloadBeforeLoad = true;                // old level out before the new one comes in
Strata.Settings.m_unloadUnusedAssets = true;              // one Resources.UnloadUnusedAssets per batch of unloads
Strata.Settings.m_loadingPriority = ThreadPriority.High;  // while busy, restored afterwards
Strata.Settings.m_zonesPerFrame = 16;                     // streaming budget
```

## Scene Sets from code

```csharp
var set = SceneSet.Create("Arena", "Assets/Arena/SC_Arena.unity", "Assets/Arena/SC_Arena_Lighting.unity");
yield return Strata.Load(set);
```

## Custom backends: Addressables, asset bundles

Strata loads through an `ISceneBackend`. The default one uses `SceneManager` in additive mode. To load scenes from
Addressables, implement the interface and install it before the first request:

```csharp
public sealed class AddressablesBackend : ISceneBackend
{
    // Keep the SceneInstance of every loaded scene to unload it later.
    public int LoadedSceneCount => SceneManager.loadedSceneCount;
    public bool IsLoaded(string key) => ...;
    public ISceneHandle Load(string key) => ...;      // Addressables.LoadSceneAsync(key, LoadSceneMode.Additive)
    public ISceneHandle Unload(string key) => ...;    // Addressables.UnloadSceneAsync(instance)
    public bool SetActive(string key) => ...;
    public ISceneHandle UnloadUnusedAssets() => null; // Addressables releases its own assets
}

Strata.SetBackend(new AddressablesBackend());
```

With a custom backend, the path of a scene reference is just a key: use Addressables addresses in `SceneSet.Create`.
