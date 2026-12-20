"""Build 007 create-a-fighter shorts masks (Resources/Octagon/ShortsMasks/<body>.png), baked in Blender 4.2.

blender -b --factory-startup --python Tools/shorts_mask.py -- <body.fbx> <body_albedo.png> <out.png> [size] [supersample]

R = shorts fabric, G = outer side stripe, B = waistband and hem trim, A = the fighter's left half. Texels are classified by
their bind-pose 3D position (rasterised through the UVs) and by the albedo (the painted shorts are dark fabric), on a grid
finer than the mask, and stored as coverage (0..255), so the colours meet in smooth lines in close-ups. The waistband and the
hems follow the top and bottom of the cloth smoothed round the body, not texel by texel.
Runtime/Presentation/FighterLook.cs recolours the shorts through the mask.
"""
import bpy, sys, math
import numpy as np
argv = sys.argv[sys.argv.index("--") + 1:]
fbx, albedo_path, out_path = argv[0], argv[1], argv[2]
M = int(argv[3]) if len(argv) > 3 else 1024        # mask size
SS = int(argv[4]) if len(argv) > 4 else 3          # samples per texel and axis
N = M * SS
WAIST, HEM = .046, .026                            # trim widths (metres)
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=fbx)
arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
body = next(o for o in bpy.data.objects if o.type == 'MESH')
def bone(n):
    b = arm.data.bones.get("mixamorig:" + n)
    return arm.matrix_world @ b.head_local
hips, ulL, ulR, kL, kR = bone("Hips"), bone("LeftUpLeg"), bone("RightUpLeg"), bone("LeftLeg"), bone("RightLeg")
z_lo = (kL.z + kR.z) / 2 + .22 * (ulL.z - kL.z)
z_hi = hips.z + .22
img = bpy.data.images.load(albedo_path)
W, H = img.size
alb = np.array(img.pixels[:], dtype=np.float32).reshape(H, W, 4)  # row 0 = bottom
lum_img = alb[..., 0] * .3 + alb[..., 1] * .59 + alb[..., 2] * .11
me = body.data
me.calc_loop_triangles()
uv = me.uv_layers.active.data
co = np.array([v.co[:] for v in me.vertices], dtype=np.float32)
mw = np.array(body.matrix_world, dtype=np.float32)
co = (co @ mw[:3, :3].T) + mw[:3, 3]
P = np.zeros((N, N, 3), np.float32); hit = np.zeros((N, N), bool); used = np.zeros((N, N), bool)
for tri in me.loop_triangles:
    vs = [co[i] for i in tri.vertices]
    # only the waist and thighs are classified (no hands and arms in the T pose); the rest just says which texels are taken
    waist = max(v[2] for v in vs) >= z_lo - .02 and min(v[2] for v in vs) <= z_hi + .02 and max(abs(v[0]) for v in vs) <= .45
    uvs = np.array([uv[l].uv[:] for l in tri.loops], dtype=np.float32) * N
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
    if not waist: continue
    p = l0[..., None] * vs[0] + l1[..., None] * vs[1] + l2[..., None] * vs[2]
    P[ys + y0, xs + x0] = p[ys, xs]
    hit[ys + y0, xs + x0] = True

# the albedo at every sample (bilinear, after a light 3x3 blur: single noisy texels must not cut holes in the cloth)
def box3(a):
    p = np.pad(a, 1, mode="edge")
    return sum(p[1 + dy:p.shape[0] - 1 + dy, 1 + dx:p.shape[1] - 1 + dx] for dy in (-1, 0, 1) for dx in (-1, 0, 1)) / 9
lum_img = box3(lum_img)
def axis(n, size):
    f = (np.arange(N) + .5) * size / N - .5
    i = np.floor(f).astype(int)
    return np.clip(i, 0, size - 1), np.clip(i + 1, 0, size - 1), (f - i).astype(np.float32)
xi0, xi1, xf = axis(N, W); yi0, yi1, yf = axis(N, H)
top = lum_img[yi0][:, xi0] * (1 - xf) + lum_img[yi0][:, xi1] * xf
bot = lum_img[yi1][:, xi0] * (1 - xf) + lum_img[yi1][:, xi1] * xf
lum = top * (1 - yf)[:, None] + bot * yf[:, None]
z = P[..., 2]
fabric = hit & (z > z_lo) & (z < z_hi) & (lum < .30)
# a sports top is dark cloth too: the shorts end where a band of skin goes all the way round
for lo in np.arange(hips.z + .02, z_hi, .006):
    slab = hit & (z >= lo) & (z < lo + .006)
    if slab.sum() > 60 and (fabric & slab).sum() < .06 * slab.sum():
        fabric &= z < lo; break
def grow(m, n):
    for _ in range(n): m = m | np.roll(m, 1, 0) | np.roll(m, -1, 0) | np.roll(m, 1, 1) | np.roll(m, -1, 1)
    return m
fabric = ~grow(~grow(fabric, 5), 5) & hit               # close pinholes (bright stitching)

# the edge of the cloth round the body: 72 directions, a robust extreme in each, smoothed, then read back by angle
upper = z > (ulL.z + hips.z) / 2 - .06
def angle(mask, cx, cy): return np.arctan2(P[..., 1] - cy, P[..., 0] - cx)
def edge_line(sel, ang, highest):
    B = 72
    idx = ((ang[sel] + math.pi) / (2 * math.pi) * B).astype(int) % B
    zs = z[sel]; e = np.full(B, np.nan)
    for k in range(B):
        v = zs[idx == k]
        if v.size > 12: e[k] = np.percentile(v, 98.5 if highest else 1.5)
    ok = ~np.isnan(e)
    if ok.sum() < 8: return None
    e = np.interp(np.arange(B), np.nonzero(ok)[0], e[ok], period=B)
    k = np.exp(-.5 * (np.arange(-6, 7) / 2.6) ** 2); k /= k.sum()
    return np.convolve(np.concatenate([e[-6:], e, e[:6]]), k, mode="valid")
def line_at(e, ang):
    B = len(e); f = (ang + math.pi) / (2 * math.pi) * B - .5
    i = np.floor(f).astype(int); t = f - i
    return e[i % B] * (1 - t) + e[(i + 1) % B] * t
band = np.zeros_like(fabric)
ang_w = angle(None, 0.0, hips.y)
line = edge_line(fabric & upper, ang_w, True)
if line is not None: band |= fabric & upper & (z > line_at(line, ang_w) - WAIST)
ang_l = np.zeros_like(z)
for sgn, ul, kn in ((1, ulL, kL), (-1, ulR, kR)):
    leg = ~upper & (P[..., 0] * sgn > 0)
    a = angle(None, (ul.x + kn.x) / 2, (ul.y + kn.y) / 2)
    ang_l = np.where(leg, a, ang_l)
    line = edge_line(fabric & leg, a, False)
    if line is not None: band |= fabric & leg & (z < line_at(line, a) + HEM)
# outer stripe: a band of even width down the outside of the hip and the leg, a little wider at the waist
blend = np.clip((z - ((ulL.z + hips.z) / 2 - .16)) / .16, 0, 1)
blend = blend * blend * (3 - 2 * blend)
cy = hips.y * blend + (ulL.y + kL.y) / 2 * (1 - blend) - .016   # a little forward: seen from the front and from the back
outside = np.abs(P[..., 0]) > abs(ulL.x + kL.x) / 2 + .02
stripe = fabric & outside & (np.abs(P[..., 1] - cy) < .026 + .009 * np.clip((z - z_lo) / (hips.z + .1 - z_lo), 0, 1))
side = hit & (P[..., 0] > 0)

# samples to coverage per texel, counting only samples on the mesh; texels beside a seam take their neighbour's value
def down(m): return m.reshape(M, SS, M, SS).sum((1, 3)).astype(np.float32)
n_hit = down(hit); known = n_hit > 0
taken = down(used) > 0                                   # texels of other parts of the body
n_fab = down(fabric)
def ratio(a, b): return np.where(b > 0, a / np.maximum(b, 1), 0).astype(np.float32)
cov = [ratio(n_fab, n_hit), ratio(down(stripe), n_fab), ratio(down(band), n_fab), ratio(down(side), n_hit)]
fab_known = n_fab > 0
def spread(v, k, rounds, keep):
    v, k = v.copy(), k.copy()
    for _ in range(rounds):
        s = np.zeros_like(v); c = np.zeros_like(v)
        for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (1, -1), (-1, 1), (-1, -1)):
            s += np.roll(np.where(k, v, 0), (dy, dx), (0, 1)); c += np.roll(k, (dy, dx), (0, 1))
        new = ~k & ~keep & (c > 0)
        v[new] = (s[new] / c[new]); k |= new
    return v
# R spreads over the island borders only; the pattern channels also spread from the cloth into the texels on its edge
other = taken & ~known
cov[0] = spread(cov[0], known, 4, other)
cov[1] = spread(cov[1], fab_known, 5, other); cov[2] = spread(cov[2], fab_known, 5, other); cov[3] = spread(cov[3], known, 4, other)
out_img = np.stack(cov, -1)
out_img[..., 3] = np.where(known | (cov[0] > 0), out_img[..., 3], 1)
res = bpy.data.images.new("mask", M, M, alpha=True)
res.alpha_mode = 'CHANNEL_PACKED'
res.pixels = out_img.ravel().tolist()
res.filepath_raw = out_path; res.file_format = 'PNG'
res.save()
print("MASK", out_path, "fabric", int(n_fab.sum() / SS / SS), "stripe", int(stripe.sum() / SS / SS), "band", int(band.sum() / SS / SS), "z", round(z_lo, 3), round(z_hi, 3))
