# Adder documentation

Adder loads scenes additively, in groups called **Scene Sets**, with reference counting: a scene shared by two sets
loads once, switching between two sets only touches the scenes that differ, and the old level is unloaded (and its
assets released) before the new one loads. It streams open worlds with far proxies, hides changes behind fades and a
loading screen, references objects across scenes, saves what is loaded, and shows all of it in Adder Studio.

## Start here

| Page | What you learn |
|---|---|
| [Getting started](getting-started.md) | Install, Quick Setup, your first Scene Set, the demo. |
| [Tutorial: an open world](tutorial-open-world.md) | Stream a world of chunks with proxies and a memory budget, step by step. |
| [Troubleshooting](troubleshooting.md) | What to check when a scene does not load, stream or light correctly. |

## Guides

| Page | What you learn |
|---|---|
| [Scene Sets](scene-sets.md) | Split a level into scenes, the active scene, includes, persistent sets. |
| [Streaming](streaming.md) | Zones and sources, distances, prediction, far proxies, the zone budget. |
| [Transitions and preloading](transitions.md) | Fades, the Loading Screen between them, instant activation. |
| [Cross-scene references](cross-scene-references.md) | Reference an object in another scene. |
| [Project settings and startup](settings.md) | The boot set, light probes, saves, editor preferences. |
| [Components](components.md) | Every component and its fields. |
| [Scripting](scripting.md) | The `Adder` API, operations, events, custom loaders and Addressables. |
| [Editor tools](editor.md) | Adder Studio, the Scene view overlay, the Hierarchy, inspectors, workflows. |
| [Performance and memory](performance.md) | What Adder does to stay cheap, and the measured costs. |

## Reference

| Page | What you find |
|---|---|
| [API reference](api.md) | Every public type and member, generated from the code. |
| [Changelog](../CHANGELOG.md) | What changed in each version. |

<img src="../../../docs/images/studio-map.png" alt="Adder Studio, Map tab: the demo's zones from above, the loaded ones in green" width="100%">
