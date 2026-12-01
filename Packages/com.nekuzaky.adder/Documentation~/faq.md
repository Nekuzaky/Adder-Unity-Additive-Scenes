# FAQ

## Do I need Adder for a simple game (a menu and a few levels)?

Not strictly, but it still helps: a persistent boot set keeps the player and the UI between levels without
`DontDestroyOnLoad`, `Adder.SwitchTo(level, fade)` changes level behind a fade in one line, and pressing Play from any
level scene brings the boot set with it. Each level can be a set with a single scene.

## Do I have to split my levels into several scenes?

No. A set with one scene works. Split when it helps: several people working on the same level, scenes shared between
levels (a terrain, a lighting setup), or an open world streamed in pieces.

## What is the difference between a scene and a Scene Set?

A scene is a Unity file with objects. A Scene Set is an asset listing scenes loaded together, plus which one is active.
Adder loads sets; the [Concepts](concepts.md) page explains why.

## Can two sets use the same scene?

Yes, that is what Adder is for. The scene loads once and stays while any loaded set uses it.

## Does Adder work with Addressables? Asset bundles?

Addressables: yes, with the backend Adder ships (`Adder.SetBackend(new AddressablesSceneBackend())`), see
[Scripting](scripting.md#addressables). Asset bundles or your own loader: implement `ISceneBackend`.

## Does it work with multiplayer?

Adder loads scenes on the machine it runs on. Each player can be a Streaming Source (split screen, or the local
players). For networked games, load the same sets on every machine through your networking library's messages;
Adder does not synchronise scenes over the network itself.

## Does it work on consoles, mobile and the web?

Adder only uses Unity's `SceneManager` and UI Toolkit, available on every platform. The demo is tested as a Windows
build; other platforms are not tested yet.

## Do baked lightmaps, NavMesh and occlusion culling work across additive scenes?

These are Unity features stored per scene, and they work when scenes are loaded additively:

- **Lightmaps**: open the scenes of a set together and bake (Window > Rendering > Lighting > Generate Lighting); each
  scene keeps its part. Adder merges the light probes of the loaded scenes for you.
- **NavMesh** (AI Navigation package): bake a NavMesh Surface per scene; the surfaces of loaded scenes are used
  together. Connect neighbouring chunks with NavMesh Links.
- **Occlusion culling**: bake with all the scenes that are visible together open at once.

## What if my code calls `SceneManager.LoadScene` in Single mode?

It unloads every scene, Adder's too. Adder notices, and loads again the scenes its sets still hold. Use
`Adder.SwitchTo(level)` instead: it keeps persistent sets and only moves what differs.

## Is it free?

Yes, MIT licensed: use it in commercial games and modify it. The MIT licence only asks that its copyright notice
stays with copies of the code (the `LICENSE.md` file of the package).

## How much does it cost per frame?

A few microseconds: about 5 µs for the scheduler and 10 µs for streaming in the built demo, about 16 µs for a world of
1000 zones. See [Performance](performance.md).

## Why does my scene load in the editor but not in the built game?

It is not in the build's scene list. See [Troubleshooting](troubleshooting.md).

## Can I load scenes without Scene Sets?

Yes: `Adder.LoadScene(path)` and `Adder.UnloadScene(path)`, reference counted like the scenes of sets.

## How do I know when a level is ready?

`await Adder.Load(level)`, `yield return Adder.Load(level)`, the operation's `Completed` event, `Adder.SetLoaded`, or
the **Scene Events** component in the level.

## Can I see what is loaded while playing?

In the editor: **Adder Studio** (`Ctrl+Alt+S`), Live and Map tabs. In a development build: the **Adder Debug Overlay**
component, toggled with F3.

## Can an AI assistant read this documentation?

Yes. [`llms.txt`](../../../llms.txt) at the root of the repository lists every page, and
[`llms-full.txt`](../../../llms-full.txt) holds the whole documentation in one file to give to an assistant.
