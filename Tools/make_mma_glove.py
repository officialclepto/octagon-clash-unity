# Build 008: an MMA glove, modelled in Blender by script, for FighterGloves.
#
# Build 009 replaced this glove with the owner's own model (Tools/fit_owner_glove.py); this script is kept for reference and is not used by the game.
#
#   "C:/Program Files/Blender Foundation/Blender 4.2/blender.exe" -b --factory-startup -P Tools/make_mma_glove.py -- <out.bytes> [preview.png]
#
# Glove space, in units of the wrist radius (the game scales it per fighter): +Z from the wrist toward the knuckles, +Y the back of
# the hand, +X the thumb side. The game mirrors X for the other hand. The front of the knuckles stays where the old fist's was
# (z 2.7), so FighterGloves.Ball and every reach measured against it still hold. The wrist cuff is still built in code.
#   leather  the hand inside (the palm panel), a padded knuckle pad over the back of the hand and round the knuckles, the thumb's
#            sleeve and the grip bar the fingertips close on
#   skin     the fingers curled out from under the pad and the free end of the thumb (drawn in the fighter's own skin colour)
#   stitch   the seams along the pad and across it behind the knuckles
#   patch    a tan panel on the back of Clepto's gloves, and on it
#   letters  "Cash" and "Out" in brush script, drawn here (no font), each word with its patch its own mesh, never mirrored
# Written as raw little-endian data (no FBX axis conversion): "OCGL", version, meshes (name, positions, normals, submeshes).
# Unity's and Blender's triangles both face where Cross(b - a, c - a) points, so the numbers go across unchanged. (Blender is
# right-handed and Unity left-handed, so the preview shows the glove's mirror image: the letters read backwards there.)
import bpy, bmesh, sys, os, math, struct
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = os.path.abspath(argv[0]) if argv else os.path.abspath("mma_glove.bytes")
PREVIEW = os.path.abspath(argv[1]) if len(argv) > 1 else None

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene

def material(name, rgb, rough):
    m = bpy.data.materials.new(name)
    m.diffuse_color = (*rgb, 1.0); m.roughness = rough
    return m

M_LEATHER = material("leather", (.035, .035, .04), .35)
M_SKIN = material("skin", (.80, .58, .45), .6)
M_STITCH = material("stitch", (.70, .70, .68), .8)
M_LETTER = material("letters", (.93, .91, .86), .5)

def sp(c, e):
    return math.copysign(abs(c) ** e, c)

def new_object(name, bm, mat, recalc=True):
    if recalc: bmesh.ops.recalc_face_normals(bm, faces=bm.faces)  # (an open sheet keeps the faces it was given)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me); bm.free()
    for p in me.polygons: p.use_smooth = True
    ob = bpy.data.objects.new(name, me)
    scene.collection.objects.link(ob)
    ob.data.materials.append(mat)
    return ob

def sweep(name, centres, frames, sections, mat, around, close_start=True, close_end=True):
    """A closed tube: at every station a ring of (u, v) section points laid out in that station's frame (u axis, v axis)."""
    bm = bmesh.new()
    rings = []
    for c, (U, V), sec in zip(centres, frames, sections):
        rings.append([bm.verts.new(c + U * u + V * v) for (u, v) in sec])
    for i in range(len(rings) - 1):
        a, b = rings[i], rings[i + 1]
        for k in range(around):
            bm.faces.new((a[k], a[(k + 1) % around], b[(k + 1) % around], b[k]))
    for idx, flag in ((0, close_start), (len(rings) - 1, close_end)):
        if flag:
            ring = rings[idx]
            mid = bm.verts.new(sum((v.co for v in ring), Vector()) / around)
            for k in range(around):
                bm.faces.new((ring[k], ring[(k + 1) % around], mid))
    return new_object(name, bm, mat)

def tube(name, pts, radii, mat, around=8, caps=True):
    """A round tube through pts with a radius per point, parallel-transport frames, domed ends."""
    n = len(pts)
    tangents = [(pts[min(n - 1, i + 1)] - pts[max(0, i - 1)]).normalized() for i in range(n)]
    ref = Vector((0, 1, 0)) if abs(tangents[0].y) < .9 else Vector((1, 0, 0))
    u = tangents[0].cross(ref).normalized()
    ring = [(math.cos(2 * math.pi * k / around), math.sin(2 * math.pi * k / around)) for k in range(around)]
    centres, frames, sections = [], [], []
    for i in range(n):
        t = tangents[i]
        u = (u - t * u.dot(t)).normalized()
        centres.append(pts[i]); frames.append((u.copy(), t.cross(u))); sections.append([(x * radii[i], y * radii[i]) for x, y in ring])
    if caps:  # a short dome at each end
        t0, t1 = tangents[0], tangents[-1]
        for f in (.85, .50):
            back = f * f
            centres.insert(0, pts[0] - t0 * radii[0] * math.sqrt(1 - f * f)); frames.insert(0, frames[0]); sections.insert(0, [(x * radii[0] * f, y * radii[0] * f) for x, y in ring])
            centres.append(pts[-1] + t1 * radii[-1] * math.sqrt(1 - f * f)); frames.append(frames[-1]); sections.append([(x * radii[-1] * f, y * radii[-1] * f) for x, y in ring])
    return sweep(name, centres, frames, sections, mat, around, caps, caps)

def bezier(p0, p1, p2, p3, n):
    out = []
    for i in range(n + 1):
        t = i / n; s = 1 - t
        out.append(p0 * s * s * s + p1 * 3 * s * s * t + p2 * 3 * s * t * t + p3 * t * t * t)
    return out

X = Vector((1, 0, 0))

# ------------------------------------------------------------------ the hand inside (the glove's palm panel), wrist to knuckles
# stations along z: (z, half width, palm y, back y); each ring a rounded rectangle
HAND = [(-.05, .80, -.50, .40), (.30, .92, -.60, .44), (.80, 1.02, -.68, .48), (1.30, 1.08, -.70, .52), (1.70, 1.10, -.66, .52),
        (1.95, 1.02, -.52, .44), (2.06, .86, -.36, .32)]
AROUND = 20
centres, frames, sections = [], [], []
for z, w, yp, yb in HAND:
    yc, h = (yb + yp) / 2, (yb - yp) / 2
    centres.append(Vector((0, yc, z))); frames.append((X, Vector((0, 1, 0))))
    sections.append([(w * sp(math.cos(2 * math.pi * k / AROUND), .45), h * sp(math.sin(2 * math.pi * k / AROUND), .45)) for k in range(AROUND)])
sweep("hand", centres, frames, sections, M_LEATHER, AROUND)

# ------------------------------------------------------------------ the knuckle pad
# its inner face lies on the back of the hand, then turns down round the knuckles; at each station a padded section, flat inside
# and domed outside, as wide as the hand and a little more over the knuckles: (inner y, z, outward normal y, z, thickness, half width)
path = []
for i in range(7):
    z = -.05 + 1.75 * i / 6
    path.append((.46 + .06 * (z / 1.7), z, 1.0, 0.0, .30 + .08 * (i / 6), 1.02 + .14 * (i / 6)))
ARC_C, ARC_R, ARC_DEG, ARC_N = (.04, 1.70), .48, 128, 10
for i in range(1, ARC_N + 1):
    a = math.radians(90 - ARC_DEG * i / ARC_N)  # from straight up, round the front, to well below level
    ny, nz = math.sin(a), math.cos(a)
    k = min(1.0, i / 4)
    path.append((ARC_C[0] + ARC_R * ny, ARC_C[1] + ARC_R * nz, ny, nz, .38 + .14 * k - .08 * max(0, (i - 8) / 2), 1.18 + .08 * k))
PAD_AROUND = 24
def pad_section(t, w, squash=1.0, narrow=1.0):
    sec = []
    for k in range(PAD_AROUND):
        ph = 2 * math.pi * k / PAD_AROUND
        u, v = sp(math.cos(ph), .36), math.sin(ph)
        v = sp(v, .48) if v > 0 else sp(v, .30)  # domed outside, flat inside; full at the corners, where a hook lands
        dome = .10 * t * (1 - u * u) if v > 0 else 0
        sec.append((w * u * narrow, ((t / 2) * v + dome) * squash))
    return sec
centres, frames, sections = [], [], []
for (y, z, ny, nz, t, w) in path:
    N = Vector((0, ny, nz))
    centres.append(Vector((0, y, z)) + N * (t / 2)); frames.append((X, N)); sections.append(pad_section(t, w))
# a rounded lip at the front: two more stations on along the path, thinner and narrower
(y, z, ny, nz, t, w) = path[-1]
N = Vector((0, ny, nz)); T = Vector((0, nz, -ny))  # onward round the arc: down and back toward the palm
for f, s, nw in ((.06, .72, .98), (.10, .32, .93)):
    centres.append(Vector((0, y, z)) + N * (t / 2) + T * f); frames.append((X, N)); sections.append(pad_section(t, w, s, nw))
# and the back end tucks into the cuff
(y, z, ny, nz, t, w) = path[0]
centres.insert(0, Vector((0, y, z - .08)) + Vector((0, t / 2, 0))); frames.insert(0, (X, Vector((0, 1, 0)))); sections.insert(0, pad_section(t, w, .5, .95))
pad = sweep("pad", centres, frames, sections, M_LEATHER, PAD_AROUND)

# ------------------------------------------------------------------ fingers, curled out from under the pad's lip into the palm
FINGERS = [(.80, .265, 1.00), (.27, .275, 1.03), (-.26, .26, .99), (-.76, .225, .90)]  # (x, radius, reach): the index by the thumb
for n, (x, r, k) in enumerate(FINGERS):
    knuckle = Vector((x, .30, 1.90))
    pip = Vector((x, -.60 * k, 2.10 + .02 * k))
    dip = Vector((x * .98, -.90 * k, 1.68))
    tip = Vector((x * .96, -.64 * k, 1.36 + .06 * (1 - k)))
    first = bezier(knuckle, knuckle + Vector((0, -.40, .24)), pip + Vector((0, .22, .10)), pip, 6)
    pts = [p for p in first if p.y < -.10][:-1]  # from just under the lip (the rest is inside the pad)
    pts += bezier(pip, pip + Vector((0, -.18, -.08)), dip + Vector((0, .06, .20)), dip, 3)[:-1]
    pts += bezier(dip, dip + Vector((0, -.05, -.16)), tip + Vector((0, -.16, .04)), tip, 3)
    radii = [r * (1.0 - .20 * (i / (len(pts) - 1)) ** 1.5) for i in range(len(pts))]
    tube(f"finger{n}", pts, radii, M_SKIN, around=10)

# ------------------------------------------------------------------ the thumb: from the side of the hand across the curled fingers
tb = bezier(Vector((1.00, -.22, .45)), Vector((1.30, -.45, 1.00)), Vector((1.20, -1.00, 1.55)), Vector((.95, -1.04, 1.80)), 5)
tb += bezier(Vector((.95, -1.04, 1.80)), Vector((.80, -1.07, 1.96)), Vector((.55, -1.06, 2.06)), Vector((.36, -1.02, 2.08)), 3)[1:]
tube("thumb", tb, [.34 - .09 * (i / (len(tb) - 1)) for i in range(len(tb))], M_SKIN, around=10)
# its leather sleeve over the base, open ends flush with the thumb (domed ends cut ragged edges into it)
tube("thumbsleeve", tb[0:5], [.33, .39, .39, .37, .29], M_LEATHER, around=10, caps=False)

# ------------------------------------------------------------------ the grip bar the fingertips close on
tube("gripbar", [Vector((-.80, -.70, 1.30)), Vector((.05, -.76, 1.36)), Vector((.78, -.70, 1.30))], [.17, .18, .17], M_LEATHER, around=8)

# ------------------------------------------------------------------ seams
dg = bpy.context.evaluated_depsgraph_get()
tree = BVHTree.FromObject(pad.evaluated_get(dg), dg)

def on_pad(x, j, lift):
    """The point on the pad's outer face over the inner path at fractional station j, at x."""
    j0 = int(min(len(path) - 2, max(0, math.floor(j)))); f = j - j0
    lerp = [path[j0][q] * (1 - f) + path[j0 + 1][q] * f for q in range(4)]
    N = Vector((0, lerp[2], lerp[3])).normalized()
    hit = tree.ray_cast(Vector((x, lerp[0], lerp[1])) + N * 2.0, -N)
    return None if hit[0] is None else hit[0] + hit[1] * lift

def dashes(name, pts, radius=.022):
    pts = [p for p in pts if p is not None]
    for k in range(0, len(pts) - 1, 2):
        a, b = pts[k], pts[k + 1]
        tube(f"{name}_{k}", [a, a + (b - a) * .45, a + (b - a) * .9], [radius] * 3, M_STITCH, around=4, caps=False)

J = len(path) - 1
for side in (-1, 1):
    dashes(f"seam{side}", [on_pad(side * .86 * (1.02 + .14 * min(1, j / 24)), j / 4, .010) for j in range(0, J * 4 - 1)])
dashes("seamx", [on_pad(-.95 + 1.9 * i / 21, 6.7, .010) for i in range(22)])

# ------------------------------------------------------------------ Cash and Out: brush script on a tan patch, as on Clepto's own gloves
# Drawn here (no font): strokes through control points in a box with the baseline at 0, the x-height at .5 and the capitals at 1,
# made smooth by a Catmull-Rom curve, heavy on the downstrokes like a brush. Like the gloves in his photo the word runs along the back
# of the hand from the wrist to the knuckles, the tops of the letters toward -X: with the fists up in a guard it reads from the bottom
# up, on both hands (-X is the thumb of the right glove, which is mirrored, and the little finger of the left).
SLANT = .18
def _slant(strokes): return [[(x + y * SLANT, y) for (x, y) in st] for st in strokes]
SCRIPT = {
    "Cash": (2.35, _slant([
        [(0.58, 0.82), (0.52, 0.96), (0.33, 0.99), (0.14, 0.82), (0.04, 0.52), (0.07, 0.20), (0.22, 0.02), (0.45, 0.02), (0.64, 0.16), (0.82, 0.38)],
        [(1.02, 0.42), (0.90, 0.49), (0.78, 0.40), (0.73, 0.20), (0.79, 0.04), (0.92, 0.03), (1.02, 0.17), (1.07, 0.40), (1.09, 0.49),
         (1.06, 0.25), (1.07, 0.05), (1.16, 0.02), (1.27, 0.12)],
        [(1.27, 0.12), (1.38, 0.38), (1.45, 0.52), (1.43, 0.38), (1.52, 0.22), (1.53, 0.08), (1.45, 0.00), (1.35, 0.03), (1.40, 0.08),
         (1.55, 0.12), (1.68, 0.30)],
        [(1.68, 0.30), (1.80, 0.62), (1.86, 0.88), (1.82, 1.00), (1.74, 0.92), (1.70, 0.60), (1.67, 0.28), (1.65, 0.00)],
        [(1.67, 0.22), (1.76, 0.42), (1.88, 0.49), (1.97, 0.40), (1.98, 0.20), (1.99, 0.04), (2.07, 0.02), (2.16, 0.10)],
    ])),
    "Out": (1.90, _slant([
        [(0.50, 0.90), (0.36, 0.99), (0.17, 0.90), (0.05, 0.64), (0.04, 0.32), (0.16, 0.06), (0.38, -0.01), (0.60, 0.10), (0.72, 0.40),
         (0.71, 0.74), (0.58, 0.95), (0.42, 0.99), (0.30, 0.90), (0.36, 0.82), (0.56, 0.80), (0.76, 0.76), (0.92, 0.60)],
        [(0.92, 0.60), (0.94, 0.48), (0.92, 0.25), (0.93, 0.06), (1.02, 0.00), (1.12, 0.08), (1.20, 0.30), (1.24, 0.50), (1.23, 0.30),
         (1.23, 0.08), (1.30, 0.01), (1.40, 0.06)],
        [(1.40, 0.06), (1.50, 0.40), (1.56, 0.80), (1.54, 0.86), (1.50, 0.60), (1.48, 0.25), (1.50, 0.04), (1.60, 0.02), (1.70, 0.10)],
        [(1.36, 0.52), (1.50, 0.55), (1.70, 0.56)],
    ])),
}

def catmull(pts, per=5):
    """A smooth curve through every control point (uniform Catmull-Rom, the ends held)."""
    if len(pts) < 3:
        return [(pts[0][0] + (pts[-1][0] - pts[0][0]) * i / per, pts[0][1] + (pts[-1][1] - pts[0][1]) * i / per) for i in range(per + 1)]
    P = [pts[0]] + list(pts) + [pts[-1]]
    out = []
    for i in range(1, len(P) - 2):
        p0, p1, p2, p3 = P[i - 1], P[i], P[i + 1], P[i + 2]
        for k in range(per):
            t = k / per; t2, t3 = t * t, t * t * t
            out.append(tuple(.5 * (2 * p1[q] + (p2[q] - p0[q]) * t + (2 * p0[q] - 5 * p1[q] + 4 * p2[q] - p3[q]) * t2 + (3 * p1[q] - p0[q] - 3 * p2[q] + p3[q]) * t3) for q in range(2)))
    out.append(pts[-1])
    return out

# the path's inner line measured along its length, so a letter keeps its shape where the back of the hand turns round the knuckles
_len = [0.0]
for i in range(1, len(path)):
    _len.append(_len[-1] + math.hypot(path[i][0] - path[i - 1][0], path[i][1] - path[i - 1][1]))
def station(s):
    """The fractional station at length s along the pad."""
    for i in range(1, len(_len)):
        if s <= _len[i] or i == len(_len) - 1:
            return i - 1 + max(0.0, min(1.0, (s - _len[i - 1]) / max(1e-6, _len[i] - _len[i - 1])))

M_PATCH = material("patch", (.70, .50, .36), .6)
M_LETTER.diffuse_color = (.04, .035, .035, 1)
TEXT_H = .78                    # the height of a capital, glove units (a wrist radius is 1)
TEXT_MID = (.18 + 2.06) / 2     # the middle of the lettering along the pad: from just clear of the cuff onto the top of the knuckle bend
PATCH_W, PATCH_LIFT, INK_LIFT = .56, .036, .040  # the patch stands clear of the seam's stitches (.032), sewn on over them

def script_word(word):
    """The tan patch and the word on it, along the back of the hand."""
    w, strokes = SCRIPT[word]
    s0 = TEXT_MID - w * TEXT_H / 2
    def at(u, v, lift):  # glyph (u along the word, v up the letter) to the pad: u along the length, the tops toward -X
        return on_pad(-(v - .48) * TEXT_H, station(s0 + u * TEXT_H), lift)
    # the patch: a rounded panel a little bigger than the word
    a0, a1 = s0 - .12, s0 + w * TEXT_H + .12
    rows, cols = 26, 9
    bm = bmesh.new()
    grid = []
    for r in range(rows + 1):
        t = r / rows
        f = max(0.0, 1 - abs(2 * t - 1) ** 4) ** .25
        row = []
        for c in range(cols + 1):
            x = (2 * c / cols - 1) * PATCH_W * max(f, .02)
            p = on_pad(x, station(a0 + (a1 - a0) * t), PATCH_LIFT)
            row.append(bm.verts.new(p) if p is not None else None)
        grid.append(row)
    for r in range(rows):
        for c in range(cols):
            q = [grid[r][c], grid[r][c + 1], grid[r + 1][c + 1], grid[r + 1][c]]
            if any(v is None for v in q): continue
            face = bm.faces.new(q)
            face.normal_update()
            mid = sum((v.co for v in q), Vector()) / 4
            jn = station(a0 + (a1 - a0) * (r + .5) / rows)
            j0 = int(min(len(path) - 2, math.floor(jn))); fr = jn - j0
            N = Vector((0, path[j0][2] * (1 - fr) + path[j0 + 1][2] * fr, path[j0][3] * (1 - fr) + path[j0 + 1][3] * fr))
            if face.normal.dot(N) < 0: face.normal_flip()
    obs = [new_object(f"{word}_patch", bm, M_PATCH, recalc=False)]
    # the strokes, heavy on the way down
    for k, st in enumerate(strokes):
        c = catmull(st)
        pts, radii = [], []
        for i, (u, v) in enumerate(c):
            a, b = c[max(0, i - 1)], c[min(len(c) - 1, i + 1)]
            dy, L = b[1] - a[1], math.hypot(b[0] - a[0], b[1] - a[1]) or 1.0
            p = at(u, v, INK_LIFT)
            if p is None: continue
            pts.append(p); radii.append(.078 * TEXT_H * (.62 + .55 * max(0.0, -dy / L)))
        if len(pts) > 1:
            obs.append(tube(f"{word}_{k}", pts, radii, M_LETTER, around=6, caps=True))
    return obs

cash = script_word("Cash")
out = script_word("Out")

# ------------------------------------------------------------------ export
def gather(objs):
    """Evaluated, triangulated geometry, welded by position and normal, a submesh per material."""
    order = ["leather", "skin", "stitch", "patch", "letters"]
    verts, normals, index = [], [], {}
    subs = {k: [] for k in order}
    for ob in objs:
        ev = ob.evaluated_get(dg)
        me = ev.to_mesh()
        me.calc_loop_triangles()
        mw = ob.matrix_world
        cn = me.corner_normals if hasattr(me, "corner_normals") else None
        name = ob.data.materials[0].name
        for tri in me.loop_triangles:
            ids = []
            for li in tri.loops:
                p = mw @ me.vertices[me.loops[li].vertex_index].co
                n = (mw.to_3x3() @ (cn[li].vector if cn is not None else me.loops[li].normal)).normalized()
                key = (round(p.x, 4), round(p.y, 4), round(p.z, 4), round(n.x, 2), round(n.y, 2), round(n.z, 2))
                if key not in index:
                    index[key] = len(verts); verts.append(p); normals.append(n)
                ids.append(index[key])
            subs[name].extend(ids)
        ev.to_mesh_clear()
    return verts, normals, [subs[k] for k in order if subs[k]], [k for k in order if subs[k]]

lettering = set(cash) | set(out)
meshes = [("fist", gather([o for o in scene.objects if o not in lettering])), ("letters_CASH", gather(cash)), ("letters_OUT", gather(out))]
os.makedirs(os.path.dirname(OUT), exist_ok=True)
with open(OUT, "wb") as f:
    f.write(b"OCGL"); f.write(struct.pack("<ii", 1, len(meshes)))
    for name, (v, n, subs, names) in meshes:
        nb = name.encode("utf-8"); f.write(struct.pack("<i", len(nb))); f.write(nb)
        f.write(struct.pack("<i", len(v)))
        for p in v: f.write(struct.pack("<fff", p.x, p.y, p.z))
        for q in n: f.write(struct.pack("<fff", q.x, q.y, q.z))
        f.write(struct.pack("<i", len(subs)))
        for s, sname in zip(subs, names):
            sb = sname.encode("utf-8"); f.write(struct.pack("<i", len(sb))); f.write(sb)
            f.write(struct.pack("<i", len(s))); f.write(struct.pack(f"<{len(s)}i", *s))
        print(f"MMAGLOVE {name}: {len(v)} vertices, {sum(len(s) for s in subs) // 3} triangles, parts {names}")
fv = meshes[0][1][0]
print("MMAGLOVE bounds", tuple(round(min(p[i] for p in fv), 3) for i in range(3)), "..", tuple(round(max(p[i] for p in fv), 3) for i in range(3)), "->", OUT)

# ------------------------------------------------------------------ previews: front, thumb side, top and from below
if PREVIEW:
    scene.render.engine = "BLENDER_WORKBENCH"
    scene.display.shading.light = "STUDIO"; scene.display.shading.color_type = "MATERIAL"
    scene.display.shading.show_specular_highlight = True
    scene.render.resolution_x = 480; scene.render.resolution_y = 480
    for ob in out: ob.hide_render = True  # one word at a time on the knuckles
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); scene.collection.objects.link(cam)
    cam.data.type = "ORTHO"; cam.data.ortho_scale = 4.4
    scene.camera = cam
    target = Vector((0, -.15, 1.35))
    shots = [("front", Vector((0, 0, 1)), Vector((0, 1, 0))), ("side", Vector((1, 0, 0)), Vector((0, 1, 0))),
             ("top", Vector((0, 1, .35)), Vector((0, 0, 1))), ("below", Vector((.35, -1, .6)), Vector((0, 0, 1)))]
    for tag, d, upv in shots:
        d = d.normalized()
        loc = target + d * 8
        fwd = -d; right = fwd.cross(upv).normalized(); up = right.cross(fwd).normalized()
        cam.matrix_world = Matrix(((right.x, up.x, -fwd.x, loc.x), (right.y, up.y, -fwd.y, loc.y), (right.z, up.z, -fwd.z, loc.z), (0, 0, 0, 1)))
        scene.render.filepath = PREVIEW.replace(".png", f"_{tag}.png")
        bpy.ops.render.render(write_still=True)
    print("MMAGLOVE preview done")
