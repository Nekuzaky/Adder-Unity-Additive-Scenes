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

Proxies are ordinary Scene Sets: give them a low priority so the full sets around the player load first, and share a
scene between several proxies (a far terrain) if you like.

## Zone budget

`Adder.Settings.m_maxStreamedZones` (Project Settings > Adder > Scheduling, 0 by default: no limit) bounds how many
zones hold their set at once. Past it, the zones closest to a source win: a closer zone takes the place of the
farthest one, which gives its set up at once (its proxy comes in if it has one), and a zone farther than every zone in
range waits. Memory stays bounded however the player moves, even with very long load distances or several players.

## Editor streaming

The **Editor streaming** toggle of the Adder overlay (Scene view) does the same in Edit Mode around the Scene view
camera: fly through the world and the sets near you open, the far ones close. It only closes scenes it opened, never a
scene with unsaved changes, the active scene, or a scene that holds Streaming Zones.

## Generating zones

Select Scene Sets in the Project window, then **Tools > Adder > Create Streaming Zones For Selected Sets**: each gets a
zone in the active scene, its box fitted to the renderers and colliders of the set's scenes (opened for a moment if
needed), with distances that scale with its size.

## Cost

Zones are checked in turn, **Zones Per Frame** at a time (16 by default, in `Adder.Settings`), with plain box
distances: no colliders, no physics queries, no allocation. With 1000 zones and the default 16 zones per frame, a zone
is checked every 63 frames, about once a second at 60 fps. Raise **Zones Per Frame** if the player moves faster than
that.

Zones that share scenes (a terrain under two chunks) share them through reference counting: the terrain loads once
and stays while either chunk is in range.

## Without a source

If no Streaming Source is enabled, zones keep their state: nothing loads and nothing unloads. The zone inspector
warns about it in Play Mode.
