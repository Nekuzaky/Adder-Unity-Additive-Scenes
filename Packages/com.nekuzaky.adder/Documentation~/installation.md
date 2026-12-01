# Installation, update and removal

## Requirements

- **Unity 6000.0** (Unity 6) or newer. Tested on 6000.0.78f1 and 6000.3.13f1.
- Any render pipeline: Built-in, URP or HDRP.
- Any platform Unity builds for. Adder uses only `SceneManager` (or Addressables) and UI Toolkit, which ship with Unity.
- Optional: the **Input System** package (the debug overlay's key uses it when the project does), **Addressables**
  (to load Addressable scenes).

## Install

1. In Unity, open **Window > Package Manager**.
2. Click **+** (top left), then **Install package from git URL...**
3. Paste the URL below and click **Install**.

```
https://github.com/Nekuzaky/Adder-Unity-Additive-Scenes.git?path=Packages/com.nekuzaky.adder
```

Unity needs [Git](https://git-scm.com/) installed to read the URL. To get a fixed version instead of the latest, add
the release tag at the end: `...?path=Packages/com.nekuzaky.adder#v0.5.0`. Releases are listed on the
[releases page](https://github.com/Nekuzaky/Adder-Unity-Additive-Scenes/releases).

You can also add the line to `Packages/manifest.json` by hand:

```json
"com.nekuzaky.adder": "https://github.com/Nekuzaky/Adder-Unity-Additive-Scenes.git?path=Packages/com.nekuzaky.adder#v0.5.0"
```

## Samples

In the Package Manager, select **Adder**, open the **Samples** tab and import:

- **Adder Demo**: a road streamed around a walking player. Open `SC_Boot` and press Play.
- **Script Examples**: the scripts of [Examples](examples.md).

## First setup

Run **Tools > Adder > Quick Setup...** once. See [Getting started](getting-started.md).

## Update

- Installed without a tag: in the Package Manager, select Adder and click **Update** (Unity reads the latest commit).
- Installed with a tag: change the tag in the URL (Package Manager > Adder > **...** > **Change version**, or edit
  `Packages/manifest.json`).

Read the [changelog](../CHANGELOG.md) before updating: it lists what changed in each version, and anything that needs
a change on your side is under **Changed**.

## Remove

1. In the Package Manager, select Adder and click **Remove**.
2. Delete what Adder created in your project, if you no longer want it:
   - `Assets/Settings/Resources/AdderProjectSettings.asset` (Project Settings > Adder);
   - your Scene Set and Transition assets;
   - the Adder components in your scenes (Scene Set Loader, Streaming Zone and Source, Loading Screen, Scene Events,
     Scene Object Id, Adder Debug Overlay). Once the package is gone they show as **Missing Script**: remove them from
     the objects.
3. Replace the calls to `Adder` in your scripts with `SceneManager` calls.

Your scenes themselves are untouched: Adder never modifies scene files.
