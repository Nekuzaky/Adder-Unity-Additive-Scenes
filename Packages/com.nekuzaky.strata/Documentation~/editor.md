# Editor tools

## Strata window

**Tools > Strata > Strata Window** (`Ctrl+Alt+S`) or **Window > Strata** lists every Scene Set of the project.

- In Edit Mode: **Open** a set (closes the other scenes), **Add** it next to the open scenes, **Close** it.
- In Play Mode: **Load**, **Switch** (to this set, keeping persistent ones) and **Unload**, and below, every scene
  Strata tracks with its state and how many sets hold it.

A warning icon marks sets with a problem; open the set's inspector to see it.

## Scene Set inspector

Lists the problems of the set in plain words: empty slots, deleted scenes, a scene listed twice, scenes missing from
the build. Missing scenes are added in one click. The buttons open and close the set in Edit Mode, and load, switch
and unload it in Play Mode.

## Scene fields

Scene references show as scene asset fields. A **Build** button appears next to a scene that is not in the build's
scene list: players could not load it.

## Menu

| Menu | What it does |
|---|---|
| Tools > Strata > Strata Window | Opens the window. |
| Tools > Strata > Add Scene Sets To Build | Adds every scene of every set to the build's scene list. |
| Tools > Strata > Create Scene Set From Open Scenes | Saves the open scenes as a new set, with the active scene selected. |

## Builds

Before every player build Strata refreshes the scene paths stored in sets (in case scenes were moved outside the
editor) and warns about scenes a set uses that the build does not include.
