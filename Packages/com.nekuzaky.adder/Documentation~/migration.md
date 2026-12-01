# Moving from SceneManager

If your project loads scenes with `SceneManager`, you can switch to Adder one piece at a time: both work side by
side. Adder only touches the scenes its sets and requests list.

## The same calls, with Adder

| With SceneManager | With Adder |
|---|---|
| `SceneManager.LoadScene("Level")` (replaces everything) | `Adder.SwitchTo(level)`: replaces every non-persistent set |
| `SceneManager.LoadSceneAsync("Level", LoadSceneMode.Additive)` | `Adder.Load(level)` |
| `SceneManager.UnloadSceneAsync("Level")` | `Adder.Unload(level)` |
| Load B, then unload A, keeping what both share by hand | `Adder.Switch(a, b)` |
| `asyncOperation.allowSceneActivation = false` | `Adder.Preload(level)`, then `Adder.Activate(level)` |
| `SceneManager.SetActiveScene(...)` after loading | The set's **Active Scene** field |
| `asyncOperation.progress` | `operation.Progress` (0 to 1, per request) or `Adder.Progress` (all requests) |
| `Resources.UnloadUnusedAssets()` after unloading | Automatic, once per batch |
| `SceneManager.sceneLoaded` | `Adder.SceneLoaded`, or `Adder.SetLoaded` for a whole set |
| `DontDestroyOnLoad` on your managers | A persistent boot set |

## Step by step

1. **Run Quick Setup** (Tools > Adder > Quick Setup...). Pick the scene with your player, cameras, managers and UI as
   the boot scene. Objects you kept alive with `DontDestroyOnLoad` can move there.
2. **Make a Scene Set per level.** Open the level's scenes, **Tools > Adder > Create Scene Set From Open Scenes**. A
   level made of one scene is a set with one scene: that is fine.
3. **Replace the loading calls**, using the table above. Give your scripts a `public SceneSet m_level;` field instead of
   a scene name, and drag the set onto it: a renamed or moved scene keeps working.
4. **Remove the bookkeeping**: lists of loaded scenes, "is it already loaded?" checks, manual `UnloadUnusedAssets`,
   code that reloads the shared scenes. Adder does it.
5. **Check the Audit** of Adder Studio: it lists the scenes missing from the build and fixes them.

## Things to know

- Adder never touches a scene you loaded with `SceneManager` and that no Adder set or request lists.
- If an Adder set lists a scene that is already loaded, Adder adopts it: it is not loaded twice, and from then on it
  unloads like the set's other scenes, when the last set holding it is released.
- Unity cannot unload its last scene. Adder keeps the old set until the new one is in, so a switch never leaves the
  game empty.
- If code reacted to `SceneManager.sceneLoaded` for every scene, it keeps working: Adder loads through `SceneManager`.
