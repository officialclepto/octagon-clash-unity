"""Draws the ring girl's round cards (Resources/Octagon/UI/Cards/card_2..5.png) with the game's own display font.

Usage: python Tools/round_cards.py            (needs Pillow; run from the repository root)
The cards are 50 x 42 cm in the game; the textures are 512 x 512 and stretched to that shape.
"""
import os
from PIL import Image, ImageDraw, ImageFont

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "Assets", "TBC", "Octagon", "Resources", "Octagon")
W, H = 1000, 840
INK, RED, PAPER = (18, 18, 22), (196, 22, 30), (243, 240, 232)


def centred(draw, text, font, cx, cy, fill, spacing=0):
    boxes = [draw.textbbox((0, 0), c, font=font) for c in text] if spacing else None
    if boxes:
        widths = [draw.textlength(c, font=font) + spacing for c in text]
        x = cx - (sum(widths) - spacing) / 2
        top = min(b[1] for b in boxes); bottom = max(b[3] for b in boxes)
        for c, w in zip(text, widths):
            draw.text((x, cy - (top + bottom) / 2), c, font=font, fill=fill); x += w
        return
    b = draw.textbbox((0, 0), text, font=font)
    draw.text((cx - (b[0] + b[2]) / 2, cy - (b[1] + b[3]) / 2), text, font=font, fill=fill)


def card(n):
    im = Image.new("RGB", (W, H), PAPER)
    d = ImageDraw.Draw(im)
    anton = lambda size: ImageFont.truetype(os.path.join(ROOT, "Fonts", "Anton-Regular.ttf"), size)
    d.rectangle([0, 0, W - 1, H - 1], outline=INK, width=26)
    d.rectangle([40, 40, W - 41, H - 41], outline=RED, width=8)
    d.rectangle([40, 40, W - 41, 218], fill=INK)
    centred(d, "ROUND", anton(132), W / 2, 129, PAPER, 14)
    centred(d, str(n), anton(500), W / 2, 462, RED)
    centred(d, "MOTOR CITY MMA", anton(62), W / 2, H - 92, INK, 6)
    return im.resize((512, 512), Image.LANCZOS)


if __name__ == "__main__":
    out = os.path.join(ROOT, "UI", "Cards")
    os.makedirs(out, exist_ok=True)
    for n in range(2, 6):
        card(n).save(os.path.join(out, "card_%d.png" % n), optimize=True)
        print("card", n)
