"""Build 009: the arena behind the first rows: two decks full of people, LED ribbons, aisles, trusses with lamps and their beams in the haze.

    python Tools/make_bowl.py <people.png from make_crowd.py> <bowl.png>

A strip of 4096 x 1024 that closes on itself, wrapped twice round the wall behind the stands (ArenaBuilder.Bowl): half a turn is 69.6 m wide, and it stands
from 1.7 m to 15 m above the canvas. Everything in it is drawn here from the game's own spectators, words and colours.
"""
import math
import os
import random
import sys

from PIL import Image, ImageChops, ImageDraw, ImageFilter, ImageFont

PEOPLE, OUT = sys.argv[1], sys.argv[2]
FONTS = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "Assets", "TBC", "Octagon", "Resources", "Octagon", "Fonts")
W, H = 4096, 1024
LOW, HIGH, AROUND = 1.7, 15.0, 69.6
PX, PY = W / AROUND, H / (HIGH - LOW)           # pixels a metre, across and up
CW, CH, TALL, FROM = 128, 170, 1.42, .93         # a cell of the people, metres in it, and its lower edge above the floor of a standing person
rng = random.Random(4)


def y_of(metres):
    return H - (metres - LOW) * PY


atlas = Image.open(PEOPLE).convert("RGBA")
LEGS = 60  # rows of pixels under a cell: the edge of the shirt drawn out downwards, darker and darker, for those who stand up


def person(i):
    c = atlas.crop(((i % 16) * CW, (i // 16) * CH, (i % 16 + 1) * CW, (i // 16 + 1) * CH)); out = Image.new("RGBA", (CW, CH + LEGS), (0, 0, 0, 0)); out.paste(c, (0, 0))
    last = c.crop((0, CH - 2, CW, CH - 1))
    for k in range(LEGS):
        r, g, b, a = last.split(); f = max(.12, .75 - k / 22)
        out.paste(Image.merge("RGBA", [ch.point(lambda v: int(v * f)) for ch in (r, g, b)] + [a]), (0, CH + k))
    return out


cells = [person(i) for i in range(96)]
TALL *= (CH + LEGS) / CH; FROM -= LEGS / CH * 1.42; CH += LEGS

base = Image.new("RGB", (W, H), (0, 0, 0))
d = ImageDraw.Draw(base)
for y in range(H):  # a cold haze that thins out upwards
    m = HIGH - y / PY
    k = max(0.0, 1 - (m - LOW) / (HIGH - LOW)) ** 1.3
    d.line((0, y, W, y), fill=(int(5 + 17 * k), int(6 + 19 * k), int(11 + 29 * k)))


def side(x):
    """-1 the red corner's half .. 1 the blue corner's (twice round: the same on both sides of the cage)."""
    return math.sin(x / W * 2 * math.pi)


def paste(img, cell, x, y):
    for at in (x, x - W, x + W):
        if at + cell.size[0] > 0 and at < W:
            img.paste(cell, (int(at), int(y)), cell)


def row(img, feet, size, light, cheer):
    """A row of people whose floor is `feet` metres up. size: how large against the first rows; light: 0..1."""
    w, h = max(3, round(CW / CH * TALL * PX * size)), max(4, round(TALL * PY * size))
    small = [c.resize((w, h), Image.LANCZOS) for c in cells]
    step = .56 * PX * size
    x = rng.random() * step
    while x < W:
        if (x / W * 16 + .06) % 1 > .055 / size ** .2 and rng.random() < .95:  # sixteen aisles, some empty seats
            p = rng.randrange(48)
            up = rng.random() < cheer
            c = small[p * 2 + (1 if up else 0)]
            s = side(x)
            l = light * rng.uniform(.72, 1.15)
            tint = (l * (1.0 + .22 * max(0, -s)), l * (.94 - .06 * abs(s)), l * (1.04 + .30 * max(0, s)))
            r, g, b, a = c.split()
            c = Image.merge("RGBA", [ch.point([min(255, int(v * t)) for v in range(256)]) for ch, t in zip((r, g, b), tint)] + [a])
            sits = .15 if up else .55  # how much lower than standing
            paste(img, c, x - w / 2 + rng.uniform(-.1, .1) * step, y_of(feet + (FROM - sits + rng.uniform(-.04, .04)) * size) - h)
        x += step
    # the wall and rail in front of them
    y0 = y_of(feet + .40 * size)
    dd = ImageDraw.Draw(img)
    c = int(6 + 20 * light)
    dd.rectangle((0, y0, W, y_of(feet) + 1), fill=(c, c, int(c * 1.35)))
    dd.line((0, y0, W, y0), fill=(int(c * 2.0), int(c * 2.0), int(c * 2.6)))


# --- upper deck, then the ribbon, then the lower deck, each from its back row down
for k in range(10, -1, -1):
    row(base, 8.2 + k * .40, .62, .20 + .016 * (10 - k), .12)
haze = Image.linear_gradient("L").rotate(180).resize((W, H)).point(lambda v: int(v * .10))  # the air between the lens and the far side
base = ImageChops.add(base, Image.merge("RGB", [haze.point(lambda v: int(v * .62)), haze.point(lambda v: int(v * .74)), haze.point(lambda v: int(v * 1.15))]))
rib0, rib1 = y_of(8.10), y_of(7.25)
d = ImageDraw.Draw(base)
d.rectangle((0, y_of(8.45), W, y_of(6.95)), fill=(6, 7, 12))
glow = Image.new("RGB", (W, H), (0, 0, 0)); gd = ImageDraw.Draw(glow)
font = ImageFont.truetype(os.path.join(FONTS, "Anton-Regular.ttf"), int((rib1 - rib0) * .86))
words = ["MOTOR CITY MMA", "OCTAGON CLASH", "McMORRAN ARENA", "OCTAGON CLASH"]
for i in range(8):
    x0, x1 = W * i / 8, W * (i + 1) / 8
    s = side((x0 + x1) / 2)
    c = (205, 26, 26) if s < -.1 else (24, 84, 220) if s > .1 else (190, 190, 200)
    gd.rectangle((x0 + 6, rib0, x1 - 6, rib1), fill=tuple(int(v * .20) for v in c))
    t = words[i % 4]
    b = gd.textbbox((0, 0), t, font=font)
    layer = Image.new("L", (b[2] + 8, int(rib1 - rib0) + 8), 0); ImageDraw.Draw(layer).text((4, (rib1 - rib0) / 2 + 2), t, font=font, fill=255, anchor="lm")
    layer = layer.resize((int(layer.size[0] * PX / PY), layer.size[1]), Image.LANCZOS)  # a metre is wider upwards than across
    glow.paste(Image.new("RGB", layer.size, tuple(min(255, int(v * 1.1 + 18)) for v in c)), (int((x0 + x1) / 2 - layer.size[0] / 2), int(rib0) - 2), layer)
gd.line((0, rib0 - 3, W, rib0 - 3), fill=(90, 90, 110), width=2)
base = ImageChops.add(base, glow)
base = ImageChops.add(base, glow.filter(ImageFilter.GaussianBlur(16)).point(lambda v: min(255, int(v * 1.5))))
for k in range(9, -1, -1):
    row(base, 1.72 + k * .47, .88 - k * .012, .42 + .042 * (9 - k), .18)

# --- phones and flashes
lights = Image.new("RGB", (W, H), (0, 0, 0)); ld = ImageDraw.Draw(lights)
for _ in range(420):
    x, m = rng.random() * W, rng.choice([rng.uniform(2.6, 6.8), rng.uniform(8.8, 12.3)])
    c = rng.choice([(200, 215, 255), (170, 190, 235), (255, 240, 220)]); k = rng.uniform(.35, 1)
    r = rng.choice([1, 1, 1, 2]); ld.rectangle((x, y_of(m), x + r, y_of(m) + r + 1), fill=tuple(int(v * k) for v in c))
base = ImageChops.add(base, lights); base = ImageChops.add(base, lights.filter(ImageFilter.GaussianBlur(4)).point(lambda v: min(255, v * 5)))

# --- tunnels: a concrete mouth with warm light deep inside and the section's number over it
small = ImageFont.truetype(os.path.join(FONTS, "Anton-Regular.ttf"), 30)
for i in range(8):
    x = W * (i + .5) / 8 + 40
    a, b = y_of(4.55), y_of(2.35); w2, h2 = int(1.9 * PX), int(b - a)
    mouth = Image.linear_gradient("L").resize((w2, h2)).point(lambda v: int(26 + v * .20))
    inside = Image.new("L", (w2, h2), 0); ImageDraw.Draw(inside).rectangle((w2 * .14, h2 * .16, w2 * .86, h2), fill=255)
    deep = Image.radial_gradient("L").resize((w2 * 2, h2 * 2)).crop((w2 // 2, h2 // 4, w2 // 2 + w2, h2 // 4 + h2)).point(lambda v: max(0, 190 - v))
    warm = Image.merge("RGB", [deep.point(lambda v: int(v * .95)), deep.point(lambda v: int(v * .70)), deep.point(lambda v: int(v * .42))])
    patch = Image.merge("RGB", [mouth, mouth, mouth.point(lambda v: min(255, int(v * 1.2)))]); patch.paste(warm, (0, 0), inside)
    base.paste(patch, (int(x - w2 / 2), int(a)))
    d = ImageDraw.Draw(base)
    d.rectangle((x - .95 * PX, a - 6, x + .95 * PX, a), fill=(120, 122, 138))
    t = str(101 + i); sign = Image.new("L", (64, 40), 0); ImageDraw.Draw(sign).text((32, 20), t, font=small, fill=255, anchor="mm"); sign = sign.resize((int(64 * PX / PY), 40))
    base.paste(Image.new("RGB", sign.size, (215, 220, 235)), (int(x - sign.size[0] / 2), int(a) + 2), sign)

# --- the roof: trusses, lamps, and their beams down into the haze
d = ImageDraw.Draw(base)
for m in (12.9, 13.7):
    d.line((0, y_of(m), W, y_of(m)), fill=(24, 25, 32), width=4)
for i in range(128):
    x = W * i / 128
    d.line((x, y_of(12.9), x + W / 256, y_of(13.7)), fill=(17, 18, 24), width=2); d.line((x + W / 256, y_of(13.7), x + W / 128, y_of(12.9)), fill=(17, 18, 24), width=2)
beams, lamps = Image.new("RGB", (W, H), (0, 0, 0)), Image.new("RGB", (W, H), (0, 0, 0))
ld = ImageDraw.Draw(lamps)
for i in range(8):
    middle = W * (i + .5) / 8
    s = side(middle)
    for j in range(5):
        x = middle + (j - 2) * 58; y = y_of(12.72)
        c = (255, 250, 240) if j % 2 == 0 else (150, 90, 90) if s < -.1 else (90, 130, 255) if s > .1 else (200, 210, 255)
        ld.ellipse((x - 7, y - 9, x + 7, y + 9), fill=c)
        if j % 2: continue
        one = Image.new("L", (900, 760), 0); lean = (j - 2) * 150 + rng.uniform(-50, 50)
        ImageDraw.Draw(one).polygon([(450 - 7, 0), (450 + 7, 0), (450 + lean + 105, 740), (450 + lean - 105, 740)], fill=255)
        fade = Image.linear_gradient("L").resize((900, 760)).point(lambda v: int((1 - v / 255) ** 1.5 * 118))
        one = ImageChops.multiply(one.filter(ImageFilter.GaussianBlur(13)), fade)
        col = (190, 208, 255) if abs(s) < .2 else (255, 205, 195) if s < 0 else (170, 198, 255)
        for at in (x - 450, x - 450 - W, x - 450 + W):
            if at < W and at + 900 > 0:
                box = Image.new("RGB", (W, H), (0, 0, 0)); box.paste(Image.new("RGB", one.size, col), (int(at), int(y)), one); beams = ImageChops.add(beams, box)
base = ImageChops.add(base, beams)
base = ImageChops.add(base, lamps)
base = ImageChops.add(base, lamps.filter(ImageFilter.GaussianBlur(9)).point(lambda v: min(255, int(v * 1.6))))
base = ImageChops.add(base, lamps.filter(ImageFilter.GaussianBlur(42)).point(lambda v: min(255, int(v * 4.0))))

# the upper edge goes over into the dark roof
fade = Image.new("L", (1, H), 255)
for y in range(H):
    m = HIGH - y / PY
    fade.putpixel((0, y), int(255 * min(1.0, max(0.0, (HIGH - .1 - m) / 1.1))))
base = ImageChops.multiply(base, Image.merge("RGB", [fade.resize((W, H))] * 3))
base.save(OUT)
print("wrote", OUT, base.size)
