"""Creates the missing .meta files of the Strata package.

Git installs are read-only, so Unity ignores any package file without a .meta. Run this after adding files
when the editor is closed (the editor creates metas itself when it is open):

    python Tools/ensure_metas.py
"""
import os
import sys
import uuid

PACKAGE = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "Packages", "com.nekuzaky.strata")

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
            with open(path + ".meta", "w", newline="\n", encoding="utf-8") as meta:
                meta.write(meta_for(path))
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
