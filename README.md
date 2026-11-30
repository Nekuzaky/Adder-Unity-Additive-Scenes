<p align="center">
  <img src="docs/media/adder-trailer.gif" alt="Adder streaming chunks of a road around the player, seen from above, with the game camera in the corner" width="100%">
</p>

<p align="center"><a href="docs/media/adder-trailer.mp4"><b>▶ Watch the trailer (49 s)</b></a></p>

<h1 align="center">Adder</h1>

<p align="center"><b>The additive scene manager for Unity: multi-scene loading, Scene Sets, reference counting, open world streaming, low memory.</b></p>

<p align="center"><i>It adds scenes. Like the snake, it is small, fast and does not let go of what it holds.</i></p>

<p align="center">
  <a href="https://github.com/Nekuzaky/Adder-Unity-Additive-Scenes/actions/workflows/tests.yml"><img alt="Tests" src="https://github.com/Nekuzaky/Adder-Unity-Additive-Scenes/actions/workflows/tests.yml/badge.svg"></a>
  <img alt="Unity 6000.3 or newer" src="https://img.shields.io/badge/Unity-6000.3%2B-1b1d24?logo=unity&logoColor=white">
  <a href="https://github.com/Nekuzaky/Adder-Unity-Additive-Scenes/releases"><img alt="Release" src="https://img.shields.io/github/v/tag/Nekuzaky/Adder-Unity-Additive-Scenes?label=release&color=2fa9b8"></a>
  <img alt="Idle update: 4 µs for 100 scenes" src="https://img.shields.io/badge/idle%20update-4%20%C2%B5s%20%2F%20100%20scenes-3ddc84">
  <img alt="GC per frame: 0 B" src="https://img.shields.io/badge/GC%20per%20frame-0%20B-3ddc84">
  <img alt="Tests: 113 EditMode, 17 PlayMode" src="https://img.shields.io/badge/tests-113%20EditMode%20%2B%2017%20PlayMode-38bdf8">
  <img alt="Built-in, URP, HDRP" src="https://img.shields.io/badge/pipelines-Built--in%20%7C%20URP%20%7C%20HDRP-8b92a2">
  <a href="LICENSE"><img alt="License: MIT" src="https://img.shields.io/badge/license-MIT-8b92a2"></a>
</p>

<p align="center">
  <a href="https://github.com/sponsors/Nekuzaky"><img alt="Sponsor on GitHub" src="https://img.shields.io/badge/Sponsor-GitHub-ea4aaa?logo=githubsponsors&logoColor=white"></a>
  <a href="https://www.patreon.com/Nekuzaky"><img alt="Patreon" src="https://img.shields.io/badge/Patreon-Nekuzaky-f96854?logo=patreon&logoColor=white"></a>
  <a href="https://buymeacoffee.com/nekuzaky"><img alt="Buy me a coffee" src="https://img.shields.io/badge/Buy%20me%20a%20coffee-Nekuzaky-ffdd00?logo=buymeacoffee&logoColor=black"></a>
</p>

**Adder** is an additive scene manager for Unity: it loads scenes additively (`LoadSceneMode.Additive`) and keeps track of them for you. Group the scenes of a level into a **Scene Set** (geometry, lighting,
gameplay, audio), then load, unload and switch sets with one call or one component. Every scene is reference
counted: a scene shared by two sets loads once, and switching between two sets only touches the scenes that differ.
Stream an open world around the player with distance zones, and keep memory low: the old level unloads and its
assets are released before the new one loads.

**Multi-scene workflows without the bookkeeping.**

## Why

`SceneManager.LoadSceneAsync(..., LoadSceneMode.Additive)` is the easy part. The hard part is everything around it:
which scenes are loaded and who still needs them, not reloading the terrain both levels share, unloading the old
level before the new one fills memory, calling `Resources.UnloadUnusedAssets` once instead of ten times, never
unloading the last scene, scenes missing from the build, references that break when a scene is renamed, and a
loading bar that tells the truth.

Adder does all of that, so a level is one asset you load, and a world is a set of zones you walk through.

## Features

### Scenes and sets

- **Scene Sets.** A level is an asset listing its scenes, with the scene to make active (lighting, new objects).
  Scene references survive renames and moves.
- **Includes.** A set can include other sets (a shared terrain, the level's audio, a lighting set), loaded first and
  shared like any scene. Include cycles are ignored.
- **Reference counting.** Sets that share a scene load it once. `Switch(forest, cave)` keeps the shared terrain, its
  objects are never destroyed and created again.
- **Requests you can call freely.** Load twice and unload once: still loaded. Load and unload in the same frame:
  nothing happens. Unload while loading: unloads once loaded. Unload a set you never loaded: a warning, not a broken
  game.
- **Priorities.** High priority sets (and the zone the player stands in) load before the others.
- **Persistent sets and a boot set.** Mark your core scene persistent and make it the boot set: it loads at start, in
  players and when you press Play from any level scene, and `SwitchTo(level)` never unloads it.

### Seamless loading

- **Preloading.** `Adder.Preload(nextLevel)` reads a level into memory without creating its objects; `Activate` shows
  it in a fraction of the time. Cancel it if the player changes their mind.
- **Transitions.** Fade to a colour, change the scenes behind it (with the Loading Screen if you want), fade back, in
  one awaitable call: `await Adder.SwitchTo(level, fade)`. Optional pause while covered, minimum duration.
- **A loading screen in one component.** Title, progress bar, tips, fades, drawn with UI Toolkit. It only shows for
  the requests you ask it to, so streaming never brings it up, and the bar always reaches 100% before it hides.
- **Memory first.** Unloads run before loads, with one `Resources.UnloadUnusedAssets` in between, so two levels are
  never in memory together. The last scene is never unloaded before its replacement is in.

### Open worlds

- **Streaming.** Streaming Zones load a set while a Streaming Source (the player, every player in split screen) is
  near a box, and unload it farther away, with hysteresis. Box distances, a fixed number of zones per frame: no physics,
  no allocation, flat cost however big the world.
- **Prediction.** Zones load along the path the player will take in the next second at its current speed, so a car
  never outruns the streaming. Teleports are ignored.
- **No thrashing.** A zone stays loaded a minimum time, so a player walking along a border does not reload it.
- **Far proxies (HLOD).** Give a zone a light stand-in set: it shows from afar and swaps with the full set up close,
  each side staying until the other is fully in, so the horizon is never empty and no frame shows a hole.
- **Zone budget.** Cap how many zones hold their set at once: the closest win, memory stays bounded.
- **Editor streaming.** In Edit Mode, sets open and close around the Scene view camera as you fly through the world.
- **Zone generator.** Select sets, one click: a zone per set, sized to its content.

### Multi-scene workflow

- **Cross-scene references.** `CrossSceneReference<Door>`: drag an object from another open scene into the field.
  Adder gives it a stable id; the reference resolves while its scene is loaded, and `WhenAvailable` waits for it.
- **Light probes that work.** The probes of additive scenes are merged after each batch of loads, so moving objects
  are lit by every loaded scene, not only the first one. Unity leaves that to you; Adder does it.
- **Scene Events.** Unity Events when a set containing the scene finished loading, and right before it unloads.
- **Saves.** `Adder.CaptureState()` and `RestoreState()` write and rebuild what is loaded; only what differs moves.
- **Addressables.** A ready backend for Addressable scenes, compiled when Addressables is installed. Or plug your own
  loader through `ISceneBackend`.

### Tools

- **Adder Studio.** Every Scene Set with its checks and one-click fixes; a Live tab with every tracked scene, load
  times and the recent events; a Streaming tab with every zone and its distance to the player; a **Map** of the world
  from above with the zones, their distances and the players; an Audit of what would break a build.
- **Scene view overlay.** Open or add any set, close the open ones, show every zone, toggle editor streaming.
- **Hierarchy labels.** Every scene row says which Scene Sets contain it, and its state in Play Mode.
- **Debug overlay in game.** Scenes, zones, proxies, counters and memory over the game, for development builds and
  consoles, toggled with F3.
- **Quick Setup.** Settings, boot set, Loading Screen, default fade and build list in one click.
- **Inspectors that explain.** Every component has its own icon, a card saying what it does, a live status in Play
  Mode and fixes for what is wrong. Play Mode loads scenes that are not in the build yet; builds warn about them.
- **Fast and allocation free.** A 1000-zone world with proxies and four players streams for about 16 µs per frame
  (0.1 % of a frame at 60 fps); in the built demo Adder takes 5 to 10 µs per frame. No managed allocation per frame
  (idle, loading, preloading or streaming), Profiler markers, all checked by tests and benchmarks.
- **Small, typed API.** `await Adder.Load(forest)`, `Adder.Switch(forest, cave)`, `Adder.Preload(next)`.

## Adder Studio

**Tools > Adder > Adder Studio** (`Ctrl+Alt+S`), shown here with the demo.

<table>
  <tr>
    <td width="50%"><img src="docs/images/studio-sets.png" alt="Scene Sets tab: the demo's sets on the left, the selected set's scenes, behaviour, includes and checks on the right"><br><b>Scene Sets</b>: every set, its scenes and checks with one-click fixes.</td>
    <td width="50%"><img src="docs/images/studio-live.png" alt="Live tab: counters, tracked scenes and the recent loads, unloads and cleanups with their durations"><br><b>Live</b>: what is loaded, load times, the last 64 events.</td>
  </tr>
  <tr>
    <td><img src="docs/images/studio-map.png" alt="Map tab: the five demo zones from above, the loaded ones in green, the player's dot and its heading, load and unload rings"><br><b>Map</b>: the world from above, zones, distances and players.</td>
    <td><img src="docs/images/studio-streaming.png" alt="Streaming tab: five zones with their set, state, distance to the player and distances, and the player source"><br><b>Streaming</b>: every zone and its distance to the closest player.</td>
  </tr>
  <tr>
    <td><img src="docs/images/studio-audit.png" alt="Audit tab: sets are fine, six scenes are missing from the build with an Add All To Build button, zones are fine"><br><b>Audit</b>: what would break a build, with the fix.</td>
    <td align="center"><img src="docs/images/inspector-loader.png" alt="Scene Set Loader inspector: a card explaining the component, then the set, timing, mode, loading screen and transition" width="80%"><br><b>Inspectors</b> that say what each component does.</td>
  </tr>
</table>

## Install

Requires **Unity 6000.3** or newer. Works with every render pipeline.

In Unity: **Window > Package Manager > + > Install package from git URL...** and paste:

```
https://github.com/Nekuzaky/Adder-Unity-Additive-Scenes.git?path=Packages/com.nekuzaky.adder
```

Add `#v0.4.2` at the end of the URL to pin a version.

## Quick start

1. **Tools > Adder > Quick Setup...**: pick your boot scene (player, cameras, UI), click Set Up Adder.
2. Open the scenes of a level together, then **Tools > Adder > Create Scene Set From Open Scenes**.
3. Add a **Scene Set Loader** to your boot scene and drop the set in (or call `Adder.Load(set)`). Press Play.
4. Open **Tools > Adder > Adder Studio** (`Ctrl+Alt+S`) to watch it load, and its Audit tab before building.

Import the **Adder Demo** sample (Package Manager > Adder > Samples) and open `SC_Boot`: a persistent core holds the
road and comes up behind the Loading Screen, then five chunks stream in and out as the player walks, each shown from
afar by a light proxy. Press F3 for the debug overlay.

<p align="center">
  <img src="docs/images/loading-screen.png" alt="The Adder Loading Screen: a title, a progress bar at 67% and a tip" width="80%">
</p>

## Components

| | Component | What it does |
|---|---|---|
| <img src="Packages/com.nekuzaky.adder/Editor/Icons/SceneSet.png" width="24"> | Scene Set (asset) | Scenes loaded and unloaded together, with an active scene and a persistent flag |
| <img src="Packages/com.nekuzaky.adder/Editor/Icons/SceneSetLoader.png" width="24"> | Scene Set Loader | Loads a set on start, on enable, when the player enters a trigger, or from a button. Additive or replace |
| <img src="Packages/com.nekuzaky.adder/Editor/Icons/StreamingZone.png" width="24"> | Streaming Zone | Loads a set while a Streaming Source is near a box, unloads it farther away |
| <img src="Packages/com.nekuzaky.adder/Editor/Icons/StreamingSource.png" width="24"> | Streaming Source | Marks what the world streams around: the player or the camera |
| <img src="Packages/com.nekuzaky.adder/Editor/Icons/AdderDebugOverlay.png" width="24"> | Adder Debug Overlay | Scenes, zones, counters and memory over the game, in development builds |
| <img src="Packages/com.nekuzaky.adder/Editor/Icons/LoadingScreen.png" width="24"> | Loading Screen | A ready-made loading screen: title, progress bar, tips, fades |
| <img src="Packages/com.nekuzaky.adder/Editor/Icons/LoadingProgress.png" width="24"> | Loading Progress | Events to drive your own loading screen: started, progress, finished |
| <img src="Packages/com.nekuzaky.adder/Editor/Icons/SceneEvents.png" width="24"> | Scene Events | Unity Events when the scene's set finished loading and before the scene unloads |
| <img src="Packages/com.nekuzaky.adder/Editor/Icons/SceneObjectId.png" width="24"> | Scene Object Id | A stable id so other scenes can reference the object (added for you) |
| <img src="Packages/com.nekuzaky.adder/Editor/Icons/AdderTransition.png" width="24"> | Transition (asset) | Fade out, change the scenes, fade back in |

## Scripting

```csharp
using Nekuzaky.Adder;

await Adder.Load(forest);                       // or yield return in a coroutine
Adder.Switch(forest, cave);                     // only the scenes that differ move

Adder.Preload(nextLevel);                       // in the background...
await Adder.SwitchTo(nextLevel, fade);          // ...then fade, activate, fade back

public CrossSceneReference<Door> m_door;        // a door in another scene
m_door.WhenAvailable(door => door.Open());

string save = Adder.CaptureState().ToJson();    // what is loaded, for a save file
```

See [Scripting](Packages/com.nekuzaky.adder/Documentation~/scripting.md) for the whole API, events and custom
backends.

## Documentation

- [Getting started](Packages/com.nekuzaky.adder/Documentation~/getting-started.md)
- [Scene Sets](Packages/com.nekuzaky.adder/Documentation~/scene-sets.md)
- [Streaming](Packages/com.nekuzaky.adder/Documentation~/streaming.md)
- [Transitions and preloading](Packages/com.nekuzaky.adder/Documentation~/transitions.md)
- [Cross-scene references](Packages/com.nekuzaky.adder/Documentation~/cross-scene-references.md)
- [Project settings and startup](Packages/com.nekuzaky.adder/Documentation~/settings.md)
- [Components](Packages/com.nekuzaky.adder/Documentation~/components.md)
- [Scripting](Packages/com.nekuzaky.adder/Documentation~/scripting.md)
- [Editor tools](Packages/com.nekuzaky.adder/Documentation~/editor.md)
- [Performance and memory](Packages/com.nekuzaky.adder/Documentation~/performance.md)

## Contributing

Bug reports, ideas and pull requests are welcome. See [CONTRIBUTING.md](CONTRIBUTING.md) for the project layout,
the scripts in `Tools/` and the code rules.

## Support

Adder is free and MIT licensed. If it saves you a few evenings, you can support its development on
[GitHub Sponsors](https://github.com/sponsors/Nekuzaky), [Patreon](https://www.patreon.com/Nekuzaky) or
[Buy Me a Coffee](https://buymeacoffee.com/nekuzaky).

Also by Nekuzaky: [Resonance](https://github.com/Nekuzaky/Resonance), game audio middleware that lives inside Unity.

## License

[MIT](LICENSE). Icons from [Bootstrap Icons](https://icons.getbootstrap.com/) (MIT), see
[Third Party Notices](Packages/com.nekuzaky.adder/Third%20Party%20Notices.md).
