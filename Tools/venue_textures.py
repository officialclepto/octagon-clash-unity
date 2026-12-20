"""Venue textures for Build 007: extract the PBR maps of the owner's Meshy arena and cage GLBs, take the third-party
logos off the arena (the source image was of a UFC event) and print the owner's own art in their place.

python -I Tools/venue_textures.py <arena.glb> <cage.glb> <owner UI art dir> <out dir> [preview.png]

Writes arena_albedo.jpg (2048), arena_normal.png (1024), arena_metal_smooth.png (1024) and the same for cage_*.
Logo boxes are atlas pixels of the 4096 base colour map. up/right are the atlas directions of world up and of the
viewer's right when facing the panel, measured from the mesh's UV/position derivatives (Blender, area weighted).
"""
import io, json, struct, sys, os
from PIL import Image, ImageDraw

LOGOS = [  # name, erase box, art (None = erase only), up, right
    ("wide screen 1", (856, 1443, 979, 1499), "board", (0.014, -1.0), (1.0, 0.015)),
    ("wide screen 2, cut by a uv seam", (1724, 1540, 1822, 1608), None, (-0.009, -1.0), (1.0, -0.011)),
    ("blue/red stage screen", (682, 1985, 881, 2067), "board", (-0.001, 1.0), (-1.0, -0.002)),
    ("barrier panel 1", (2749, 1453, 2802, 1561), "board", (1.0, -0.002), (0.002, 1.0)),
    ("barrier panel 2", (2678, 1887, 2733, 2011), "board", (1.0, 0.0), (0.0, 1.0)),
    ("barrier panel 3", (31, 3125, 96, 3265), "board", (-1.0, -0.024), (0.024, -1.0)),
    ("barrier panel 4", (2703, 3311, 2758, 3421), "board", (-1.0, -0.019), (0.019, -1.0)),
    ("barrier panel 5, partial", (2322, 3848, 2394, 3928), None, (0.996, -0.087), (0.089, 0.996)),
    ("front barrier panel", (1645, 3977, 1783, 4047), "board", (-0.103, 0.995), (-0.995, -0.103)),
    ("stray fragment", (2040, 515, 2175, 572), None, (0, -1), (1, 0)),
]


def glb_maps(path):
    raw = open(path, "rb").read()
    n, = struct.unpack_from("<I", raw, 12)
    m = json.loads(raw[20:20 + n]); binoff = 20 + n + 8

    def img(ti):
        t = m["textures"][ti]; si = t.get("source")
        bv = m["bufferViews"][m["images"][si]["bufferView"]]
        o = binoff + bv.get("byteOffset", 0)
        return Image.open(io.BytesIO(raw[o:o + bv["byteLength"]]))

    mat = m["materials"][0]; pbr = mat["pbrMetallicRoughness"]
    return (img(pbr["baseColorTexture"]["index"]).convert("RGB"), img(mat["normalTexture"]["index"]).convert("RGB"),
            img(pbr["metallicRoughnessTexture"]["index"]).convert("RGB"))


def inpaint(im, box):
    """Fill box from its border: the mean of row-wise and column-wise linear interpolation (keeps gradients)."""
    x0, y0, x1, y1 = box; px = im.load()
    w, h = x1 - x0, y1 - y0
    left = [px[x0 - 1, y] for y in range(y0, y1)]; right = [px[x1, y] for y in range(y0, y1)]
    top = [px[x, y0 - 1] for x in range(x0, x1)]; bottom = [px[x, min(y1, im.height - 1)] for x in range(x0, x1)]
    for j in range(h):
        for i in range(w):
            u, v = (i + .5) / w, (j + .5) / h
            a = [left[j][c] * (1 - u) + right[j][c] * u for c in range(3)]
            b = [top[i][c] * (1 - v) + bottom[i][c] * v for c in range(3)]
            px[x0 + i, y0 + j] = tuple(int(round((a[c] + b[c]) * .5)) for c in range(3))


def paste(im, box, art, up, right):
    """Draw art (RGBA) centred in box, its x along `right` and its y (down) along -`up`, as large as fits."""
    x0, y0, x1, y1 = box
    rx, ry = right; ux, uy = up; dx, dy = -ux, -uy
    bw, bh = x1 - x0, y1 - y0
    # extents of the box along right / down (directions are close to the atlas axes)
    ext_r = abs(rx) * bw + abs(ry) * bh; ext_d = abs(dx) * bw + abs(dy) * bh
    aw, ah = art.size
    s = min(ext_r * 1.06 / aw, ext_d * 1.18 / ah)
    cx, cy = (x0 + x1) / 2, (y0 + y1) / 2
    # output pixel (X, Y) in the box region -> art pixel: solve [X-cx, Y-cy] = s*(i'*R + j'*D)
    det = rx * dy - ry * dx
    ia, ib = dy / (det * s), -dx / (det * s)
    ja, jb = -ry / (det * s), rx / (det * s)
    pad = 24
    rx0, ry0 = int(x0 - pad), int(y0 - pad)
    W, H = int(bw + 2 * pad), int(bh + 2 * pad)
    # i = ia*(X+rx0-cx) + ib*(Y+ry0-cy) + aw/2 ; j = ja*(...) + jb*(...) + ah/2
    ox, oy = rx0 - cx, ry0 - cy
    data = (ia, ib, ia * ox + ib * oy + aw / 2, ja, jb, ja * ox + jb * oy + ah / 2)
    layer = art.transform((W, H), Image.AFFINE, data, resample=Image.BICUBIC)
    region = im.crop((rx0, ry0, rx0 + W, ry0 + H)).convert("RGBA")
    region.alpha_composite(layer)
    im.paste(region.convert("RGB"), (rx0, ry0))


def flat(im, box, value):
    ImageDraw.Draw(im).rectangle(box, fill=value)


def median_ring(im, box, r=6):
    x0, y0, x1, y1 = box; px = im.load(); vals = []
    for x in range(x0 - r, x1 + r):
        for y in (y0 - r, y1 + r - 1):
            vals.append(px[x, y])
    for y in range(y0 - r, y1 + r):
        for x in (x0 - r, x1 + r - 1):
            vals.append(px[x, y])
    return tuple(sorted(v[c] for v in vals)[len(vals) // 2] for c in range(3))


def write(key, albedo, normal, mr, out):
    albedo.resize((2048, 2048), Image.LANCZOS).save(os.path.join(out, key + "_albedo.jpg"), quality=92, subsampling=0)
    normal.resize((1024, 1024), Image.LANCZOS).save(os.path.join(out, key + "_normal.png"), optimize=True)
    r, g, b = mr.resize((1024, 1024), Image.LANCZOS).split()
    smooth = g.point(lambda v: 255 - v)  # URP Lit: metallic in R, smoothness in A (glTF: G roughness, B metallic)
    Image.merge("RGBA", (b, b, b, smooth)).save(os.path.join(out, key + "_metal_smooth.png"), optimize=True)


def emission(albedo, out, key):
    """Glow map: the brightest parts of the baked albedo (screens, light strips, lit signage) keep their colour, the
    rest goes black. URP Lit adds it on top of the lit surface, so the screens read as lit in any light."""
    small = albedo.convert("RGB").resize((1024, 1024), Image.LANCZOS)
    lum = small.convert("L")
    lo, hi = 115, 215
    mask = lum.point(lambda v: 0 if v <= lo else 255 if v >= hi else int(255 * ((v - lo) / (hi - lo)) ** 2 * (3 - 2 * (v - lo) / (hi - lo))))
    black = Image.new("RGB", small.size, (0, 0, 0))
    Image.composite(small, black, mask).save(os.path.join(out, key + "_emission.jpg"), quality=90, subsampling=0)


def main():
    arena, cage, art_dir, out = sys.argv[1:5]
    os.makedirs(out, exist_ok=True)
    board = Image.open(os.path.join(art_dir, "board.png")).convert("RGBA")
    a, n, mr = glb_maps(arena)
    before = a.copy()
    for name, box, art, up, right in LOGOS:
        inpaint(a, box)
        for m in (n, mr):  # the maps differ in size (4096 / 2048): scale the atlas box
            k = m.width / 4096
            b = tuple(int(round(v * k)) for v in box)
            flat(m, b, median_ring(m, b, max(2, int(6 * k))))
        if art == "board": paste(a, box, board, up, right)
        print("logo:", name, box, "->", art or "erased")
    write("arena", a, n, mr, out)
    emission(a, out, "arena")
    c, cn, cmr = glb_maps(cage)
    write("cage", c, cn, cmr, out)
    if len(sys.argv) > 5:  # before / after crops
        cw = 220; sheet = Image.new("RGB", (cw * len(LOGOS), cw * 2 + 14), (0, 0, 0)); dr = ImageDraw.Draw(sheet)
        for k, (name, box, art, up, right) in enumerate(LOGOS):
            x0, y0, x1, y1 = box; m = max(x1 - x0, y1 - y0) // 2 + 30; cx, cy = (x0 + x1) // 2, (y0 + y1) // 2
            crop = (cx - m, cy - m, cx + m, cy + m)
            sheet.paste(before.crop(crop).resize((cw, cw)), (k * cw, 14)); sheet.paste(a.crop(crop).resize((cw, cw)), (k * cw, cw + 14))
            dr.text((k * cw + 2, 1), name[:30], fill=(255, 220, 0))
        sheet.save(sys.argv[5])


if __name__ == "__main__":
    main()
