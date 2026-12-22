"""Build 014: the lettering on the officials' shirts (Resources/Octagon/Officials/referee_back.png, doctor_back.png), in the game's
own display font (Anton, SIL Open Font License).

Usage: python Tools/officials_print.py            (needs Pillow; run from the repository root)

The game cuts the patch of shirt across the upper back out of the official's body (OfficialOutfit) and lays this picture on it, so
the background is exactly the shirt's colour (the same value the game gives the shirt) and only the letters show. 1024 x 256: the
patch is about 34 x 8.5 cm.
"""
import os
from PIL import Image, ImageDraw, ImageFont

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "Assets", "TBC", "Octagon", "Resources", "Octagon")
W, H = 1024, 256
# the shirts' colours, sRGB: keep in step with OfficialOutfit.RefereeShirt and DoctorShirt
SHIRTS = {"referee": ((20, 20, 23), "REFEREE"), "doctor": ((24, 38, 74), "DOCTOR")}
INK = (232, 232, 228)


def letters(text, colour):
    im = Image.new("RGB", (W, H), colour)
    d = ImageDraw.Draw(im)
    font = ImageFont.truetype(os.path.join(ROOT, "Fonts", "Anton-Regular.ttf"), 150)
    spacing = 14
    widths = [d.textlength(c, font=font) + spacing for c in text]
    boxes = [d.textbbox((0, 0), c, font=font) for c in text]
    top, bottom = min(b[1] for b in boxes), max(b[3] for b in boxes)
    x = (W - (sum(widths) - spacing)) / 2
    for c, w in zip(text, widths):
        d.text((x, H / 2 - (top + bottom) / 2), c, font=font, fill=INK)
        x += w
    return im


def main():
    out = os.path.join(ROOT, "Officials")
    os.makedirs(out, exist_ok=True)
    for key, (colour, text) in SHIRTS.items():
        path = os.path.join(out, key + "_back.png")
        letters(text, colour).save(path)
        print("wrote", path)


if __name__ == "__main__":
    main()
