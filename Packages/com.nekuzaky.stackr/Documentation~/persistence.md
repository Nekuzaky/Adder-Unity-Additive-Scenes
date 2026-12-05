# World state that survives streaming

When a Streaming Zone unloads a chunk and loads it again later, Unity loads the scene from disk: every door is closed
again, every enemy is back, every coin is back on the ground. Stackr keeps what changed, in memory, while scenes stream
out and back in, and writes it to your save file when you ask.

## No code: Persistent Object

Add **Persistent Object** (**Add Component > Stackr > Persistent Object**) to an object saved in a scene. It adds a
**Scene Object Id** (the stable id the state is stored under) if the object has none.

| Field | Default | What it keeps |
|---|---|---|
| Save Active | on | Whether the object is active: a picked-up item you hide stays hidden, a secret you reveal stays revealed. |
| Save Transform | off | The local position, rotation and scale: a pushed crate stays where it was pushed, a door stays swung open. |
| Remember Destroyed | on | When the object is destroyed during play (a killed enemy, a collected coin), it is destroyed again each time its scene loads. |
| Save Components | on | The state of every component on the object that implements `IPersistentState` (below). |

When does it happen:

- **Capture**: right before Stackr unloads the scene (the `SceneUnloading` event), for every Persistent Object of the
  scene, active or not.
- **Restore**: when the scene loads again. Active objects restore in their own `Awake`, which runs before the `Awake` of
  your scripts (execution order -10000); objects inactive in the scene restore right after the scene loaded, before any
  `Start`. A destroyed object is deactivated and destroyed in its own `Awake`, before any `Start` runs.
- **Destroyed**: an object destroyed while its scene stays loaded is remembered as destroyed. Objects destroyed because
  their scene unloads, or because Play Mode ends, are not.

## Your own state: IPersistentState

Implement `IPersistentState` on any MonoBehaviour that sits next to a Persistent Object:

```csharp
public class Door : MonoBehaviour, IPersistentState
{
    [System.Serializable]
    private class State
    {
        public bool m_open;
        public float m_health;
    }

    private bool _open;
    private float _health = 100f;

    public string CaptureState() => JsonUtility.ToJson(new State { m_open = _open, m_health = _health });

    public void RestoreState(string state)
    {
        var saved = JsonUtility.FromJson<State>(state);
        _health = saved.m_health;
        SetOpen(saved.m_open);
    }

    private void SetOpen(bool open) => _open = open;
}
```

`CaptureState` runs right before the scene unloads; returning null keeps nothing. `RestoreState` runs when the scene
loads again, **after `Awake` and before `Start`** of every script: initialise in `Awake`, read the restored state in
`Start`. If the object is inactive when its scene loads, `RestoreState` waits until it is activated. Several components
of the same type on one object are told apart by their order.

## Values by key: Stackr.WorldState

`Stackr.WorldState` also holds your own values, for state that is not on one object (a quest step, a lever that opens
three doors, objects spawned at runtime):

```csharp
Stackr.WorldState.Set("bridge.lowered", "true");
Stackr.WorldState.Set("quest.bridge", new BridgeQuest { m_step = 2 }); // a [Serializable] class or struct

if (Stackr.WorldState.TryGet<BridgeQuest>("quest.bridge", out var quest)) Debug.Log(quest.m_step);
var step = Stackr.WorldState.Get("quest.bridge", new BridgeQuest()).m_step;
Stackr.WorldState.Remove("bridge.lowered");
```

| Member | What it does |
|---|---|
| `Set(key, value)`, `Get(key)`, `TryGet(key, out value)`, `Has(key)`, `Remove(key)` | Your values, as text or as a [Serializable] type (JsonUtility). |
| `IsDestroyed(id)`, `MarkDestroyed(id)` | Whether the object with this Scene Object Id stays destroyed. |
| `HasObject(id)`, `Forget(id)` | Whether an object's state is remembered; forget it so the object comes back as the scene has it. |
| `ToJson()`, `FromJson(json)`, `Clear()` | The whole state as JSON; replace it; forget everything (a new game). |
| `Changed` | Raised when the content changes. |

`PersistentObject.Capture()` stores an object's state at once, without waiting for its scene to unload;
`PersistentObject.Forget()` forgets it.

## Save files

The world state lives in memory: it is lost when the game quits. Write it next to the loaded scenes:

```csharp
[System.Serializable]
public class SaveFile
{
    public StackrState m_scenes;
    public string m_world;
}

var save = new SaveFile { m_scenes = Stackr.CaptureState(), m_world = Stackr.CaptureWorldState() };
File.WriteAllText(path, JsonUtility.ToJson(save));

var loaded = JsonUtility.FromJson<SaveFile>(File.ReadAllText(path));
Stackr.RestoreWorldState(loaded.m_world);
await Stackr.RestoreState(loaded.m_scenes);
```

`CaptureWorldState()` first stores the state of the Persistent Objects of the loaded scenes, then returns everything as
JSON. `RestoreWorldState(json)` replaces the world state and applies it at once to the loaded scenes; scenes loaded
afterwards pick it up as they load. Call it **before** `RestoreState`: an object the previous state destroyed cannot
come back once its scene is loaded. For an exact restore, load the save from a menu or a loading scene, so no level scene
is loaded when you call it.

## Limits

- Only objects saved in a scene are tracked: their Scene Object Id is the key. Objects spawned at runtime copy the id of
  their prefab; keep their state with `Stackr.WorldState.Set` instead.
- The capture runs for scenes Stackr unloads (Scene Sets, Streaming Zones, `UnloadScene`). A scene unloaded with
  `SceneManager` directly is captured object by object as it is destroyed, which is best effort.
- An object destroyed during play cannot come back while its scene stays loaded: `Forget` it, then reload the scene.
- Restores are applied once per load; nothing runs per frame, so idle cost is zero. Captures and restores allocate a
  little (JSON), only when a scene unloads or loads.
