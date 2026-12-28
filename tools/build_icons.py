#!/usr/bin/env python3
"""Draws the MeraLang icon (needs Pillow and the DejaVu fonts) and the Store tile images."""
import pathlib
from PIL import Image, ImageDraw, ImageFont

ROOT = pathlib.Path(__file__).resolve().parent.parent
FONT = "/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf"


def draw(size: int) -> Image.Image:
    s = 1024
    image = Image.new("RGBA", (s, s))
    d = ImageDraw.Draw(image)
    d.rounded_rectangle((32, 32, s - 32, s - 32), radius=210, fill=(0, 103, 192, 255))
    d.text((330, 350), "A", font=ImageFont.truetype(FONT, 500), fill="white", anchor="mm")
    # U+FEC9 is the isolated form of ain, so no text shaping is needed.
    d.text((710, 660), "\uFEC9", font=ImageFont.truetype(FONT, 520), fill="white", anchor="mm")
    d.line((640, 200, 390, 830), fill=(255, 255, 255, 150), width=34)
    return image.resize((size, size), Image.LANCZOS)


def tile(width: int, height: int) -> Image.Image:
    canvas = Image.new("RGBA", (width, height))
    icon = draw(int(min(width, height) * 0.66))
    canvas.alpha_composite(icon, ((width - icon.width) // 2, (height - icon.height) // 2))
    return canvas


assets = ROOT / "src/MeraLang.App/Assets"
draw(256).save(assets / "MeraLang.ico", sizes=[(n, n) for n in (16, 20, 24, 32, 40, 48, 64, 256)])
store = ROOT / "packaging/Assets"
store.mkdir(parents=True, exist_ok=True)
for name, size in (("StoreLogo", 50), ("Square44x44Logo", 44), ("Square150x150Logo", 150)):
    for scale in (100, 200):
        pixels = size * scale // 100
        image = draw(pixels) if size == 44 or size == 50 else tile(pixels, pixels)
        image.save(store / f"{name}.scale-{scale}.png")
for size in (16, 24, 32, 48, 256):
    for suffix in ("", "_altform-unplated", "_altform-lightunplated"):
        draw(size).save(store / f"Square44x44Logo.targetsize-{size}{suffix}.png")
