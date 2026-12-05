# Cross-scene references

Unity cannot save a reference from an object in one scene to an object in another: the field is cleared when the
scene is saved. With additive scenes you need it all the time (a lever in the gameplay scene opening a door in the
geometry scene, a spawn point in a level used by the player in the boot scene).

Stackr's `CrossSceneReference<T>` does it:

```csharp
public class Lever : MonoBehaviour
{
    public CrossSceneReference<Door> m_door;

    public void Pull()
    {
        if (m_door.TryGet(out var door)) door.Open();
    }
}
```

In the inspector it is an object field. Open both scenes, then drag the door from the other scene into it. Stackr adds
a **Scene Object Id** component to the door (a stable id saved with its scene) and stores that id and the door's scene
in the field. While the door's scene is closed, the field says which scene it is in, with a button to open it.

At runtime:

| Member | What it does |
|---|---|
| `Value` | The target, or null while its scene is not loaded. |
| `TryGet(out T)` | The target, if available. |
| `IsAvailable` | True while the target's scene is loaded and the target enabled. |
| `WhenAvailable(callback)` | Calls back now if the target is there, or as soon as its scene loads. |
| `ScenePath` | Where the target was when it was assigned: what to load to reach it. |

`CrossSceneReference` without a type points to a GameObject. Arrays and lists of references work.

## Scene Object Id

The component holds the id. Duplicating an object in the editor gives the copy a new id, so references keep pointing to
the original. Removing the component, or calling `Regenerate()`, breaks the references to the object.

`SceneObjects.Find(id)`, `SceneObjects.TryGet` and `SceneObjects.WhenAvailable` look objects up by id from code. The
`Registered` and `Unregistered` events tell when objects with ids come and go.
