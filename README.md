<p align="center">
  <img src="docs/images/demo.png" alt="Adder streaming chunks of a road around the player" width="100%">
</p>

<h1 align="center">Adder</h1>

<p align="center"><b>The additive scene manager for Unity: multi-scene loading, Scene Sets, reference counting, open world streaming, low memory.</b></p>

<p align="center"><i>It adds scenes. Like the snake, it is small, fast and does not let go of what it holds.</i></p>

<p align="center">
  <a href="https://github.com/Nekuzaky/Adder-Unity-Additive-Scenes/actions/workflows/tests.yml"><img alt="Tests" src="https://github.com/Nekuzaky/Adder-Unity-Additive-Scenes/actions/workflows/tests.yml/badge.svg"></a>
  <img alt="Unity 6000.3 or newer" src="https://img.shields.io/badge/Unity-6000.3%2B-1b1d24?logo=unity&logoColor=white">
  <a href="https://github.com/Nekuzaky/Adder-Unity-Additive-Scenes/releases"><img alt="Release" src="https://img.shields.io/github/v/tag/Nekuzaky/Adder-Unity-Additive-Scenes?label=release&color=2fa9b8"></a>
  <img alt="Idle update: 4 µs for 100 scenes" src="https://img.shields.io/badge/idle%20update-4%20%C2%B5s%20%2F%20100%20scenes-3ddc84">
  <img alt="GC per frame: 0 B" src="https://img.shields.io/badge/GC%20per%20frame-0%20B-3ddc84">
  <img alt="Tests: 43 EditMode, 6 PlayMode" src="https://img.shields.io/badge/tests-43%20EditMode%20%2B%206%20PlayMode-38bdf8">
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

- **Scene Sets.** A level is an asset listing its scenes, with the scene to make active (lighting, new objects).
  Scene references survive renames and moves.
- **Reference counting.** Sets that share a scene load it once. `Switch(forest, cave)` keeps the shared terrain, its
  objects are never destroyed and created again.
- **Requests you can call freely.** Load twice and unload once: still loaded. Load and unload in the same frame:
  nothing happens. Unload while loading: unloads once loaded. Unload a set you never loaded: a warning, not a broken
  game.
- **Memory first.** Unloads run before loads, with one `Resources.UnloadUnusedAssets` in between, so two levels are
  never in memory together. The last scene is never unloaded before its replacement is in.
- **Streaming.** Streaming Zones load a set while a Streaming Source (the player, every player in split screen) is
  near a box, and unload it farther away, with hysteresis so the edge never flickers. Box distances, a fixed number of
  zones per frame: no physics, no allocation, flat cost however big the world.
- **Persistent sets.** Mark your core scene (player, managers, UI) persistent: `SwitchTo(level)` replaces everything
  else.
- **Loading screens without code.** The Loading Progress component shows a screen, fills a bar and hides it with a
  minimum duration. `m_loadingPriority` speeds loading up only while Adder is busy.
- **Editor tools.** The Adder window opens any set in the editor or loads it in Play Mode and shows every tracked
  scene live. The Scene Set inspector explains problems in plain words and fixes missing build scenes in one click.
  Play Mode loads scenes that are not in the build yet; builds warn about them.
- **Fast and allocation free.** About 4 µs per frame idle with 100 tracked scenes, and no managed allocation per frame,
  idle or loading, checked by tests.
- **Plug in Addressables.** Loading goes through a small `ISceneBackend` interface you can replace.
- **Small, typed API.** `Adder.Load(forest)`, `Adder.Switch(forest, cave)`, `yield return Adder.SwitchTo(menu)`.

## Install

Requires **Unity 6000.3** or newer. Works with every render pipeline.

In Unity: **Window > Package Manager > + > Install package from git URL...** and paste:

```
https://github.com/Nekuzaky/Adder-Unity-Additive-Scenes.git?path=Packages/com.nekuzaky.adder
```

Add `#v0.1.0` at the end of the URL to pin a version.

## Quick start

1. Open the scenes of a level together, then **Tools > Adder > Create Scene Set From Open Scenes**.
2. Add a **Scene Set Loader** to your boot scene and drop the set in. Press Play.
3. Before building, **Tools > Adder > Add Scene Sets To Build**.

Import the **Adder Demo** sample (Package Manager > Adder > Samples) and open `SC_Boot`: a persistent core holds the
road, and five chunks stream in and out as the player walks. The overlay lists every scene Adder tracks.

## Components

| Component | What it does |
|---|---|
| Scene Set Loader | Loads a set on start, on enable, when the player enters a trigger, or from a button. Additive or replace. |
| Streaming Zone | Loads a set while a Streaming Source is near a box, unloads it farther away. |
| Streaming Source | Marks what the world streams around: the player or the camera. |
| Loading Progress | Shows a loading screen, fills a bar, hides it when everything is settled. |

## Scripting

```csharp
using Nekuzaky.Adder;

yield return Adder.Load(forest);

Adder.Switch(forest, cave).Completed += operation => Debug.Log("In the cave");

Adder.SwitchTo(mainMenu);           // everything except persistent sets goes
loadingBar.value = Adder.Progress;  // 0..1 over every request in flight

Adder.Settings.m_loadingPriority = ThreadPriority.High;
```

See [Scripting](Packages/com.nekuzaky.adder/Documentation~/scripting.md) for the whole API, events and custom
backends.

## Documentation

- [Getting started](Packages/com.nekuzaky.adder/Documentation~/getting-started.md)
- [Scene Sets](Packages/com.nekuzaky.adder/Documentation~/scene-sets.md)
- [Streaming](Packages/com.nekuzaky.adder/Documentation~/streaming.md)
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

[MIT](LICENSE).
