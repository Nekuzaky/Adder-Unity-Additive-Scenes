# Performance and memory

Stackr's job is to make additive loading cheap and predictable. What it does:

- **Shared scenes never reload.** Scenes are reference counted across sets and single-scene requests. Switching from
  one set to another only unloads and loads the scenes that differ.
- **One level in memory at a time.** Unloads finish before loads start (`m_unloadBeforeLoad`), so the peak is the
  larger of the two levels, not their sum.
- **One asset cleanup per batch.** `Resources.UnloadUnusedAssets` is slow (it walks every object). Stackr runs it once
  after a batch of unloads, between the unloads and the loads of a switch, instead of once per scene, and never while
  a scene is still moving.
- **Bounded loading.** At most `m_maxConcurrentLoads` scenes load at once: Unity integrates scenes on the main thread
  one by one, so more requests in flight only add hitches.
- **Loading priority on demand.** `m_loadingPriority` changes `Application.backgroundLoadingPriority` only while Stackr
  is busy and restores it after.
- **Allocation free.** Once running, the per-frame update allocates nothing, idle or while scenes load, and streaming
  checks allocate nothing (checked by `PerformanceTests`). A request allocates its operation, once.
- **Cheap per frame.** An idle update with 100 tracked scenes takes about 4 microseconds in the editor. Streaming
  checks a fixed number of zones per frame with box distances, so 10 zones or 10 000 cost the same per frame.
- **No physics.** Streaming does not use colliders or triggers, so it adds nothing to the physics step.
- **Priorities.** The zone the player stands in, and high priority sets, load before the rest.
- **Preloading.** Read the next level while the player is busy, activate it in a fraction of the time.
- **Profiler markers.** `Stackr.Tick` and `Stackr.Streaming` show in the Unity Profiler, so you see Stackr's cost next
  to the rest of the frame.

- **A bounded budget.** With a zone budget, an admission looks only at the zones in range, not at the whole world.
- **Light probes merged once.** Probes of additive scenes are merged once per batch of loads and unloads, not once per
  scene.

## Measured

`BenchmarkTests` (in the editor, where code runs slower than in a player) and `Tools/Smoke.ps1` (the demo built for
Windows, at 60 fps) measure Stackr and fail if it gets several times slower.

| Situation | Mean | 99th percentile |
|---|---|---|
| 1000 zones (half with proxies), 4 players walking, streaming | 16 µs | 23 µs |
| Same, the scheduler | 4 µs | 8 µs |
| Same, zone budget of 32 | 16 µs | 23 µs |
| Worst case of the budget: every one of 1000 zones wants in, 64 checks per frame | 40 µs | 67 µs |
| Built demo, `Stackr.Tick` (Profiler marker) | 5 µs | 25 µs |
| Built demo, `Stackr.Streaming` (Profiler marker) | 10 µs | 29 µs |

At 60 fps a frame lasts 16 667 µs: streaming a 1000-zone world takes about 0.1 % of it. In the built demo, nothing
Stackr does takes more than 0.5 ms after the first frames (code compiled on first use, behind the loading screen).

Streaming with proxies and a budget allocates nothing once the zones are stable; each request that loads or unloads a
set allocates its operation.

What Stackr cannot remove is Unity's own work when a scene comes in: integrating it on the main thread and running its
`Awake` and `OnEnable`. Keep chunks small, preload what comes next, and move heavy start-up code out of `Awake`.

## Tips

- Split heavy levels into geometry, lighting and gameplay scenes: people can work on them at the same time, and sets
  can share the parts they have in common.
- Keep a small persistent core (player, cameras, managers, UI, audio) and mark its set **Persistent**.
- Put streamed chunks' static geometry in their own scenes and bake their lighting per scene.
- Behind a loading screen, set `m_loadingPriority` to `High`; during gameplay, leave it at `Normal` or lower.
