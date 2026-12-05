# Streaming

Streaming loads parts of the world around the player and unloads them behind. It takes two components:

- **Streaming Source** on what the world streams around: the player, the camera, every player in split screen.
- **Streaming Zone** on an object in a persistent scene, one per chunk: a box and the Scene Set to load near it.

## Distances

Each zone has a box (centre and size, in the object's space, so it follows its rotation and scale) and two
distances measured from the box:

- **Load Distance**: the set loads when any source comes this close (0: only inside the box).
- **Unload Distance**: the set unloads when every source is farther than this.

The unload distance is always at least the load distance. The gap between them is the hysteresis: walking along the
edge of a zone never makes it load and unload over and over. Pick a load distance large enough for the set to finish
loading before the player sees the area: at a speed of `v` metres per second and a load time of `t` seconds, use at
least `v * t`.

Select a zone to see its box (blue), its load distance (green) and its unload distance (orange) in the Scene view,
and drag the box handles to resize it. **Fit To Open Set** sizes the box to the renderers of the set's scenes when
they are open in the editor.

## Prediction, thrashing and priority

- **Lookahead** (on the Streaming Source, 1 s by default): zones also load along the path the source will take in that
  many seconds at its current speed, so a car or a falling player never outruns the streaming. Speeds above Maximum
  Speed (a teleport, a respawn) are ignored.
- **Minimum Loaded Time** (on the zone, 3 s by default): once loaded, a zone keeps its set at least this long even if
  the source leaves at once, so a player going back and forth across a border does not reload it every time.
- **Priority**: the zone a source stands in requests its set with high priority, so it loads before the zones around.
  Other zones use their set's priority.

## Far proxies (HLOD)

Give a zone a **Proxy Set**: a light stand-in of the area. Make it a scene of its own with a few cheap objects: the
ground, one big block per row of buildings, flat pictures of trees (impostors). The demo's `SC_Chunk_N_Far` scenes are
examples: a ground and two boxes per chunk. The proxy loads
while a source is within **Proxy Distance** of the box and the zone itself is out of range, so the horizon is never
empty; the full set replaces it up close.

The swap never leaves a hole. Walking in, the proxy stays until every scene of the full set is loaded; walking out,
the full set stays until the proxy is loaded. The proxy unloads past Proxy Distance plus the gap between the zone's load
and unload distances, the same hysteresis as the zone. In Play Mode the Map shows zones on their proxy in purple and
the Streaming tab says **Proxy**; the Scene view draws the proxy distance in purple.

### Generating proxies

**Tools > Stackr > Generate Far Proxies For Selected Sets** builds the proxy for you. For each selected set it opens the
scenes, keeps the meshes at least 2 m across (the lowest level of a LOD Group), merges them into one mesh per
material, and saves a proxy scene `SC_<Name>_Proxy`, its set `SO_<Name>_Proxy` (low priority) and the meshes next to
the set. The zones of the open scenes that load the set get it as their proxy. Running it again replaces the proxy.
**Split Scene Into Cells** does the same for every cell with **Generate far proxies**.

The merged meshes are then simplified: vertices closer than 1 m are welded into one and the triangles that collapse
disappear, which keeps the silhouette and drops most of the detail nobody sees from afar. The Console reports the
vertex count before and after. For finer control, add LOD Groups with a light last level, or edit the proxy scene by
hand.

Proxies are ordinary Scene Sets: give them a low priority so the full sets around the player load first, and share a
scene between several proxies (a far terrain) if you like.

## Streaming layers

A **Streaming Layer** (Create > Stackr > Streaming Layer) holds load, unload and proxy distances and a minimum loaded
time. Zones with a layer use the layer's values instead of their own, so one asset tunes every zone of a kind: terrain
from 400 m, buildings from 150 m, props from 50 m.

## Failed loads

When a zone's set fails to load, the zone lets it go and tries again **Retry Delay** seconds later (5 by default, 0:
never) while a source is still in range. `Stackr.SceneFailed` reports every failure.

## Memory budget

**Memory Budget MB** in Project Settings > Stackr > Streaming caps what Unity may allocate (0: no limit). Twice a
second Stackr compares it with `Profiler.GetTotalAllocatedMemoryLong`; above it, the farthest zone goes, and zones
farther than the ones loaded stay out until memory falls under 90 % of the budget. A zone a source stands in always
stays. `Stackr.IsOverMemoryBudget` tells whether streaming is holding back.

## Zone budget

`Stackr.Settings.m_maxStreamedZones` (Project Settings > Stackr > Scheduling, 0 by default: no limit) bounds how many
zones hold their set at once. Past it, the zones closest to a source win: a closer zone takes the place of the
farthest one, which gives its set up at once (its proxy comes in if it has one), and a zone farther than every zone in
range waits. Memory stays bounded however the player moves, even with very long load distances or several players.

## Editor streaming

The **Editor streaming** toggle of the Stackr overlay (Scene view) does the same in Edit Mode around the Scene view
camera: fly through the world and the sets near you open, the far ones close. It only closes scenes it opened, never a
scene with unsaved changes, the active scene, or a scene that holds Streaming Zones.

## Splitting a scene into cells

**Tools > Stackr > Split Scene Into Cells...** cuts the active scene into a grid on the ground plane (X and Z). The
scene itself is never changed. In the output folder you get:

- one scene per cell, with its Scene Set;
- a copy of your scene, the **core**, with a persistent set and one Streaming Zone per cell, sized to its content.

**Preview** lists what each cell gets, what stays in the core and why, and the references that would break.

| Stays in the core | |
|---|---|
| Cameras, audio listeners, canvases, event systems, volumes, directional lights | and Stackr's own components |
| Objects tagged `Player`, `MainCamera` or `GameController` | |
| Objects with no renderer, collider, terrain, light or sound | managers, empty markers |
| Objects wider or deeper than two cells | large grounds, skies |
| What you selected, with **Keep the selected objects in the core** | |

**Open empty parent objects** splits the children of an object that only groups others and is larger than a cell; each
cell gets parents with the same names and transforms. Prefab instances always move whole.

Unity cannot keep a plain reference from one scene to another, so Stackr refuses to split when one would break. Keep
those objects in the core, use a [cross-scene reference](cross-scene-references.md), or tick **Split even if references
break**. Baked lighting and navigation need to be baked again.

Then add a **Streaming Source** to your player if the core has none, and make the core set the boot set in Project
Settings > Stackr to start from any scene.

## Generating zones

Select Scene Sets in the Project window, then **Tools > Stackr > Create Streaming Zones For Selected Sets**: each gets a
zone in the active scene, its box fitted to the renderers and colliders of the set's scenes (opened for a moment if
needed), with distances that scale with its size.

## Cost

Zones are checked in turn, **Zones Per Frame** at a time (16 by default, in `Stackr.Settings`), with plain box
distances: no colliders, no physics queries, no allocation. With 1000 zones and the default 16 zones per frame, a zone
is checked every 63 frames, about once a second at 60 fps. Raise **Zones Per Frame** if the player moves faster than
that.

Zones that share scenes (a terrain under two chunks) share them through reference counting: the terrain loads once
and stays while either chunk is in range.

## Without a source

If no Streaming Source is enabled, zones keep their state: nothing loads and nothing unloads. The zone inspector
warns about it in Play Mode.
