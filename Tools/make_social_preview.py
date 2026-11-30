"""Renders docs/media/social-preview.png (1280x640, GitHub's social preview) and docs/media/banner.png (the README header).

    python Tools/make_social_preview.py

Needs: pip install resvg-py pillow, and the Segoe UI fonts of Windows.
"""
import io
import os

import resvg_py
from PIL import Image, ImageChops, ImageDraw, ImageFilter, ImageFont

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..")
ICONS = os.path.join(ROOT, "Packages", "com.nekuzaky.adder", "Editor", "UI", "Icons")
MEDIA = os.path.join(ROOT, "docs", "media")
FONTS = "C:/Windows/Fonts"

BACKGROUND = (17, 19, 23)
ACCENT = (56, 168, 112)
TEXT = (232, 234, 238)
MUTED = (139, 146, 162)


def font(name, size):
    return ImageFont.truetype(os.path.join(FONTS, name), size)


def logo(size):
    svg = open(os.path.join(ICONS, "layers-fill.svg"), encoding="utf-8").read()
    glyph = Image.open(io.BytesIO(bytes(resvg_py.svg_to_bytes(svg_string=svg, width=int(size * 0.56), height=int(size * 0.56))))).convert("RGBA")
    tile = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    ImageDraw.Draw(tile).rounded_rectangle((0, 0, size - 1, size - 1), radius=size // 4, fill=ACCENT + (255,))
    tile.alpha_composite(glyph, ((size - glyph.width) // 2, (size - glyph.height) // 2))
    return tile


def background(width, height):
    image = Image.new("RGB", (width, height), BACKGROUND)
    glow = Image.new("RGB", (width, height), BACKGROUND)
    ImageDraw.Draw(glow).ellipse((-width * 0.2, -height * 0.6, width * 0.6, height * 1.0), fill=(22, 44, 36))
    return Image.blend(image, glow.filter(ImageFilter.GaussianBlur(120)), 1.0)


def map_strip():
    """The header of Adder Studio's Map tab above the band where its zones are drawn."""
    shot = Image.open(os.path.join(ROOT, "docs", "images", "studio-map.png")).convert("RGB")
    body = shot.crop((0, 90, shot.width, shot.height))
    corner = Image.new("RGB", body.size, body.getpixel((body.width - 4, body.height - 4)))
    box = ImageChops.difference(body, corner).convert("L").point(lambda v: 255 if v > 18 else 0).getbbox()
    header = shot.crop((0, 0, shot.width, 34))
    band = shot.crop((0, box[1] + 90 - 14, shot.width, box[3] + 90 + 14))
    strip = Image.new("RGB", (shot.width, header.height + band.height), corner.getpixel((0, 0)))
    strip.paste(header, (0, 0))
    strip.paste(band, (0, header.height))
    return strip


def screenshot(path, width):
    return screenshot_image(Image.open(path).convert("RGB"), width)


def screenshot_image(shot, width):
    shot = shot.resize((width, round(shot.height * width / shot.width)), Image.Resampling.LANCZOS)
    mask = Image.new("L", shot.size, 0)
    ImageDraw.Draw(mask).rounded_rectangle((0, 0, shot.width - 1, shot.height - 1), radius=14, fill=255)
    framed = Image.new("RGBA", shot.size, (0, 0, 0, 0))
    framed.paste(shot, (0, 0), mask)
    border = ImageDraw.Draw(framed)
    border.rounded_rectangle((0, 0, shot.width - 1, shot.height - 1), radius=14, outline=(52, 56, 66), width=2)
    return framed


def shadow(image, offset=14, blur=24):
    layer = Image.new("RGBA", (image.width + blur * 4, image.height + blur * 4), (0, 0, 0, 0))
    layer.paste((0, 0, 0, 150), (blur * 2, blur * 2 + offset, blur * 2 + image.width, blur * 2 + offset + image.height))
    return layer.filter(ImageFilter.GaussianBlur(blur))


def social_preview():
    width, height = 1280, 640
    image = background(width, height).convert("RGBA")
    draw = ImageDraw.Draw(image)

    image.alpha_composite(logo(96), (80, 96))
    draw.text((196, 92), "Adder", font=font("seguisb.ttf", 92), fill=TEXT)
    draw.text((82, 222), "The additive scene manager", font=font("segoeui.ttf", 36), fill=TEXT)
    draw.text((82, 266), "for Unity", font=font("segoeui.ttf", 36), fill=TEXT)
    features = [
        "Scene Sets with reference counting",
        "Open world streaming with far proxies",
        "Preloading, fades and a loading screen",
        "Adder Studio: live view, map, audit",
    ]
    y = 340
    for feature in features:
        draw.rounded_rectangle((84, y + 13, 96, y + 25), radius=3, fill=ACCENT)
        draw.text((112, y), feature, font=font("segoeui.ttf", 26), fill=MUTED)
        y += 44
    draw.text((82, 556), "github.com/Nekuzaky/Adder-Unity-Additive-Scenes", font=font("segoeui.ttf", 22), fill=(96, 104, 120))

    shot = screenshot(os.path.join(ROOT, "docs", "images", "demo.png"), 560)
    x, y = 664, 92
    halo = shadow(shot)
    image.alpha_composite(halo, (x - 48, y - 48))
    image.alpha_composite(shot, (x, y))
    shot = screenshot_image(map_strip(), 400)
    x, y = 800, 352
    halo = shadow(shot)
    image.alpha_composite(halo, (x - 48, y - 48))
    image.alpha_composite(shot, (x, y))
    image.convert("RGB").save(os.path.join(MEDIA, "social-preview.png"), optimize=True)


def banner():
    width, height = 1280, 300
    image = background(width, height).convert("RGBA")
    draw = ImageDraw.Draw(image)
    image.alpha_composite(logo(84), (72, 72))
    draw.text((176, 64), "Adder", font=font("seguisb.ttf", 80), fill=TEXT)
    draw.text((74, 182), "The additive scene manager for Unity", font=font("segoeui.ttf", 30), fill=TEXT)
    draw.text((74, 226), "Scene Sets  ·  streaming  ·  proxies  ·  transitions  ·  Adder Studio", font=font("segoeui.ttf", 22), fill=MUTED)

    live = Image.open(os.path.join(ROOT, "docs", "images", "studio-live.png")).convert("RGB")
    shot = screenshot_image(live.crop((0, 0, live.width, round(live.width * 236 / 520))), 520)
    x, y = 700, 32
    image.alpha_composite(shadow(shot), (x - 48, y - 48))
    image.alpha_composite(shot, (x, y))
    image.convert("RGB").save(os.path.join(MEDIA, "banner.png"), optimize=True)


def main():
    os.makedirs(MEDIA, exist_ok=True)
    social_preview()
    banner()
    print("docs/media/social-preview.png, docs/media/banner.png")


if __name__ == "__main__":
    main()
