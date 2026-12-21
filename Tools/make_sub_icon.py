"""Build 008: the SUB button's icon, a padlock drawn in the line style of the other touch icons (white rounded strokes on clear).
Drawn here at 4x and scaled down, so no picture comes from anywhere else.  python Tools/make_sub_icon.py"""
import os, sys
from PIL import Image, ImageDraw

S = 4                      # drawn at 512 px, saved at 128 px
W = 128 * S
stroke = 11 * S            # the other icons have strokes about 11 px wide

img = Image.new("RGBA", (W, W), (255, 255, 255, 0))
d = ImageDraw.Draw(img)
white = (255, 255, 255, 255)
# the shackle: a U upside down above the body
cx = W // 2
sw, top, bottom = 25 * S, 14 * S, 58 * S           # half its width, its top, where it goes into the body
d.arc([cx - sw, top, cx + sw, top + 2 * sw], 180, 360, fill=white, width=stroke)
for x in (cx - sw, cx + sw):
    d.line([x, top + sw, x, bottom], fill=white, width=stroke)
for x in (cx - sw, cx + sw):                         # rounded ends where the shackle meets the arc
    r = stroke // 2
    d.ellipse([x - r, top + sw - r, x + r, top + sw + r], fill=white)
# the body: a rounded box drawn as an outline, with the keyhole in it
bx0, by0, bx1, by1 = 22 * S, 54 * S, 106 * S, 116 * S
d.rounded_rectangle([bx0, by0, bx1, by1], radius=14 * S, outline=white, width=stroke)
kr = 8 * S
d.ellipse([cx - kr, 78 * S - kr, cx + kr, 78 * S + kr], fill=white)
d.rounded_rectangle([cx - 4 * S, 80 * S, cx + 4 * S, 98 * S], radius=4 * S, fill=white)

out = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(__file__), "..", "Assets", "TBC", "Octagon", "Resources", "Octagon", "UI", "Icons", "ic_sub.png")
img.resize((128, 128), Image.LANCZOS).save(out)
print("wrote", os.path.normpath(out))
