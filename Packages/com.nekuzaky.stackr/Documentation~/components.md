# Components

All components are under **Add Component > Stackr**.

## Scene Set Loader

Loads a Scene Set without code.

<img src="images/inspector-loader.png" alt="The Scene Set Loader inspector: a card saying what the component does, then the set, when it loads, the mode, the loading screen and the transition" width="60%">

| Field | Default | What it does |
|---|---|---|
| Scene Set | none | The set to load. |
| Timing | On Start | **On Start**, **On Enable**, **On Trigger Enter** (a collider with the tag enters this object's trigger) or **Manual** (call `Load()` from a button or a UnityEvent). |
| Trigger Tag | `Player` | For On Trigger Enter: only colliders with this tag. Empty: any collider. |
| Mode | Additive | **Additive** adds the set. **Replace** calls `Stackr.SwitchTo`: every non-persistent set goes, this one comes. |
| Unload On Disable | off | Releases the set when the component is disabled or destroyed (Additive mode only). |
| Show Loading Screen | off | Shows the Loading Screen until the set is loaded (a Loading Screen component must be enabled). |
| Transition | none | Fades out, loads, fades back in. The transition decides whether the Loading Screen shows. See [Transitions](transitions.md). |
| On Loaded | | Called when the set is loaded. |

**On Trigger Enter** needs a Collider with **Is Trigger** on this object (the inspector's **Add Trigger** button adds
one), and a Collider plus a **Rigidbody** or **Character Controller** on the player: Unity only reports trigger events
when one of the two objects has one.

## Streaming Zone

Loads a Scene Set while a Streaming Source is near a box, and shows its proxy from afar. Put it in a scene that is
always loaded (the boot or core scene). See [Streaming](streaming.md).

| Field | Default | What it does |
|---|---|---|
| Scene Set | none | The set loaded while a source is in range. |
| Center, Size | (0, 0, 0), (50, 20, 50) | The box, in the object's space: it follows the object's position, rotation and scale. Drag its handles in the Scene view. |
| Load Distance | 25 m | The set loads when a source comes this close to the box (0: only inside it). |
| Unload Distance | 40 m | The set unloads when every source is farther than this. At least the load distance. |
| Minimum Loaded Time | 3 s | The set stays at least this long once loaded. |
| Proxy Set | none | A light stand-in shown from afar. Optional. |
| Proxy Distance | 150 m | The proxy shows within this distance while the zone is out of range. At least the unload distance. |
| On Loaded, On Unloaded | | Called when the zone's set is loaded, and when the zone gives it back. |

## Streaming Source

Marks what the world streams around. Put it on the player or the camera; for several players, one on each.

| Field | Default | What it does |
|---|---|---|
| Lookahead | 1 s | Zones also load along the path the source will take in this many seconds at its current speed. 0: only where it is. |
| Maximum Speed | 200 m/s | Faster moves are teleports: they are not used to predict the path. |

## Loading Screen

A ready-made loading screen drawn with UI Toolkit (no uGUI needed): a title, a progress bar, the percentage and a
random tip. Put it on an object at the root of your boot scene: it survives scene unloads.

| Field | Default | What it does |
|---|---|---|
| Panel Settings | Stackr's | The UI Toolkit panel it draws on. Stackr's own panel is assigned when you add the component. |
| Title | `Loading` | The text above the bar. |
| Tips | none | One tip is picked at random every time the screen appears. |
| Tip Interval | 0 s | Shows another tip every this many unscaled seconds while the screen is up. 0: one tip per load. |
| Background, Accent | dark grey, green | Colours of the screen and of the bar. |
| Background Image | none | A picture behind the screen, scaled to fill it (cropped to keep its aspect). |
| Trigger | Tracked Requests | **Tracked Requests**: only requests passed to `LoadingScreen.Track` or loaded by a Scene Set Loader with Show Loading Screen, so streaming never brings it up. **Every Load**: whenever Stackr is busy. |
| Minimum Duration | 0.5 s | Keeps the screen at least this long, so a fast load does not flash it. The bar always fills before the screen hides. |
| Fade Duration | 0.25 s | Fade in and out time, in unscaled seconds. |
| Wait For Input | off | Once loading is over, keeps the screen until a key, a click, a touch or a gamepad button is pressed (with the Input System or the old Input Manager, whichever the project uses). A transition that shows the screen waits too. With Every Load, every load waits. |
| Continue Text | `Press any key to continue` | Shown under the bar while waiting for the key press. |
| Dont Destroy On Load | on | Keeps the screen alive when scenes are unloaded. Needs the object at the root of its scene. |

```csharp
LoadingScreen.Track(Stackr.SwitchTo(level));
if (LoadingScreen.Current.IsWaitingForInput) { ... }   // loading is over, the screen waits for a key
```

Shown by a transition, the screen stays up until the transition covers it again, even when the transition's minimum
duration is longer than the screen's.

<img src="images/loading-screen.png" alt="The loading screen: a title, a green progress bar at 67% and a tip" width="100%">

## Stackr Debug Overlay

What Stackr is doing, over the game, for development builds and consoles where Stackr Studio is not there: busy or idle,
every scene and its state, the streaming zones in range or on their proxy, the counters and the memory in use. Put it
on an object at the root of your boot scene.

| Field | Default | What it does |
|---|---|---|
| Panel Settings | Stackr's | The UI Toolkit panel it draws on. Stackr's own panel is assigned when you add the component. |
| Visible | on | Shown when the game starts. |
| Corner | Top Left | The corner of the screen it sits in. |
| Toggle Key | F3 | Shows and hides it (with the Input System or the old Input Manager, whichever the project uses). |
| Max Scenes | 12 | The most scenes listed; the others are counted. |
| Refresh Interval | 0.25 s | How often the text is rebuilt. |
| Development Builds Only | on | Removes the overlay from release builds. |
| Dont Destroy On Load | on | Keeps the overlay alive when scenes are unloaded. Needs the object at the root of its scene. |

```csharp
FindAnyObjectByType<StackrDebugOverlay>().Visible = true;
```

## Scene Events

Unity Events for the scene the component is in:

| Event | When |
|---|---|
| On Set Loaded | Stackr finished loading a set that contains this scene: every scene of the set is there, cross-scene references resolve. |
| On Scene Unloading | Right before Stackr unloads this scene. Its objects still exist: save their state, stop sounds. |

## Scene Object Id

A stable id on an object, so other scenes can reference it. Added for you by cross-scene reference fields. See
[Cross-scene references](cross-scene-references.md).

## Loading Progress

Connects your own loading screen without code.

| Field | Default | What it does |
|---|---|---|
| On Started | | Stackr started loading or unloading: show the loading screen. |
| On Progress | | Every frame while busy, with the progress from 0 to 1: connect a uGUI Slider's value or an Image's fill amount. |
| On Finished | | Everything is settled: hide the loading screen. |
| Minimum Duration | 0.25 s | Keeps the screen at least this long, so a fast load does not flash it. |

For a loading screen that hides the switch, set `Stackr.Settings.m_loadingPriority` to `High` first: Unity then
gives loading more time per frame.
