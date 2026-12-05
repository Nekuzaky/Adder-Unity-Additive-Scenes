<p align="center">
  <img src="docs/media/banner.png" alt="Stackr, the additive scene manager for Unity" width="100%">
</p>

<p align="center">
  <a href="https://github.com/Nekuzaky/Adder-Unity-Additive-Scenes/actions/workflows/tests.yml"><img alt="Tests" src="https://github.com/Nekuzaky/Adder-Unity-Additive-Scenes/actions/workflows/tests.yml/badge.svg"></a>
  <a href="https://github.com/Nekuzaky/Adder-Unity-Additive-Scenes/releases"><img alt="Release" src="https://img.shields.io/github/v/tag/Nekuzaky/Adder-Unity-Additive-Scenes?label=release&color=38a870"></a>
  <img alt="Unity 6000.0 or newer" src="https://img.shields.io/badge/Unity-6000.0%2B-1b1d24?logo=unity&logoColor=white">
  <img alt="Built-in, URP, HDRP" src="https://img.shields.io/badge/pipelines-Built--in%20%7C%20URP%20%7C%20HDRP-8b92a2">
  <img alt="Tests: 115 EditMode, 17 PlayMode" src="https://img.shields.io/badge/tests-115%20EditMode%20%2B%2017%20PlayMode-38bdf8">
  <img alt="GC per frame: 0 B" src="https://img.shields.io/badge/GC%20per%20frame-0%20B-3ddc84">
  <a href="LICENSE"><img alt="License: MIT" src="https://img.shields.io/badge/license-MIT-8b92a2"></a>
</p>

**Stackr** loads Unity scenes additively and keeps track of them for you. Group the scenes of a level into a
**Scene Set**, then load, unload and switch sets with one call or one component. Every scene is reference counted, so
a scene shared by two sets loads once and a switch only touches the scenes that differ. Stream open worlds around the
player with far proxies, hide changes behind fades and a loading screen, and watch everything in **Stackr Studio**.

<p align="center">
  <img src="docs/media/streaming.gif" alt="The demo: chunks of a road stream in around the player, far chunks show their purple proxy; below, Stackr Studio's Map shows the same zones from above" width="100%">
</p>

<p align="center"><a href="docs/media/stackr-trailer.mp4"><b>▶ Watch the trailer</b></a> · <a href="Packages/com.nekuzaky.stackr/Documentation~/index.md"><b>Documentation</b></a> · <a href="Packages/com.nekuzaky.stackr/Documentation~/tutorial-open-world.md"><b>Open world tutorial</b></a> · <a href="Packages/com.nekuzaky.stackr/Documentation~/api.md"><b>API reference</b></a></p>

## Why

`SceneManager.LoadSceneAsync(..., LoadSceneMode.Additive)` is the easy part. The hard part is everything around it:
which scenes are loaded and who still needs them, not reloading the terrain two levels share, unloading the old level
before the new one fills memory, cleaning up assets once instead of ten times, scenes missing from the build, light
probes that only work in the first scene, and a loading bar that tells the truth.

Stackr does all of that. A level is one asset you load; a world is a set of zones you walk through. Every word below
(reference counting, hysteresis, proxies...) is explained in plain terms in
[Concepts](Packages/com.nekuzaky.stackr/Documentation~/concepts.md).

## Features

| | |
|---|---|
| **Scene Sets** | A level is an asset listing its scenes and its active scene. Sets can include other sets (a shared terrain, the level's audio). References survive renames and moves. |
| **Reference counting** | Shared scenes load once. Load twice and unload once: still loaded. Requests in any order, from anywhere, never break the game. |
| **Memory first** | Unloads before loads, one asset cleanup per batch, the last scene kept until its replacement is in. |
| **Seamless loading** | Preload the next level and activate it almost at once. Fades, an optional loading screen and a minimum duration in one awaitable call. |
| **Open worlds** | Streaming Zones load around every player with hysteresis and prediction. Far proxies (HLOD) swap with the full chunk without ever leaving a hole. A zone budget bounds memory. |
| **Multi-scene workflow** | Cross-scene references, Scene Events, light probes merged across scenes, saves of what is loaded, Addressables. |
| **Stackr Studio** | Every set with its checks and fixes, live scenes and load times, every zone, a map of the world, an audit of the build. |
| **Editor tools** | Scene view overlay, editor streaming around the camera, Hierarchy labels, Quick Setup, a zone generator, inspectors that explain. |
| **In the game** | A ready-made Loading Screen and a debug overlay (F3) for development builds and consoles. |
| **Fast** | A 1000-zone world streams for about 16 µs per frame, with no managed allocation, measured by benchmarks and in a built player. |

## Install

Requires **Unity 6000.0** (Unity 6) or newer.

**Window > Package Manager > + > Install package from git URL...** and paste:

```
https://github.com/Nekuzaky/Adder-Unity-Additive-Scenes.git?path=Packages/com.nekuzaky.stackr
```

Add `#v0.5.1` at the end of the URL to pin a version. Updating and removing: [Installation](Packages/com.nekuzaky.stackr/Documentation~/installation.md).

## Quick start

1. **Tools > Stackr > Quick Setup...**: pick your boot scene (player, cameras, UI), click **Set Up Stackr**.
2. Open the scenes of a level together, then **Tools > Stackr > Create Scene Set From Open Scenes**.
3. Load it: a **Scene Set Loader** in the boot scene, or one line of code. Press Play.
4. Open **Tools > Stackr > Stackr Studio** (`Ctrl+Alt+S`, `Cmd+Alt+S` on macOS) to watch it load, and check its
   **Audit** before building.

```csharp
using Nekuzaky.Stackr;
using UnityEngine;

public class Game : MonoBehaviour
{
    public SceneSet m_forest;                       // drag Scene Set assets here in the Inspector
    public SceneSet m_cave;
    public SceneSet m_nextLevel;
    public StackrTransition m_fade;
    public CrossSceneReference<Light> m_sun;        // an object in another scene

    public async void Play()
    {
        await Stackr.Load(m_forest);                 // or yield return in a coroutine
        await Stackr.Switch(m_forest, m_cave);       // only the scenes that differ move

        var preload = Stackr.Preload(m_nextLevel);   // read the next level in the background...
        await Stackr.SwitchTo(m_nextLevel, m_fade);  // ...then fade, activate, fade back

        m_sun.WhenAvailable(sun => sun.intensity = 2f);
        string save = Stackr.CaptureState().ToJson(); // what is loaded, for a save file
    }
}
```

Import the **Stackr Demo** sample (Package Manager > Stackr > Samples) and open `SC_Boot`: a persistent core comes up
behind the Loading Screen, then five chunks stream in and out around the player, each shown from afar by its proxy.
Press **F3** for the debug overlay.

## Stackr Studio

**Tools > Stackr > Stackr Studio** (`Ctrl+Alt+S`).

<p align="center">
  <img src="docs/media/studio-live.gif" alt="The Live tab while the demo streams: counters, tracked scenes and the recent loads, unloads and cleanups" width="88%">
</p>

<table>
  <tr>
    <td width="50%"><img src="docs/images/studio-sets.png" alt="Scene Sets tab: the demo's sets on the left, the selected set's scenes, behaviour, includes and checks"><br><b>Scene Sets</b>: every set, its scenes, and checks with one-click fixes.</td>
    <td width="50%"><img src="docs/images/studio-map.png" alt="Map tab: the demo's zones from above, loaded ones in green, proxies in purple, the player and its heading"><br><b>Map</b>: the world from above, zones, proxies, distances and players.</td>
  </tr>
  <tr>
    <td><img src="docs/images/studio-streaming.png" alt="Streaming tab: every zone with its set, state, distance to the player and distances"><br><b>Streaming</b>: every zone and its distance to the closest player.</td>
    <td><img src="docs/images/studio-audit.png" alt="Audit tab: scenes missing from the build with an Add All To Build button"><br><b>Audit</b>: what would break a build, with the fix.</td>
  </tr>
</table>

## Components

| | Component | What it does |
|---|---|---|
| <img src="Packages/com.nekuzaky.stackr/Editor/Icons/SceneSet.png" width="24"> | Scene Set (asset) | Scenes loaded and unloaded together, with an active scene, includes and a persistent flag |
| <img src="Packages/com.nekuzaky.stackr/Editor/Icons/SceneSetLoader.png" width="24"> | Scene Set Loader | Loads a set on start, on enable, when the player enters a trigger, or from a button |
| <img src="Packages/com.nekuzaky.stackr/Editor/Icons/StreamingZone.png" width="24"> | Streaming Zone | Loads a set while a player is near a box, shows its proxy from afar |
| <img src="Packages/com.nekuzaky.stackr/Editor/Icons/StreamingSource.png" width="24"> | Streaming Source | Marks what the world streams around: the player or the camera |
| <img src="Packages/com.nekuzaky.stackr/Editor/Icons/LoadingScreen.png" width="24"> | Loading Screen | A ready-made loading screen: title, progress bar, tips, fades |
| <img src="Packages/com.nekuzaky.stackr/Editor/Icons/StackrTransition.png" width="24"> | Transition (asset) | Fade out, change the scenes, fade back in |
| <img src="Packages/com.nekuzaky.stackr/Editor/Icons/StackrDebugOverlay.png" width="24"> | Stackr Debug Overlay | Scenes, zones, counters and memory over the game, in development builds |
| <img src="Packages/com.nekuzaky.stackr/Editor/Icons/LoadingProgress.png" width="24"> | Loading Progress | Events to drive your own loading screen |
| <img src="Packages/com.nekuzaky.stackr/Editor/Icons/SceneEvents.png" width="24"> | Scene Events | Unity Events when the scene's set finished loading and before it unloads |
| <img src="Packages/com.nekuzaky.stackr/Editor/Icons/SceneObjectId.png" width="24"> | Scene Object Id | A stable id so other scenes can reference the object (added for you) |

## Documentation

New to additive scenes? Start with **[Concepts](Packages/com.nekuzaky.stackr/Documentation~/concepts.md)**: every idea in plain
words, with a glossary. The full table of contents is the [documentation index](Packages/com.nekuzaky.stackr/Documentation~/index.md).

| Start here | Guides | Reference and help |
|---|---|---|
| [Concepts](Packages/com.nekuzaky.stackr/Documentation~/concepts.md) | [Scene Sets](Packages/com.nekuzaky.stackr/Documentation~/scene-sets.md) | [Components](Packages/com.nekuzaky.stackr/Documentation~/components.md) |
| [Installation](Packages/com.nekuzaky.stackr/Documentation~/installation.md) | [Streaming](Packages/com.nekuzaky.stackr/Documentation~/streaming.md) | [API reference](Packages/com.nekuzaky.stackr/Documentation~/api.md) |
| [Getting started](Packages/com.nekuzaky.stackr/Documentation~/getting-started.md) | [Transitions and preloading](Packages/com.nekuzaky.stackr/Documentation~/transitions.md) | [FAQ](Packages/com.nekuzaky.stackr/Documentation~/faq.md) |
| [Examples](Packages/com.nekuzaky.stackr/Documentation~/examples.md) | [Cross-scene references](Packages/com.nekuzaky.stackr/Documentation~/cross-scene-references.md) | [Troubleshooting](Packages/com.nekuzaky.stackr/Documentation~/troubleshooting.md) |
| [Tutorial: an open world](Packages/com.nekuzaky.stackr/Documentation~/tutorial-open-world.md) | [Project settings and startup](Packages/com.nekuzaky.stackr/Documentation~/settings.md) | [Changelog](Packages/com.nekuzaky.stackr/CHANGELOG.md) |
| | [Scripting](Packages/com.nekuzaky.stackr/Documentation~/scripting.md) | |
| | [Editor tools](Packages/com.nekuzaky.stackr/Documentation~/editor.md) | |
| | [Performance and memory](Packages/com.nekuzaky.stackr/Documentation~/performance.md) | |
| | [Moving from SceneManager](Packages/com.nekuzaky.stackr/Documentation~/migration.md) | |

**For AI assistants:** [`llms.txt`](llms.txt) indexes the documentation; [`llms-full.txt`](llms-full.txt) is all of it in
one file.

## Quality

- 115 EditMode and 17 PlayMode tests: scheduling, streaming, proxies, editor tools, real scenes.
- A stress test with 200 zones, proxies, three players and loads finishing out of order, checked every frame.
- Benchmarks: a 1000-zone world streams for about 16 µs per frame; no allocation once stable.
- `Tools/Smoke.ps1` builds the demo for Windows and runs it, comparing Stackr with Unity's SceneManager every frame.

## Contributing

Bug reports, ideas and pull requests are welcome. See [CONTRIBUTING.md](CONTRIBUTING.md) for the project layout,
the scripts in `Tools/` and the code rules.

## Support

Stackr is free and MIT licensed. If it saves you a few evenings, you can support its development on
[GitHub Sponsors](https://github.com/sponsors/Nekuzaky), [Patreon](https://www.patreon.com/Nekuzaky) or
[Buy Me a Coffee](https://buymeacoffee.com/nekuzaky).

Also by Nekuzaky: [Resonance](https://github.com/Nekuzaky/Resonance), game audio middleware that lives inside Unity.

## License

[MIT](LICENSE). Icons from [Bootstrap Icons](https://icons.getbootstrap.com/) (MIT), see
[Third Party Notices](Packages/com.nekuzaky.stackr/Third%20Party%20Notices.md).
