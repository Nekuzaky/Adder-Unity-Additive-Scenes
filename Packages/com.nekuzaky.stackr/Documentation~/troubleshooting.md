# Troubleshooting

## A scene loads in the editor but not in the player

The scene is not in the build. Open Stackr Studio > **Audit** and click **Add All To Build**, or use **Add To Build**
in the Scene Set inspector. Stackr warns about it before every build.

## Nothing streams in

- Is there an enabled **Streaming Source**? Without one, zones keep their state: the zone inspector says so in Play
  Mode.
- Is the source within the zone's **Load Distance** of its box? Select the zone to see the distances in the Scene
  view, or look at the **Map** tab.
- With **Max Streamed Zones**, closer zones may hold every slot: the **Streaming** tab shows which zones are in range.

## A Scene Set Loader set to On Trigger Enter never loads

- The loader's object needs a Collider with **Is Trigger** on (the inspector's **Add Trigger** button adds one).
- The player needs a Collider and a **Rigidbody** or a **Character Controller**: Unity only reports trigger events when
  one of the two objects has one.
- The player's tag must match **Trigger Tag** (`Player` by default), or clear the field to accept any collider.

## C# warns "Because this call is not awaited" (CS4014)

Inside an `async` method, await every Stackr request (`await Stackr.Unload(set);`) or keep it in a variable
(`var operation = Stackr.Unload(set);`). Outside `async` methods, calling `Stackr.Unload(set);` alone is fine.

## A chunk loads and unloads over and over

Raise the gap between **Load Distance** and **Unload Distance**, and the **Minimum Loaded Time**.

## The Loading Screen does not show

It shows for requests given to `LoadingScreen.Track`, Scene Set Loaders with **Show Loading Screen**, and transitions
with the option, so streaming never brings it up. Set **Trigger** to **Every Load** to show it whenever Stackr is busy.
It also needs **Panel Settings** (the inspector offers Stackr's own).

## Objects in additive scenes are lit wrong

- Lighting settings (skybox, ambient, fog) come from the **active scene**: set the set's **Active Scene**.
- Moving objects use light probes: leave **Merge Light Probes** on in Project Settings > Stackr.

## The demo is pink

Its objects use the render pipeline's default material through the `DemoColor` script; if they are pink, the project
has no default material for its pipeline. Assign a material to the renderers, or switch the pipeline asset.

## A preloaded set loads fully in the editor

Unity can only hold a scene before activation when it is in the build's scene list. Add the scene to the build, or
accept that the editor loads it fully (players behave correctly).

## A reference to an object in another scene is null

The scene that holds the object is not loaded yet. Use `reference.WhenAvailable(callback)` instead of reading
`Value` at start, and check the object has a **Scene Object Id**.

## `await Stackr.Load` never returns

Awaiting continues in Stackr's update: it needs Play Mode (or a player). In Edit Mode tools, use the operation's
`Completed` event or open the scenes with the editor menus.

## Play Mode without domain reload

Stackr resets itself when Play Mode starts, so **Enter Play Mode Options** with domain reload off are supported. Your
own static handlers on `Stackr` events must be removed when Play Mode ends, like any static event.

## Errors about ScriptableSingleton or persistent objects on reload

"ScriptableSingleton already exists" and "You may not pass in objects that are already persistent" come from Unity's
overlay system on Unity 6, not from Stackr. Deleting `Library/Build Profiles` sometimes clears them.
