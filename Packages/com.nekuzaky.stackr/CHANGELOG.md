# Changelog

All notable changes to this package are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the project uses [Semantic Versioning](https://semver.org/).

## [1.0.0-pre.2] - 2026-12-05

### Added

- **World state that survives streaming**: a **Persistent Object** keeps an object as the player left it (active,
  moved, destroyed) when its chunk unloads and comes back; `IPersistentState` saves any component's own state, and
  `Stackr.WorldState` stores your values. `Stackr.CaptureWorldState()` and `RestoreWorldState(json)` put it in a save.
  See [Persistence](Documentation~/persistence.md).
- **Open World sample**: a 768 m landscape with a village, farms, forests, a lake and mountains, cut into 36 streamed
  cells with far proxies and two streaming layers, driven on autopilot or with WASD.
- **Welcome window** with one-click first steps, and a **Profile** tab in Stackr Studio: per-scene load times,
  slowest scenes, an estimate of the memory each one adds, and a CSV export.

## [1.0.0-pre.1] - 2026-12-05

### Added (performance and control)

- **Memory budget** for streaming: past it, the farthest zones go and far ones stay out.
- Far proxies are **simplified** (vertices closer than 1 m welded): far fewer vertices for the same silhouette.
- **Scene gates**: `Stackr.DelayReady(scene)` holds a load (and its transition) until your scene is ready,
  `Stackr.DelayUnload(scene)` holds an unload until you are done.
- `AsAwaitable(token)` and `WithTimeout(seconds)` on requests.

### Changed

- **Adder is now Stackr.** The package is `com.nekuzaky.stackr`, the namespace `Nekuzaky.Stackr`, the static class
  `Stackr` (`Stackr.Load(set)`), the menus **Tools > Stackr** and **Create > Stackr**, and every type that started
  with `Adder` starts with `Stackr`. Script GUIDs are unchanged, so components and assets in your scenes keep working;
  update your `using` lines and calls, and rename `Resources/AdderProjectSettings.asset` to
  `StackrProjectSettings.asset`.

### Added

- **Far proxies generated for you**: Tools > Stackr > Generate Far Proxies For Selected Sets merges the meshes of a set
  (2 m and larger, lowest LOD) into one mesh per material, in a proxy scene and set assigned to the zones that load it.
  Split Scene Into Cells can do it for every cell.
- **Streaming Layers**: shared load, unload and proxy distances for many zones.
- Failed loads: `StackrOperation.FailedScenes`, the `Stackr.SceneFailed` event, and zones that try again after
  **Retry Delay**.
- Loaded content: `Stackr.GetScenes`, `GetRootObjects`, `FindInSet`, `FindAllInSet` and `MoveToSet`.
- Transitions: **Wipe** and **Circle** styles besides Fade, an image or UXML content on the cover.
- Loading Screen: **Wait For Input** ("press any key"), a background image, and tips that rotate.
- Editor: drag scenes onto a set or onto Stackr Studio, Update From Open Scenes, Open and Add buttons in the Loader and
  Zone inspectors, clickable rows in the Streaming and Live tabs with an event filter, a context menu and New Empty
  Set in the Sets list, three new Audit checks, and Tools > Stackr > Import Build Scenes...

### Fixed

- A transition held by the Loading Screen could show the world before covering it again.
- Fit To Set opens a closed set to measure it.

## [0.7.0] - 2026-12-05

### Added

- **Tools > Stackr > Split Scene Into Cells...**: cuts a scene into a grid of scenes with their Scene Sets and Streaming
  Zones, with a preview, a list of the references that would break, and the original scene left untouched.

## [0.6.0] - 2026-12-04

### Changed

- What a Streaming Zone or an additive Scene Set Loader holds now belongs to it: `Unload`, `SwitchTo`, `UnloadAll`
  and saves no longer take it away. A loader in Replace mode no longer unloads on disable.
- `SwitchTo` and `RestoreState` leave exactly one reference on the sets they load.
- A set made by `SceneSet.Create` has its name as id.
- Saves record the active scene.
- Stackr no longer links to web pages: documentation opens from the package, and the repository and support buttons
  are gone.

### Fixed

- Addressables: the first loads failed when Addressables was not initialized yet. Tested with Addressables 2.9.1 in
  the editor and in a Windows player.
- Zones and trigger loaders left empty after `SwitchTo`, `UnloadAll` or a restore.
- Set events missing or doubled after `SwitchTo`, `UnloadAll`, `RestoreState` and `Preload`.
- A zone or loader given another set while holding one now releases the old one. A loader disabled during a fade out no
  longer loads, and `On Loaded` is not raised on failure.
- Scene Set ids are saved in the asset, and a duplicated set gets its own.
- Scene and cross-scene references follow moved scenes in builds.
- The Loading Screen and the debug overlay come back after their object is reactivated, and a second Loading Screen no
  longer leaves none when disabled.
- Pending cross-scene callbacks skip destroyed objects, and one that throws does not stop the others.
- Editor: tools follow Scene Set includes, are guarded in Play Mode, follow undo, find inactive cross-scene targets,
  remember what editor streaming opened, fit rotated zones, keep the active scene when the list changes, refresh
  Stackr Studio, and can close a partly open set.

## [0.5.1] - 2026-12-04

### Fixed

- Loading or switching to a preloaded set now consumes the preload: its scenes no longer stay in memory after the set
  is unloaded.
- A load that ends without its scene (a failed Addressables handle) is reported as a failure instead of a success,
  and a failed preload no longer waits for ever.
- An exception thrown by an event handler, a `Completed` handler or a transition's request is logged and no longer
  blocks Stackr.
- A transition whose request is already over no longer waits for ever for the Loading Screen.
- Cross-scene reference events no longer keep subscribers from a previous play session when domain reload is off.
- Quick Setup moves a scene to the top of the build only when there is a boot set, no longer saves a boot scene whose
  changes you chose not to save, and says when it could not do everything.
- The new identifier of a second prefab instance with a Scene Object Id is saved as an override, and prefab assets
  and Prefab Mode no longer compete with the instances for identifiers.
- The Scene view overlay stays filled after being collapsed or moved.

### Changed

- `package.json` declares `unityRelease`, and the third party notices and documentation links match the shipped files.

## [0.5.0] - 2026-12-01

### Changed

- Stackr now supports **Unity 6000.0** (Unity 6) and newer, instead of 6000.3. Tested on 6000.0.78f1 and 6000.3.13f1.
- The editor glyphs are PNG textures instead of SVG files, so the package no longer depends on the Vector Graphics
  module, which only exists from Unity 6000.3.

### Fixed

- Installing the package in a Unity 6000.0 to 6000.2 project failed with "Package
  [com.unity.modules.vectorgraphics@1.0.0] cannot be found".

## [0.4.4] - 2026-12-01

### Added

- Documentation for newcomers and for AI assistants:
  - [Concepts](Documentation~/concepts.md): additive loading, Scene Sets, reference counting, persistent and boot sets,
    streaming and proxies in plain words, with diagrams and a glossary of every term;
  - [Examples](Documentation~/examples.md): nine complete scripts, compiled by the tests;
  - [Installation, update and removal](Documentation~/installation.md), [Moving from SceneManager](Documentation~/migration.md)
    and an [FAQ](Documentation~/faq.md);
  - `llms.txt` and `llms-full.txt` at the root of the repository.
- The **Script Examples** sample: the scripts of the Examples page, to import from the Package Manager.

### Fixed

- Documentation: missing steps (adding a Scene Set Loader, opening the core scene before generating zones, the
  Rigidbody that trigger events need), field tables with defaults for every component, the Addressables section that
  contradicted itself, the recommended unload distance, the Map's proxy colour, and snippets that did not compile.

## [0.4.3] - 2026-12-01

### Added

- **Create > Stackr > One Scene Set Per Selected Scene**: a set for each selected scene, for the chunks of a world.
- Documentation: a complete [API reference](Documentation~/api.md) generated from the code, an
  [open world tutorial](Documentation~/tutorial-open-world.md), a [troubleshooting](Documentation~/troubleshooting.md)
  page, and a new index and getting started.
- Every public member of the runtime is described (summaries, and tooltips on serialized fields).

### Fixed

- Leaving Play Mode could leave an `[Stackr]` object behind ("Some objects were not cleaned up when closing the
  scene"): a component shutting down after Stackr's runner recreated it. Stackr now stops at the very start of leaving
  Play Mode.
- The Streaming tab of Stackr Studio no longer starts Stackr's runtime to read a setting.

### Changed

- The code has no comments any more: the public API keeps a short summary for IntelliSense, everything else reads on
  its own.
- README with a banner, GIFs of the demo and of Stackr Studio, and new screenshots; a social preview image.

## [0.4.2] - 2026-11-30

### Changed

- The zone budget looks only at the zones in range when a zone wants in, not at every zone: its worst case (every one
  of 1000 zones wanting in) went from 0.32 ms to 0.04 ms per frame.

### Verified

- `BenchmarkTests`: a 1000-zone world with proxies and four players costs about 16 µs per frame for streaming and
  4 µs for the scheduler, with or without a budget; streaming with proxies and a budget allocates nothing once stable.
  The limits fail the tests if Stackr gets several times slower.
- `Tools/Smoke.ps1` reports the `Stackr.Tick` and `Stackr.Streaming` Profiler markers of the built demo at 60 fps:
  5 µs and 10 µs on average, under 0.5 ms on every frame after start-up.
- 113 EditMode and 17 PlayMode tests.

## [0.4.1] - 2026-11-30

### Fixed

- The build check warned that every scene was missing from the build when the build was given its scenes by a build
  script or a Build Profile: it now reads the scenes of the build being made.

### Verified

- A stress test: 200 zones sharing terrain scenes, half with proxies, three players walking and teleporting, loads
  finishing out of order, with and without a zone budget, five seeds. Every frame checks the holds, the budget, double
  loads and that no zone ever shows neither its set nor its proxy. Planted bugs in the proxy swap and the budget make
  it fail.
- The same with real scenes in Play Mode, Stackr's state compared with SceneManager every frame.
- The demo built as a Windows player (development and release) and run for 40 seconds: no error, every chunk and
  proxy streamed, the debug overlay present in development builds only (`Tools/Smoke.ps1`).
- 109 EditMode and 17 PlayMode tests.

## [0.4.0] - 2026-11-30

### Added

- **Far proxies (HLOD)** on Streaming Zones: a Proxy Set and a Proxy Distance. The proxy shows while a source is
  within that distance and the zone is out of range; walking in or out, each side stays until the other is fully
  loaded, so no frame shows neither. `StreamingZone.HoldsSet` and `HoldsProxy`. Shown in purple on the Map and in the
  Scene view, "Proxy" in the Streaming tab.
- **Zone budget**: `Stackr.Settings.m_maxStreamedZones` bounds the zones holding their set at once; the closest win.
- **Light probe merging**: the probes of additive scenes are merged (`LightProbes.TetrahedralizeAsync`) once per batch
  of loads and unloads, on by default (`m_mergeLightProbes`). Logged in the Live tab and counted in
  `StackrStats.LightProbeMerges`.
- **Stackr Debug Overlay** component: scenes, zones, proxies, counters and memory over the game, toggled with a key
  (Input System or the Input Manager), removed from release builds by default.
- **Hierarchy labels**: each scene row shows the Scene Sets containing it, and its state in Play Mode. Project
  Settings > Stackr > Show Sets In Hierarchy.
- `Stackr.IsReady(set)`: true once every scene of the set and its includes is loaded.
- The demo shows every chunk from afar through a proxy and uses the Debug Overlay (F3).

### Changed

- Streaming Zone events: On Unloaded fires when the zone actually releases its set (after its proxy is in, if it has
  one).
- The demo's own overlay script is replaced by the Stackr Debug Overlay.

## [0.3.1] - 2026-11-30

Found by looking at every window in a real editor.

### Fixed

- The demo was pink under URP and HDRP: its objects now use the render pipeline's default material.
- Scene Set panel (inspector and Studio): the Scenes and Behaviour titles were drawn twice and the scene list started
  folded; list elements were labelled with the scene's GUID.
- A stylesheet warning on every domain reload (`:last-child` does not exist in USS).
- Stackr Studio in a narrow window: the tabs keep their icons and drop their names, the set's name ends with an
  ellipsis instead of going under the Open buttons.
- The Map drew every zone's rings into a grid: only the zones in range and the selected one show them.
- The Streaming tab lists zones by name in Play Mode, and the Live progress bar is empty when idle.
- Counts read "1 scene", "6 scenes" instead of "scene(s)".

## [0.3.0] - 2026-11-30

### Added

- **Includes**: a Scene Set can include other sets (shared terrain, audio, lighting), loaded before its own scenes and
  reference counted like them. Cycles are ignored. Releasing a set gives back exactly what its load took.
- **Priorities**: `LoadPriority` on sets and requests (`Stackr.Load(set, LoadPriority.High)`); high priority scenes
  load first.
- **Preloading**: `Stackr.Preload`, `Activate`, `CancelPreload`, `IsPreloaded`, and the new `SceneState.Ready`. Backends
  opt in with `IPreloadSceneBackend`.
- **Transitions**: `StackrTransition` assets (fade colour and durations, Loading Screen between the fades, minimum
  duration, pause), `Stackr.SwitchTo(set, transition)`, `Stackr.Load(set, transition)`, `Stackr.Transition(...)`, and a
  Transition field on Scene Set Loaders. `TransitionOperation` can be yielded or awaited.
- **await** on `StackrOperation` and `TransitionOperation`.
- **Events**: `Stackr.SetLoaded`, `SetUnloaded`, `SceneUnloading` (before an unload), and the **Scene Events** component.
- **Cross-scene references**: `CrossSceneReference<T>`, the **Scene Object Id** component, `SceneObjects` lookups,
  and an inspector field that accepts objects from any open scene.
- **Project Settings > Stackr**: scheduling defaults, a **boot set** loaded at start (press Play from any scene), the
  panel transitions draw on, a default transition, and a catalog of every set kept up to date.
- **Saves**: `Stackr.CaptureState`, `RestoreState`, `StackrState` JSON, `Stackr.Find` by id or name, `SceneSet.Id`.
- **Streaming**: velocity lookahead on Streaming Sources, a minimum loaded time on zones, high priority for the zone a
  source stands in.
- **Addressables**: `AddressablesSceneBackend`, compiled when the Addressables package is installed.
- **Editor**: a Map tab (zones from above, with distances and sources), the Stackr overlay of the Scene view (open,
  add and close sets, show all zones, editor streaming), editor streaming around the Scene view camera, Quick Setup,
  Create Streaming Zones For Selected Sets, Scene Set From Selected Scenes, inspectors and icons for the new
  components, Preload / Activate / Fade To buttons in Play Mode.
- Profiler markers `Stackr.Tick` and `Stackr.Streaming`.

### Changed

- `SceneState` gained `Ready` (between `Loading` and `Loaded`): code that compared states by number must be updated.
- Streaming zones keep their set at least 3 s by default and sources predict 1 s ahead; set Minimum Loaded Time and
  Lookahead to 0 for the old behaviour.
- `StackrOperation` constructors and `ISceneBackend` gained preload support through new interfaces; custom backends
  keep working without it (preloads then load fully).

## [0.2.0] - 2026-11-30

### Added

- Stackr Studio (Tools > Stackr > Stackr Studio, `Ctrl+Alt+S`), in UI Toolkit, replacing the Stackr window:
  - **Scene Sets**: every set with search, persistent and problem markers, open or loaded chips; the selected set with
    its scenes, active scene menu, checks with one-click fixes, shared scenes, and Open / Load buttons.
  - **Live**: tracked, loaded and moving scenes, loads and unloads, average load time, last request and last asset
    cleanup durations, the progress of the requests in flight, every tracked scene and the last 64 events.
  - **Streaming**: every zone with its set, state, distance to the closest source and distances, and every source.
  - **Audit**: broken sets, scenes missing from the build, zones without a set, shared scenes, with fixes and a count.
  - Double-clicking a Scene Set opens it in the Studio.
- Loading Screen component: a ready-made screen drawn with UI Toolkit (title, progress bar, percentage, tips), with
  fades and a minimum duration. It only shows for requests given to `LoadingScreen.Track` or loaded by a Scene Set
  Loader with the new Show Loading Screen option, so streaming never brings it up. The bar always reaches 100%
  before the screen hides. Ships with its own Panel Settings, assigned when the component is added.
- `Stackr.Stats`: counters, durations and an allocation-free log of the last 64 events. `StackrOperation.Duration`.
- Icons for every component and the Scene Set asset, and UI Toolkit inspectors with a card, a live status in Play
  Mode and fixes (Scene Set Loader: Add Trigger). Scene fields show the scene's state in Play Mode.
- The demo comes up behind the Loading Screen.

### Changed

- The package depends on the built-in UI Elements and Vector Graphics modules.

## [0.1.0] - 2026-11-30

### Added

- Scene Sets: assets listing scenes loaded together, with an active scene and a persistent flag. Scene references
  store the scene's GUID and follow renames and moves.
- `Stackr.Load`, `Unload`, `Switch`, `SwitchTo`, `UnloadAll`, `LoadScene` and `UnloadScene`, reference counted across
  sets and single scenes. Requests return a `StackrOperation` to yield, await through `Completed`, or poll for
  `Progress`.
- Scheduling for memory: unloads before loads, one `Resources.UnloadUnusedAssets` per batch between them, a limit on
  loads in flight, a loading priority applied only while busy, and the last scene kept until its replacement is in.
- Streaming Zones and Streaming Sources: box distances with hysteresis, several sources, a fixed number of zones
  checked per frame.
- Components: Scene Set Loader, Streaming Zone, Streaming Source, Loading Progress.
- Editor: the Stackr window, the Scene Set inspector with problems in plain words, scene fields with a Build button,
  a box handle and Fit To Open Set for zones, Play Mode loading of scenes missing from the build, a build check, and
  menu items to create a set from the open scenes and to add every set to the build.
- `ISceneBackend` to load scenes from Addressables or asset bundles.
- The Stackr Demo sample.

### Verified

- 43 EditMode tests (scheduling, streaming, editor tools, performance) and 6 PlayMode tests with real scenes and the
  demo. The per-frame update allocates nothing, idle or loading, and an idle update with 100 scenes takes about 4 µs.
