"""Writes Documentation~/api.md, the API reference, from the public types of the runtime and their /// summaries,
and copies the code of Samples~/ScriptExamples into Documentation~/examples.md.

    python Tools/make_api_docs.py
"""
import glob
import html
import os
import re

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "Packages", "com.nekuzaky.stackr")
OUTPUT = os.path.join(ROOT, "Documentation~", "api.md")

TYPE = re.compile(r"^(\s*)public\s+((?:static\s+|sealed\s+|abstract\s+|partial\s+|readonly\s+)*)(class|struct|enum|interface)\s+(\w+(?:<\w+>)?)([^{]*)")
GROUPS = [
    ("Loading scenes", ["Stackr", "SceneSet", "SceneReference", "StackrOperation", "SceneGate", "LoadPriority", "SceneState", "StackrSettings"]),
    ("Components", ["SceneSetLoader", "StreamingZone", "StreamingSource", "StreamingLayer", "LoadingScreen", "LoadingProgress", "SceneEvents", "StackrDebugOverlay"]),
    ("Transitions", ["StackrTransition", "TransitionOperation"]),
    ("Cross-scene references", ["CrossSceneReference", "CrossSceneReference<T>", "SceneObjectId", "SceneObjects"]),
    ("World state", ["WorldState", "PersistentObject", "IPersistentState"]),
    ("Saves, settings and diagnostics", ["StackrState", "StackrProjectSettings", "StackrStats", "StackrEvent", "StackrEventKind"]),
    ("Custom loaders", ["ISceneBackend", "ISceneHandle", "IPreloadSceneBackend", "IPreloadHandle", "AddressablesSceneBackend"]),
]


def summary(lines):
    text = " ".join(line.strip()[3:].strip() for line in lines)
    if "<inheritdoc" in text:
        return "Implements `ISceneBackend`."
    text = re.sub(r"</?summary>", "", text)
    text = re.sub(r'<see cref="([^"]+)"\s*/>', lambda m: f"`{m.group(1).split('.')[-1]}`", text)
    text = re.sub(r'<paramref name="([^"]+)"\s*/>', r"`\1`", text)
    text = re.sub(r"<c>(.*?)</c>", r"`\1`", text)
    text = re.sub(r"<[^>]+>", "", text)
    return html.unescape(re.sub(r"\s+", " ", text)).strip()


def signature(line):
    text = line.strip()
    text = re.sub(r"^(\[[^\]]*\]\s*)+", "", text)
    text = re.split(r"\s*=>\s*|\s*\{\s*(?!get|set)", text)[0]
    if "{ get" in text:
        text = text[:text.index("{ get")] + "{ get; }"
    field = re.match(r"^([^(=]+?)\s*=\s*.*$", text)
    if field and "(" not in field.group(1):
        text = field.group(1)
    text = text.rstrip(";,").strip()
    return text


def parse(path):
    lines = open(path, encoding="utf-8").read().split("\n")
    types = []
    stack = []
    doc = []
    tooltip = ""
    depth = 0
    pending = None
    for line in lines:
        stripped = line.strip()
        if stripped.startswith("///"):
            doc.append(line)
            continue
        if stripped.startswith("["):
            found = re.search(r'Tooltip\("((?:\\.|[^"\\])*)"\)', stripped)
            if found:
                tooltip = found.group(1).replace('\\"', '"')
            rest = re.sub(r"^(\[[^\]]*\]\s*)+", "", stripped)
            if not rest:
                continue
            line = stripped = rest
        match = TYPE.match(line)
        if match:
            name = match.group(4)
            parent = stack[-1][1]["name"] if stack else None
            entry = {"name": name, "kind": match.group(3), "doc": summary(doc), "members": [], "parent": parent,
                     "declaration": f"public {match.group(2)}{match.group(3)} {name}{match.group(5).rstrip()}".replace("  ", " ")}
            types.append(entry)
            pending = entry
            doc = []
        elif stack and depth == stack[-1][0] and stripped:
            owner = stack[-1][1]
            public = stripped.startswith("public ") or owner["kind"] in ("interface", "enum")
            internal_member = " override " in f" {stripped} " or "GetAwaiter" in stripped
            if public and not internal_member and not stripped.startswith("}") and not stripped.startswith("#"):
                owner["members"].append((signature(stripped), summary(doc) or tooltip))
            doc = []
            tooltip = ""
        elif stripped:
            doc = []
            tooltip = ""
        code = re.sub(r'"(?:\\.|[^"\\])*"', '""', line)
        if pending is not None and "{" in code:
            stack.append((depth + 1, pending))
            pending = None
        depth += code.count("{") - code.count("}")
        while stack and depth < stack[-1][0]:
            stack.pop()
    return types


def refresh_examples():
    """Copies the code of every Samples~/ScriptExamples file into examples.md, under its marker."""
    path = os.path.join(ROOT, "Documentation~", "examples.md")
    text = open(path, encoding="utf-8").read()

    def code(match):
        source = open(os.path.join(ROOT, "Samples~", "ScriptExamples", match.group(1)), encoding="utf-8").read().rstrip()
        return f"<!-- example {match.group(1)} -->\n```csharp\n{source}\n```"

    text = re.sub(r"<!-- example (\S+) -->\n```csharp\n.*?```", code, text, flags=re.S)
    open(path, "w", encoding="utf-8", newline="\n").write(text)


def main():
    refresh_examples()
    merged = {}
    paths = glob.glob(os.path.join(ROOT, "Runtime", "**", "*.cs"), recursive=True)
    for path in sorted(paths, key=lambda path: (os.path.basename(path) != "Stackr.cs", path)):
        for entry in parse(path):
            key = f"{entry['parent']}.{entry['name']}" if entry["parent"] else entry["name"]
            if key in merged:
                merged[key]["members"].extend(entry["members"])
                merged[key]["doc"] = merged[key]["doc"] or entry["doc"]
            else:
                merged[key] = entry

    out = ["# API reference", "",
           "Every public type of the `Nekuzaky.Stackr` namespace. Generated from the code by `Tools/make_api_docs.py`;",
           "the guides ([Scripting](scripting.md), [Streaming](streaming.md)...) show how they fit together.", ""]
    for title, names in GROUPS:
        out.append(f"- [{title}](#{title.lower().replace(' ', '-').replace(',', '')})")
    out.append("")
    listed = set()
    for title, names in GROUPS:
        out += [f"## {title}", ""]
        for name in names:
            entry = merged.get(name)
            if entry is None:
                continue
            listed.add(name)
            out += [f"### {name}", "", entry["doc"] or "", "", "```csharp", entry["declaration"], "```", ""]
            nested = [value for key, value in merged.items() if value["parent"] == entry["name"]]
            members = [m for m in entry["members"] if m[0]]
            if members:
                out += ["| Member | Description |", "|---|---|"]
                for code, doc in members:
                    out.append(f"| `{code.replace('|', '&#124;')}` | {doc.replace('|', '&#124;')} |")
                out.append("")
            for inner in [value for value in nested if value["kind"] == "enum"]:
                values = ", ".join(f"`{code.rstrip(',')}`" for code, _ in inner["members"])
                out += [f"**{entry['name']}.{inner['name']}** ({inner['kind']}): {inner['doc'] or ''} {values}".strip(), ""]
    missing = [key for key, value in merged.items() if value["parent"] is None and key not in listed]
    if missing:
        raise SystemExit(f"Public types missing from GROUPS: {missing}")
    open(OUTPUT, "w", encoding="utf-8", newline="\n").write("\n".join(out).rstrip() + "\n")
    print(f"api.md: {len(listed)} types")


if __name__ == "__main__":
    main()
