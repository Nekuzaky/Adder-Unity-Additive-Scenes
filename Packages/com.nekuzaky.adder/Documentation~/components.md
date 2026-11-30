# Components

All components are under **Add Component > Adder**.

## Scene Set Loader

Loads a Scene Set without code.

| Field | What it does |
|---|---|
| Scene Set | The set to load. |
| Timing | **On Start**, **On Enable**, **On Trigger Enter** (a collider with the tag enters this object's trigger) or **Manual** (call `Load()` from a button or a UnityEvent). |
| Trigger Tag | For On Trigger Enter: only colliders with this tag. Empty: any collider. |
| Mode | **Additive** adds the set. **Replace** calls `Adder.SwitchTo`: every non-persistent set goes, this one comes. |
| Unload On Disable | Releases the set when the component is disabled or destroyed. |
| Show Loading Screen | Shows the Loading Screen until the set is loaded (a Loading Screen component must be enabled). |
| On Loaded | Called when the set is loaded. |

## Streaming Zone

Loads a Scene Set while a Streaming Source is near a box. See [Streaming](streaming.md).

## Streaming Source

Marks what the world streams around. Put it on the player or the camera.

## Loading Screen

A ready-made loading screen drawn with UI Toolkit (no uGUI needed): a title, a progress bar, the percentage and a
random tip. Put it on an object at the root of your boot scene: it survives scene unloads.

| Field | What it does |
|---|---|
| Panel Settings | The UI Toolkit panel it draws on. Adder's own panel is assigned when you add the component. |
| Title, Tips | The text shown. One tip is picked at random every time the screen appears. |
| Background, Accent | Colours of the screen and of the bar. |
| Trigger | **Tracked Requests** (default): only requests passed to `LoadingScreen.Track` or loaded by a Scene Set Loader with Show Loading Screen, so streaming never brings it up. **Every Load**: whenever Adder is busy. |
| Minimum Duration | Keeps the screen at least this long, so a fast load does not flash it. The bar always fills before the screen hides. |
| Fade Duration | Fade in and out time, in unscaled seconds. |
| Dont Destroy On Load | Keeps the screen alive when scenes are unloaded. |

```csharp
LoadingScreen.Track(Adder.SwitchTo(level));
```

<img src="../../../docs/images/loading-screen.png" alt="The loading screen: a title, a green progress bar at 67% and a tip" width="100%">

## Loading Progress

Connects your own loading screen without code.

| Field | What it does |
|---|---|
| On Started | Adder started loading or unloading: show the loading screen. |
| On Progress | Every frame while busy, with the progress from 0 to 1: connect a Slider's value or an Image's fill amount. |
| On Finished | Everything is settled: hide the loading screen. |
| Minimum Duration | Keeps the screen at least this long, so a fast load does not flash it. |

For a loading screen that hides the switch, set `Adder.Settings.m_loadingPriority` to `High` first: Unity then
gives loading more time per frame.
