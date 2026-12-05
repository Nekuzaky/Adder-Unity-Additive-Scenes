"""Edits the Stackr trailer from footage filmed by the TrailerCapture test.

    pip install pillow numpy imageio-ffmpeg resvg-py
    $env:STACKR_TRAILER_DIR = "<folder>"; ./Tools/Test.ps1 -Platform PlayMode -Filter TrailerCapture
    python Tools/make_trailer.py <folder> docs/media

Writes stackr-trailer.mp4 (1280x720, 30 fps, with a synthesized soundtrack) and stackr-trailer.gif (a short loop for
the README). Every frame of game footage is real: the demo filmed in Unity, the map drawn from Stackr's state.
"""
import io
import json
import math
import re
import os
import subprocess
import sys
import wave

import imageio_ffmpeg
import numpy as np
import resvg_py
from PIL import Image, ImageDraw, ImageFilter, ImageFont

W, H, FPS = 1280, 720, 30
ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..")
GLYPHS = os.path.join(ROOT, "Packages", "com.nekuzaky.stackr", "Editor", "UI", "Icons")
FONTS = "C:/Windows/Fonts/"

BG = (23, 24, 27)
PANEL = (32, 34, 39)
BORDER = (52, 55, 62)
TEXT = (226, 228, 232)
DIM = (150, 154, 162)
ACCENT = (56, 168, 112)
ORANGE = (224, 140, 60)


def font(name, size):
    return ImageFont.truetype(FONTS + name, size)


F_TITLE = font("segoeuib.ttf", 96)
F_H1 = font("segoeuib.ttf", 52)
F_H2 = font("seguisb.ttf", 34)
F_BODY = font("segoeui.ttf", 26)
F_SMALL = font("segoeui.ttf", 20)
F_CODE = font("consola.ttf", 34)
F_CODE_SMALL = font("consola.ttf", 22)
F_TAG = font("seguisb.ttf", 18)


# --- helpers ---------------------------------------------------------------------------------------------------

def ease(t):
    t = max(0.0, min(1.0, t))
    return t * t * (3 - 2 * t)


def ease_out(t):
    t = max(0.0, min(1.0, t))
    return 1 - (1 - t) ** 3


def background(t=0.0):
    image = Image.new("RGB", (W, H), BG)
    glow = Image.new("RGB", (W, H), (0, 0, 0))
    draw = ImageDraw.Draw(glow)
    cx = W * (0.3 + 0.1 * math.sin(t * 0.4))
    draw.ellipse((cx - 520, -380, cx + 520, 380), fill=(22, 70, 48))
    glow = glow.filter(ImageFilter.GaussianBlur(160))
    return Image.blend(image, glow, 0.45)


def icon(glyph, size, color=(56, 168, 112), radius_ratio=0.2, square=True):
    """A component icon (white glyph on a rounded square), rendered sharp at any size."""
    scale = 4
    big = size * scale
    base = Image.new("RGBA", (big, big), (0, 0, 0, 0))
    if square:
        ImageDraw.Draw(base).rounded_rectangle((0, 0, big - 1, big - 1), radius=int(big * radius_ratio), fill=color + (255,))
    svg = open(os.path.join(GLYPHS, glyph + ".svg"), encoding="utf-8").read()
    glyph_size = int(big * (0.53 if square else 1.0))
    picture = Image.open(io.BytesIO(bytes(resvg_py.svg_to_bytes(svg_string=svg, width=glyph_size, height=glyph_size)))).convert("RGBA")
    base.alpha_composite(picture, ((big - glyph_size) // 2, (big - glyph_size) // 2))
    return base.resize((size, size), Image.LANCZOS)


def text(draw, xy, value, fnt, fill=TEXT, anchor="la", alpha=1.0):
    color = fill + (int(255 * alpha),) if len(fill) == 3 else fill
    draw.text(xy, value, font=fnt, fill=color, anchor=anchor)


def overlay(base):
    layer = Image.new("RGBA", base.size, (0, 0, 0, 0))
    return layer, ImageDraw.Draw(layer)


def caption(frame, tag, line, t, code=None):
    """A lower-third caption: a green tag, a sentence and optionally a line of code."""
    layer, draw = overlay(frame)
    appear = ease_out(t / 0.5)
    y = H - 150 + int(30 * (1 - appear))
    height = 112 if code else 78
    draw.rounded_rectangle((40, y, 40 + 860, y + height), radius=14, fill=(18, 19, 22, int(225 * appear)), outline=BORDER + (int(255 * appear),))
    tag_width = draw.textlength(tag, font=F_TAG) + 24
    draw.rounded_rectangle((60, y + 16, 60 + tag_width, y + 46), radius=8, fill=ACCENT + (int(255 * appear),))
    text(draw, (72, y + 31), tag, F_TAG, (255, 255, 255), "lm", appear)
    text(draw, (80 + tag_width, y + 31), line, F_SMALL, TEXT, "lm", appear)
    if code:
        code_line(draw, (62, y + 76), code, F_CODE_SMALL, appear)
    frame.alpha_composite(layer)


TOKEN_COLORS = {
    "await": (197, 134, 192), "public": (86, 156, 214), "var": (86, 156, 214), "new": (86, 156, 214),
    "Stackr": (78, 201, 176), "CrossSceneReference": (78, 201, 176), "Door": (78, 201, 176), "string": (86, 156, 214),
    "StackrState": (78, 201, 176),
}


def code_line(draw, xy, source, fnt, alpha=1.0):
    """Draws C# with simple syntax colours: keywords, types, methods, identifiers."""
    x, y = xy
    token = ""
    for i, ch in enumerate(source + " "):
        if ch.isalnum() or ch == "_":
            token += ch
            continue
        if token:
            color = TOKEN_COLORS.get(token)
            if color is None:
                color = (220, 220, 170) if ch == "(" else (156, 220, 254)
            text(draw, (x, y), token, fnt, color, "lm", alpha)
            x += draw.textlength(token, font=fnt)
            token = ""
        if i < len(source):
            text(draw, (x, y), ch, fnt, (212, 212, 212), "lm", alpha)
            x += draw.textlength(ch, font=fnt)
    return x


def code_panel(frame, box, lines, t, typing=1.2, title="C#"):
    layer, draw = overlay(frame)
    x0, y0, x1, y1 = box
    draw.rounded_rectangle(box, radius=16, fill=(30, 31, 36, 245), outline=BORDER + (255,))
    for i, color in enumerate([(237, 106, 94), (245, 191, 79), (98, 197, 84)]):
        draw.ellipse((x0 + 20 + i * 22, y0 + 18, x0 + 34 + i * 22, y0 + 32), fill=color + (255,))
    text(draw, (x1 - 24, y0 + 25), title, F_SMALL, DIM, "rm")
    total = sum(len(line) for line in lines)
    shown = int(total * min(1.0, t / typing))
    y = y0 + 80
    for line in lines:
        visible = line[:max(0, shown)]
        shown -= len(line)
        end = code_line(draw, (x0 + 36, y), visible, F_CODE)
        if 0 <= shown < 0 or (0 < len(visible) < len(line)):
            if int(t * 2.5) % 2 == 0:
                draw.rectangle((end + 2, y - 20, end + 5, y + 20), fill=TEXT + (255,))
        y += 56
    frame.alpha_composite(layer)


def footage(folder, kind, index):
    path = os.path.join(folder, kind, f"{index:04d}." + ("png" if kind == "ui" else "jpg"))
    return Image.open(path).convert("RGBA")


# --- scenes ------------------------------------------------------------------------------------------------------

class Scene:
    def __init__(self, duration, render):
        self.duration = duration
        self.render = render


def intro(t):
    frame = background(t).convert("RGBA")
    layer, draw = overlay(frame)
    appear = ease_out(t / 0.9)
    size = int(150 * (0.7 + 0.3 * appear))
    logo = icon("layers-fill", size)
    logo.putalpha(logo.getchannel("A").point(lambda a: int(a * appear)))
    frame.alpha_composite(logo, (W // 2 - size // 2, 150 + (150 - size) // 2))
    title_alpha = ease((t - 0.4) / 0.6)
    text(draw, (W // 2, 390), "Stackr", F_TITLE, TEXT, "mm", title_alpha)
    text(draw, (W // 2, 470), "The additive scene manager for Unity", F_H2, DIM, "mm", ease((t - 0.8) / 0.6))
    text(draw, (W // 2, 540), "Scene Sets  ·  Streaming  ·  Transitions  ·  Zero GC", F_BODY, ACCENT, "mm", ease((t - 1.3) / 0.6))
    frame.alpha_composite(layer)
    return frame


def hook(t):
    frame = background(t + 4).convert("RGBA")
    layer, draw = overlay(frame)
    text(draw, (W // 2, 170), "Load a level in one line.", F_H1, TEXT, "mm", ease(t / 0.5))
    text(draw, (W // 2, 228), "Shared scenes load once. Unloads go first. Nothing to babysit.", F_BODY, DIM, "mm", ease((t - 0.3) / 0.5))
    frame.alpha_composite(layer)
    code_panel(frame, (190, 300, 1090, 520), ["await Stackr.Load(forest);", "Stackr.Switch(forest, cave);"], max(0.0, t - 0.5), typing=2.0)
    return frame


def boot(folder):
    def render(t):
        index = min(int(t * FPS), 104)
        frame = footage(folder, "game", index)
        frame.alpha_composite(footage(folder, "ui", index))
        caption(frame, "LOADING SCREEN", "Shows only for the requests you ask for. Never flashes.", t, "loader.m_showLoadingScreen = true;")
        return frame
    return render


def streaming(folder, states):
    scale = H / (2 * 56.0)

    def to_image(x, z):
        return 640 + (x - 80) * scale, 360 - z * scale

    def render(t):
        index = min(105 + int(t * FPS), 419)
        state = states[index]
        frame = footage(folder, "top", index)
        layer, draw = overlay(frame)
        # Rings only for the zone the player is in, or the map turns into a grid.
        current = min(state["zones"], key=lambda zone: abs((zone["x0"] + zone["x1"]) / 2 - state["x"]))
        for zone in (current,):
            for margin, color, width in ((zone["unload"], ORANGE + (120,), 2), (zone["load"], ACCENT + (170,), 2)):
                a = to_image(zone["x0"] - margin, zone["z1"] + margin)
                b = to_image(zone["x1"] + margin, zone["z0"] - margin)
                draw.rectangle((a[0], a[1], b[0], b[1]), outline=color, width=width)
        for zone in state["zones"]:
            a = to_image(zone["x0"], zone["z1"])
            b = to_image(zone["x1"], zone["z0"])
            fill = ACCENT + (70,) if zone["in"] else (120, 124, 134, 40)
            draw.rectangle((a[0], a[1], b[0], b[1]), fill=fill, outline=(ACCENT if zone["in"] else (140, 144, 152)) + (255,), width=3)
            text(draw, (a[0] + 10, b[1] - 12), zone["name"].replace("SO_", ""), F_TAG, TEXT, "ls")
        px, py = to_image(state["x"], state["z"])
        draw.ellipse((px - 16, py - 16, px + 16, py + 16), fill=(255, 255, 255, 60))
        draw.ellipse((px - 8, py - 8, px + 8, py + 8), fill=(255, 255, 255, 255))
        frame.alpha_composite(layer)

        game = footage(folder, "game", index).resize((448, 252), Image.LANCZOS)
        layer, draw = overlay(frame)
        draw.rounded_rectangle((W - 488, 32, W - 32, 292), radius=12, fill=(18, 19, 22, 230), outline=BORDER + (255,))
        frame.alpha_composite(layer)
        frame.alpha_composite(game, (W - 484, 36))

        loaded = sum(1 for zone in state["zones"] if zone["in"])
        hud, draw = overlay(frame)
        draw.rounded_rectangle((32, 32, 452, 152), radius=12, fill=(18, 19, 22, 220), outline=BORDER + (255,))
        text(draw, (52, 62), f"Chunks loaded: {loaded} / {len(state['zones'])}", F_H2.font_variant(size=26), TEXT, "lm")
        text(draw, (52, 98), f"Loads {state['loads']}   Unloads {state['unloads']}", F_SMALL, DIM, "lm")
        text(draw, (52, 128), "0 B allocated per frame", F_SMALL, ACCENT, "lm")
        frame.alpha_composite(hud)
        caption(frame, "STREAMING", "Zones load around the player and unload behind. Green: load. Orange: unload.", t)
        return frame
    return render


def components(t):
    frame = background(t + 9).convert("RGBA")
    layer, draw = overlay(frame)
    text(draw, (W // 2, 140), "No code needed: two components.", F_H1, TEXT, "mm", ease(t / 0.5))
    frame.alpha_composite(layer)
    cards = [
        ("bounding-box", ORANGE, "Streaming Zone", "Loads a Scene Set near a box,", "unloads it farther away."),
        ("broadcast", (150, 110, 214), "Streaming Source", "On the player. Predicts where it", "goes, never outrun by the world."),
    ]
    for i, (glyph, color, title, line1, line2) in enumerate(cards):
        appear = ease_out((t - 0.3 - i * 0.25) / 0.6)
        x = 150 + i * 520
        y = 260 + int(40 * (1 - appear))
        layer, draw = overlay(frame)
        draw.rounded_rectangle((x, y, x + 460, y + 220), radius=18, fill=PANEL + (int(240 * appear),), outline=BORDER + (int(255 * appear),))
        text(draw, (x + 140, y + 70), title, F_H2, TEXT, "lm", appear)
        text(draw, (x + 32, y + 150), line1, F_BODY, DIM, "lm", appear)
        text(draw, (x + 32, y + 186), line2, F_BODY, DIM, "lm", appear)
        frame.alpha_composite(layer)
        picture = icon(glyph, 84, color)
        picture.putalpha(picture.getchannel("A").point(lambda a: int(a * appear)))
        frame.alpha_composite(picture, (x + 32, y + 28))
    layer, draw = overlay(frame)
    text(draw, (W // 2, 560), "Box distances, a fixed number of zones per frame: no physics, flat cost.", F_BODY, ACCENT, "mm", ease((t - 1.2) / 0.5))
    frame.alpha_composite(layer)
    return frame


def transition(folder):
    def render(t):
        index = min(420 + int(t * FPS), 569)
        frame = footage(folder, "game", index)
        frame.alpha_composite(footage(folder, "ui", index))
        caption(frame, "TRANSITIONS", "Fade out, load behind the Loading Screen, fade back in.", t, "await Stackr.SwitchTo(cave, fade);")
        return frame
    return render


FEATURES = [
    ("layers-fill", ACCENT, "Scene Sets", "Levels as assets, with includes"),
    ("diagram-3-fill", (92, 166, 214), "Reference counting", "Shared scenes never reload"),
    ("hourglass-bottom", (196, 158, 64), "Preload & Activate", "Ready early, shown instantly"),
    ("circle-half", (110, 120, 140), "Transitions", "Fades + loading screen"),
    ("link-45deg", (52, 160, 170), "Cross-scene refs", "Drag objects across scenes"),
    ("clock-history", (150, 110, 214), "Saves", "Capture and restore"),
    ("box-seam" if os.path.exists(os.path.join(GLYPHS, "box-seam.svg")) else "stack", (214, 96, 120), "Addressables", "Ready when installed"),
    ("activity", ACCENT, "Stackr Studio", "Live, map, audit, setup"),
]


def features(t):
    frame = background(t + 13).convert("RGBA")
    layer, draw = overlay(frame)
    text(draw, (W // 2, 96), "Everything additive scenes need.", F_H1, TEXT, "mm", ease(t / 0.5))
    frame.alpha_composite(layer)
    for i, (glyph, color, title, line) in enumerate(FEATURES):
        appear = ease_out((t - 0.3 - i * 0.12) / 0.5)
        column, row = i % 4, i // 4
        x = 60 + column * 295
        y = 180 + row * 235 + int(30 * (1 - appear))
        layer, draw = overlay(frame)
        draw.rounded_rectangle((x, y, x + 275, y + 205), radius=16, fill=PANEL + (int(240 * appear),), outline=BORDER + (int(255 * appear),))
        text(draw, (x + 24, y + 120), title, F_H2.font_variant(size=26), TEXT, "lm", appear)
        text(draw, (x + 24, y + 162), line, F_SMALL.font_variant(size=17), DIM, "lm", appear)
        frame.alpha_composite(layer)
        picture = icon(glyph, 64, color)
        picture.putalpha(picture.getchannel("A").point(lambda a: int(a * appear)))
        frame.alpha_composite(picture, (x + 24, y + 26))
    return frame


STEPS = [
    ("Install", "Package Manager > Add from git URL", "github.com/Nekuzaky/Adder-Unity-Additive-Scenes.git?path=Packages/com.nekuzaky.stackr"),
    ("Quick Setup", "Tools > Stackr > Quick Setup: boot set, loading screen, build", None),
    ("Scene Sets", "Open a level's scenes > Create Scene Set From Open Scenes", None),
    ("Load it", "A Scene Set Loader, a Streaming Zone, or one line of code", "await Stackr.Load(level);"),
]


def tutorial(t):
    frame = background(t + 20).convert("RGBA")
    layer, draw = overlay(frame)
    text(draw, (90, 100), "Get started in 4 steps", F_H1, TEXT, "lm", ease(t / 0.5))
    frame.alpha_composite(layer)
    for i, (title, line, code) in enumerate(STEPS):
        appear = ease_out((t - 0.4 - i * 0.9) / 0.6)
        y = 175 + i * 128
        x = 90 + int(40 * (1 - appear))
        layer, draw = overlay(frame)
        draw.ellipse((x, y, x + 64, y + 64), fill=ACCENT + (int(255 * appear),))
        text(draw, (x + 32, y + 32), str(i + 1), F_H2, (255, 255, 255), "mm", appear)
        text(draw, (x + 92, y + 16), title, F_H2, TEXT, "lm", appear)
        text(draw, (x + 92, y + 52), line, F_BODY, DIM, "lm", appear)
        if code:
            draw.rounded_rectangle((x + 92, y + 78, x + 92 + draw.textlength(code, font=F_CODE_SMALL) + 28, y + 112), radius=8, fill=(30, 31, 36, int(255 * appear)))
            code_line(draw, (x + 106, y + 95), code, F_CODE_SMALL, appear)
        frame.alpha_composite(layer)
    return frame


def outro(t):
    frame = background(t + 30).convert("RGBA")
    layer, draw = overlay(frame)
    appear = ease_out(t / 0.8)
    logo = icon("layers-fill", 120)
    logo.putalpha(logo.getchannel("A").point(lambda a: int(a * appear)))
    frame.alpha_composite(logo, (W // 2 - 60, 150))
    text(draw, (W // 2, 330), "Stackr", F_TITLE.font_variant(size=80), TEXT, "mm", appear)
    text(draw, (W // 2, 410), "github.com/Nekuzaky/Adder-Unity-Additive-Scenes", F_H2.font_variant(size=28), ACCENT, "mm", ease((t - 0.4) / 0.6))
    text(draw, (W // 2, 465), "Free  ·  MIT  ·  Unity 6000.0+  ·  Built-in, URP, HDRP", F_BODY, DIM, "mm", ease((t - 0.7) / 0.6))
    text(draw, (W // 2, 600), "by Nekuzaky", F_SMALL, DIM, "mm", ease((t - 1.0) / 0.6))
    frame.alpha_composite(layer)
    fade = max(0.0, (t - 4.2) / 0.8)
    if fade > 0:
        frame = Image.blend(frame, Image.new("RGBA", (W, H), (0, 0, 0, 255)), min(1.0, fade))
    return frame


# --- music ---------------------------------------------------------------------------------------------------------

def soundtrack(duration, path, rate=44100):
    """A calm synth pad with a soft pulse: four chords, 96 BPM, fades in and out."""
    samples = int(duration * rate)
    time = np.arange(samples) / rate
    beat = 60.0 / 96
    chords = [[57, 60, 64], [53, 57, 60], [48, 52, 55], [55, 59, 62]]  # Am F C G
    audio = np.zeros(samples)
    bar = beat * 4
    for start in np.arange(0, duration, bar):
        chord = chords[int(start / bar) % 4]
        mask = (time >= start) & (time < start + bar + 0.6)
        local = time[mask] - start
        envelope = np.minimum(1, local / 0.8) * np.exp(-np.maximum(0, local - bar) * 4)
        for note in chord:
            frequency = 440 * 2 ** ((note - 69) / 12)
            tone = np.sin(2 * np.pi * frequency * local) + 0.3 * np.sin(2 * np.pi * frequency * 2.003 * local)
            audio[mask] += 0.08 * tone * envelope
        bass = 440 * 2 ** ((chord[0] - 12 - 69) / 12)
        audio[mask] += 0.12 * np.sin(2 * np.pi * bass * local) * envelope
    for start in np.arange(0, duration, beat):
        mask = (time >= start) & (time < start + 0.25)
        local = time[mask] - start
        audio[mask] += 0.35 * np.sin(2 * np.pi * (55 + 60 * np.exp(-local * 30)) * local) * np.exp(-local * 18)
    audio *= np.minimum(1, time / 1.5) * np.minimum(1, (duration - time) / 2.0)
    audio = np.clip(audio / max(1e-6, np.abs(audio).max()) * 0.8, -1, 1)
    stereo = np.stack([audio, np.roll(audio, 300)], axis=1)
    with wave.open(path, "wb") as out:
        out.setnchannels(2)
        out.setsampwidth(2)
        out.setframerate(rate)
        out.writeframes((stereo * 32767).astype(np.int16).tobytes())


# --- assembly ------------------------------------------------------------------------------------------------------

def main():
    footage_folder = sys.argv[1]
    output = sys.argv[2] if len(sys.argv) > 2 else os.path.join(ROOT, "docs", "media")
    os.makedirs(output, exist_ok=True)
    # Older captures wrote decimal commas on some machines: a comma between two digits is never a JSON separator.
    states = [json.loads(re.sub(r"(?<=\d),(?=\d)", ".", line)) for line in open(os.path.join(footage_folder, "state.jsonl"), encoding="utf-8")]

    scenes = [
        Scene(4.0, intro),
        Scene(4.5, hook),
        Scene(3.5, boot(footage_folder)),
        Scene(10.0, streaming(footage_folder, states)),
        Scene(4.5, components),
        Scene(5.0, transition(footage_folder)),
        Scene(6.0, features),
        Scene(6.5, tutorial),
        Scene(5.0, outro),
    ]
    crossfade = 0.4
    duration = sum(scene.duration for scene in scenes)
    music = os.path.join(output, "soundtrack.wav")
    soundtrack(duration, music)
    video = os.path.join(output, "stackr-trailer.mp4")
    silent = os.path.join(output, "stackr-trailer-silent.mp4")

    writer = imageio_ffmpeg.write_frames(silent, (W, H), fps=FPS, codec="libx264", pix_fmt_out="yuv420p", quality=8, macro_block_size=1)
    writer.send(None)
    starts = np.cumsum([0] + [scene.duration for scene in scenes])
    gif_frames = []
    for index in range(int(duration * FPS)):
        t = index / FPS
        current = int(np.searchsorted(starts, t, side="right") - 1)
        scene = scenes[current]
        local = t - starts[current]
        frame = scene.render(local).convert("RGB")
        if local < crossfade and current > 0:
            previous = scenes[current - 1].render(scenes[current - 1].duration - 1 / FPS).convert("RGB")
            frame = Image.blend(previous, frame, ease(local / crossfade))
        writer.send(np.asarray(frame).tobytes())
        if current == 3 and 1.0 <= local < 7.0 and index % 2 == 0:
            gif_frames.append(frame.resize((640, 360), Image.LANCZOS))
        if index % 150 == 0:
            print(f"{t:5.1f}s / {duration:.1f}s")
    writer.close()

    ffmpeg = imageio_ffmpeg.get_ffmpeg_exe()
    subprocess.run([ffmpeg, "-y", "-loglevel", "error", "-i", silent, "-i", music, "-c:v", "copy", "-c:a", "aac", "-b:a", "160k", "-shortest", video], check=True)
    os.remove(silent)
    os.remove(music)

    gif = os.path.join(output, "stackr-trailer.gif")
    gif_frames[0].save(gif, save_all=True, append_images=gif_frames[1:], duration=int(1000 / 15), loop=0, optimize=True)
    print("wrote", video, "and", gif)


if __name__ == "__main__":
    main()
