# Tutorial: an open world

This tutorial streams a world made of chunks around the player, with far proxies so the horizon is never empty and a
budget so memory stays bounded. The **Stackr Demo** sample is the finished result. The words used here are explained in
[Concepts](concepts.md).

## 1. Split the world

Cut the world into chunks of a few dozen metres, one scene each: `SC_Chunk_0`, `SC_Chunk_1`... Keep every object at
its real position in the world: when all chunk scenes are open together, the world looks whole. Put what every chunk
needs (the player, cameras, light, managers, UI) in a small **core** scene instead.

For each chunk, you can also make a **proxy** scene, shown from afar: the same area in a few cheap objects. A quick
way: duplicate the chunk scene (select it, **Edit > Duplicate**), rename it `SC_Chunk_0_Far`, open it, delete the
small objects, and replace each group of buildings with one simple box of the same size and colour.

## 2. Make the sets

1. Select the chunk scenes in the Project window, then right-click > **Create > Stackr > One Scene Set Per Selected
   Scene**: one set per scene (`SO_Chunk_0`...). Do the same for the proxies.
2. Make a set for the core scene, tick **Persistent**, and set it as the **Boot Set** in Project Settings > Stackr (or
   run **Quick Setup**).
3. Give the proxy sets a **Low** priority: the chunks around the player load first.

## 3. Create the zones

Zones must live in a scene that is always loaded, so they can load the chunks: the core scene.

1. Open the core scene (double-click it), and make sure it is the active scene (right-click it in the Hierarchy >
   **Set Active Scene**).
2. Select the chunk sets in the Project window, then **Tools > Stackr > Create Streaming Zones For Selected Sets**.
   Each set gets a Streaming Zone in the active scene, its box fitted to the chunk's renderers and colliders.
3. Save the core scene.

On each zone, adjust if needed (the generator picks distances from the chunk's size):

| Field | Start with | Why |
|---|---|---|
| Load Distance | 10 to 20 m | The chunk loads when a player comes this close to its box. |
| Unload Distance | about 1.6 times the load distance | The gap stops a player on a border from reloading it. |
| Minimum Loaded Time | 3 s | Same, for a player going back and forth. |
| Proxy Set | `SO_Chunk_N_Far` | Shown from afar. |
| Proxy Distance | 3 to 6 times the load distance | How far the proxies show. |

Select a zone to see its box (blue), load distance (green), unload distance (orange) and proxy distance (purple) in
the Scene view.

## 4. Mark the player

Add a **Streaming Source** to the player (or the camera). For several players, give each one a source: a zone loads
when any source comes close. **Lookahead** (1 s) loads ahead of fast players; **Maximum Speed** ignores teleports.

## 5. Bound the memory

In **Edit > Project Settings > Stackr**, unfold **Scheduling**, and under its **Streaming** header set **Max Streamed
Zones** to the most chunks you want in memory at once, for example 9. The zones closest to a player win; the others
fall back to their proxy.

## 6. Watch it run

Press Play, then open **Stackr Studio**:

- **Map**: the world from above. Green zones are loaded, purple zones show their proxy, white dots are the players.
- **Streaming**: every zone, its state and its distance to the closest player.
- **Live**: every scene, its load time, the last events.

Add an **Stackr Debug Overlay** to the boot scene to see the same in a development build (F3).

## 7. Edit the world

The **Stackr** overlay sits in a corner of the Scene view (if hidden: hover the Scene view, open the Overlays menu
with its shortcut, **`** by default, set in **Edit > Shortcuts > Overlays**, and tick **Stackr**). Turn on **Editor streaming** there: the chunks around the Scene view camera open
and close as you fly through the world, so you can edit a large world without opening it all.

## Going further

- Share scenes between chunks (a terrain under four chunks): Scene Sets **Includes** load it once.
- Light probes of the chunks are merged automatically after each batch of loads (Project Settings > Stackr).
- See [Streaming](streaming.md) for every option and [Performance](performance.md) for the costs.
