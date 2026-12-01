# Transitions and preloading

## Transitions

A transition hides a scene change: the screen fades to a colour, the scenes change behind it (with the Loading Screen
if you want), then the screen fades back.

Create one with **Assets > Create > Adder > Transition**:

| Field | Default | What it does |
|---|---|---|
| Color | black | The colour the screen fades to. |
| Fade Out Duration, Fade In Duration | 0.35 s | In unscaled seconds (they keep running when the game is paused). |
| Smooth | on | Ease in and out instead of a linear fade. |
| Show Loading Screen | on | Between the fades, show the enabled Loading Screen (fade out, reveal the screen, wait, cover it, fade in). Without one, the screen stays the fade colour. |
| Minimum Duration | 0.2 s | Stay covered at least this long. |
| Pause Time | off | `Time.timeScale = 0` while the screen is covered. |

Use it from a **Scene Set Loader** (its Transition field), or from code:

```csharp
await Adder.SwitchTo(level, fade);                       // fade, switch, fade back
await Adder.Load(arena, fade);
await Adder.Transition(fade, () => Adder.Switch(a, b));  // any request
```

A null transition uses the Default Transition of Project Settings > Adder, or a 0.35 s black fade. Transitions play
one after the other. The fade draws on the Panel Settings of Project Settings > Adder, above the Loading Screen.

`TransitionOperation` tells where it is (`CurrentPhase`, `Cover` from 0 to 1), gives the scene request once it started
(`Request`), and can be yielded or awaited.

## Preloading

Preloading reads a set's scenes into memory without creating their objects. Activating it later is almost instant:
the next level while the player reads a menu, the room behind a door they are about to open.

```csharp
Adder.Preload(nextLevel);                 // in the background
...
await Adder.SwitchTo(nextLevel);          // or Adder.Activate(nextLevel): only the activation is left
Adder.CancelPreload(nextLevel);           // changed your mind
```

What to know:

- While a preload waits for activation, **Unity queues every other scene load behind it**. Preload one set at a time,
  shortly before you need it, and activate or cancel it soon.
- Unity cannot cancel a load: cancelling a preload activates its scenes, then unloads them.
- `Adder.SwitchTo` keeps preloads (you are probably preloading what comes next); `Adder.UnloadAll` drops them.
- In the editor, a scene that is not in the build's scene list cannot be held before activation: it loads fully, and
  Adder says so once. Add it to the build to preview preloading.
- A preloaded scene shows as **Preloaded** in Adder Studio, and its state is `SceneState.Ready`.
