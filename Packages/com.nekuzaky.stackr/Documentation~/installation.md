# Installation, update and removal

## Requirements

- **Unity 6000.0** (Unity 6) or newer. Tested on 6000.0.78f1 and 6000.3.13f1.
- Any render pipeline: Built-in, URP or HDRP.
- Any platform Unity builds for. Stackr uses only `SceneManager` (or Addressables) and UI Toolkit, which ship with Unity.
- Optional: the **Input System** package (the debug overlay's key uses it when the project does), **Addressables**
  (to load Addressable scenes).

## Install

1. Get **Stackr** on the Unity Asset Store with your Unity account.
2. In Unity, open **Window > Package Manager** and select **My Assets**.
3. Select **Stackr**, then **Download** and **Install**.

## Samples

In the Package Manager, select **Stackr**, open the **Samples** tab and import:

- **Stackr Demo**: a road streamed around a walking player. Open `SC_Boot` and press Play.
- **Script Examples**: the scripts of [Examples](examples.md).

## First setup

Run **Tools > Stackr > Quick Setup...** once. See [Getting started](getting-started.md).

## Update

In **Window > Package Manager > My Assets**, select Stackr and click **Update**.

Read the [changelog](../CHANGELOG.md) before updating: it lists what changed in each version, and anything that needs
a change on your side is under **Changed**.

## Support

Contact the publisher from Stackr's page on the Unity Asset Store.

## Remove

1. In the Package Manager, select Stackr and click **Remove**.
2. Delete what Stackr created in your project, if you no longer want it:
   - `Assets/Settings/Resources/StackrProjectSettings.asset` (Project Settings > Stackr);
   - your Scene Set and Transition assets;
   - the Stackr components in your scenes (Scene Set Loader, Streaming Zone and Source, Loading Screen, Scene Events,
     Scene Object Id, Stackr Debug Overlay). Once the package is gone they show as **Missing Script**: remove them from
     the objects.
3. Replace the calls to `Stackr` in your scripts with `SceneManager` calls.

Your scenes themselves are untouched: Stackr never modifies scene files.
