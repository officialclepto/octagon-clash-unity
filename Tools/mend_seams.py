"""Build 007: mends the texture seams of the fighter models (the roster, the created-fighter bodies and the ring card girl), in Blender 4.2.

blender -b --factory-startup --python Tools/mend_seams.py -- <body.fbx> <body folder> <body> [out folder]

The models came with four faults along the edges of their texture islands, which drew crease lines and hard-edged patches over
foreheads, noses, ears, arms and backs:
 - the mesh: every island got its own vertex normals, up to 90 degrees apart at one spot. OctagonArtPipeline.SmoothSeams joins
   them when Unity imports the body; smooth_seams() below is the same sum, so that the light map is fitted to it;
 - <body>_normal.png does not agree across an edge: the same spot of skin faces two ways depending on which island draws it. The
   outermost texels take the value from further in, then both sides are bent to their average and the correction fades out over
   the next REACH texels. Real creases (hems, gloves) stay;
 - <body>_metal_smooth.png has bright outlines: the last texels of an island take the values from further in;
 - <body>_albedo.png has black right up to the islands: the islands get a 12 texel margin of their own colour.
Run it once on the converted textures (Tools/glb_textures.py).
"""
import bpy, sys, math
import numpy as np
a = sys.argv[sys.argv.index("--") + 1:]
fbx, folder, body_key = a[0], a[1].rstrip("/\\"), a[2]
out = a[3].rstrip("/\\") if len(a) > 3 else folder
REACH = 18
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=fbx)
me = next(o for o in bpy.data.objects if o.type == 'MESH').data
me.calc_loop_triangles()
L = len(me.loops)
def per_loop(attr, k):
    v = np.zeros(L * k, np.float32); me.loops.foreach_get(attr, v); return v.reshape(L, k) if k > 1 else v
LIMIT = math.cos(math.radians(100))
def smooth_seams():
    """Vertices that share a spot get one normal: the angle-weighted sum of all faces there. Sides more than 100 degrees apart
    (a hem, the rim of a glove) stay apart. Returns how many corners moved and by how much."""
    vid = np.zeros(L, np.int32); me.loops.foreach_get("vertex_index", vid)
    p = np.zeros(len(me.vertices) * 3, np.float32); me.vertices.foreach_get("co", p); p = p.reshape(-1, 3)
    old = np.zeros(L * 3, np.float32); me.corner_normals.foreach_get("vector", old); old = old.reshape(-1, 3)
    tri = np.array([t.loops[:] for t in me.loop_triangles]); c = p[vid[tri]]
    e = [c[:, (k + 1) % 3] - c[:, k] for k in range(3)]
    face = np.cross(e[0], -e[2]); face /= np.maximum(np.linalg.norm(face, axis=1, keepdims=True), 1e-20)
    total = np.zeros((len(p), 3)); own = np.zeros((len(p), 3)); np.add.at(own, vid, old)
    for k in range(3):
        x, y = e[k], -e[(k + 2) % 3]
        a = np.arccos(np.clip((x * y).sum(1) / np.maximum(np.linalg.norm(x, axis=1) * np.linalg.norm(y, axis=1), 1e-20), -1, 1))
        np.add.at(total, vid[tri[:, k]], face * a[:, None])
    own /= np.maximum(np.linalg.norm(own, axis=1, keepdims=True), 1e-9)
    _, spot = np.unique(np.round(p / max(1e-9, np.ptp(p[:, 2])), 6), axis=0, return_inverse=True); spot = spot.reshape(-1)
    order = np.argsort(spot, kind="stable"); cut = np.flatnonzero(np.diff(spot[order])) + 1
    new = own.copy()
    for g in np.split(order, cut):
        if len(g) < 2: continue
        m = (own[g] @ own[g].T > LIMIT).astype(float) @ total[g]; n = np.linalg.norm(m, axis=1, keepdims=True)
        new[g] = np.where(n > 1e-9, m / np.maximum(n, 1e-9), own[g])
    turn = np.degrees(np.arccos(np.clip((new * own).sum(1), -1, 1)))
    me.normals_split_custom_set(new[vid].tolist())
    return int((turn > 1).sum()), float(turn[turn > 1].mean()), float(turn.max())
moved = smooth_seams()
me.calc_loop_triangles(); me.calc_tangents()
uv = np.zeros(L * 2, np.float32); me.uv_layers.active.data.foreach_get("uv", uv); uv = uv.reshape(-1, 2)
Nrm, Tan, Sgn = per_loop("normal", 3), per_loop("tangent", 3), per_loop("bitangent_sign", 1)
Vid = np.zeros(L, np.int32); me.loops.foreach_get("vertex_index", Vid)
co = np.zeros(len(me.vertices) * 3, np.float32); me.vertices.foreach_get("co", co); co = co.reshape(-1, 3)
_, where = np.unique(np.round(co / max(1e-9, np.ptp(co[:, 2])), 6), axis=0, return_inverse=True)   # vertices split by the converter meet again
Pos = where.reshape(-1)[Vid]
tris = np.array([t.loops[:] for t in me.loop_triangles]); tris = tris[~np.isnan(uv[tris]).any((1, 2))]
def load(name):
    i = bpy.data.images.load(f"{folder}/{body_key}_{name}.png"); i.colorspace_settings.name = 'Non-Color'; i.alpha_mode = 'CHANNEL_PACKED'
    w, h = i.size
    return np.array(i.pixels[:], np.float32).reshape(h, w, 4), i.depth
def save(name, px, depth):
    h, w = px.shape[:2]
    i = bpy.data.images.new(name, w, h, alpha=depth == 32); i.colorspace_settings.name = 'Non-Color'; i.alpha_mode = 'CHANNEL_PACKED'
    i.pixels = np.clip(px, 0, 1).ravel().tolist()
    s = bpy.context.scene.render.image_settings; s.file_format = 'PNG'; s.color_mode = 'RGBA' if depth == 32 else 'RGB'; s.color_depth = '8'
    i.filepath_raw = f"{out}/{body_key}_{name}.png"; i.file_format = 'PNG'; i.save()
normal, nd = load("normal"); N = normal.shape[0]
assert normal.shape[1] == N

# islands: triangles joined where they share an edge in the texture; seams: mesh edges whose two sides are apart in the texture
key = {}; pid = np.zeros(L, np.int64)
for i, (u, v) in enumerate(np.round(uv, 5)):
    pid[i] = key.setdefault((float(u), float(v)), len(key)) if not (math.isnan(u) or math.isnan(v)) else -1
edges, solid = {}, {}
for t, (x, y, z) in enumerate(tris):
    for p, q in ((x, y), (y, z), (z, x)):
        edges.setdefault((min(pid[p], pid[q]), max(pid[p], pid[q])), []).append((t, p, q))
        solid.setdefault((min(Pos[p], Pos[q]), max(Pos[p], Pos[q])), []).append((p, q) if Pos[p] <= Pos[q] else (q, p))
root = list(range(len(tris)))
def find(x):
    while root[x] != x: root[x] = root[root[x]]; x = root[x]
    return x
border = []
for e in edges.values():
    if len(e) == 1: border.append(e[0][1:])
    for o in e[1:]: root[find(o[0])] = find(e[0][0])
seams = [(e[0], e[1]) for e in solid.values() if len(e) == 2 and pid[e[0][0]] != pid[e[1][0]] or len(e) == 2 and pid[e[0][1]] != pid[e[1][1]]]
label = np.zeros((N, N), np.int32)
names = {}
for t, tri in enumerate(tris):
    c = uv[tri]; c = (c - np.floor(c.mean(0))) * N
    x0, y0 = np.floor(c.min(0)).astype(int); x1, y1 = np.ceil(c.max(0)).astype(int)
    gx, gy = np.meshgrid(np.arange(x0, x1 + 1) + .5, np.arange(y0, y1 + 1) + .5)
    d = (c[1][1] - c[2][1]) * (c[0][0] - c[2][0]) + (c[2][0] - c[1][0]) * (c[0][1] - c[2][1])
    if abs(d) < 1e-9: continue
    l0 = ((c[1][1] - c[2][1]) * (gx - c[2][0]) + (c[2][0] - c[1][0]) * (gy - c[2][1])) / d
    l1 = ((c[2][1] - c[0][1]) * (gx - c[2][0]) + (c[0][0] - c[2][0]) * (gy - c[2][1])) / d
    ys, xs = np.nonzero((l0 >= 0) & (l1 >= 0) & (1 - l0 - l1 >= 0))
    label[(ys + y0) % N, (xs + x0) % N] = names.setdefault(find(t), len(names) + 1)
line = np.zeros((N, N), bool)
for p, q in border:
    n = max(2, int(np.abs(uv[p] - uv[q]).max() * N * 2) + 1)
    s = uv[p] + (uv[q] - uv[p]) * np.linspace(0, 1, n)[:, None]
    line[np.floor(s[:, 1] * N).astype(int) % N, np.floor(s[:, 0] * N).astype(int) % N] = True
NEAR = ((1, 0), (-1, 0), (0, 1), (0, -1)); ALL = NEAR + ((1, 1), (1, -1), (-1, 1), (-1, -1))
dist = np.where(line, 0, 99); reach = line.copy()
for r in range(1, REACH + 4):                            # texels from the nearest island edge (octagonal distance)
    g = reach.copy()
    for s in (ALL if r % 2 else NEAR): g |= np.roll(reach, s, (0, 1))
    dist[g & ~reach] = r; reach = g

def refill(px, inner, margin):
    """Texels nearer than `inner` to an island edge, and a margin outside, take the colour from further inside their island."""
    px = px.copy(); good = (label > 0) & (dist >= inner); lab = np.where(good, label, 0)
    small = (label > 0) & ~np.isin(label, np.unique(label[good])); good |= small; lab[small] = label[small]   # slivers keep theirs
    for _ in range(inner + margin + 2):
        s = np.zeros_like(px); c = np.zeros((N, N), np.float32); nl = np.zeros_like(lab)
        for d in ALL:
            l = np.roll(lab, d, (0, 1)); ok = (l > 0) & ((label == 0) | (l == label)) & (lab == 0)
            s += np.where(ok[..., None], np.roll(px, d, (0, 1)), 0); c += ok; nl = np.where(ok, l, nl)
        new = (c > 0) & (lab == 0)
        px[new] = s[new] / c[new][:, None]; lab[new] = nl[new]
    return px

unit = lambda v: v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-6)
def steps(side): return max(2, int(np.abs(uv[side[0]] - uv[side[1]]).max() * N * 2) + 1)
def samples(side, n):
    """n points along a seam on one side: texel indices and the tangent frame there."""
    p, q = side; k = np.linspace(0, 1, n)[:, None]
    u = uv[p] + (uv[q] - uv[p]) * k
    nn = unit(Nrm[p] + (Nrm[q] - Nrm[p]) * k); tt = Tan[p] + (Tan[q] - Tan[p]) * k
    return np.floor(u[:, 1] * N).astype(int) % N, np.floor(u[:, 0] * N).astype(int) % N, nn, tt, np.cross(nn, tt) * Sgn[p]
pairs = []
for A, B in seams:
    m = max(steps(A), steps(B)); one, two = samples(A, m), samples(B, m)
    if float((one[2] * two[2]).sum(-1).min()) >= .94: pairs.append((one, two))          # the others are real creases in the mesh
one, two = ([np.concatenate([p[side][k] for p in pairs]) for k in range(5)] for side in (0, 1))
def mismatch(n):
    """How far the two sides of the smooth seams disagree about which way the skin faces (degrees), and the corrections to their average."""
    fix = np.zeros((N, N, 3), np.float32); hits = np.zeros((N, N), np.float32); world = []
    for y, x, nn, tt, bt in (one, two): v = n[y, x]; world.append(unit(tt * v[:, :1] + bt * v[:, 1:2] + nn * v[:, 2:]))
    mid = unit(world[0] + world[1])
    for y, x, nn, tt, bt in (one, two):
        want = unit(np.stack([(mid * unit(tt)).sum(-1), (mid * unit(bt)).sum(-1), (mid * nn).sum(-1)], -1))
        np.add.at(fix, (y, x), want - n[y, x]); np.add.at(hits, (y, x), 1)
    return float(np.degrees(np.arccos(np.clip((world[0] * world[1]).sum(-1), -1, 1))).mean()), fix / np.maximum(hits, 1)[..., None], hits > 0

raw = normal[..., :3] * 2 - 1
n = unit(refill(normal, 2, 12)[..., :3] * 2 - 1)
first, cleaned = mismatch(unit(raw))[0], mismatch(n)[0]
inside = (label > 0) & (dist <= REACH)                          # the correction relaxes to nothing REACH texels in
for _ in range(3):
    _, fix, held = mismatch(n)
    ys, xs = np.nonzero(inside & ~held); flat = ys * N + xs
    near = [((ys + dy) % N) * N + (xs + dx) % N for dy, dx in NEAR]
    same = [(label.reshape(-1)[q] == label.reshape(-1)[flat]).astype(np.float32) for q in near]
    count = np.maximum(sum(same), 1)[:, None]
    c = np.where(held[..., None], fix, 0).reshape(-1, 3)
    for _ in range(220): c[flat] = sum(c[q] * k[:, None] for q, k in zip(near, same)) / count
    c = c.reshape(N, N, 3); fade = np.clip(1 - dist / REACH, 0, 1)[..., None] ** .5
    n = unit(n + np.where((inside | held)[..., None], c * np.where(held[..., None], 1, fade), 0))
last = mismatch(n)[0]
px = np.concatenate([n * .5 + .5, np.ones((N, N, 1), np.float32)], -1)
normal[..., :3] = np.where(((label > 0) | line)[..., None], px, refill(px, 0, 12))[..., :3]
save("normal", normal, nd)
for name, inner in (("albedo", 1), ("metal_smooth", 3)):
    px, d = load(name)
    if px.shape[0] != N: raise SystemExit(f"{name} is {px.shape}, the normal map {N}")
    save(name, refill(px, inner, 12), d)
print("MENDED", body_key, "islands", len(names), "seams", len(seams), "| corners smoothed %d, by %.0f degrees (most %.0f)" % moved, "| disagreement across the smooth seams: %.1f as delivered, %.1f without the outer texels, %.1f mended" % (first, cleaned, last))
