# Adder documentation

Adder loads scenes additively, in groups called **Scene Sets**, with reference counting: a scene shared by two sets
loads once, switching between two sets only touches the scenes that differ, and the old level is unloaded (and its
assets released) before the new one loads.

- [Getting started](getting-started.md): install, your first Scene Set, Play Mode.
- [Scene Sets](scene-sets.md): splitting a level into scenes, the active scene, persistent sets.
- [Streaming](streaming.md): Streaming Zones and Sources, distances, prediction, open worlds.
- [Transitions and preloading](transitions.md): fades, the Loading Screen between them, instant activation.
- [Cross-scene references](cross-scene-references.md): reference objects in other scenes.
- [Project settings and startup](settings.md): the boot set, Quick Setup, saves.
- [Components](components.md): Scene Set Loader, Streaming Zone and Source, Loading Screen, Loading Progress, Scene Events, Scene Object Id.
- [Scripting](scripting.md): the `Adder` API, operations, events, custom backends (Addressables).
- [Editor tools](editor.md): Adder Studio (Scene Sets, Live, Streaming, Map, Audit), the Scene view overlay, editor streaming, the inspectors, workflows.
- [Performance and memory](performance.md): what Adder does to keep loads smooth and memory low.
