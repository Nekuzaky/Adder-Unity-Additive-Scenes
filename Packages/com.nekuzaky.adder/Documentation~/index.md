# Adder documentation

Adder loads Unity scenes additively, in groups called **Scene Sets**, and keeps track of them: a scene shared by two
sets loads once, switching between two sets only touches the scenes that differ, and the old level is unloaded (and
its memory freed) before the new one loads. It streams open worlds with far proxies, hides changes behind fades and a
loading screen, references objects across scenes, saves what is loaded, and shows all of it in Adder Studio.

New here? Read in this order: **Concepts**, **Getting started**, then **Examples** or the **open world tutorial**.

## Start here

| Page | What you learn |
|---|---|
| [Concepts](concepts.md) | What additive loading is, why Adder exists, every idea in plain words, and a glossary. |
| [Installation](installation.md) | Requirements, install, samples, update, remove. |
| [Getting started](getting-started.md) | Quick Setup, your first Scene Set, loading it, the demo. |
| [Examples](examples.md) | Complete scripts for common tasks, ready to copy. |
| [Tutorial: an open world](tutorial-open-world.md) | Stream a world of chunks with proxies and a memory budget, step by step. |

## Guides

| Page | What you learn |
|---|---|
| [Scene Sets](scene-sets.md) | Split a level into scenes, the active scene, includes, persistent sets. |
| [Streaming](streaming.md) | Zones and sources, distances, prediction, far proxies, the zone budget. |
| [Transitions and preloading](transitions.md) | Fades, the Loading Screen between them, instant activation. |
| [Cross-scene references](cross-scene-references.md) | Reference an object in another scene. |
| [Project settings and startup](settings.md) | The boot set, light probes, saves, editor preferences. |
| [Scripting](scripting.md) | The `Adder` API, operations, events, Addressables and custom loaders. |
| [Editor tools](editor.md) | Adder Studio, the Scene view overlay, the Hierarchy, inspectors, workflows. |
| [Performance and memory](performance.md) | What Adder does to stay cheap, and the measured costs. |
| [Moving from SceneManager](migration.md) | Replace `SceneManager` calls with Adder, step by step. |

## Reference and help

| Page | What you find |
|---|---|
| [Components](components.md) | Every component, every field, its default. |
| [API reference](api.md) | Every public type and member, generated from the code. |
| [FAQ](faq.md) | Short answers to common questions. |
| [Troubleshooting](troubleshooting.md) | What to check when a scene does not load, stream or light correctly. |
| [Changelog](../CHANGELOG.md) | What changed in each version. |

For AI assistants: [`llms.txt`](../../../llms.txt) lists these pages, [`llms-full.txt`](../../../llms-full.txt) holds
all of them in one file.

<img src="../../../docs/images/studio-map.png" alt="Adder Studio, Map tab: the demo's zones from above, loaded ones in green, proxies in purple" width="100%">
