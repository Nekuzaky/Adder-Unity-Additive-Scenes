"""Renders the component icons of the package: a white Bootstrap glyph on a rounded colour square, 64 px.

    pip install resvg-py pillow
    python Tools/make_icons.py

Glyphs come from Editor/UI/Icons (already white). Add an entry to ICONS for a new component.
"""
import io
import os

import resvg_py
from PIL import Image, ImageDraw

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "Packages", "com.nekuzaky.adder", "Editor")
ICONS = {
    "Adder": ("layers-fill", (56, 168, 112)),
    "SceneSet": ("layers-fill", (56, 168, 112)),
    "SceneSetLoader": ("box-arrow-in-down", (66, 135, 205)),
    "StreamingZone": ("bounding-box", (224, 140, 60)),
    "StreamingSource": ("broadcast", (150, 110, 214)),
    "LoadingProgress": ("hourglass-split", (196, 158, 64)),
    "LoadingScreen": ("display", (214, 96, 120)),
    "SceneEvents": ("lightning-fill", (206, 168, 44)),
    "SceneObjectId": ("link-45deg", (52, 160, 170)),
    "AdderTransition": ("circle-half", (110, 120, 140)),
    "AdderDebugOverlay": ("bug-fill", (200, 84, 84)),
}
SIZE, GLYPH = 256, 136


def render(name, glyph, color):
    base = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
    ImageDraw.Draw(base).rounded_rectangle((6, 6, SIZE - 7, SIZE - 7), radius=52, fill=color + (255,))
    path = os.path.join(ROOT, "UI", "Icons", glyph + ".svg")
    if not os.path.exists(path):
        path = os.path.join(os.path.dirname(os.path.abspath(__file__)), "glyphs", glyph + ".svg")
    svg = open(path, encoding="utf-8").read()
    image = Image.open(io.BytesIO(bytes(resvg_py.svg_to_bytes(svg_string=svg, width=GLYPH, height=GLYPH)))).convert("RGBA")
    base.alpha_composite(image, ((SIZE - GLYPH) // 2, (SIZE - GLYPH) // 2))
    base.resize((64, 64), Image.LANCZOS).save(os.path.join(ROOT, "Icons", name + ".png"))


def main():
    for name, (glyph, color) in ICONS.items():
        render(name, glyph, color)
        print("rendered", name)


if __name__ == "__main__":
    main()
