"""Build 007 create-a-fighter scalps (Resources/Octagon/ScalpMaps), baked in Blender 4.2.

blender -b --factory-startup --python Tools/scalp_map.py -- <body> <body.fbx> <body_albedo.png> <out_dir> [size] [supersample]

<body>.png        which texels of the body's texture are scalp skin, and where on the head they are:
                  RGB = direction from the middle of the cranium (right, up, forward; *.5+.5), A = coverage. Ears, eyes and the
                  inside of the mouth are left out. Runtime/Presentation/FighterLook.cs tints the scalp under the hair with it,
                  which is what makes fades and hairlines soft.
<body>_shape.txt  how far the scalp is from that middle, every 10 degrees round the head and 5 degrees up it. The distance is
                  measured from the inside out, so hair goes behind the ears and not over them.
                  First line: middle of the cranium above and in front of the head joint, hips to head, top of the head (metres),
                  elevation of the hairline painted on the forehead (degrees).
                  Runtime/Presentation/FighterHair.cs builds the hair on it.
"""
import bpy, sys, math
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
argv = sys.argv[sys.argv.index("--") + 1:]
body_key, fbx, albedo_path, out_dir = argv[0], argv[1], argv[2], argv[3].rstrip("/\\")
M = int(argv[4]) if len(argv) > 4 else 1024
SS = int(argv[5]) if len(argv) > 5 else 3
N = M * SS
# the middle of the cranium above the head joint (model metres)
UP = {"cf_ath": .1281, "cf_lean": .1211, "cf_mid": .1163, "cf_heavy": .1319, "cf_fem": .1246}[body_key]
FWD = -.0040
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=fbx)
arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
body = next(o for o in bpy.data.objects if o.type == 'MESH')
def bone(n): return arm.matrix_world @ arm.data.bones.get("mixamorig:" + n).head_local
head, hips = bone("Head"), bone("Hips")
C = Vector((0, head.y - FWD, head.z + UP))             # the bodies face -Y in Blender; their right is -X
me = body.data
me.calc_loop_triangles()
uv = me.uv_layers.active.data
co = [body.matrix_world @ v.co for v in me.vertices]
tris = [tuple(t.vertices) for t in me.loop_triangles]
bvh = BVHTree.FromPolygons(co, tris)

# ---- the shape, from the inside out
COLS, ROWS, EL0 = 36, 25, -35
def ray(az, el):
    a, e = math.radians(az), math.radians(el)
    d = Vector((-math.sin(a) * math.cos(e), -math.cos(a) * math.cos(e), math.sin(e)))
    hit = bvh.ray_cast(C, d, .4)
    return hit[3] if hit[0] is not None else None
raw = np.array([[ray(c * 10, EL0 + r * 5) or np.nan for c in range(COLS)] for r in range(ROWS)])
missing = int(np.isnan(raw).sum())
raw = np.where(np.isnan(raw), np.nanmean(raw), raw)
pad = np.pad(raw, ((1, 1), (0, 0)), mode="edge")
g = (np.roll(pad, 1, 1) + 2 * pad + np.roll(pad, -1, 1)) / 4
smooth = (g[:-2] + 2 * g[1:-1] + g[2:]) / 4
shape = np.maximum(smooth, raw - .0006)                # rounder than the mesh, but the mesh never comes through
top = max(ray(0, 90), float(shape[-1].mean()) - .001)

# ---- the map
P = np.zeros((N, N, 3), np.float32); ok = np.zeros((N, N), np.float32); used = np.zeros((N, N), bool)
for tri, vi in zip(me.loop_triangles, tris):
    vs = np.array([co[i][:] for i in vi], np.float32)
    uvs = np.array([uv[l].uv[:] for l in tri.loops], np.float32) * N
    x0, y0 = np.floor(uvs.min(0)).astype(int); x1, y1 = np.ceil(uvs.max(0)).astype(int)
    x0, y0 = max(x0, 0), max(y0, 0); x1, y1 = min(x1, N - 1), min(y1, N - 1)
    if x1 < x0 or y1 < y0: continue
    gx, gy = np.meshgrid(np.arange(x0, x1 + 1) + .5, np.arange(y0, y1 + 1) + .5)
    a, b, c = uvs
    d = (b[1] - c[1]) * (a[0] - c[0]) + (c[0] - b[0]) * (a[1] - c[1])
    if abs(d) < 1e-9: continue
    l0 = ((b[1] - c[1]) * (gx - c[0]) + (c[0] - b[0]) * (gy - c[1])) / d
    l1 = ((c[1] - a[1]) * (gx - c[0]) + (a[0] - c[0]) * (gy - c[1])) / d
    l2 = 1 - l0 - l1
    inside = (l0 >= -.02) & (l1 >= -.02) & (l2 >= -.02)
    if not inside.any(): continue
    ys, xs = np.nonzero(inside)
    used[ys + y0, xs + x0] = True
    rel = vs - np.array(C[:], np.float32)
    if np.linalg.norm(rel, axis=1).max() > .21 or rel[:, 2].min() < -.11 or np.abs(rel[:, 0]).max() > .125: continue
    p = l0[..., None] * vs[0] + l1[..., None] * vs[1] + l2[..., None] * vs[2]
    P[ys + y0, xs + x0] = p[ys, xs] - np.array(C[:], np.float32)
    # scalp skin sees the middle of the head; an ear, a lid or a lip has another surface in between
    for y, x in zip(ys, xs):
        if (x + y) % 2: continue                        # every other sample is enough for a yes or no
        q = p[y, x]; v = C - Vector([float(t) for t in q]); dist = v.length; v.normalize()
        free = bvh.ray_cast(Vector([float(t) for t in q]) + v * .0015, v, dist - .004)[0] is None
        ok[y + y0, x + x0] = 1 if free else -1
length = np.linalg.norm(P, axis=2, keepdims=True)
D = np.where(length > 0, P / np.maximum(length, 1e-6), 0)
D = np.stack([-D[..., 0], D[..., 2], -D[..., 1]], -1)   # right, up, forward
def down(a): return a.reshape(M, SS, M, SS, *a.shape[2:]).sum((1, 3))
on = length[..., 0] > 0
cnt = down(on.astype(np.float32))
dirs = down(D * on[..., None])
yes, no = down((ok > 0).astype(np.float32)), down((ok < 0).astype(np.float32))
alpha = np.where(yes + no > 0, yes / np.maximum(yes + no, 1), 0)
known = cnt > 0
texel_used = down(used.astype(np.float32)) > 0
for _ in range(4):                                       # a margin round the islands, never into another part of the body
    s = np.zeros_like(dirs); t = np.zeros_like(cnt); u = np.zeros_like(alpha)
    for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (1, -1), (-1, 1), (-1, -1)):
        k = np.roll(known, (dy, dx), (0, 1))
        s += np.roll(np.where(known[..., None], dirs / np.maximum(cnt, 1)[..., None], 0), (dy, dx), (0, 1)); t += k
        u += np.roll(np.where(known, alpha, 0), (dy, dx), (0, 1))
    new = ~known & ~texel_used & (t > 0)
    dirs[new] = (s[new] / t[new][:, None]); cnt[new] = 1; alpha[new] = u[new] / t[new]; known |= new
ln = np.linalg.norm(dirs, axis=2, keepdims=True)
dirs = np.where(ln > 1e-6, dirs / np.maximum(ln, 1e-6), 0)
alpha = np.where(dirs[..., 1] > -.75, alpha, 0)
# the painted hairline over the forehead: where the skin darkens most between the brows and the top of the head
alb = bpy.data.images.load(albedo_path); alb.colorspace_settings.name = 'Non-Color'
aw, ah = alb.size
pic = np.array(alb.pixels[:], np.float32).reshape(ah, aw, 4)[np.minimum((np.arange(M) * ah) // M, ah - 1)][:, np.minimum((np.arange(M) * aw) // M, aw - 1)]
el = np.degrees(np.arcsin(np.clip(dirs[..., 1], -1, 1))); az = np.degrees(np.arctan2(dirs[..., 0], dirs[..., 2]))
mid = (alpha > .9) & (np.abs(az) < 16)
steps = np.arange(26, 66)
tone = np.array([pic[..., :3].mean(-1)[mid & (np.abs(el - e) < 2.5)].mean() for e in steps])
front = float(steps[2:-2][np.argmin(tone[4:] - tone[:-4])])
with open(f"{out_dir}/{body_key}_shape.txt", "w", newline="\n") as f:
    f.write(f"{UP:.4f} {FWD:.4f} {(head - hips).length:.4f} {top:.4f} {front:.1f}\n")
    for r in range(ROWS): f.write(" ".join(str(int(round(v * 10000))) for v in shape[r]) + "\n")

out = np.zeros((M, M, 4), np.float32)
out[..., :3] = np.where(alpha[..., None] > 0, dirs * .5 + .5, 0)
out[..., 3] = alpha
img = bpy.data.images.new("scalp", M, M, alpha=True)
img.alpha_mode = 'CHANNEL_PACKED'
img.colorspace_settings.name = 'Non-Color'
img.pixels = out.ravel().tolist()
img.filepath_raw = f"{out_dir}/{body_key}.png"; img.file_format = 'PNG'
img.save()
print("SCALP", body_key, "texels", int((alpha > 0).sum()), "rays missing", missing, "radius %.3f-%.3f" % (shape.min(), shape.max()), "top %.4f" % top,
      "hips-head %.4f" % (head - hips).length, "hairline %.1f" % front)
