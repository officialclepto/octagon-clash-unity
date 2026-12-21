"""Build 009: what a season of fights leaves on a white canvas: grey scuffs, foot marks, smudges, washed-out stains, dirt along the fence.

    python Tools/make_canvas_wear.py <canvas_wear.png>

A grey picture of 1024 x 1024 over the whole mat (white = clean); ArenaBuilder.PrintedMat multiplies the owner's canvas art by it, lighter over the
printed logo. The canvas was one flat white that burnt out under the lights. Drawn here from noise, no photos.
"""
import math
import random
import sys

from PIL import Image, ImageChops, ImageDraw, ImageFilter

N = 1024
rng = random.Random(21)


def noise(cells, seed):
    r = random.Random(seed)
    im = Image.new("L", (cells, cells)); im.putdata([r.randrange(256) for _ in range(cells * cells)])
    return im.resize((N, N), Image.BICUBIC)


def cloud(seed):
    a = noise(6, seed); a = Image.blend(a, noise(17, seed + 1), .42); a = Image.blend(a, noise(48, seed + 2), .30); return Image.blend(a, noise(140, seed + 3), .20)


def darken(img, mask, amount):
    """img * (1 - amount * mask)"""
    return ImageChops.multiply(img, mask.point(lambda v: 255 - int(v * amount)))


wear = Image.new("L", (N, N), 255)
# soft grey clouds of dirt over everything
wear = darken(wear, cloud(1).point(lambda v: max(0, min(255, (v - 96) * 2))), .13)
wear = darken(wear, cloud(9).point(lambda v: max(0, min(255, (v - 138) * 5))), .16)

# scuffs: short strokes, mostly where the fighters circle (2 to 3.5 m from the middle) and in front of the fence
S = 2
lay = Image.new("L", (N * S, N * S), 0); d = ImageDraw.Draw(lay)
for _ in range(1100):
    r = rng.choice([rng.gauss(.21, .07), rng.gauss(.30, .07), rng.uniform(0, .45)]); a = rng.uniform(0, 2 * math.pi)
    x, y = (.5 + r * math.cos(a)) * N * S, (.5 + r * math.sin(a)) * N * S
    way, bend, length = rng.uniform(0, 2 * math.pi), rng.uniform(-.55, .55), rng.choice([rng.uniform(8, 26), rng.uniform(20, 60), rng.uniform(40, 130)]) * S
    pts = []
    for k in range(9):
        t = k / 8 - .5; pts.append((x + math.cos(way + bend * t) * length * t, y + math.sin(way + bend * t) * length * t))
    d.line(pts, fill=int(rng.triangular(14, 120, 30)), width=int(rng.choice([1, 2, 2, 3, 5, 8]) * S), joint="curve")
lay = lay.resize((N, N), Image.LANCZOS).filter(ImageFilter.GaussianBlur(.9))
lay = ImageChops.multiply(lay, cloud(30).point(lambda v: max(0, min(255, (v - 70) * 3))))  # broken up, not drawn with a pen
wear = darken(wear, lay, .55)

# foot marks and smudges: patches with ragged edges
lay = Image.new("L", (N, N), 0); d = ImageDraw.Draw(lay)
for _ in range(330):
    r = abs(rng.gauss(.20, .12)); a = rng.uniform(0, 2 * math.pi)
    x, y = (.5 + r * math.cos(a)) * N, (.5 + r * math.sin(a)) * N
    one = Image.new("L", (90, 90), 0); w, h = rng.uniform(5, 11), rng.uniform(11, 30)
    ImageDraw.Draw(one).ellipse((45 - w, 45 - h, 45 + w, 45 + h), fill=int(rng.uniform(30, 130)))
    one = one.rotate(rng.uniform(0, 180), Image.BICUBIC).filter(ImageFilter.GaussianBlur(rng.uniform(1.5, 5)))
    box = Image.new("L", (N, N), 0); box.paste(one, (int(x - 45), int(y - 45))); lay = ImageChops.lighter(lay, box)
lay = ImageChops.multiply(lay, cloud(50).point(lambda v: max(0, min(255, (v - 92) * 4))))
wear = darken(wear, lay, .46)

# a few washed-out old stains with a darker rim
for _ in range(9):
    r = abs(rng.gauss(.20, .09)); a = rng.uniform(0, 2 * math.pi); x, y, s = (.5 + r * math.cos(a)) * N, (.5 + r * math.sin(a)) * N, rng.uniform(14, 40)
    m = Image.new("L", (N, N), 0); dd = ImageDraw.Draw(m)
    pts = [(x + math.cos(k / 24 * 2 * math.pi) * s * rng.uniform(.75, 1.15), y + math.sin(k / 24 * 2 * math.pi) * s * rng.uniform(.75, 1.15)) for k in range(24)]
    dd.polygon(pts, fill=70); m = m.filter(ImageFilter.GaussianBlur(3)); rim = Image.new("L", (N, N), 0); ImageDraw.Draw(rim).line(pts + pts[:1], fill=130, width=3); m = ImageChops.lighter(m, rim.filter(ImageFilter.GaussianBlur(2)))
    wear = darken(wear, m, .30)

# the seams of the canvas panels, dirt along the fence, and the weave
seams = Image.new("L", (N, N), 0); d = ImageDraw.Draw(seams)
for k in (.29, .71): d.line((0, k * N, N, k * N), fill=120, width=2)
wear = darken(wear, seams.filter(ImageFilter.GaussianBlur(1.1)), .22)
edge = Image.new("L", (N, N), 255); ImageDraw.Draw(edge).polygon([((.5 + .415 / math.cos(math.pi / 8) * math.cos(math.pi / 8 + k * math.pi / 4)) * N, (.5 + .415 / math.cos(math.pi / 8) * math.sin(math.pi / 8 + k * math.pi / 4)) * N) for k in range(8)], fill=0)
edge = edge.filter(ImageFilter.GaussianBlur(22)); edge = ImageChops.multiply(edge, cloud(70).point(lambda v: 110 + v // 2))
wear = darken(wear, edge, .30)
wear = ImageChops.multiply(wear, Image.effect_noise((N, N), 26).point(lambda v: 255 - max(0, min(26, abs(v - 128) // 2))))
wear.save(sys.argv[1])
h = wear.histogram(); n = sum(h); print("wrote", sys.argv[1], "average", round(sum(i * c for i, c in enumerate(h)) / n, 1))
