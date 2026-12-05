# Concepts

This page explains the ideas behind Stackr in plain words. It assumes you know the basics of the Unity editor: the
Hierarchy, the Inspector, the Project window and Play Mode. Every term in **bold** is also in the
[glossary](#glossary) at the end, with a few Unity terms the other pages use.

## Scenes, and why load several at once

A Unity **scene** is a file (`.unity`) holding objects: the ground, the lights, the enemies, the player. A small game
can live in one scene. Bigger games split their content into many scenes:

- **To work together.** Two people cannot edit the same scene at the same time without conflicts. If the level's
  geometry, its lighting and its gameplay live in three scenes, three people can work at once.
- **To share.** The player, the cameras, the music and the menus are the same in every level. Put them in one scene
  that stays loaded, instead of copying them into every level.
- **To save memory.** An open world does not fit in memory. Cut it into pieces and load only the pieces near the
  player.

Loading a scene **additively** means adding it to the scenes already loaded, instead of replacing them. Unity can do
it (`SceneManager.LoadSceneAsync(path, LoadSceneMode.Additive)`), but then you have to remember which scenes are
loaded, who still needs each one, in which order to load and unload them, and when to free memory. Stackr does that
part.

## Scene Sets: a level is one asset

A **Scene Set** is an asset that lists the scenes of one thing: a level, a room, a chunk of the world, the main menu.
You load the set, Stackr loads its scenes.

<img src="images/diagram-sets.png" alt="Two levels, Forest and Cave, share the Terrain scene. Switching from Forest to Cave keeps Terrain loaded: only the scenes that differ move." width="100%">

A set also chooses its **active scene**: the scene Unity uses for the lighting settings (sky, fog, ambient light) and
where new objects appear when the game creates them. A set can **include** other sets, so a shared piece (a terrain,
the level's music) is listed once and used by several levels.

## Reference counting: shared scenes stay loaded

Think of every loaded scene as a room with a counter of people inside. Each set that is loaded and lists the scene
adds one person; unloading the set removes one. The room closes when the last person leaves.

| You do | Terrain is held by | Terrain |
|---|---|---|
| Load Forest (Terrain, Forest) | Forest | loaded |
| Load Cave (Terrain, Cave) | Forest, Cave | stays loaded, not loaded twice |
| Unload Forest | Cave | stays loaded |
| Unload Cave | nobody | unloaded |

This is **reference counting**. It is why `Stackr.Switch(forest, cave)` never unloads and reloads the terrain: it is
held by Cave before Forest lets it go. It also makes Stackr safe to call from anywhere: loading a set twice and
unloading it once leaves it loaded, because someone still holds it.

## Persistent sets and the boot set

Some scenes must never go: the player, the cameras, the game managers, the UI. Put them in a scene of their own (the
**boot scene**), make a set for it, and tick **Persistent**. A **persistent** set survives `Stackr.SwitchTo(level)`,
which unloads everything else, and `Stackr.UnloadAll()`.

The **boot set** is that persistent set, chosen in Project Settings > Stackr. It loads as soon as the game starts, and
also when you press Play in the editor from any level scene, so you can test a level without opening the boot scene.
**Quick Setup** makes the boot set for you.

## Requests and operations

Every call to Stackr (`Load`, `Unload`, `Switch`...) is a **request**. A request does not load anything right away: it
changes the counters, and Stackr moves the scenes over the next frames. It returns an **operation** you can wait for:

```csharp
await Stackr.Load(level);          // in an async method
yield return Stackr.Load(level);   // in a coroutine
Stackr.Load(level).Completed += _ => Debug.Log("Loaded");
```

Loading takes time because Unity reads the scene from disk and creates its objects. Stackr loads a few scenes at a time,
unloads before loading so two levels are never in memory together, and frees unused memory once per batch.

## Hiding the change: transitions, loading screen, preloading

- A **transition** fades the screen to a colour, changes the scenes while nothing is visible, and fades back.
- The **Loading Screen** is a ready-made screen with a progress bar, shown while a request runs.
- **Preloading** reads a set into memory in the background without showing it. When the player opens the door,
  **activating** it is almost instant.

## Streaming an open world

<img src="images/diagram-zone.png" alt="A Streaming Zone: its box, the load distance around it, the larger unload distance, and the even larger proxy distance. The player loads the zone when entering the load distance and unloads it past the unload distance." width="100%">

A **Streaming Zone** is a box in the world with a set to load near it. A **Streaming Source** marks what the world
streams around: the player (or every player). When a source comes within the zone's **load distance**, the set loads;
when every source is farther than the **unload distance**, it unloads.

The unload distance is larger than the load distance on purpose. Without that gap, a player standing on the border
would load and unload the zone every second. This gap is called **hysteresis**.

Far away, a zone can show its **proxy**: a cheap stand-in of the area (a few big blocks instead of hundreds of
objects) so the horizon is not empty. Up close, the real set replaces it. Games call this **HLOD** (hierarchical level
of detail). The area always shows one of the two: each side stays until the other is fully loaded.

A **zone budget** caps how many zones are loaded at once; the zones closest to a player win.

## Objects in other scenes

Unity cannot save a reference from an object in one scene to an object in another scene. Stackr's
**cross-scene reference** can: drag the object from the other scene into the field, and the reference finds it once its
scene is loaded.

## What happens in a frame

1. Streaming checks a few zones against the players and turns them into requests.
2. Stackr starts the unloads that are due, then frees unused memory once, then starts the loads, a few at a time.
3. Finished scenes are reported: operations complete, events fire, the active scene is set.
4. When everything is settled, light probes of the new scenes are merged.

All of it costs a few microseconds per frame. See [Performance](performance.md).

## Glossary

| Term | Meaning |
|---|---|
| **Active scene** | The scene Unity uses for lighting settings (sky, fog, ambient) and where new objects appear. One at a time. A Scene Set chooses it. |
| **Activate** | Finish a preload: create the objects of a preloaded set. Almost instant. |
| **Additive loading** | Adding a scene to the ones already loaded, instead of replacing them. |
| **Backend** | What actually loads scenes for Stackr: Unity's SceneManager by default, Addressables, or your own (`ISceneBackend`). |
| **Boot scene** | The scene with what every level needs: player, cameras, managers, UI. |
| **Boot set** | The persistent set of the boot scene, loaded at start (Project Settings > Stackr). |
| **Build (scene list)** | The scenes a player build contains (File > Build Profiles). A scene not in it cannot load in the built game. |
| **Chunk** | A piece of an open world, usually one scene, streamed in and out by a zone. |
| **Catalog** | The list of every Scene Set of the project, kept by Stackr so saves can find sets in a built game. |
| **Cleanup** | `Resources.UnloadUnusedAssets`: frees textures, meshes and sounds nothing uses any more. Stackr runs it once per batch of unloads. |
| **Cross-scene reference** | A field pointing to an object in another scene. Resolves while that scene is loaded. |
| **Development build** | A player build with the **Development Build** option (Build Profiles): debugging tools, the Profiler and Stackr's debug overlay work in it. |
| **Domain reload** | Unity restarting your scripts when entering Play Mode. **Enter Play Mode Options** can skip it to enter Play Mode faster; Stackr supports both. |
| **Editor streaming** | Streaming in the editor around the Scene view camera, to edit a big world without opening it all. |
| **GUID** | The permanent id Unity gives every asset, stored in its `.meta` file. It does not change when the asset is renamed or moved. |
| **Holder** | A request that keeps a scene loaded: a loaded set, a `LoadScene` call, a preload. See reference counting. |
| **HLOD** | Hierarchical level of detail: showing a cheap version of far content. Stackr's proxies. |
| **Hysteresis** | The gap between the load and unload distances, so a player on a border does not make a zone load and unload over and over. |
| **Impostor** | A flat picture or very simple mesh standing for a detailed object seen from afar. |
| **Include** | A set listed inside another set, loaded with it. A way to share scenes between levels. |
| **Light probes** | Points storing the light of a scene, used to light moving objects. Stackr merges the probes of all loaded scenes. |
| **Load distance** | How close a player must come to a zone's box for its set to load. |
| **Loading Screen** | Stackr's ready-made screen with a title, a progress bar and tips. |
| **Minimum loaded time** | How long a zone keeps its set at least, even if the player leaves at once. |
| **Operation** | What a request returns: wait for it, read its progress, or subscribe to its end. |
| **Panel Settings** | A UI Toolkit asset saying how a UI is drawn on screen. Stackr ships one for its Loading Screen, fades and overlay. |
| **Persistent** | A set that `SwitchTo` and `UnloadAll` keep. For the boot set. |
| **Preload** | Read a set into memory without creating its objects, to show it almost instantly later. |
| **Profiler** | Unity's tool showing where frame time goes (Window > Analysis > Profiler). Stackr's work shows as `Stackr.Tick` and `Stackr.Streaming`. |
| **Priority** | Which waiting scenes load first: Low, Normal or High. |
| **Proxy** | A light stand-in set shown for a zone from afar. |
| **Proxy distance** | How close a player must be for a zone's proxy to show. |
| **Reference counting** | Counting the holders of each scene and unloading it only when none is left. |
| **Request** | A call to Stackr: load, unload, switch, preload. Never blocks. |
| **Scene** | A Unity file (`.unity`) holding objects. |
| **Scene Object Id** | A component giving an object a stable id, so other scenes can reference it. |
| **Scene Set** | An asset listing scenes loaded and unloaded together. |
| **Source (Streaming Source)** | What the world streams around: a player or a camera. |
| **Switch** | Replace one set with another; the scenes both share stay. `SwitchTo` replaces every non-persistent set. |
| **Transition** | A fade out, the scene change, a fade in. |
| **UI Toolkit, uGUI** | Unity's two UI systems. Stackr's screens use UI Toolkit; you can use either for your own. |
| **UnityEvent** | A list of functions set in the Inspector (like a button's On Click), called when something happens. |
| **Unload distance** | How far every player must be from a zone's box for its set to unload. Larger than the load distance. |
| **Zone (Streaming Zone)** | A box in the world with a set loaded near it. |
| **Zone budget** | The most zones loaded at once (`m_maxStreamedZones`). The closest win. |
