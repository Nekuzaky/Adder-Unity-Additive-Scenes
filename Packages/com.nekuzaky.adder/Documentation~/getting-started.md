# Getting started

## Install

Requires **Unity 6000.3** or newer. Works with every render pipeline and has no dependency besides the built-in
physics module.

**Window > Package Manager > + > Install package from git URL...** and paste:

```
https://github.com/Nekuzaky/Adder-Unity-Additive-Scenes.git?path=Packages/com.nekuzaky.adder
```

## Your first Scene Set

1. Split your level into scenes that different people can edit at the same time, for example `SC_Forest_Geometry`,
   `SC_Forest_Lighting` and `SC_Forest_Gameplay`.
2. Open them together in the editor, then **Tools > Adder > Create Scene Set From Open Scenes**. You get a Scene Set
   asset that lists them. (Or **Assets > Create > Adder > Scene Set** and drag the scenes in.)
3. Choose the **Active Scene**: the one that holds the lighting settings, where new objects are created.
4. Put a **Scene Set Loader** in your boot scene, drop the set in, press Play.
5. Open **Tools > Adder > Adder Studio** (`Ctrl+Alt+S`) to see every set, what is loaded, and what to fix.

In the editor, scenes load even if they are not in the build's scene list. Before a player build, click **Add Them
To The Build** in the Scene Set inspector, or **Tools > Adder > Add Scene Sets To Build** for every set at once.
Adder also warns you before every build.

## From code

```csharp
using Nekuzaky.Adder;

yield return Adder.Load(forest);           // in a coroutine
Adder.Switch(forest, cave);                // only the scenes that differ move
Adder.SwitchTo(mainMenu);                  // replace everything except persistent sets
```

## The demo

Import **Adder Demo** from the Package Manager (Adder > Samples) and open `SC_Boot`. A persistent Core set holds
the road and the light and comes up behind the Loading Screen; five chunks stream in and out as the player walks.
The overlay in the corner lists every scene Adder tracks, and the Live and Streaming tabs of Adder Studio show the
same thing in detail.

<img src="../../../docs/images/demo.png" alt="The demo: two chunks are loaded around the player, the next one is not yet" width="100%">
