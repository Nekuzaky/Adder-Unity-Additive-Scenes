# Components

All components are under **Add Component > Adder**.

## Scene Set Loader

Loads a Scene Set without code.

<img src="../../../docs/images/inspector-loader.png" alt="The Scene Set Loader inspector: a card saying what the component does, then the set, when it loads, the mode, the loading screen and the transition" width="60%">

| Field | What it does |
|---|---|
| Scene Set | The set to load. |
| Timing | **On Start**, **On Enable**, **On Trigger Enter** (a collider with the tag enters this object's trigger) or **Manual** (call `Load()` from a button or a UnityEvent). |
| Trigger Tag | For On Trigger Enter: only colliders with this tag. Empty: any collider. |
| Mode | **Additive** adds the set. **Replace** calls `Adder.SwitchTo`: every non-persistent set goes, this one comes. |
| Unload On Disable | Releases the set when the component is disabled or destroyed. |
| Show Loading Screen | Shows the Loading Screen until the set is loaded (a Loading Screen component must be enabled). |
| Transition | Fades out, loads, fades back in. The transition decides whether the Loading Screen shows. See [Transitions](transitions.md). |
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

## Adder Debug Overlay

What Adder is doing, over the game, for development builds and consoles where Adder Studio is not there: busy or idle,
every scene and its state, the streaming zones in range or on their proxy, the counters and the memory in use. Put it
on an object at the root of your boot scene.

| Field | What it does |
|---|---|
| Panel Settings | The UI Toolkit panel it draws on. Adder's own panel is assigned when you add the component. |
| Visible, Corner | Shown at start, and in which corner. |
| Toggle Key | Shows and hides it (F3 by default; Input System or the old Input Manager). |
| Max Scenes, Refresh Interval | How many scenes are listed, and how often the text is rebuilt. |
| Development Builds Only | Removes the overlay from release builds (on by default). |

```csharp
FindAnyObjectByType<AdderDebugOverlay>().Visible = true;
```

## Scene Events

Unity Events for the scene the component is in:

| Event | When |
|---|---|
| On Set Loaded | Adder finished loading a set that contains this scene: every scene of the set is there, cross-scene references resolve. |
| On Scene Unloading | Right before Adder unloads this scene. Its objects still exist: save their state, stop sounds. |

## Scene Object Id

A stable id on an object, so other scenes can reference it. Added for you by cross-scene reference fields. See
[Cross-scene references](cross-scene-references.md).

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
