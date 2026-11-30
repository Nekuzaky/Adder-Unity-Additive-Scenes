# Strata documentation

Strata loads scenes additively, in groups called **Scene Sets**, with reference counting: a scene shared by two sets
loads once, switching between two sets only touches the scenes that differ, and the old level is unloaded (and its
assets released) before the new one loads.

- [Getting started](getting-started.md): install, your first Scene Set, Play Mode.
- [Scene Sets](scene-sets.md): splitting a level into scenes, the active scene, persistent sets.
- [Streaming](streaming.md): Streaming Zones and Sources, distances and hysteresis, open worlds.
- [Components](components.md): Scene Set Loader, Streaming Zone, Streaming Source, Loading Progress.
- [Scripting](scripting.md): the `Strata` API, operations, events, custom backends (Addressables).
- [Editor tools](editor.md): the Strata window, the Scene Set inspector, build checks.
- [Performance and memory](performance.md): what Strata does to keep loads smooth and memory low.
