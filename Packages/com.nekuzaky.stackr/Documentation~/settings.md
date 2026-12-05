# Project settings and startup

**Edit > Project Settings > Stackr** (or the gear in Stackr Studio). The first time, click **Create Stackr Settings**: the
asset goes to `Assets/Settings/Resources/StackrProjectSettings.asset`, in a Resources folder so players read it too.

| Setting | What it does |
|---|---|
| Scheduling | The defaults of `Stackr.Settings` when the game starts: loads in flight, unload before load, asset cleanup, loading priority, zones per frame, zone budget, light probe merging. |
| Boot Set | The persistent set with the player, cameras, managers and UI. |
| Load Boot Set On Start | Loads the boot set right after the first scene, in players and in Play Mode. |
| Panel Settings | The UI Toolkit panel transitions draw their fade on, and Loading Screens use when they have none. Stackr's own is assigned when the settings are created. |
| Default Transition | Used when a request asks for a transition without giving one (`Stackr.SwitchTo(set, transition: null)`). |
| Catalog | Every Scene Set of the project, kept up to date by the editor and before every build, so saves and `Stackr.Find` can resolve sets in a player. |

## Light probes

Unity only uses the light probes of the first scene until the probes of additive scenes are merged with
`LightProbes.TetrahedralizeAsync`. **Merge Light Probes** (on by default) does it for you: when scenes with probes come
or go, Stackr merges them once the batch of loads and unloads is over, so a level of ten scenes is merged once, not ten
times. The Live tab of Stackr Studio logs every merge.

## Editor (this computer)

**Show Sets In Hierarchy** writes the Scene Sets containing each scene on its row of the Hierarchy, and its state in
Play Mode. It is a preference of this computer, not of the project.

## Press Play from any scene

With **Load Boot Set On Start**, the boot set is loaded right after the first scene. In the editor, that first scene is
whatever you had open: open a level's scenes, press Play, and the player, cameras and UI of the boot set come with
them. If the boot set lists the scene that is already open (the build's first scene in a player), it is adopted, not
loaded twice.

## Quick Setup

**Tools > Stackr > Quick Setup...** (or the wand in Stackr Studio) does it all in one click:

1. creates the settings;
2. makes the chosen boot scene a persistent, high priority boot set loaded on start;
3. adds a Loading Screen to the boot scene;
4. creates a default fade transition;
5. adds every scene of every set to the build, the boot scene first.

Every step is skipped if it is already done, so it is safe to run again.

## Saves

```csharp
string json = Stackr.CaptureState().ToJson();          // which sets and scenes are loaded
Stackr.RestoreState(StackrState.FromJson(json));         // load what the save lists, unload the rest
```

Persistent sets are left out of the state (they are loaded at start). Restoring only moves the scenes that differ: a
scene loaded now and in the save stays. Sets are saved by id (`SceneSet.Id`), which survives renames; the catalog lets
a player find them.
