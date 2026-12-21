"""Build 007 (Clepto added in Build 008): the owner's roster photos -> 4:5 portrait cards (head to waist, 400x500) and full-body pose cards (960 px tall),
both with feathered alpha edges. Writes <out dir>/Portraits/<id>.png and <out dir>/Poses/<id>.png.

python Tools/photo_cards.py <photo dir> <out dir> [preview.png]      (Python 3 + Pillow)

<photo dir>/<id>.jpg are the owner's photos (1125 x 2000, Shane's 947 x 2000), one per fighter id below. The numbers are
pixels in those photos: the face centre x, the top of the head and the waist. Ids without a photo in <photo dir> are skipped.
Clepto's photo was taken in a gym: Tools/photo_cutout.py first stands him on a studio backdrop like the others.
"""
import sys, os
from PIL import Image, ImageDraw
src, out = sys.argv[1], sys.argv[2]
P = {  # id: (face centre x, head top y, waist y)
    'tp':     (565, 95, 860),
    'ben':    (545, 70, 800),
    'joseph': (555, 90, 880),
    'shane':  (690, 160, 900),
    'justus': (545, 145, 880),
    'blake':  (490, 135, 930),
    'james':  (560, 135, 890),
    'hayden': (610, 105, 880),
    'clepto': (545, 115, 900),   # Build 008: the top of the cap
}
def smooth(t): t = max(0.0, min(1.0, t)); return t * t * (3 - 2 * t)
def feather(im, l, r, t, b):
    w, h = im.size
    mask = Image.new('L', (w, h))
    col = [smooth(min(x / (l * w), (w - 1 - x) / (r * w))) for x in range(w)]
    row = [smooth(min(y / (t * h), (h - 1 - y) / (b * h))) for y in range(h)]
    mask.putdata([int(255 * col[x] * row[y]) for y in range(h) for x in range(w)])
    im = im.convert('RGBA'); im.putalpha(mask); return im
os.makedirs(os.path.join(out, 'Portraits'), exist_ok=True); os.makedirs(os.path.join(out, 'Poses'), exist_ok=True)
cards = []
for pid, (fx, top, waist) in P.items():
    if not os.path.exists(os.path.join(src, pid + '.jpg')): continue
    im = Image.open(os.path.join(src, pid + '.jpg')).convert('RGB')
    W, H = im.size
    # portrait: head top 7% down, waist near the bottom; 4:5
    ch = int((waist - top) / .86); cw = int(ch * .8)
    y0 = int(top - .07 * ch); x0 = int(min(max(fx - cw / 2, 0), W - cw))
    y0 = max(0, y0)
    p = im.crop((x0, y0, x0 + cw, y0 + ch)).resize((400, 500), Image.LANCZOS)
    p = feather(p, .08, .08, .03, .20)
    p.save(os.path.join(out, 'Portraits', pid + '.png'), optimize=True)
    # full body: the whole photo at 960 px tall
    f = im.resize((int(W * 960 / H), 960), Image.LANCZOS)
    f = feather(f, .07, .07, .03, .05)
    f.save(os.path.join(out, 'Poses', pid + '.png'), optimize=True)
    cards.append((pid, p, f))
    print(pid, 'portrait crop', (x0, y0, x0 + cw, y0 + ch), 'pose', f.size)
if len(sys.argv) > 3:
    sheet = Image.new('RGB', (len(cards) * 200, 250 + 360 + 20), (32, 34, 40)); dr = ImageDraw.Draw(sheet)
    for i, (pid, p, f) in enumerate(cards):
        a = p.resize((200, 250)); sheet.paste(a, (i * 200, 14), a)
        b = f.resize((int(f.width * 360 / f.height), 360)); sheet.paste(b, (i * 200 + (200 - b.width) // 2, 270), b)
        dr.text((i * 200 + 3, 1), pid, fill=(255, 220, 0))
    sheet.save(sys.argv[3])
