# Getting started

New to additive scenes? Read [Concepts](concepts.md) first: five minutes, no prior knowledge needed.

## Install

Requires **Unity 6000.0** (Unity 6) or newer. Works with the Built-in Render Pipeline, URP and HDRP.

In **Window > Package Manager > My Assets**, download and import **Stackr**. Updating and removing:
[Installation](installation.md).

## Set up the project

After the import, the **Welcome** window opens (also in **Tools > Stackr > Welcome**). It lists what is already done
in the project and has a button for each first step below: Quick Setup, importing the build's scenes as Scene Sets,
splitting a large scene into streamed cells, opening the demo, Stackr Studio and this documentation. Tick **Don't
show again** to stop it opening when the project opens.

**Tools > Stackr > Quick Setup...** does everything in one window:

1. Pick your **boot scene**: the scene with what every level needs (the player, the cameras, the managers, the UI).
   If your game has a single scene for now, pick it: you can move things later.
2. Click **Set Up Stackr**. Stackr creates its settings, makes the boot scene a persistent **boot set** that loads at
   start (even when you press Play from a level scene), adds a Loading Screen, a default fade, and puts every scene
   of every set in the build.

## Your first Scene Set

1. Make the scenes of your level (**File > New Scene**, then **File > Save As**), for example `SC_Forest_Geometry`,
   `SC_Forest_Lighting` and `SC_Forest_Gameplay`. One scene is fine too. To move objects from one scene to another,
   open both and drag the objects between them in the Hierarchy.
2. Open them together: double-click the first scene in the Project window, then right-click each other scene >
   **Open Scene Additive**. Then **Tools > Stackr > Create Scene Set From Open Scenes**. You get a Scene Set asset that
   lists them (or **Assets > Create > Stackr > Scene Set** and drag the scenes in).
3. Select the new Scene Set asset and, in its Inspector, choose the **Active Scene**: the one that holds the lighting
   settings, where new objects are created.
4. Load it from the boot scene: open it, create an empty GameObject (**GameObject > Create Empty**), click **Add
   Component > Stackr > Scene Set Loader**, and drag the set onto its **Scene Set** field. It loads on start. (From code:
   `Stackr.Load(set)`, see [Examples](examples.md).)
5. Press Play. If the level's scenes are already open in the editor, Stackr adopts them instead of loading them again,
   and the boot set comes with them.
6. Open **Tools > Stackr > Stackr Studio** (`Ctrl+Alt+S`, `Cmd+Alt+S` on macOS) to see every set, what is loaded, and
   what to fix.

In the editor, scenes load even if they are not in the build's scene list. The Scene Set inspector and the Audit tab
of Stackr Studio show the ones missing with an **Add To Build** button, and Stackr warns before every build.

## From code

Give your script `SceneSet` fields, drag the sets onto them in the Inspector, and call Stackr:

```csharp
using Nekuzaky.Stackr;
using UnityEngine;

public class GameFlow : MonoBehaviour
{
    public SceneSet m_forest;
    public SceneSet m_cave;
    public SceneSet m_mainMenu;
    public StackrTransition m_fade;

    public async void EnterCave()
    {
        await Stackr.Switch(m_forest, m_cave);           // only the scenes that differ move
    }

    public async void BackToMenu()
    {
        await Stackr.SwitchTo(m_mainMenu, m_fade);       // fade out, replace everything except persistent sets, fade in
    }
}
```

More complete scripts: [Examples](examples.md).

## The demo

Import **Stackr Demo** from the Package Manager (Stackr > Samples) and open `SC_Boot`. A persistent Core set holds the
road and the light and comes up behind the Loading Screen; five chunks stream in and out as the player walks, each
shown from afar by a light proxy. Press **F3** for the debug overlay, and open the Live, Streaming and Map tabs of
Stackr Studio to watch it in detail. After a run, the Profile tab lists every scene that loaded, slowest first.

<img src="images/demo.png" alt="The demo: two chunks are loaded around the player, the next one is not yet" width="100%">

## Next

- [Concepts](concepts.md): the ideas and a glossary.
- [Examples](examples.md): complete scripts for common tasks.
- [Scene Sets](scene-sets.md): split levels, share scenes between them.
- [Open world tutorial](tutorial-open-world.md): stream a world with zones, proxies and a budget.
- [Troubleshooting](troubleshooting.md): what to check when something does not load.
