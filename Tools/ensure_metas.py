"""Creates the missing .meta files of the Adder package.

Git installs are read-only, so Unity ignores any package file without a .meta. Run this after adding files
when the editor is closed (the editor creates metas itself when it is open):

    python Tools/ensure_metas.py
"""
import os
import sys
import uuid

PACKAGE = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "Packages", "com.nekuzaky.adder")

TAIL = "  userData: \n  assetBundleName: \n  assetBundleVariant: \n"


def meta_for(path):
    guid = uuid.uuid4().hex
    head = f"fileFormatVersion: 2\nguid: {guid}\n"
    if os.path.isdir(path):
        return head + "folderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n" + TAIL
    ext = os.path.splitext(path)[1].lower()
    name = os.path.basename(path)
    if ext == ".cs":
        return head + ("MonoImporter:\n  externalObjects: {}\n  serializedVersion: 2\n  defaultReferences: []\n"
                       "  executionOrder: 0\n  icon: {instanceID: 0}\n") + TAIL
    if ext == ".asmdef":
        return head + "AssemblyDefinitionImporter:\n  externalObjects: {}\n" + TAIL
    if name == "package.json":
        return head + "PackageManifestImporter:\n  externalObjects: {}\n" + TAIL
    if ext in (".svg", ".png"):
        # Icons: SVGs import as UI Toolkit vector images, PNGs as editor GUI textures.
        template = os.path.join(os.path.dirname(os.path.abspath(__file__)), "meta-templates", ext[1:] + ".meta")
        return open(template, encoding="utf-8").read().replace("{guid}", guid)
    if ext in (".uss", ".tss"):
        # Style sheets use scripted importers: copy a meta Unity wrote, or let Unity write the first one.
        template = os.path.join(os.path.dirname(os.path.abspath(__file__)), "meta-templates", ext[1:] + ".meta")
        if not os.path.exists(template):
            return None
        return open(template, encoding="utf-8").read().replace("{guid}", guid)
    if ext in (".md", ".txt", ".json", ".xml", ".bytes"):
        return head + "TextScriptImporter:\n  externalObjects: {}\n" + TAIL
    return head + "DefaultImporter:\n  externalObjects: {}\n" + TAIL


def hidden(name):
    return name.startswith(".") or name.endswith("~")


def main():
    created = 0
    for root, dirs, files in os.walk(PACKAGE):
        dirs[:] = [d for d in dirs if not hidden(d)]
        for name in dirs + files:
            if name.endswith(".meta") or hidden(name):
                continue
            path = os.path.join(root, name)
            if os.path.exists(path + ".meta"):
                continue
            content = meta_for(path)
            if content is None:
                print("skipped, open the package in Unity to create it:", os.path.relpath(path, PACKAGE))
                continue
            with open(path + ".meta", "w", newline="\n", encoding="utf-8") as meta:
                meta.write(content)
            created += 1
            print("created", os.path.relpath(path + ".meta", PACKAGE))
    # Orphans: a .meta whose file is gone.
    for root, dirs, files in os.walk(PACKAGE):
        dirs[:] = [d for d in dirs if not hidden(d)]
        for name in files:
            if name.endswith(".meta") and not os.path.exists(os.path.join(root, name[:-5])):
                os.remove(os.path.join(root, name))
                print("removed orphan", name)
    print(f"{created} meta file(s) created")


if __name__ == "__main__":
    sys.exit(main())
