# Transitions and preloading

## Transitions

A transition hides a scene change: the screen is covered (a fade, a wipe or a closing circle), the scenes change
behind it (with the Loading Screen if you want), then the screen is uncovered.

Create one with **Assets > Create > Stackr > Transition**:

| Field | Default | What it does |
|---|---|---|
| Style | Fade | **Fade**: the whole screen fades to the colour. **Wipe**: the colour slides across the screen, then slides away the same way. **Circle**: a circle closes on the centre of the screen, then opens again. |
| Direction | Right | For a wipe: the way the colour moves (Left, Right, Up, Down). Right comes in from the left edge and leaves by the right one. |
| Color | black | The colour that covers the screen. |
| Image | none | A picture shown at the centre of the cover, a logo for instance. It fades in with the cover. |
| Image Size | 0.3 | The largest share of the screen the image may take; it keeps its aspect. |
| Content | none | A UXML (Visual Tree Asset) drawn over the cover, for a spinner or your own layout. |
| Fade Out Duration, Fade In Duration | 0.35 s | Time to cover and to uncover the screen, whatever the style. In unscaled seconds (they keep running when the game is paused). |
| Smooth | on | Ease in and out instead of a linear motion. |
| Show Loading Screen | on | While covered, show the enabled Loading Screen (cover, reveal the screen, wait, cover it, uncover). Without one, the screen stays covered. |
| Minimum Duration | 0.2 s | Stay covered at least this long. The Loading Screen stays up all that time, even if its own minimum is shorter. |
| Pause Time | off | `Time.timeScale = 0` while the screen is covered. |

Existing transitions keep the Fade style. Use one from a **Scene Set Loader** (its Transition field), or from code:

```csharp
var fade = StackrTransition.Fade(0.35f, 0.35f, Color.black);
var wipe = StackrTransition.Wipe(StackrTransition.WipeDirection.Left, 0.4f, 0.4f);
var iris = StackrTransition.Circle(close: 0.5f, open: 0.5f, color: Color.white);

await Stackr.SwitchTo(level, fade);                       // cover, switch, uncover
await Stackr.Load(arena, wipe);
await Stackr.Transition(iris, () => Stackr.Switch(a, b));  // any request
```

A null transition uses the Default Transition of Project Settings > Stackr, or a 0.35 s black fade. Transitions play
one after the other. They draw on the Panel Settings of Project Settings > Stackr, above the Loading Screen, and block
clicks while they play.

If the Loading Screen has **Wait For Input** on, the transition waits for the key press before covering the screen
again. See [Loading Screen](components.md#loading-screen).

`TransitionOperation` tells where it is (`CurrentPhase`, `Cover` from 0 to 1 for every style), gives the scene request
once it started (`Request`), and can be yielded or awaited.

## Preloading

Preloading reads a set's scenes into memory without creating their objects. Activating it later is almost instant:
the next level while the player reads a menu, the room behind a door they are about to open.

```csharp
Stackr.Preload(nextLevel);                 // in the background
...
await Stackr.SwitchTo(nextLevel);          // or Stackr.Activate(nextLevel): only the activation is left
Stackr.CancelPreload(nextLevel);           // changed your mind
```

What to know:

- While a preload waits for activation, **Unity queues every other scene load behind it**. Preload one set at a time,
  shortly before you need it, and activate or cancel it soon.
- Unity cannot cancel a load: cancelling a preload activates its scenes, then unloads them.
- `Stackr.SwitchTo` keeps preloads (you are probably preloading what comes next); `Stackr.UnloadAll` drops them.
- In the editor, a scene that is not in the build's scene list cannot be held before activation: it loads fully, and
  Stackr says so once. Add it to the build to preview preloading.
- A preloaded scene shows as **Preloaded** in Stackr Studio, and its state is `SceneState.Ready`.
