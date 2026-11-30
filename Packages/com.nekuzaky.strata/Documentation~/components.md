# Components

All components are under **Add Component > Strata**.

## Scene Set Loader

Loads a Scene Set without code.

| Field | What it does |
|---|---|
| Scene Set | The set to load. |
| Timing | **On Start**, **On Enable**, **On Trigger Enter** (a collider with the tag enters this object's trigger) or **Manual** (call `Load()` from a button or a UnityEvent). |
| Trigger Tag | For On Trigger Enter: only colliders with this tag. Empty: any collider. |
| Mode | **Additive** adds the set. **Replace** calls `Strata.SwitchTo`: every non-persistent set goes, this one comes. |
| Unload On Disable | Releases the set when the component is disabled or destroyed. |
| On Loaded | Called when the set is loaded. |

## Streaming Zone

Loads a Scene Set while a Streaming Source is near a box. See [Streaming](streaming.md).

## Streaming Source

Marks what the world streams around. Put it on the player or the camera.

## Loading Progress

Connects a loading screen without code.

| Field | What it does |
|---|---|
| On Started | Strata started loading or unloading: show the loading screen. |
| On Progress | Every frame while busy, with the progress from 0 to 1: connect a Slider's value or an Image's fill amount. |
| On Finished | Everything is settled: hide the loading screen. |
| Minimum Duration | Keeps the screen at least this long, so a fast load does not flash it. |

For a loading screen that hides the switch, set `Strata.Settings.m_loadingPriority` to `High` first: Unity then
gives loading more time per frame.
