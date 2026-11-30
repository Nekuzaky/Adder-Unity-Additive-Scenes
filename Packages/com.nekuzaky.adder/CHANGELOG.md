# Changelog

All notable changes to this package are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the project uses [Semantic Versioning](https://semver.org/).

## [0.2.0] - 2026-11-30

### Added

- Adder Studio (Tools > Adder > Adder Studio, `Ctrl+Alt+S`), in UI Toolkit, replacing the Adder window:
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
- `Adder.Stats`: counters, durations and an allocation-free log of the last 64 events. `AdderOperation.Duration`.
- Icons for every component and the Scene Set asset, and UI Toolkit inspectors with a card, a live status in Play
  Mode and fixes (Scene Set Loader: Add Trigger). Scene fields show the scene's state in Play Mode.
- The demo comes up behind the Loading Screen.

### Changed

- The package depends on the built-in UI Elements and Vector Graphics modules.

## [0.1.0] - 2026-11-30

### Added

- Scene Sets: assets listing scenes loaded together, with an active scene and a persistent flag. Scene references
  store the scene's GUID and follow renames and moves.
- `Adder.Load`, `Unload`, `Switch`, `SwitchTo`, `UnloadAll`, `LoadScene` and `UnloadScene`, reference counted across
  sets and single scenes. Requests return a `AdderOperation` to yield, await through `Completed`, or poll for
  `Progress`.
- Scheduling for memory: unloads before loads, one `Resources.UnloadUnusedAssets` per batch between them, a limit on
  loads in flight, a loading priority applied only while busy, and the last scene kept until its replacement is in.
- Streaming Zones and Streaming Sources: box distances with hysteresis, several sources, a fixed number of zones
  checked per frame.
- Components: Scene Set Loader, Streaming Zone, Streaming Source, Loading Progress.
- Editor: the Adder window, the Scene Set inspector with problems in plain words, scene fields with a Build button,
  a box handle and Fit To Open Set for zones, Play Mode loading of scenes missing from the build, a build check, and
  menu items to create a set from the open scenes and to add every set to the build.
- `ISceneBackend` to load scenes from Addressables or asset bundles.
- The Adder Demo sample.

### Verified

- 43 EditMode tests (scheduling, streaming, editor tools, performance) and 6 PlayMode tests with real scenes and the
  demo. The per-frame update allocates nothing, idle or loading, and an idle update with 100 scenes takes about 4 µs.
