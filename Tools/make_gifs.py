"""Makes the README GIFs from the frames Tools > Stackr > Dev > Record Media writes to Temp/StackrMedia.

    python Tools/make_gifs.py

docs/media/streaming.gif: the demo's Game view above Stackr Studio's Map, frame for frame.
docs/media/studio-live.gif: the Live tab while the demo streams.
Needs: pip install pillow
"""
import glob
import os

from PIL import Image, ImageChops

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..")
FRAMES = os.path.join(ROOT, "Temp", "StackrMedia")
OUTPUT = os.path.join(ROOT, "docs", "media")
FPS = 12
BACKGROUND = (24, 25, 28)


def load(folder):
    paths = sorted(glob.glob(os.path.join(FRAMES, folder, "*.png")))
    return [Image.open(path).convert("RGB").transpose(Image.Transpose.FLIP_TOP_BOTTOM) for path in paths]


def content_box(frames, top):
    """The area where anything differs from the window background, over every frame, below `top`."""
    left, upper, right, lower = frames[0].width, frames[0].height, 0, 0
    for frame in frames[:: max(1, len(frames) // 12)]:
        body = frame.crop((0, top, frame.width, frame.height))
        background = Image.new("RGB", body.size, body.getpixel((body.width - 4, body.height - 4)))
        box = Image.eval(_difference(body, background), lambda v: 255 if v > 18 else 0).getbbox()
        if box:
            left, upper = min(left, box[0]), min(upper, box[1] + top)
            right, lower = max(right, box[2]), max(lower, box[3] + top)
    return left, upper, right, lower


def _difference(a, b):
    return ImageChops.difference(a, b).convert("L")


def save_gif(frames, path, colors=255):
    # One palette for every frame, built from frames across the whole clip plus a white band: small white marks
    # (the player, the Map's dots) would otherwise be merged into a nearby colour.
    samples = frames[:: max(1, len(frames) // 8)]
    montage = Image.new("RGB", (samples[0].width, samples[0].height * (len(samples) + 1)), (242, 242, 247))
    for index, sample in enumerate(samples):
        montage.paste(sample, (0, index * sample.height))
    palette = montage.quantize(colors=colors, method=Image.Quantize.MEDIANCUT)
    indexed = [frame.quantize(palette=palette, dither=Image.Dither.NONE) for frame in frames]
    indexed[0].save(path, save_all=True, append_images=indexed[1:], duration=int(1000 / FPS), loop=0, optimize=True, disposal=1)
    print(f"{os.path.relpath(path, ROOT)}: {len(frames)} frames, {frames[0].size[0]}x{frames[0].size[1]}, {os.path.getsize(path) / 1e6:.1f} MB")


def streaming():
    game = load("game")
    studio = load("map")
    count = min(len(game), len(studio))
    toolbar = 22
    width = 960
    zones = content_box(studio[:count], top=90)
    scene = content_box(game[:count], top=toolbar)
    frames = []
    for index in range(count):
        view = game[index].crop((0, toolbar, game[index].width, min(game[index].height, scene[3] + 8)))
        view = view.resize((width, round(view.height * width / view.width)), Image.Resampling.LANCZOS)
        strip = studio[index].crop((max(0, zones[0] - 16), zones[1] - 12, min(studio[index].width, zones[2] + 16), zones[3] + 12))
        strip = strip.resize((width, round(strip.height * width / strip.width)), Image.Resampling.LANCZOS)
        canvas = Image.new("RGB", (width, view.height + strip.height), BACKGROUND)
        canvas.paste(view, (0, 0))
        canvas.paste(strip, (0, view.height))
        frames.append(canvas)
    save_gif(frames, os.path.join(OUTPUT, "streaming.gif"))


def live():
    frames = load("live")
    box = content_box(frames, top=40)
    cropped = [frame.crop((0, 0, frame.width, min(frame.height, box[3] + 12))) for frame in frames]
    width = 880
    resized = [frame.resize((width, round(frame.height * width / frame.width)), Image.Resampling.LANCZOS) for frame in cropped]
    save_gif(resized, os.path.join(OUTPUT, "studio-live.gif"), colors=96)


def main():
    os.makedirs(OUTPUT, exist_ok=True)
    streaming()
    live()


if __name__ == "__main__":
    main()
