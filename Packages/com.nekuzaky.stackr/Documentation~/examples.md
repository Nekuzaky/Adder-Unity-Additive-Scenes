# Examples

Complete scripts for the most common tasks. Each one compiles as it is: they ship as the **Script Examples** sample
(Package Manager > Stackr > Samples > Script Examples > Import) and are compiled by Stackr's tests.

Every script uses `SceneSet` fields: drag Scene Set assets onto them in the Inspector. To make a Scene Set, open the
scenes of a level and use **Tools > Stackr > Create Scene Set From Open Scenes**.

> **About `async`.** `await Stackr.Load(set)` only works inside a method marked `async`. In an `async` method, await
> every Stackr request (or store it in a variable): C# warns about requests left neither awaited nor stored (CS4014).
> In a coroutine, use `yield return Stackr.Load(set)` instead.

## Contents

- [A button that goes to a level, with a fade](#a-button-that-goes-to-a-level-with-a-fade)
- [Load a level when the game starts, and report progress](#load-a-level-when-the-game-starts-and-report-progress)
- [Load a room while the player is inside a trigger](#load-a-room-while-the-player-is-inside-a-trigger)
- [Preload the area behind a door](#preload-the-area-behind-a-door)
- [A loading bar of your own](#a-loading-bar-of-your-own)
- [Save and restore what is loaded](#save-and-restore-what-is-loaded)
- [Put the player on the level's spawn point](#put-the-player-on-the-levels-spawn-point)
- [React when sets load and unload](#react-when-sets-load-and-unload)
- [Create a streaming zone from code](#create-a-streaming-zone-from-code)

## A button that goes to a level, with a fade

1. Create a UI button (or any object), add the `LevelButton` script.
2. Drag the level's Scene Set onto **Level**. Optionally drag a Transition asset onto **Fade** (Assets > Create >
   Stackr > Transition); empty uses the default fade.
3. Select the button, find **On Click ()** in its Inspector, click **+**, drag the object holding `LevelButton` into
   the empty slot, then pick **LevelButton > Play** in the function menu.

Everything except persistent sets is replaced by the level. To do the same without code, use a **Scene Set Loader**
with Timing **Manual**, Mode **Replace** and a Transition, and call its `Load()` from the button.

<!-- example LevelButton.cs -->
```csharp
using UnityEngine;

namespace Nekuzaky.Stackr.Examples
{
    public sealed class LevelButton : MonoBehaviour
    {
        #region Public

        [Header("Level")]
        [Tooltip("The level to go to.")]
        public SceneSet m_level;

        [Space(10), Header("Transition")]
        [Tooltip("The fade to play. Empty: the Default Transition of Project Settings > Stackr.")]
        public StackrTransition m_fade;

        #endregion


        #region Main API

        public async void Play()
        {
            await Stackr.SwitchTo(m_level, m_fade);
            Debug.Log($"{m_level.name} is ready.");
        }

        #endregion
    }
}
```

## Load a level when the game starts, and report progress

A coroutine version, for code that does not use `async`. `Progress` goes from 0 to 1; `HasFailed` is true if a
scene could not be loaded (most often: not in the build's scene list).

<!-- example LoadOnStart.cs -->
```csharp
using System.Collections;
using UnityEngine;

namespace Nekuzaky.Stackr.Examples
{
    public sealed class LoadOnStart : MonoBehaviour
    {
        #region Public

        [Header("Level")]
        [Tooltip("The set to load when the game starts.")]
        public SceneSet m_level;

        #endregion


        #region Unity API

        private IEnumerator Start()
        {
            var operation = Stackr.Load(m_level);
            while (!operation.IsDone)
            {
                Debug.Log($"Loading {m_level.name}: {operation.Progress:P0}");
                yield return null;
            }

            if (operation.HasFailed) Debug.LogError($"A scene of {m_level.name} could not be loaded: is it in the build?");
            else Debug.Log($"{m_level.name} loaded in {operation.Duration:0.00} s.");
        }

        #endregion
    }
}
```

## Load a room while the player is inside a trigger

1. Create an empty GameObject where the room is, add a **Box Collider**, size it to the area, tick **Is Trigger**
   (the script does it when added).
2. Add the `RoomTrigger` script, drag the room's Scene Set onto **Room**.
3. Give the player the tag **Player** (select it, then the **Tag** menu at the top of the Inspector), a Collider, and a
   **Rigidbody** or a **Character Controller**: Unity only reports trigger events when one of the two objects has one.

Without code, a **Scene Set Loader** with Timing **On Trigger Enter** loads the room when the player enters, but does
not unload it when they leave: use this script when the room must go away again.

<!-- example RoomTrigger.cs -->
```csharp
using UnityEngine;

namespace Nekuzaky.Stackr.Examples
{
    [RequireComponent(typeof(Collider))]
    public sealed class RoomTrigger : MonoBehaviour
    {
        #region Public

        [Header("Room")]
        [Tooltip("The set loaded while the player is inside this trigger.")]
        public SceneSet m_room;

        [Tooltip("Only colliders with this tag count.")]
        public string m_playerTag = "Player";

        #endregion


        #region Unity API

        private void Reset() => GetComponent<Collider>().isTrigger = true;

        private void OnTriggerEnter(Collider other)
        {
            if (other.CompareTag(m_playerTag)) Stackr.Load(m_room);
        }

        private void OnTriggerExit(Collider other)
        {
            if (other.CompareTag(m_playerTag) && Stackr.IsLoaded(m_room)) Stackr.Unload(m_room);
        }

        #endregion
    }
}
```

## Preload the area behind a door

Preloading reads the next area while the player walks to the door; opening it is then almost instant. Call
`PlayerApproaches` from a trigger in front of the door, `PlayerWalksAway` when they leave, and `OpenDoor` when the door
opens. Preload one area at a time: while a preload waits, Unity queues other scene loads behind it.

<!-- example DoorPreloader.cs -->
```csharp
using UnityEngine;

namespace Nekuzaky.Stackr.Examples
{
    public sealed class DoorPreloader : MonoBehaviour
    {
        #region Public

        [Header("Next Area")]
        [Tooltip("The area behind the door.")]
        public SceneSet m_nextArea;

        [Tooltip("The area the player is in now, replaced when the door opens.")]
        public SceneSet m_currentArea;

        #endregion


        #region Main API

        public void PlayerApproaches()
        {
            if (!Stackr.IsLoaded(m_nextArea) && !Stackr.IsPreloaded(m_nextArea)) Stackr.Preload(m_nextArea);
        }

        public void PlayerWalksAway()
        {
            if (Stackr.IsPreloaded(m_nextArea)) Stackr.CancelPreload(m_nextArea);
        }

        public async void OpenDoor()
        {
            await Stackr.Activate(m_nextArea);
            await Stackr.Unload(m_currentArea);
        }

        #endregion
    }
}
```

## A loading bar of your own

A UI Toolkit progress bar that shows while Stackr is busy. Add a **UI Document** component to an object of the boot
scene, set its **Panel Settings** (Stackr ships one: `Packages/Stackr/Runtime/UI/StackrPanelSettings`), and add this
script. For a ready-made screen with a title and tips, use the **Loading
Screen** component instead; to drive a uGUI slider without code, use **Loading Progress**.

<!-- example LoadingBar.cs -->
```csharp
using UnityEngine;
using UnityEngine.UIElements;

namespace Nekuzaky.Stackr.Examples
{
    [RequireComponent(typeof(UIDocument))]
    public sealed class LoadingBar : MonoBehaviour
    {
        #region Public

        [Header("Look")]
        [Tooltip("The text above the bar.")]
        public string m_title = "Loading";

        #endregion


        #region Private and Protected

        private ProgressBar _bar;

        #endregion


        #region Unity API

        private void OnEnable()
        {
            _bar = new ProgressBar { title = m_title, lowValue = 0f, highValue = 1f };
            _bar.style.width = Length.Percent(40f);
            var root = GetComponent<UIDocument>().rootVisualElement;
            root.style.alignItems = Align.Center;
            root.style.justifyContent = Justify.Center;
            root.Add(_bar);
            Stackr.BusyChanged += OnBusyChanged;
            OnBusyChanged(Stackr.IsBusy);
        }

        private void OnDisable()
        {
            Stackr.BusyChanged -= OnBusyChanged;
            _bar?.RemoveFromHierarchy();
        }

        private void Update()
        {
            if (Stackr.IsBusy) _bar.value = Stackr.Progress;
        }

        #endregion


        #region Tools and Utilities

        private void OnBusyChanged(bool busy) => _bar.style.display = busy ? DisplayStyle.Flex : DisplayStyle.None;

        #endregion
    }
}
```

## Save and restore what is loaded

`CaptureState` records which sets and scenes are loaded; `RestoreState` loads what the save lists and unloads the
rest, moving only what differs. Persistent sets are left out: they are always loaded. Sets are found by id, so this
works in a built game as long as Project Settings > Stackr exists (it keeps the catalog of sets).

<!-- example SaveSlot.cs -->
```csharp
using UnityEngine;

namespace Nekuzaky.Stackr.Examples
{
    public sealed class SaveSlot : MonoBehaviour
    {
        #region Public

        [Header("Slot")]
        [Tooltip("The PlayerPrefs key the loaded scenes are saved under.")]
        public string m_key = "stackr.save";

        #endregion


        #region Main API

        public void Save()
        {
            PlayerPrefs.SetString(m_key, Stackr.CaptureState().ToJson());
            PlayerPrefs.Save();
        }

        public async void Load()
        {
            if (!PlayerPrefs.HasKey(m_key)) return;
            await Stackr.RestoreState(StackrState.FromJson(PlayerPrefs.GetString(m_key)));
            Debug.Log("The saved world is back.");
        }

        #endregion
    }
}
```

## Put the player on the level's spawn point

The player lives in the boot scene, the spawn point in the level scene. Open both scenes, add the script to the
player, and drag the spawn point from the level scene onto **Spawn Point**: Stackr gives it a **Scene Object Id**. When
the level loads, the player moves there.

<!-- example SpawnAtLevelStart.cs -->
```csharp
using UnityEngine;

namespace Nekuzaky.Stackr.Examples
{
    public sealed class SpawnAtLevelStart : MonoBehaviour
    {
        #region Public

        [Header("Spawn")]
        [Tooltip("The spawn point, in the level's scene. Open both scenes and drag it in.")]
        public CrossSceneReference<Transform> m_spawnPoint;

        #endregion


        #region Unity API

        private void Start() => m_spawnPoint.WhenAvailable(MoveTo);

        #endregion


        #region Tools and Utilities

        private void MoveTo(Transform spawn) => transform.SetPositionAndRotation(spawn.position, spawn.rotation);

        #endregion
    }
}
```

## React when sets load and unload

Stackr's events are static: subscribe in `OnEnable`, unsubscribe in `OnDisable`. `SceneUnloading` fires while the
scene's objects still exist, to save their state. The **Scene Events** component does the same without code, for the
scene it is in.

<!-- example SceneSetLogger.cs -->
```csharp
using UnityEngine;

namespace Nekuzaky.Stackr.Examples
{
    public sealed class SceneSetLogger : MonoBehaviour
    {
        #region Unity API

        private void OnEnable()
        {
            Stackr.SetLoaded += OnSetLoaded;
            Stackr.SetUnloaded += OnSetUnloaded;
            Stackr.SceneUnloading += OnSceneUnloading;
        }

        private void OnDisable()
        {
            Stackr.SetLoaded -= OnSetLoaded;
            Stackr.SetUnloaded -= OnSetUnloaded;
            Stackr.SceneUnloading -= OnSceneUnloading;
        }

        #endregion


        #region Tools and Utilities

        private static void OnSetLoaded(SceneSet set) => Debug.Log($"{set.name} is loaded.");

        private static void OnSetUnloaded(SceneSet set) => Debug.Log($"{set.name} is unloaded.");

        private static void OnSceneUnloading(string path) => Debug.Log($"{path} is about to unload: save what you need from it.");

        #endregion
    }
}
```

## Create a streaming zone from code

Zones are ordinary components: add them at runtime for procedural worlds. The values below fit chunks of about 40
metres; see [Streaming](streaming.md) for how to choose them.

<!-- example ZoneFromCode.cs -->
```csharp
using UnityEngine;

namespace Nekuzaky.Stackr.Examples
{
    public sealed class ZoneFromCode : MonoBehaviour
    {
        #region Public

        [Header("Chunk")]
        [Tooltip("The set streamed around this object.")]
        public SceneSet m_chunk;

        [Tooltip("Its light stand-in, shown from afar. Optional.")]
        public SceneSet m_chunkFar;

        #endregion


        #region Unity API

        private void Awake()
        {
            var zone = gameObject.AddComponent<StreamingZone>();
            zone.m_sceneSet = m_chunk;
            zone.m_proxySet = m_chunkFar;
            zone.m_size = new Vector3(40f, 20f, 40f);
            zone.m_loadDistance = 20f;
            zone.m_unloadDistance = 32f;
            zone.m_proxyDistance = 120f;
        }

        #endregion
    }
}
```
