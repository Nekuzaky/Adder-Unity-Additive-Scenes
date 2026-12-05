# Asset Store submission (1.0.0-pre.1)

Preparation notes for publishing `com.nekuzaky.stackr` on the Unity Asset Store, against the
[submission guidelines](https://assetstore.unity.com/publishing/submission-guidelines). This file stays outside the
package.

## State of the package

| Rule | Subject | State |
|---|---|---|
| 1.1.b, 2.5.i | No errors or warnings | Compiles in an empty 6000.0.78f1 project with both samples, no C# warning |
| 1.1.c, 5.2.c | Dependencies | Only Unity modules; Input System and Addressables are optional |
| 1.2.a, 1.2.b | Third party licences | `Third Party Notices.md` (Bootstrap Icons, MIT) |
| 1.3 | Unity version | 6000.0 and newer. Not tested on 6.5 or newer |
| 2.1.e | Paths under 150 characters | Yes |
| 2.3 | Offline documentation | Markdown in `Documentation~` |
| 2.5.a | Namespaces | `Nekuzaky.Stackr` |
| 2.5.1.a | Menus | `Tools/Stackr` and `Assets > Create > Stackr` |
| 5.2.e | Manifest | name, displayName, version, unity, unityRelease, author, description |

## To decide or do before submitting

- **Support contact.** The documentation sends users to the Asset Store page. Repository and support buttons are gone.
- **Licence file.** `LICENSE.md` in the package is still MIT: decide what the store version ships. Versions already
  published stay MIT.
- **Public repository.** The root README and `llms.txt` still describe the git installation; they go private with it.
- **unityRelease** is `0f1`; the oldest release actually tested is 6000.0.78f1.
- **Unity 6.5 or newer** (1.3.c, 2.5.h): if you submit from such an editor, test URP or HDRP and Enter Play Mode without
  domain reload first.
- **Publisher account** (5.1): identity verification for UPM packages, publisher name matching the `author` field,
  working website and email.
- **Before the final 1.0.0:** check by hand the new windows and inspectors, the transition styles and the "press any
  key" screen, and try Split Scene Into Cells with proxies on a real level.
- **Marketing images** and their sizes come from the Publisher Portal.

## Description (draft: rewrite it in your own words, 3.1.a)

Stackr is an additive scene manager. Group scenes into Scene Sets, load, unload and switch them with reference counting
so shared scenes never reload, preload the next level, hide changes behind transitions and a loading screen, stream
open worlds with distance zones and far proxies, reference objects across scenes, save what is loaded, and watch it
all in Stackr Studio. Split a big scene into streamed cells and generate its far proxies in one click.

Requirements: Unity 6000.0 or newer. Optional: Input System, Addressables.

Third party: icons from Bootstrap Icons, MIT licence (see Third Party Notices).

Limitations to state: preloading follows Unity's `allowSceneActivation`, so other loads wait behind a preloaded scene.
A preload of several scenes was checked in the editor.

## AI disclosure (1.6.a, required)

Draft for the "AI description" field. Complete the second sentence with what you actually did; do not submit it as is.

> The code, documentation, tests and media tools of this package were written with Claude (Anthropic), used through
> Claude Code. Human work: [your design decisions, review, testing in your projects, changes].
