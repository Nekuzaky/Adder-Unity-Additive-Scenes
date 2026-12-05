# Editor tools

## Stackr Studio

**Tools > Stackr > Stackr Studio** (`Ctrl+Alt+S`, `Cmd+Alt+S` on macOS) or **Window > Stackr Studio**. Double-clicking a Scene Set opens it
there too. The header shows whether the editor is in Edit Mode, in Play Mode, or loading (with the progress), and
links to the documentation and the repository.

### Scene Sets

Every Scene Set of the project on the left, with a search field. Each row shows its number of scenes ("3 scenes"),
a pin for persistent sets, a warning sign for sets with a problem (the tooltip says how many, the Checks of the set
list them), and a chip for the sets open (Edit Mode) or loaded (Play Mode). At the bottom: create a set from the open
scenes, create an empty set (**New Empty Set**, in the folder selected in the Project window, or Assets), and add the
scenes of every set to the build.

- **Drop scenes on the list** to create one set per scene, next to each scene (like **One Scene Set Per Selected
  Scene**).
- **Right-click a set** for **Rename** (in place: Enter confirms, Escape cancels), **Duplicate**, **Delete...** (asks
  first, then moves the asset to the trash), **Update From Open Scenes**, **Ping** and **Show in Explorer** (**Reveal
  in Finder** on macOS).

On the right, the selected set:

- **Open**, **Open Additive**, **Close** and **Update From Open Scenes** in Edit Mode; **Load**, **Switch To** and
  **Unload** in Play Mode.
- Its scenes, with a **Build** button next to a scene missing from the build and, in Play Mode, the scene's state.
- The active scene as a menu, and the persistent flag.
- **Checks**: empty slots, deleted scenes, scenes listed twice, scenes missing from the build, with one-click fixes.
- **Shared scenes**: the scenes this set shares with other sets, which stay loaded when switching between them.

**Drop scene assets on the list of scenes** (one or several, from the Project window) to add them at the end of the
set. Scenes already in the set are skipped; Undo removes them again. The Scene Set inspector accepts drops too.

**Update From Open Scenes** replaces the set's own scenes with the scenes open in the editor that are saved, in the
Hierarchy's order. Scenes the set's includes already load are left out, and the includes are kept. The active scene of
the editor becomes the set's active scene (or "keep the current active scene" if it belongs to an include). Undo
reverts it.

### Live

In Play Mode: how many scenes Stackr tracks, how many are loaded and moving, the number of loads and unloads, the
average load time, the duration of the last request and of the last `Resources.UnloadUnusedAssets`, and the progress
of the requests in flight. Below, every tracked scene with its state and how many sets hold it, and the last 64
events (loads, unloads, failures, cleanups) with how long each took, and the number of failed loads. A menu above
the events filters them: all, without cleanups (hides asset cleanups and light probe merges), loads, unloads or
failures. Click a scene, in either table, to select and ping its scene asset.

### Streaming

Every Streaming Zone with its set, whether it is in range, the distance to the closest source and its load and unload
distances, and every Streaming Source with its position. In Edit Mode it lists the zones of the open scenes. It also
shows how many frames a full check of all zones takes with the current **Zones Per Frame**. The distances shown are
the ones in use: a zone's Streaming Layer's when it has one. Click a zone to select it and frame its box in the Scene
view; in Play Mode, click a source to select it.

### Map

The streaming zones seen from above: their boxes (green when in range in Play Mode, purple when showing their proxy,
blue when their set is open in Edit Mode), the load (green) and unload (orange) distances of the zones in range and of
the selected zone, and the sources as white dots with a line to where they are heading (the Scene view camera in blue
in Edit Mode). Click a zone to select it and frame it in the Scene view.

<img src="images/studio-map.png" alt="The Map tab in Play Mode: the demo's zones, loaded ones in green, proxies in purple, the player's dot" width="100%">

### Audit

Everything that would break a player build or waste time, in plain words, with fixes:

- sets with problems (**Show** opens the set);
- a missing boot set: the project settings load a boot set on start, but none is assigned (**Quick Setup...**);
- scenes missing from the build (**Add All To Build**);
- Streaming Zones without a set, and open scenes with zones but no source (**Select**);
- Scene Set Loaders without a set in the open scenes (**Select**);
- objects of the open scenes sharing a Scene Object Id, which cross-scene references could resolve to the wrong
  object (**New Ids** keeps the id of the first and gives the others a new one; Undo reverts it);
- the scenes shared between sets (for information).

The tab's badge counts the problem rows shown (scenes missing from the build count as one row; information rows are
not counted).

### Profile

Every scene Stackr loaded during Play Mode, slowest first, with how many times it loaded, its average, last and
longest load time, its average unload time (the tooltip gives the number of unloads and the last one), and the memory
allocated while it loaded. The three slowest rows are highlighted; a scene that failed to load is shown in red, with
the number of failures in its tooltip. Click a row to select and ping the scene asset.

The header totals the session: scenes, loads, average load time, unloads, failed loads and asset cleanups
(`Resources.UnloadUnusedAssets`). **Copy as CSV** puts the table on the clipboard (one row per scene, times in
milliseconds, invariant number format) for a spreadsheet or a bug report; **Clear** empties it.

The profile is recorded in the editor from Stackr's event log whether the Studio is open or not. It is reset when
Play Mode starts and kept after Play Mode ends, so the last session can be read at rest; recompiling scripts clears
it. Times are the ones Stackr measures, from the request to the end of the load or unload, so a scene waiting behind
others in the queue counts its wait. **Allocated** is an estimate: the change of
`Profiler.GetTotalAllocatedMemoryLong` between the start of the request and the frame the scene finished loading,
shared between the scenes that finished in the same frame. It includes anything else the game allocated meanwhile
and can be negative when memory was released. Measure a player build with the Unity Profiler for exact figures.

## Welcome window

**Tools > Stackr > Welcome** opens a practical guide to the first steps, with one button each:

- **Quick Setup**: opens Quick Setup (settings, boot set, Loading Screen, build list).
- **Import my build scenes**: runs **Tools > Stackr > Import Build Scenes...**.
- **Split the open scene into cells**: opens **Split Scene Into Cells...** (Edit Mode only).
- **Open the demo**: opens `SC_Boot` of the imported Stackr Demo sample. If the sample is not imported, it explains
  where to import it (**Window > Package Manager > Stackr > Samples**) and can open the Package Manager.
- **Open Stackr Studio** and **Read the documentation**.

At the top, a checklist reads the project: whether the Stackr settings exist, whether a boot set is assigned, how many
Scene Sets exist and how many Streaming Zones are in the open scenes. Steps already done get a green mark.

The window opens by itself once per editor session after Stackr is imported, until **Don't show again** is ticked
(saved per project on this computer). It never opens in batch mode or Play Mode.

## Scene view overlay

The **Stackr** overlay of the Scene view (on by default; if hidden, hover the Scene view and open the Overlays menu
with its shortcut, **`** by default, set in **Edit > Shortcuts > Overlays**, then tick **Stackr**):

- a menu of every Scene Set with **Open** and **Add** buttons;
- the sets open right now, each with a close button;
- **Show all zones**: draw every Streaming Zone's box and distances, not only the selected one;
- **Editor streaming**: open and close sets around the Scene view camera (see [Streaming](streaming.md));
- a button to Stackr Studio.

## Hierarchy

Every scene row of the Hierarchy shows, on its right, the Scene Sets that contain the scene, and its state in Play
Mode. Turn it off in Project Settings > Stackr (Show Sets In Hierarchy).

## Workflows

| Where | What it does |
|---|---|
| Tools > Stackr > Quick Setup... | Settings, boot set, Loading Screen, default transition and build list in one click. |
| Project window > Create > Stackr > Scene Set From Selected Scenes | A set listing the selected scenes. |
| Project window > Create > Stackr > One Scene Set Per Selected Scene | A set for each selected scene: the chunks of an open world. |
| Tools > Stackr > Create Streaming Zones For Selected Sets | A zone per selected set, fitted to its content. |
| Tools > Stackr > Split Scene Into Cells... | [A scene cut into a grid](streaming.md#splitting-a-scene-into-cells) with its sets and zones. |
| Tools > Stackr > Create Scene Set From Open Scenes | A set listing the open scenes, with the active scene selected. |
| Tools > Stackr > Import Build Scenes... | A set for each enabled build scene no set uses yet. |
| Drop scenes on a set's scene list | Adds them to the set, without duplicates. |
| Drop scenes on the Studio's list of sets | A set for each dropped scene. |
| Update From Open Scenes (set actions, Studio right-click menu) | The set's own scenes become the open saved scenes. |
| Edit > Project Settings > Stackr | The project settings. |

### Importing the build's scenes

**Tools > Stackr > Import Build Scenes...** is the quickest start for a project that already lists its scenes in
**File > Build Profiles** (Build Settings). It finds every enabled scene of the build's scene list that no Scene Set
uses yet, asks for a folder inside Assets, and creates one set per scene there (`SC_Forest.unity` gives
`SO_Forest.asset`). If the first scene of the build got a new set, it then offers to make it the persistent boot set
of the project settings (creating the settings if needed), loaded when the game starts. It reports what it created
in a dialog and in the Console, and selects the new sets. Asset creation cannot be undone with Undo (delete the
assets); the boot set change can.

## Inspectors

Every Stackr component has its own icon and an inspector that starts with a card saying what it does, then its fields
and, in Play Mode, a live status line:

- **Scene Set Loader**: whether its set is loaded or loading. Under the set: **Open**, **Add** (open additively) and
  **Show in Studio** (**Load** and **Unload** in Play Mode). Trigger Tag only shows when the timing is On Trigger
  Enter. Warns about a missing set, or a trigger timing without a trigger collider (**Add Trigger** fixes it).
- **Streaming Zone**: in range or not, and the distance to the closest source. The same **Open**, **Add** and **Show in
  Studio** buttons under the set. With a Streaming Layer, the zone's own distances are greyed out: the layer's apply.
  Drag the box handles in the Scene view; **Fit To Set** sizes the box to the set's renderers, opening the set's
  closed scenes for the measure and closing them again.
- **Streaming Source**: how many zones are in range.
- **Loading Progress**: whether Stackr is busy, with the progress.
- **Loading Screen**: visible or hidden, with the progress, or "waiting for a key" when Wait For Input holds it after
  loading; fixes a missing panel. Continue Text only shows when Wait For Input is on, and a note warns when Wait For
  Input is combined with Trigger = Every Load (every streaming load would wait for a key).
- **Scene Events**: which sets contain the scene.
- **Scene Object Id**: the id, with a copy button.
- **Transition**: what it does, in one sentence, naming its style ("Wipe right in 0.4 s", "Circle closes in 0.5 s")
  and its image. Direction only shows for the Wipe style.

The **Scene Set** inspector is the same panel as the Sets tab of the Studio, with the Open / Load buttons.

## Scene fields

Scene references show as scene asset fields. A **Build** button appears next to a scene that is not in the build's
scene list: players could not load it. In Play Mode, a chip shows the scene's state.

## Menu

| Menu | What it does |
|---|---|
| Tools > Stackr > Stackr Studio | Opens the Studio. |
| Tools > Stackr > Quick Setup... | Sets the project up. |
| Tools > Stackr > Create Streaming Zones For Selected Sets | A zone per selected set. |
| Tools > Stackr > Split Scene Into Cells... | Cuts the active scene into streamed cells. |
| Tools > Stackr > Add Scene Sets To Build | Adds every scene of every set to the build's scene list. |
| Tools > Stackr > Create Scene Set From Open Scenes | Saves the open scenes as a new set, with the active scene selected. |
| Tools > Stackr > Import Build Scenes... | Creates a set for each enabled build scene without one, and offers the boot set. |
| Tools > Stackr > Documentation | Opens this documentation. |
| Tools > Stackr > Welcome | Opens the welcome window and its first steps. |

## Builds

Before every player build Stackr refreshes the scene paths stored in sets (in case scenes were moved outside the
editor) and warns about scenes a set uses that the build does not include.
