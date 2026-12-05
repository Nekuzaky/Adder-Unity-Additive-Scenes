"""Writes llms.txt and llms-full.txt at the root of the repository: the documentation for AI assistants.

    python Tools/make_llms_txt.py

llms.txt follows https://llmstxt.org: a title, a summary and links to every page. llms-full.txt holds every page in
one file, in reading order, so an assistant can be given the whole documentation at once.
"""
import os
import re

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..")
DOCS = "Packages/com.nekuzaky.stackr/Documentation~"
REPOSITORY = "https://github.com/Nekuzaky/Adder-Unity-Additive-Scenes/blob/main/"

SECTIONS = [
    ("Start here", [
        ("concepts", "what additive loading is, Scene Sets, reference counting, persistent and boot sets, streaming, proxies, and a glossary of every term"),
        ("installation", "requirements, installing from the git URL, samples, updating and removing the package"),
        ("getting-started", "Quick Setup, the first Scene Set, loading it with a component or code, the demo"),
        ("examples", "complete C# scripts: level button with a fade, load on start, room trigger, preloading, loading bar, saves, spawn point, events, zones from code"),
        ("tutorial-open-world", "step by step: chunks, sets, Streaming Zones, proxies, a zone budget, editor streaming"),
    ]),
    ("Guides", [
        ("scene-sets", "Scene Set fields, sharing scenes, includes, how a set loads"),
        ("streaming", "Streaming Zones and Sources, load and unload distances, prediction, far proxies, the zone budget, cost"),
        ("transitions", "fade transitions, the Loading Screen between fades, preloading and activation"),
        ("cross-scene-references", "CrossSceneReference<T>, Scene Object Id, finding objects in other scenes"),
        ("settings", "Project Settings > Stackr, the boot set, light probe merging, Quick Setup, saves"),
        ("scripting", "the Stackr API: requests, operations, await and coroutines, state, events, settings, Addressables, custom backends"),
        ("editor", "Stackr Studio tabs, the Scene view overlay, Hierarchy labels, inspectors, menus, build checks"),
        ("performance", "what Stackr does for memory and frame time, and measured costs"),
        ("migration", "replacing SceneManager calls with Stackr, step by step"),
    ]),
    ("Reference", [
        ("components", "every component and asset, every field with its default"),
        ("api", "every public type and member of the Nekuzaky.Stackr namespace"),
        ("faq", "short answers: simple games, Addressables, multiplayer, platforms, licence, cost"),
        ("troubleshooting", "scenes not loading in builds, streaming not working, loading screen, lighting, references"),
    ]),
]

SUMMARY = ("Stackr is a Unity package (Unity 6000.3+, namespace Nekuzaky.Stackr) that loads scenes additively in groups "
           "called Scene Sets, with reference counting: shared scenes load once, a switch only touches the scenes that "
           "differ, unloads run before loads. It streams open worlds with Streaming Zones, Streaming Sources and far "
           "proxies, plays fade transitions with a loading screen, preloads levels, references objects across scenes, "
           "saves what is loaded, and has an editor window, Stackr Studio. Install from "
           "https://github.com/Nekuzaky/Adder-Unity-Additive-Scenes.git?path=Packages/com.nekuzaky.stackr")


def page(name):
    return open(os.path.join(ROOT, DOCS, name + ".md"), encoding="utf-8").read()


def absolute(link):
    """A link of a documentation page, as a full GitHub address."""
    return REPOSITORY + os.path.normpath(os.path.join(DOCS, link)).replace(os.sep, "/")


def main():
    index = ["# Stackr", "", f"> {SUMMARY}", ""]
    full = ["# Stackr: the complete documentation", "", SUMMARY, ""]
    for title, names in SECTIONS:
        index += [f"## {title}", ""]
        for name, summary in names:
            text = page(name)
            heading = text.split("\n")[0].lstrip("# ").strip()
            index.append(f"- [{heading}]({REPOSITORY}{DOCS}/{name}.md): {summary}")
            body = re.sub(r'<img [^>]*>\n?', "", text)
            body = re.sub(r"\]\((?!http|#)([^)#]+)(#[^)]*)?\)", lambda m: f"]({absolute(m.group(1))}{m.group(2) or ''})", body)
            full += ["", "---", "", f"<!-- {DOCS}/{name}.md -->", "", body.strip(), ""]
        index.append("")
    changelog = open(os.path.join(ROOT, "Packages/com.nekuzaky.stackr/CHANGELOG.md"), encoding="utf-8").read()
    full += ["", "---", "", "<!-- Packages/com.nekuzaky.stackr/CHANGELOG.md -->", "", changelog.strip(), ""]
    index += ["## Optional", "", f"- [Changelog]({REPOSITORY}Packages/com.nekuzaky.stackr/CHANGELOG.md): what changed in each version",
              f"- [README]({REPOSITORY}README.md): overview, features, screenshots", ""]
    open(os.path.join(ROOT, "llms.txt"), "w", encoding="utf-8", newline="\n").write("\n".join(index))
    open(os.path.join(ROOT, "llms-full.txt"), "w", encoding="utf-8", newline="\n").write("\n".join(full).rstrip() + "\n")
    print(f"llms.txt, llms-full.txt ({os.path.getsize(os.path.join(ROOT, 'llms-full.txt')) // 1024} KB)")


if __name__ == "__main__":
    main()
