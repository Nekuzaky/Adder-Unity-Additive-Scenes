# Performance and memory

Adder's job is to make additive loading cheap and predictable. What it does:

- **Shared scenes never reload.** Scenes are reference counted across sets and single-scene requests. Switching from
  one set to another only unloads and loads the scenes that differ.
- **One level in memory at a time.** Unloads finish before loads start (`m_unloadBeforeLoad`), so the peak is the
  larger of the two levels, not their sum.
- **One asset cleanup per batch.** `Resources.UnloadUnusedAssets` is slow (it walks every object). Adder runs it once
  after a batch of unloads, between the unloads and the loads of a switch, instead of once per scene, and never while
  a scene is still moving.
- **Bounded loading.** At most `m_maxConcurrentLoads` scenes load at once: Unity integrates scenes on the main thread
  one by one, so more requests in flight only add hitches.
- **Loading priority on demand.** `m_loadingPriority` changes `Application.backgroundLoadingPriority` only while Adder
  is busy and restores it after.
- **Allocation free.** Once running, the per-frame update allocates nothing, idle or while scenes load, and streaming
  checks allocate nothing (checked by `PerformanceTests`). A request allocates its operation, once.
- **Cheap per frame.** An idle update with 100 tracked scenes takes about 4 microseconds in the editor. Streaming
  checks a fixed number of zones per frame with box distances, so 10 zones or 10 000 cost the same per frame.
- **No physics.** Streaming does not use colliders or triggers, so it adds nothing to the physics step.
- **Priorities.** The zone the player stands in, and high priority sets, load before the rest.
- **Preloading.** Read the next level while the player is busy, activate it in a fraction of the time.
- **Profiler markers.** `Adder.Tick` and `Adder.Streaming` show in the Unity Profiler, so you see Adder's cost next
  to the rest of the frame.

## Tips

- Split heavy levels into geometry, lighting and gameplay scenes: people can work on them at the same time, and sets
  can share the parts they have in common.
- Keep a small persistent core (player, cameras, managers, UI, audio) and mark its set **Persistent**.
- Put streamed chunks' static geometry in their own scenes and bake their lighting per scene.
- Behind a loading screen, set `m_loadingPriority` to `High`; during gameplay, leave it at `Normal` or lower.
