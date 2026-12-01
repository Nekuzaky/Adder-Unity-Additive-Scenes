# Editor tools

## Adder Studio

**Tools > Adder > Adder Studio** (`Ctrl+Alt+S`, `Cmd+Alt+S` on macOS) or **Window > Adder Studio**. Double-clicking a Scene Set opens it
there too. The header shows whether the editor is in Edit Mode, in Play Mode, or loading (with the progress), and
links to the documentation and the repository.

### Scene Sets

Every Scene Set of the project on the left, with a search field. A pin marks persistent sets, a warning sign marks
sets with a problem, and a chip shows which sets are open (Edit Mode) or loaded (Play Mode). At the bottom: create a
set from the open scenes, and add the scenes of every set to the build.

On the right, the selected set:

- **Open**, **Open Additive** and **Close** in Edit Mode; **Load**, **Switch To** and **Unload** in Play Mode.
- Its scenes, with a **Build** button next to a scene missing from the build and, in Play Mode, the scene's state.
- The active scene as a menu, and the persistent flag.
- **Checks**: empty slots, deleted scenes, scenes listed twice, scenes missing from the build, with one-click fixes.
- **Shared scenes**: the scenes this set shares with other sets, which stay loaded when switching between them.

### Live

In Play Mode: how many scenes Adder tracks, how many are loaded and moving, the number of loads and unloads, the
average load time, the duration of the last request and of the last `Resources.UnloadUnusedAssets`, and the progress
of the requests in flight. Below, every tracked scene with its state and how many sets hold it, and the last 64
events (loads, unloads, failures, cleanups) with how long each took.

### Streaming

Every Streaming Zone with its set, whether it is in range, the distance to the closest source and its load and unload
distances, and every Streaming Source with its position. In Edit Mode it lists the zones of the open scenes. It also
shows how many frames a full check of all zones takes with the current **Zones Per Frame**.

### Map

The streaming zones seen from above: their boxes (green when in range in Play Mode, purple when showing their proxy,
blue when their set is open in Edit Mode), the load (green) and unload (orange) distances of the zones in range and of
the selected zone, and the sources as white dots with a line to where they are heading (the Scene view camera in blue
in Edit Mode). Click a zone to select it and frame it in the Scene view.

<img src="../../../docs/images/studio-map.png" alt="The Map tab in Play Mode: the demo's zones, loaded ones in green, proxies in purple, the player's dot" width="100%">

### Audit

Everything that would break a player build or waste time, in plain words, with fixes: sets with problems, scenes
missing from the build (**Add All To Build**), zones without a set and open scenes with zones but no source, and the
scenes shared between sets. The tab shows how many problems there are.

## Scene view overlay

The **Adder** overlay of the Scene view (on by default; if hidden, hover the Scene view and open the Overlays menu
with its shortcut, **`** by default, set in **Edit > Shortcuts > Overlays**, then tick **Adder**):

- a menu of every Scene Set with **Open** and **Add** buttons;
- the sets open right now, each with a close button;
- **Show all zones**: draw every Streaming Zone's box and distances, not only the selected one;
- **Editor streaming**: open and close sets around the Scene view camera (see [Streaming](streaming.md));
- a button to Adder Studio.

## Hierarchy

Every scene row of the Hierarchy shows, on its right, the Scene Sets that contain the scene, and its state in Play
Mode. Turn it off in Project Settings > Adder (Show Sets In Hierarchy).

## Workflows

| Where | What it does |
|---|---|
| Tools > Adder > Quick Setup... | Settings, boot set, Loading Screen, default transition and build list in one click. |
| Project window > Create > Adder > Scene Set From Selected Scenes | A set listing the selected scenes. |
| Project window > Create > Adder > One Scene Set Per Selected Scene | A set for each selected scene: the chunks of an open world. |
| Tools > Adder > Create Streaming Zones For Selected Sets | A zone per selected set, fitted to its content. |
| Tools > Adder > Create Scene Set From Open Scenes | A set listing the open scenes, with the active scene selected. |
| Edit > Project Settings > Adder | The project settings. |

## Inspectors

Every Adder component has its own icon and an inspector that starts with a card saying what it does, then its fields
and, in Play Mode, a live status line:

- **Scene Set Loader**: whether its set is loaded or loading. Warns about a missing set, or a trigger timing without a
  trigger collider (**Add Trigger** fixes it).
- **Streaming Zone**: in range or not, and the distance to the closest source. Drag the box handles in the Scene view;
  **Fit To Open Set** sizes the box to the set's renderers.
- **Streaming Source**: how many zones are in range.
- **Loading Progress**: whether Adder is busy, with the progress.
- **Loading Screen**: visible or hidden, with the progress; fixes a missing panel.
- **Scene Events**: which sets contain the scene.
- **Scene Object Id**: the id, with a copy button.
- **Transition**: what it does, in one sentence.

The **Scene Set** inspector is the same panel as the Sets tab of the Studio, with the Open / Load buttons.

## Scene fields

Scene references show as scene asset fields. A **Build** button appears next to a scene that is not in the build's
scene list: players could not load it. In Play Mode, a chip shows the scene's state.

## Menu

| Menu | What it does |
|---|---|
| Tools > Adder > Adder Studio | Opens the Studio. |
| Tools > Adder > Quick Setup... | Sets the project up. |
| Tools > Adder > Create Streaming Zones For Selected Sets | A zone per selected set. |
| Tools > Adder > Add Scene Sets To Build | Adds every scene of every set to the build's scene list. |
| Tools > Adder > Create Scene Set From Open Scenes | Saves the open scenes as a new set, with the active scene selected. |
| Tools > Adder > Documentation | Opens this documentation. |

## Builds

Before every player build Adder refreshes the scene paths stored in sets (in case scenes were moved outside the
editor) and warns about scenes a set uses that the build does not include.
