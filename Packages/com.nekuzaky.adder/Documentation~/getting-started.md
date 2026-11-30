# Getting started

## Install

Requires **Unity 6000.3** or newer. Works with the Built-in Render Pipeline, URP and HDRP.

**Window > Package Manager > + > Install package from git URL...** and paste:

```
https://github.com/Nekuzaky/Adder-Unity-Additive-Scenes.git?path=Packages/com.nekuzaky.adder
```

Add `#v0.4.3` (or any release tag) at the end of the URL to pin a version.

## Set up the project

**Tools > Adder > Quick Setup...** does everything in one window:

1. Pick your **boot scene**: the scene with the player, the cameras, the managers and the UI.
2. Click **Set Up Adder**. Adder creates its settings, makes the boot scene a persistent **boot set** that loads at
   start (even when you press Play from a level scene), adds a Loading Screen, a default fade, and puts every scene
   of every set in the build.

## Your first Scene Set

1. Split your level into scenes that different people can edit at the same time, for example `SC_Forest_Geometry`,
   `SC_Forest_Lighting` and `SC_Forest_Gameplay`.
2. Open them together in the editor, then **Tools > Adder > Create Scene Set From Open Scenes**. You get a Scene Set
   asset that lists them (or **Assets > Create > Adder > Scene Set** and drag the scenes in).
3. Choose the **Active Scene**: the one that holds the lighting settings, where new objects are created.
4. Load it: put a **Scene Set Loader** in your boot scene and drop the set in, or call `Adder.Load(set)`. Press Play.
5. Open **Tools > Adder > Adder Studio** (`Ctrl+Alt+S`) to see every set, what is loaded, and what to fix.

In the editor, scenes load even if they are not in the build's scene list. The Scene Set inspector and the Audit tab
of Adder Studio show the ones missing with an **Add To Build** button, and Adder warns before every build.

## From code

```csharp
using Nekuzaky.Adder;

await Adder.Load(forest);                  // or yield return in a coroutine
Adder.Switch(forest, cave);                // only the scenes that differ move
await Adder.SwitchTo(mainMenu, fade);      // fade out, replace everything except persistent sets, fade in
```

## The demo

Import **Adder Demo** from the Package Manager (Adder > Samples) and open `SC_Boot`. A persistent Core set holds the
road and the light and comes up behind the Loading Screen; five chunks stream in and out as the player walks, each
shown from afar by a light proxy. Press **F3** for the debug overlay, and open the Live, Streaming and Map tabs of
Adder Studio to watch it in detail.

<img src="../../../docs/images/demo.png" alt="The demo: two chunks are loaded around the player, the next one is not yet" width="100%">

## Next

- [Scene Sets](scene-sets.md): split levels, share scenes between them.
- [Open world tutorial](tutorial-open-world.md): stream a world with zones, proxies and a budget.
- [Troubleshooting](troubleshooting.md): what to check when something does not load.
