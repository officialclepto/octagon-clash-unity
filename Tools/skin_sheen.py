"""Build 009: wet skin, like the owner's reference picture. Raises the smoothness of the skin texels in a fighter's metal_smooth map
(URP Lit: R = metallic, A = smoothness) to a patchy sweat sheen and leaves hair, shorts, cap and tape as they were.

python Tools/skin_sheen.py <fighters dir> <key> [<key> ...]      e.g. Assets/TBC/Octagon/Art/Fighters clepto tp

Skin is found in <key>_albedo.png by its colour (the YCbCr skin range, with soft edges) and by how even the paint is (braids, beards
and printed cloth are busy; skin is even). Where skin-coloured paint falls in two groups by the map's own smoothness, the rougher group
is cloth or hair and keeps its finish: Blake's tan shorts are the colour of his skin (Meshy painted them at about 0.37 against 0.44),
and a part of Clepto's braids is as even as skin. Meshy painted the skin at about 0.44 smoothness, which the material's 0.62 made 0.27: matte.
The sheen goes to 0.58..0.90 in patches a few centimetres across, so highlights break up as they do on sweat and not on plastic.
The map is marked in a PNG text chunk and a second run leaves it alone; glb_textures.py writes the plain map again.
Pillow only (no numpy).
"""
import random, sys, pathlib
from PIL import Image, ImageChops, ImageFilter, ImageMath
from PIL.PngImagePlugin import PngInfo

MARK = "octagon-skin-sheen"
LOW, HIGH = .58, .90          # sweat sheen range on skin (map smoothness)
EVEN_FROM, EVEN_TO = 6, 13    # mean deviation of brightness: even skin below the first, busy paint above the second


def ramp(ch, lo, hi, feather):
    """255 inside lo..hi, falling to 0 over `feather` outside it."""
    def f(v):
        d = max(lo - v, v - hi, 0)
        return int(255 * max(0., 1. - d / feather))
    return ch.point(f)


def rough_cut(smooth, sure):
    """The map smoothness (0..255) under which skin-coloured paint is cloth or hair, or None: the deepest valley below the most common
    smoothness of the sure skin, when a cluster of at least 8 % lies below it and the valley holds at most a third of that cluster."""
    h = smooth.histogram(sure)
    w = 6
    bins = [sum(h[i:i + w]) for i in range(0, 256, w)]
    tot = float(sum(bins)) or 1.
    top = max(range(len(bins)), key=lambda i: bins[i])
    best = None
    for v in range(top - 1, 0, -1):
        below = max(bins[:v])
        if below / tot >= .08 and bins[v] <= below / 3. and (best is None or bins[v] < bins[best]):
            best = v
    return None if best is None else best * w + w / 2.


def skin_mask(albedo, smooth=None, report=None):
    y, cb, cr = albedo.convert("YCbCr").split()
    colour = ImageChops.multiply(ImageChops.multiply(ramp(cb, 80, 125, 8), ramp(cr, 135, 172, 8)), ramp(y, 34, 255, 14))
    # evenness: how far the brightness strays from its local mean, averaged over about 9 texels (skin strays little, hair a lot).
    # Both averages count only painted texels: the black between the UV islands would make every island's edge look busy, and the
    # sheen would stop short of each seam.
    valid = y.point(lambda v: 255 if v > 12 else 0)
    sv = valid.filter(ImageFilter.BoxBlur(4))
    def local(img):  # mean over the painted texels round each texel (F)
        return ImageMath.lambda_eval(lambda a: a["float"](a["s"]) * 255. / (a["float"](a["v"]) + .5),
                                     s=ImageChops.multiply(img, valid).filter(ImageFilter.BoxBlur(4)), v=sv)
    away = ImageMath.lambda_eval(lambda a: abs(a["float"](a["y"]) - a["m"]), y=y, m=local(y)).convert("L")
    dev = local(away).convert("L")
    even = dev.point(lambda v: int(255 * min(1., max(0., (EVEN_TO - v) / (EVEN_TO - EVEN_FROM)))))
    m = ImageChops.multiply(colour, even)
    if smooth is not None:
        cut = rough_cut(smooth, m.point(lambda v: 255 if v > 160 else 0))
        if report is not None:
            report.append(cut)
        if cut is not None:
            m = ImageChops.multiply(m, smooth.point(lambda v: int(255 * min(1., max(0., (v - cut + 3) / 6.)))))
    return m.filter(ImageFilter.GaussianBlur(1.6))  # soft


def sweat(size, seed):
    """Patchy value noise in 0..255: blotches of two sizes."""
    rnd = random.Random(seed)
    out = None
    for cells, weight in ((24, .62), (96, .38)):
        small = Image.new("L", (cells, cells))
        small.putdata([rnd.randrange(256) for _ in range(cells * cells)])
        big = small.resize(size, Image.BICUBIC)
        out = big if out is None else Image.blend(out, big, weight)
    out = out.point(lambda v: max(0, min(255, int((v - 128) * 2.1 + 128))))  # the blend flattens it: stretch back
    return out.filter(ImageFilter.GaussianBlur(2.5))  # no corners from the small grid


def process(folder, key):
    d = pathlib.Path(folder) / key
    ms_path = d / f"{key}_metal_smooth.png"
    ms = Image.open(ms_path)
    if ms.info.get(MARK):
        print(key, "already done")
        return
    albedo = Image.open(d / f"{key}_albedo.png").convert("RGB")
    if albedo.size != ms.size:
        albedo = albedo.resize(ms.size, Image.BICUBIC)
    r, g, b, a = ms.convert("RGBA").split()
    cuts = []
    mask = skin_mask(albedo, a, cuts)
    noise = sweat(ms.size, sum(map(ord, key)))
    target = noise.point(lambda v: int(255 * (LOW + (HIGH - LOW) * v / 255.)))
    # never less glossy than the paint was
    target = ImageChops.lighter(target, a)
    a2 = Image.composite(target, a, mask)
    info = PngInfo()
    info.add_text(MARK, "1")
    Image.merge("RGBA", (r, g, b, a2)).save(ms_path, pnginfo=info, optimize=True)
    cover = sum(i * n for i, n in enumerate(mask.histogram())) / (255. * ms.size[0] * ms.size[1])
    print(key, ms.size, "skin %.2f of the map" % cover, "" if cuts[0] is None else "(paint under %.2f smoothness is cloth or hair)" % (cuts[0] / 255.))


if __name__ == "__main__":
    folder = sys.argv[1]
    for k in sys.argv[2:]:
        process(folder, k)
