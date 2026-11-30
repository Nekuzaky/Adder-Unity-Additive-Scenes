# Tutorial: an open world

This tutorial streams a world made of chunks around the player, with far proxies so the horizon is never empty and a
budget so memory stays bounded. The **Adder Demo** sample is the finished result.

## 1. Split the world

Cut the world into chunks of a few dozen metres, one scene each: `SC_Chunk_0`, `SC_Chunk_1`... Put what every chunk
needs (the player, cameras, light, managers, UI) in a small **core** scene instead.

For each chunk, you can also make a **proxy** scene: the same area in a few cheap objects (the ground, merged
buildings, impostors), shown from afar. `SC_Chunk_0_Far`, `SC_Chunk_1_Far`...

## 2. Make the sets

1. Select the chunk scenes in the Project window, then right-click > **Create > Adder > One Scene Set Per Selected
   Scene**: one set per scene (`SO_Chunk_0`...). Do the same for the proxies.
2. Make a set for the core scene, tick **Persistent**, and set it as the **Boot Set** in Project Settings > Adder (or
   run **Quick Setup**).
3. Give the proxy sets a **Low** priority: the chunks around the player load first.

## 3. Create the zones

Select the chunk sets, **Tools > Adder > Create Streaming Zones For Selected Sets**. Each set gets a Streaming Zone
in the active scene, its box fitted to the chunk's renderers. On each zone:

| Field | Start with | Why |
|---|---|---|
| Load Distance | 10 to 20 m | The chunk loads when a player comes this close to its box. |
| Unload Distance | twice the load distance | The gap stops a player on a border from reloading it. |
| Minimum Loaded Time | 3 s | Same, for a player going back and forth. |
| Proxy Set | `SO_Chunk_N_Far` | Shown from afar. |
| Proxy Distance | 3 to 6 times the load distance | How far the proxies show. |

Select a zone to see its box (blue), load distance (green), unload distance (orange) and proxy distance (purple) in
the Scene view.

## 4. Mark the player

Add a **Streaming Source** to the player (or the camera). For several players, give each one a source: a zone loads
when any source comes close. **Lookahead** (1 s) loads ahead of fast players; **Maximum Speed** ignores teleports.

## 5. Bound the memory

In Project Settings > Adder > Scheduling, set **Max Streamed Zones** to the most chunks you want in memory at once,
for example 9. The zones closest to a player win; the others fall back to their proxy.

## 6. Watch it run

Press Play, then open **Adder Studio**:

- **Map**: the world from above. Green zones are loaded, purple zones show their proxy, white dots are the players.
- **Streaming**: every zone, its state and its distance to the closest player.
- **Live**: every scene, its load time, the last events.

Add an **Adder Debug Overlay** to the boot scene to see the same in a development build (F3).

## 7. Edit the world

Turn on **Editor streaming** in the Adder overlay of the Scene view: the chunks around the Scene view camera open and
close as you fly through the world, so you can edit a large world without opening it all.

## Going further

- Share scenes between chunks (a terrain under four chunks): Scene Sets **Includes** load it once.
- Light probes of the chunks are merged automatically after each batch of loads (Project Settings > Adder).
- See [Streaming](streaming.md) for every option and [Performance](performance.md) for the costs.
