# Getting started

## Install

Requires **Unity 6000.3** or newer. Works with every render pipeline and has no dependency besides the built-in
physics module.

**Window > Package Manager > + > Install package from git URL...** and paste:

```
https://github.com/Nekuzaky/Strata.git?path=Packages/com.nekuzaky.strata
```

## Your first Scene Set

1. Split your level into scenes that different people can edit at the same time, for example `SC_Forest_Geometry`,
   `SC_Forest_Lighting` and `SC_Forest_Gameplay`.
2. Open them together in the editor, then **Tools > Strata > Create Scene Set From Open Scenes**. You get a Scene Set
   asset that lists them. (Or **Assets > Create > Strata > Scene Set** and drag the scenes in.)
3. Choose the **Active Scene**: the one that holds the lighting settings, where new objects are created.
4. Put a **Scene Set Loader** in your boot scene, drop the set in, press Play.

In the editor, scenes load even if they are not in the build's scene list. Before a player build, click **Add Them
To The Build** in the Scene Set inspector, or **Tools > Strata > Add Scene Sets To Build** for every set at once.
Strata also warns you before every build.

## From code

```csharp
using Nekuzaky.Strata;

yield return Strata.Load(forest);           // in a coroutine
Strata.Switch(forest, cave);                // only the scenes that differ move
Strata.SwitchTo(mainMenu);                  // replace everything except persistent sets
```

## The demo

Import **Strata Demo** from the Package Manager (Strata > Samples) and open `SC_Boot`. A persistent Core set holds
the road and the light; five chunks stream in and out as the player walks. The overlay in the corner lists every
scene Strata tracks.

<img src="../../../docs/images/demo.png" alt="The demo: two chunks are loaded around the player, the next one is not yet" width="100%">
