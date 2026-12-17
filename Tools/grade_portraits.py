"""Build 005 fix: colour-grade the fighter portraits (Babylon renders were pale, flat and overexposed).
Python 3 + Pillow. Usage: python grade_portraits.py <in dir> <out dir>   (in-place is allowed: same dir twice)

Per portrait (RGBA cut-outs, alpha untouched):
  1. exposure: only overexposed portraits come down (dark skin tones are never brightened)
  2. tone curve: deeper shadows, mids slightly down, highlights rolled off so pale skin keeps its colour
  3. warmer white balance (R up, B down) and vibrance (dull colours gain most, rich skin tones barely move)
  4. local contrast ("clarity", large-radius unsharp) and fine sharpening, only inside the silhouette (no edge halos)
  5. key light: a soft fall-off from the face (upper centre) to darker lower corners
"""
import sys, pathlib, site
sys.path.append(site.getusersitepackages())
from PIL import Image, ImageFilter, ImageChops

CURVE = [(0, 0), (.08, .04), (.25, .18), (.5, .45), (.75, .70), (.9, .82), (1, .9)]
GAIN = (1.03, 1.0, .93)         # R, G, B white balance
VIBRANCE = .4
TARGET = .6                     # mean luminance above which a portrait is pulled down

def curve(x):
    for (x0, y0), (x1, y1) in zip(CURVE, CURVE[1:]):
        if x <= x1:
            t = (x - x0) / (x1 - x0); t = t * t * (3 - 2 * t) * .35 + t * .65   # gentle smoothing between points
            return y0 + (y1 - y0) * t
    return CURVE[-1][1]

def lut(gain):
    return [max(0, min(255, round(255 * curve(min(1.0, i / 255 * gain))))) for i in range(256)]

def exposure(rgb, a):
    """Mean luminance of the opaque pixels; > TARGET means overexposed."""
    lum, n = 0.0, 0
    for (r, g, b), al in zip(rgb.getdata(), a.getdata()):
        if al > 200: lum += (.2126 * r + .7152 * g + .0722 * b) / 255; n += 1
    mean = lum / max(1, n)
    return max(.86, TARGET / mean) if mean > TARGET else 1.0

def vibrance(rgb):
    h, s, v = rgb.convert("HSV").split()
    s = s.point(lambda x: min(255, round(x * (1 + VIBRANCE * (1 - x / 255)))))
    return Image.merge("HSV", (h, s, v)).convert("RGB")

def light(size):
    w, h = size
    g = Image.new("L", (w, h))
    px = g.load()
    for y in range(h):
        for x in range(w):
            dx = (x - w * .5) / (w * .62); dy = (y - h * .3) / (h * .95)
            d = (dx * dx + dy * dy) ** .5
            px[x, y] = max(0, min(255, round(255 * (1.04 - .40 * min(1.0, d) ** 1.5))))
    return g

def grade(src, dst):
    im = Image.open(src).convert("RGBA")
    r, g, b, a = im.split()
    e = exposure(Image.merge("RGB", (r, g, b)), a)
    rgb = Image.merge("RGB", [r.point(lut(GAIN[0] * e)), g.point(lut(GAIN[1] * e)), b.point(lut(GAIN[2] * e))])
    rgb = vibrance(rgb)
    sharp = rgb.filter(ImageFilter.UnsharpMask(radius=14, percent=45, threshold=2)).filter(ImageFilter.UnsharpMask(radius=1.1, percent=65, threshold=1))
    inner = a.filter(ImageFilter.MinFilter(9)).filter(ImageFilter.GaussianBlur(3))   # filters stay away from the cut-out edge
    rgb = Image.composite(sharp, rgb, inner)
    lit = light(rgb.size)
    rgb = Image.merge("RGB", [ImageChops.multiply(c, lit) for c in rgb.split()])
    out = Image.merge("RGBA", (*rgb.split(), a))
    out.save(dst, optimize=True)

if __name__ == "__main__":
    src, dst = pathlib.Path(sys.argv[1]), pathlib.Path(sys.argv[2])
    dst.mkdir(parents=True, exist_ok=True)
    files = sorted(src.glob("*.png"))
    for f in files: grade(f, dst / f.name)
    print("graded", len(files), "portraits")
