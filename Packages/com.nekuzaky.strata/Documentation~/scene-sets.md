# Scene Sets

A **Scene Set** is a list of scenes loaded and unloaded together. Create one with **Assets > Create > Strata > Scene
Set** or from the open scenes (**Tools > Strata > Create Scene Set From Open Scenes**).

| Field | What it does |
|---|---|
| Scenes | The scenes of the set, loaded in this order. References survive renames and moves (they store the scene's GUID). |
| Active Scene | Index of the scene made active once the set is loaded: its lighting settings apply and `Instantiate` puts new objects in it. -1 keeps the current active scene. |
| Persistent | Persistent sets survive `Strata.SwitchTo` and `Strata.UnloadAll`. Use it for the core scene with the player, managers, audio and UI. |

## Sharing scenes

Several sets can list the same scene. Strata counts how many loaded sets hold every scene and only unloads it when
the last one lets it go. A typical layout:

```
SO_Core      (persistent)  SC_Core
SO_Forest                  SC_Terrain, SC_Forest, SC_Forest_Lighting
SO_Cave                    SC_Terrain, SC_Cave,   SC_Cave_Lighting
```

`Strata.Switch(forest, cave)` keeps `SC_Terrain` loaded: its objects are not destroyed and created again, and no
time is spent loading it.

## How a scene set loads

1. The request takes the new scenes and releases the old ones. A scene in both does not move.
2. Scenes no set needs any more unload first (if **Unload Before Load** is on, the default).
3. Once they are gone, `Resources.UnloadUnusedAssets` runs once for the whole batch.
4. The new scenes load, at most **Max Concurrent Loads** at a time, in the order of the set.
5. The set's active scene becomes active and the operation completes.

Unity cannot unload its last loaded scene. If a switch would empty the world, Strata loads the new set first and
unloads the old one right after.

## In the editor

The Scene Set inspector opens the set (**Open**, **Open Additive**, **Close**), lists problems in plain words
(empty slots, deleted scenes, a scene listed twice, scenes missing from the build) and, in Play Mode, loads,
switches and unloads it.
