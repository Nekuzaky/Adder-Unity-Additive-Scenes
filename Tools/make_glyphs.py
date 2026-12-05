"""Renders the editor glyphs, Tools/glyphs/*.svg, to white PNG textures in the package.

    python Tools/make_glyphs.py

The PNG files work on every Unity version, without the Vector Graphics module; the style sheet tints them. A glyph
keeps the GUID of its .meta file when it is rendered again.
"""
import os
import re
import uuid

import resvg_py

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..")
SOURCE = os.path.join(ROOT, "Tools", "glyphs")
TARGET = os.path.join(ROOT, "Packages", "com.nekuzaky.stackr", "Editor", "UI", "Icons")
SIZE = 64

META = """fileFormatVersion: 2
guid: {guid}
TextureImporter:
  internalIDToNameTable: []
  externalObjects: {{}}
  serializedVersion: 13
  mipmaps:
    mipMapMode: 0
    enableMipMap: 1
    sRGBTexture: 1
  isReadable: 0
  textureFormat: 1
  maxTextureSize: 2048
  textureSettings:
    serializedVersion: 2
    filterMode: 2
    aniso: 1
    mipBias: 0
    wrapU: 1
    wrapV: 1
    wrapW: 1
  nPOTScale: 0
  spriteMode: 0
  alphaUsage: 1
  alphaIsTransparency: 1
  textureType: 2
  textureShape: 1
  platformSettings:
  - serializedVersion: 4
    buildTarget: DefaultTexturePlatform
    maxTextureSize: 2048
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 0
    compressionQuality: 50
    crunchedCompression: 0
    overridden: 0
  userData:
  assetBundleName:
  assetBundleVariant:
"""


def guid_of(meta):
    if not os.path.exists(meta):
        return uuid.uuid4().hex
    return re.search(r"guid: (\w+)", open(meta, encoding="utf-8").read()).group(1)


def main():
    names = sorted(name[:-4] for name in os.listdir(SOURCE) if name.endswith(".svg"))
    for name in names:
        png = os.path.join(TARGET, name + ".png")
        data = resvg_py.svg_to_bytes(svg_path=os.path.join(SOURCE, name + ".svg"), width=SIZE, height=SIZE)
        open(png, "wb").write(bytes(data))
        meta = png + ".meta"
        guid = guid_of(meta)
        open(meta, "w", encoding="utf-8", newline="\n").write(META.format(guid=guid))
    print(f"{len(names)} glyphs, {SIZE} px")


if __name__ == "__main__":
    main()
