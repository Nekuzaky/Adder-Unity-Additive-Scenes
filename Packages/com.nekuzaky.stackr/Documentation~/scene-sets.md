# Scene Sets

A **Scene Set** is a list of scenes loaded and unloaded together. Create one with **Assets > Create > Stackr > Scene
Set** or from the open scenes (**Tools > Stackr > Create Scene Set From Open Scenes**).

| Field | What it does |
|---|---|
| Scenes | The scenes of the set, loaded in this order. References survive renames and moves: they store the scene's GUID, the permanent id Unity gives every asset. |
| Active Scene | The scene made active once the set is loaded: its lighting settings apply and `Instantiate` puts new objects in it. In the Inspector it is a menu of the set's scenes; **(keep the current active scene)** leaves the active scene as it is (-1 from code). |
| Includes | Other sets loaded with this one, before its own scenes: a shared terrain, the level's audio, a lighting set. Includes can include sets too; cycles are ignored. |
| Persistent | Persistent sets survive `Stackr.SwitchTo` and `Stackr.UnloadAll()` (only `UnloadAll(includePersistent: true)` removes them). Use it for the core scene with the player, managers, audio and UI. |
| Priority | When several scenes wait, high priority ones load first. A request can override it: `Stackr.Load(set, LoadPriority.High)`. |

## Sharing scenes

Several sets can list the same scene. Stackr counts how many loaded sets hold every scene and only unloads it when
the last one lets it go. A typical layout:

```
SO_Core      (persistent)  SC_Core
SO_Forest                  SC_Terrain, SC_Forest, SC_Forest_Lighting
SO_Cave                    SC_Terrain, SC_Cave,   SC_Cave_Lighting
```

`Stackr.Switch(forest, cave)` keeps `SC_Terrain` loaded: its objects are not destroyed and created again, and no
time is spent loading it.

The same with **Includes**: make `SO_Terrain` a set of its own and include it in `SO_Forest` and `SO_Cave`. Each level
then lists only its own scenes, and the terrain is shared the same way. Releasing a set gives back exactly the scenes
its load took, even if its includes were edited in between.

## How a scene set loads

1. The request takes the new scenes and releases the old ones. A scene in both does not move.
2. Scenes no set needs any more unload first (if **Unload Before Load** is on, the default; it and the next settings
   are in Project Settings > Stackr > Scheduling).
3. Once they are gone, `Resources.UnloadUnusedAssets` runs once for the whole batch.
4. The new scenes load, at most **Max Concurrent Loads** at a time, in the order of the set.
5. The set's active scene becomes active and the operation completes.

Unity cannot unload its last loaded scene. If a switch would empty the world, Stackr loads the new set first and
unloads the old one right after.

## In the editor

The Scene Set inspector opens the set (**Open**, **Open Additive**, **Close**), lists problems in plain words
(empty slots, deleted scenes, a scene listed twice, scenes missing from the build) and, in Play Mode, loads,
switches and unloads it.
