# Changelog

All notable changes to this package are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the project uses [Semantic Versioning](https://semver.org/).

## [0.1.0] - 2026-11-30

### Added

- Scene Sets: assets listing scenes loaded together, with an active scene and a persistent flag. Scene references
  store the scene's GUID and follow renames and moves.
- `Strata.Load`, `Unload`, `Switch`, `SwitchTo`, `UnloadAll`, `LoadScene` and `UnloadScene`, reference counted across
  sets and single scenes. Requests return a `StrataOperation` to yield, await through `Completed`, or poll for
  `Progress`.
- Scheduling for memory: unloads before loads, one `Resources.UnloadUnusedAssets` per batch between them, a limit on
  loads in flight, a loading priority applied only while busy, and the last scene kept until its replacement is in.
- Streaming Zones and Streaming Sources: box distances with hysteresis, several sources, a fixed number of zones
  checked per frame.
- Components: Scene Set Loader, Streaming Zone, Streaming Source, Loading Progress.
- Editor: the Strata window, the Scene Set inspector with problems in plain words, scene fields with a Build button,
  a box handle and Fit To Open Set for zones, Play Mode loading of scenes missing from the build, a build check, and
  menu items to create a set from the open scenes and to add every set to the build.
- `ISceneBackend` to load scenes from Addressables or asset bundles.
- The Strata Demo sample.

### Verified

- 43 EditMode tests (scheduling, streaming, editor tools, performance) and 6 PlayMode tests with real scenes and the
  demo. The per-frame update allocates nothing, idle or loading, and an idle update with 100 scenes takes about 4 µs.
