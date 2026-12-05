"""Draws the diagrams of the documentation: docs/images/diagram-sets.png and docs/images/diagram-zone.png.

    python Tools/make_diagrams.py

Needs: pip install pillow, and the Segoe UI fonts of Windows.
"""
import math
import os

from PIL import Image, ImageDraw, ImageFont

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..")
IMAGES = os.path.join(ROOT, "docs", "images")
FONTS = "C:/Windows/Fonts"

BACKGROUND = (20, 22, 26)
PANEL = (30, 33, 39)
BORDER = (58, 63, 74)
TEXT = (232, 234, 238)
MUTED = (139, 146, 162)
GREEN = (56, 168, 112)
BLUE = (66, 135, 205)
ORANGE = (224, 140, 60)
PURPLE = (150, 110, 214)
SCALE = 2


def font(name, size):
    return ImageFont.truetype(os.path.join(FONTS, name), size * SCALE)


def box(draw, rect, fill, outline=None, radius=10, width=2):
    x0, y0, x1, y1 = (value * SCALE for value in rect)
    draw.rounded_rectangle((x0, y0, x1, y1), radius=radius * SCALE, fill=fill, outline=outline, width=width * SCALE)


def text(draw, position, value, size=16, fill=TEXT, bold=False, anchor="la"):
    draw.text((position[0] * SCALE, position[1] * SCALE), value, font=font("seguisb.ttf" if bold else "segoeui.ttf", size), fill=fill, anchor=anchor)


def arrow(draw, start, end, fill=MUTED, width=3):
    sx, sy, ex, ey = (value * SCALE for value in (*start, *end))
    draw.line((sx, sy, ex, ey), fill=fill, width=width * SCALE)
    length = math.hypot(ex - sx, ey - sy)
    dx, dy = (ex - sx) / length, (ey - sy) / length
    back, side = 14 * SCALE, 8 * SCALE
    draw.polygon([(ex, ey), (ex - dx * back - dy * side, ey - dy * back + dx * side), (ex - dx * back + dy * side, ey - dy * back - dx * side)], fill=fill)


def finish(image, name):
    image = image.resize((image.width // SCALE, image.height // SCALE), Image.Resampling.LANCZOS)
    image.save(os.path.join(IMAGES, name), optimize=True)


def scene(draw, x, y, name, state, color):
    box(draw, (x, y, x + 200, y + 44), PANEL, color, radius=8)
    text(draw, (x + 14, y + 11), name, 16, TEXT, bold=True)
    text(draw, (x + 186, y + 13), state, 13, color, anchor="ra")


def diagram_sets():
    width, height = 1000, 470
    image = Image.new("RGB", (width * SCALE, height * SCALE), BACKGROUND)
    draw = ImageDraw.Draw(image)
    text(draw, (40, 30), "Stackr.Switch(forest, cave)", 22, TEXT, bold=True)
    text(draw, (40, 64), "Only the scenes that differ move. The terrain both levels share stays loaded.", 15, MUTED)

    box(draw, (40, 110, 300, 300), (24, 27, 32), BORDER)
    text(draw, (60, 124), "SO_Forest  (before)", 15, MUTED, bold=True)
    scene(draw, 70, 160, "SC_Terrain", "", GREEN)
    scene(draw, 70, 224, "SC_Forest", "", GREEN)

    arrow(draw, (320, 205), (420, 205))

    box(draw, (440, 110, 960, 300), (24, 27, 32), BORDER)
    text(draw, (460, 124), "What Stackr does", 15, MUTED, bold=True)
    scene(draw, 470, 160, "SC_Terrain", "stays", GREEN)
    scene(draw, 470, 224, "SC_Forest", "unloads first", ORANGE)
    scene(draw, 720, 160, "SC_Cave", "loads", BLUE)
    text(draw, (720, 228), "Held by Forest, then Cave:", 13, MUTED)
    text(draw, (720, 248), "it never reaches zero holders.", 13, MUTED)

    box(draw, (40, 330, 960, 440), PANEL, BORDER)
    text(draw, (60, 346), "Reference counting", 16, TEXT, bold=True)
    rows = [("Load Forest", "Terrain held by 1", GREEN), ("Load Cave", "Terrain held by 2: not loaded again", GREEN),
            ("Unload Forest", "Terrain held by 1: stays", GREEN), ("Unload Cave", "Terrain held by 0: unloads", ORANGE)]
    for index, (action, result, color) in enumerate(rows):
        x = 60 + index * 225
        text(draw, (x, 378), action, 14, TEXT, bold=True)
        text(draw, (x, 402), result, 12, color)
    finish(image, "diagram-sets.png")


def diagram_zone():
    width, height = 1000, 520
    image = Image.new("RGB", (width * SCALE, height * SCALE), BACKGROUND)
    draw = ImageDraw.Draw(image)
    text(draw, (40, 28), "A Streaming Zone, seen from above", 22, TEXT, bold=True)
    text(draw, (40, 62), "Distances are measured from the box. The gaps between them stop a player on a border from loading and unloading over and over.", 14, MUTED)

    cx, cy = 330, 300
    rings = [(200, PURPLE, "Proxy Distance: the proxy shows"), (130, ORANGE, "Unload Distance: the set unloads past it"),
             (80, GREEN, "Load Distance: the set loads inside it")]
    for radius, color, _ in rings:
        x0, y0, x1, y1 = (v * SCALE for v in (cx - 60 - radius, cy - 40 - radius * 0.55, cx + 60 + radius, cy + 40 + radius * 0.55))
        draw.rounded_rectangle((x0, y0, x1, y1), radius=24 * SCALE, outline=color, width=3 * SCALE)
    box(draw, (cx - 60, cy - 40, cx + 60, cy + 40), (40, 62, 90), BLUE, radius=6, width=3)
    text(draw, (cx, cy - 10), "Zone box", 15, TEXT, bold=True, anchor="ma")

    player = (cx - 225, cy + 95)
    px, py = (v * SCALE for v in player)
    draw.ellipse((px - 9 * SCALE, py - 9 * SCALE, px + 9 * SCALE, py + 9 * SCALE), fill=TEXT)
    arrow(draw, (player[0] + 12, player[1] - 8), (cx - 70, cy + 20), fill=TEXT, width=2)
    text(draw, (player[0] - 4, player[1] + 16), "Player (Streaming Source), walking in", 13, TEXT)

    legend_x = 620
    y = 150
    for _, color, label in rings[::-1]:
        draw.rounded_rectangle(((legend_x) * SCALE, (y + 4) * SCALE, (legend_x + 22) * SCALE, (y + 18) * SCALE), radius=4 * SCALE, outline=color, width=3 * SCALE)
        text(draw, (legend_x + 34, y), label, 15, TEXT)
        y += 40
    draw.rounded_rectangle((legend_x * SCALE, (y + 4) * SCALE, (legend_x + 22) * SCALE, (y + 18) * SCALE), radius=4 * SCALE, fill=(40, 62, 90), outline=BLUE, width=3 * SCALE)
    text(draw, (legend_x + 34, y), "The box: the area the set covers", 15, TEXT)

    steps = ["Walking in: the proxy shows, then the set loads; the proxy stays until the set is in.",
             "Walking out: the set stays until the proxy is in, then unloads.",
             "Far away: nothing is loaded."]
    y = 350
    for step in steps:
        text(draw, (legend_x, y), "•", 15, GREEN, bold=True)
        cut = step.rfind(" ", 0, 52) if len(step) > 52 else len(step)
        lines = [step[:cut], step[cut + 1:]] if len(step) > 52 else [step]
        for index, line in enumerate(lines):
            text(draw, (legend_x + 18, y + index * 22), line, 14, MUTED)
        y += 22 * len(lines) + 12
    finish(image, "diagram-zone.png")


def main():
    os.makedirs(IMAGES, exist_ok=True)
    diagram_sets()
    diagram_zone()
    print("docs/images/diagram-sets.png, docs/images/diagram-zone.png")


if __name__ == "__main__":
    main()
