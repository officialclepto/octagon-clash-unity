# Build 009: the owner's MMA glove model made into the game's glove (FighterGloves), by script in Blender.
#
#   "C:/Program Files/Blender Foundation/Blender 4.2/blender.exe" -b --factory-startup -P Tools/fit_owner_glove.py -- <glove.glb> <out_dir> [preview_prefix]
#
# The owner's model (black_mma_glove_red_t.glb, made with Meshy and given for the game on 2026-12-21) is one left glove on an open
# hand: about two million triangles, 4K textures, a red wrap round the wrist. The game needs a fist, small enough for a phone.
# This script:
#   1. bends the finger loops 90 degrees toward the palm round the knuckles, so the glove makes a fist: the padded backs of the loops
#      become the striking face and their openings face the palm;
#   2. builds a low-poly copy (about 5,800 triangles), unwraps it and bakes the model's colour, normals and roughness onto it (Cycles);
#   3. cuts it at the top of the wrap: the hand goes on the hand bone and the cuff (the wrap and its rims) on the forearm, as before,
#      so a bent wrist slides the hand in the cuff; a short sleeve under the hand and a rim round the cuff's mouths close the gaps;
#   4. adds the bare fingers, curled out of the loops into the palm, and the tip of the thumb (the game draws them in the fighter's
#      own skin colour);
#   5. turns the wrap's red into grey, so the game tints the cuff in each fighter's colour (black stays black);
#   6. writes mma_glove.bytes, mma_glove_albedo.png, mma_glove_normal.png and mma_glove_metal_smooth.png into <out_dir>
#      (Assets/TBC/Octagon/Resources/Octagon/Gloves), and with a preview prefix renders the result.
# Glove space (FighterGloves): units of the wrist radius, +Z from the wrist joint toward the knuckles, +Y the back of the hand, +X the
# thumb side, a left glove (the game mirrors X for the right hand). The model's thumb is on -x, so it goes into glove space mirrored
# (x -> -x, triangles turned over, tangent signs worked out again): Blender is right-handed and Unity left-handed, so the mirror keeps
# it a left glove.
# File: "OCGL", version 2, the count of meshes, then for each its name, vertex count, positions, normals, uvs, tangents (x y z w),
# the count of parts, and for each part its name and its triangles' vertex indices; all little-endian.
import bpy, bmesh, sys, os, math, struct
import numpy as np
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
SRC = os.path.abspath(argv[0])
OUT = os.path.abspath(argv[1])
PREVIEW = os.path.abspath(argv[2]) if len(argv) > 2 else None

# The model, in its own units (about 10 cm each): z up the hand from the wrist to the fingertips, +y the back of the hand, thumb on -x.
Z0, R = .58, .18          # the knuckle bend: where it starts, and its radius
YC = 0.0                  # the bend's neutral line, the middle of the finger loops
CUT = -.30                # the top of the wrap's upper rim: the cuff below it, the hand above
XC = .085                 # the middle of the wrist across
TRIS = 5800               # low-poly triangles, hand and cuff together
TEX = 1024
# Glove space: the wrist joint at the cut, the front of the fist 2.72 wrist radii ahead of it (where FighterGloves.Ball puts it).
FRONT = 2.72
HAND_DEPTH = 1.25         # the fist a quarter deeper than the model, back of the hand to the curled fingers (it reads at a distance)
CUFF_RX, CUFF_RY = 1.20, 1.08   # the cuff's half-width and half-depth: round any model's forearm (its wrist radius is 1)

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
layer = bpy.context.view_layer
bpy.ops.import_scene.gltf(filepath=SRC)
high = next(o for o in bpy.data.objects if o.type == 'MESH')
high.data.transform(high.matrix_world)
high.parent = None
high.matrix_world.identity()
for o in list(bpy.data.objects):
    if o is not high:
        bpy.data.objects.remove(o)


def coords(me):
    a = np.empty(len(me.vertices) * 3, np.float32)
    me.vertices.foreach_get("co", a)
    return a.reshape(-1, 3)


def bend(p):
    """The finger loops folded toward the palm (-y) round the knuckle line (x) at z = Z0."""
    p = np.array(p, np.float64, copy=True).reshape(-1, 3)
    y, z = p[:, 1].copy(), p[:, 2].copy()
    s, u = z - Z0, y - YC
    arc = R * math.pi / 2
    phi = np.clip(s, 0, arc) / R
    rad = R + u
    ny = (YC - R) + rad * np.cos(phi)
    nz = Z0 + rad * np.sin(phi)
    past = np.maximum(s - arc, 0)
    ny -= past
    m = s > 0
    p[m, 1], p[m, 2] = ny[m], nz[m]
    return p


# ---- the finger loops and the thumb, measured on the open hand
co = coords(high.data)
step, x0 = .01, -.60
bins = np.arange(x0, .70, step)
top = np.full(len(bins), -9.0)
up = co[co[:, 2] > .5]
k = np.floor((up[:, 0] - x0) / step).astype(int)
ok = (k >= 0) & (k < len(bins))
np.maximum.at(top, k[ok], up[ok, 2])
valid = np.where(top > .78)[0]
first, last = valid.min(), valid.max()
smooth = np.convolve(np.where(top > -9, top, .5), np.ones(3) / 3, mode="same")
gaps = []
for i in range(first + 3, last - 2):
    if smooth[i] < smooth[i - 1] and smooth[i] <= smooth[i + 1]:
        depth = min(smooth[max(first, i - 12):i].max(), smooth[i + 1:min(last, i + 12) + 1].max()) - smooth[i]
        gaps.append((depth, i))
gaps = sorted(i for _, i in sorted(gaps, reverse=True)[:3])
if len(gaps) == 3:
    edges = [first] + gaps + [last]
    fingers = [((bins[a] + bins[b] + step) / 2, top[a:b + 1].max()) for a, b in zip(edges[:-1], edges[1:])]
else:
    fingers = [(-.38, .867), (-.09, .952), (.23, .947), (.52, .851)]  # as measured on the owner's model
print("GLOVE finger loops (x, top):", [(round(float(x), 3), round(float(t), 3)) for x, t in fingers])
thumb = co[(co[:, 0] < fingers[0][0] - .14) & (co[:, 2] > .2)]
t_top = thumb[:, 2].max()
thumb_tip = thumb[thumb[:, 2] > t_top - .03].mean(0)
print("GLOVE thumb opening", thumb_tip.round(3))

# ---- the fist: the high-poly model bent (its normal map follows the bend)
co = bend(co).astype(np.float32)
high.data.vertices.foreach_set("co", co.ravel())
high.data.update()
front_z = float(co[:, 2].max())
print("GLOVE bent fist: front at z %.3f" % front_z)

# ---- the low-poly copy: welded (the model's vertices are split along its UV seams), its UVs dropped, decimated
low = high.copy()
low.data = high.data.copy()
low.name = "glove_low"
scene.collection.objects.link(low)
low.data.materials.clear()
while low.data.uv_layers:
    low.data.uv_layers.remove(low.data.uv_layers[0])
bm = bmesh.new()
bm.from_mesh(low.data)
bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-4)
bmesh.ops.triangulate(bm, faces=bm.faces[:])
tris_before = len(bm.faces)
bm.to_mesh(low.data)
bm.free()
dec = low.modifiers.new("decimate", 'DECIMATE')
dec.ratio = TRIS / tris_before
layer.objects.active = low
bpy.ops.object.select_all(action='DESELECT')
low.select_set(True)
bpy.ops.object.modifier_apply(modifier=dec.name)
print("GLOVE decimated %d -> %d faces" % (tris_before, len(low.data.polygons)))

# the cut at the top of the wrap, the two pieces split apart; parts: 0 the hand, 1 the fingers' skin, 2 the cuff
bm = bmesh.new()
bm.from_mesh(low.data)
bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=(0, 0, CUT), plane_no=(0, 0, 1))
bmesh.ops.triangulate(bm, faces=bm.faces[:])
on_cut = [e for e in bm.edges if all(abs(v.co.z - CUT) < 1e-5 for v in e.verts)]
bmesh.ops.split_edges(bm, edges=on_cut)
part = bm.faces.layers.int.new("part")
for f in bm.faces:
    f[part] = 2 if f.calc_center_median().z < CUT else 0
for f in bm.faces:
    f.smooth = True
bm.to_mesh(low.data)
bm.free()

# ---- unwrap and bake the model onto it
bpy.ops.object.mode_set(mode='EDIT')
bpy.ops.mesh.select_all(action='SELECT')
bpy.ops.uv.smart_project(angle_limit=math.radians(60), island_margin=0.004, area_weight=0.0, correct_aspect=True, scale_to_bounds=False)
bpy.ops.object.mode_set(mode='OBJECT')

scene.render.engine = 'CYCLES'
scene.cycles.device = 'CPU'
scene.cycles.samples = 4
mat = bpy.data.materials.new("glove_bake")
mat.use_nodes = True
low.data.materials.append(mat)
node = mat.node_tree.nodes.new('ShaderNodeTexImage')
mat.node_tree.nodes.active = node
bake = scene.render.bake
bake.use_selected_to_active = True
bake.cage_extrusion = .03
bake.max_ray_distance = .10
bake.margin = 6
bake.target = 'IMAGE_TEXTURES'
high.select_set(True)
low.select_set(True)
layer.objects.active = low


def baked(kind, name, colour):
    img = bpy.data.images.new(name, TEX, TEX, alpha=False)
    img.colorspace_settings.name = colour
    node.image = img
    if kind == 'DIFFUSE':
        bpy.ops.object.bake(type='DIFFUSE', pass_filter={'COLOR'})
    elif kind == 'NORMAL':
        bpy.ops.object.bake(type='NORMAL', normal_space='TANGENT')
    else:
        bpy.ops.object.bake(type=kind)
    px = np.empty(TEX * TEX * 4, np.float32)
    img.pixels.foreach_get(px)
    print("GLOVE baked", kind)
    return px.reshape(TEX, TEX, 4)


albedo = baked('DIFFUSE', "albedo", 'sRGB')
normal = baked('NORMAL', "normal", 'Non-Color')
rough = baked('ROUGHNESS', "roughness", 'Non-Color')

# the wrap: red to grey, so the game's tint gives it each fighter's colour, its folds kept (the red channel carries them)
r, g, b = albedo[..., 0], albedo[..., 1], albedo[..., 2]
red = (r > .18) & (r > g * 2.2) & (r > b * 2.0)
ref = float(np.percentile(r[red], 90)) if red.any() else 1.0
grey = np.clip(r / ref * .95, 0, 1)  # the wrap reads in the full colour of the tint, its folds darker
for c in range(3):
    albedo[..., c] = np.where(red, grey, albedo[..., c])
print("GLOVE wrap texels %.1f%%, red reference %.3f" % (red.mean() * 100, ref))
ms = np.zeros_like(rough)
ms[..., 3] = 1 - rough[..., 0]  # metallic 0 (leather), smoothness in the alpha as URP Lit reads it
print("GLOVE smoothness mean %.3f, range %.3f..%.3f" % (ms[..., 3].mean(), ms[..., 3].min(), ms[..., 3].max()))


def save(px, name, colour, alpha):
    img = bpy.data.images.new(name, TEX, TEX, alpha=alpha)
    img.colorspace_settings.name = colour
    img.pixels.foreach_set(px.ravel())
    img.filepath_raw = os.path.join(OUT, name + ".png")
    img.file_format = 'PNG'
    img.save()
    return img


os.makedirs(OUT, exist_ok=True)
img_albedo = save(albedo, "mma_glove_albedo", 'sRGB', False)
img_normal = save(normal, "mma_glove_normal", 'Non-Color', False)
img_ms = save(ms, "mma_glove_metal_smooth", 'Non-Color', True)

# ---- after the bake: the sleeve under the hand, the rims in the cuff's mouths, the fingers and the thumb's tip
bm = bmesh.new()
bm.from_mesh(low.data)
part = bm.faces.layers.int.get("part")
uvl = bm.loops.layers.uv.active


def skirt(edges, centre, shrink, depth, pid):
    """A band hung from open edges: each edge's new face runs it backwards (so it faces the same way as its own face), its far
    corners pulled toward centre (x, y) by shrink and moved depth in z; the uvs repeat the edge's (dark leather there)."""
    made = {}

    def far(v):
        if v not in made:
            c = v.co
            made[v] = bm.verts.new((centre[0] + (c.x - centre[0]) * shrink, centre[1] + (c.y - centre[1]) * shrink, c.z + depth))
        return made[v]
    out = []
    for e in edges:
        l = next(l for l in e.link_loops)
        a, b = l.vert, l.link_loop_next.vert
        ua, ub = l[uvl].uv.copy(), l.link_loop_next[uvl].uv.copy()
        f = bm.faces.new((b, a, far(a), far(b)))
        for loop, uv in zip(f.loops, (ub, ua, ua, ub)):
            loop[uvl].uv = uv
        f[part] = pid
        f.smooth = True
        out.append(f)
    new_edges = set()
    for f in out:
        for e in f.edges:
            if e.is_boundary and all(v in made.values() for v in e.verts):
                new_edges.add(e)
    return list(new_edges)


def open_edges(pid, near_z=None):
    es = [e for e in bm.edges if e.is_boundary and e.link_faces[0][part] == pid]
    if near_z is not None:
        es = [e for e in es if all(abs(v.co.z - near_z) < .02 for v in e.verts)]
    return es


hand_base = open_edges(0, CUT)
cuff_top = open_edges(2, CUT)
others = [e for e in open_edges(2) if all(v.co.z < CUT - .05 for v in e.verts)]
hc = np.array([v.co[:] for e in hand_base for v in e.verts]).mean(0)
skirt(hand_base, (hc[0], hc[1]), .90, -.18, 0)                   # the sleeve: slides inside the cuff when the wrist bends
inner = skirt(cuff_top, (XC, 0), .74, 0, 2)                        # a rim across the cuff's top mouth
skirt(inner, (XC, 0), 1.0, -.08, 2)                                # and a short wall down from it
if others:                                                         # the elbow end, if the model left it open
    rim = skirt(others, (XC, 0), .74, 0, 2)
    skirt(rim, (XC, 0), 1.0, .08, 2)
print("GLOVE sleeve %d edges, cuff mouth %d edges, elbow end %d edges" % (len(hand_base), len(cuff_top), len(others)))


def catmull(points, per=3):
    pts = [points[0]] + points + [points[-1]]
    out = []
    for i in range(1, len(pts) - 2):
        p0, p1, p2, p3 = pts[i - 1], pts[i], pts[i + 1], pts[i + 2]
        for j in range(per):
            t = j / per
            out.append(.5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (-p0 + 3 * p1 - 3 * p2 + p3) * t ** 3))
    out.append(points[-1])
    return out


def tube(points, r0, r1, ring=8, cap=2):
    """A finger: a tube along a smooth curve through points, its radius r0 to r1, rounded at both ends."""
    pts = catmull([Vector(p) for p in points])
    n = len(pts)
    T = [(pts[min(i + 1, n - 1)] - pts[max(i - 1, 0)]).normalized() for i in range(n)]
    N = [T[0].orthogonal().normalized()]
    for i in range(1, n):
        v = N[-1] - T[i] * N[-1].dot(T[i])
        N.append(v.normalized())
    rads = [r0 + (r1 - r0) * i / (n - 1) for i in range(n)]
    layers = []
    for k in range(1, cap):  # the rounded start
        a = math.pi / 2 * k / cap
        layers.append((pts[0] - T[0] * rads[0] * math.cos(a), rads[0] * math.sin(a), T[0], N[0]))
    for i in range(n):
        layers.append((pts[i], rads[i], T[i], N[i]))
    for k in range(cap - 1, 0, -1):  # the rounded end
        a = math.pi / 2 * k / cap
        layers.append((pts[-1] + T[-1] * rads[-1] * math.cos(a), rads[-1] * math.sin(a), T[-1], N[-1]))
    rings = []
    for li, (c, rr, t, nn) in enumerate(layers):
        bb = t.cross(nn)
        rings.append([bm.verts.new(c + rr * (math.cos(2 * math.pi * j / ring) * nn + math.sin(2 * math.pi * j / ring) * bb)) for j in range(ring)])
    start = bm.verts.new(pts[0] - T[0] * rads[0])
    end = bm.verts.new(pts[-1] + T[-1] * rads[-1])
    faces = []
    for a_, b_ in zip(rings[:-1], rings[1:]):
        for j in range(ring):
            faces.append(bm.faces.new((a_[j], a_[(j + 1) % ring], b_[(j + 1) % ring], b_[j])))
    for j in range(ring):
        faces.append(bm.faces.new((start, rings[0][(j + 1) % ring], rings[0][j])))
        faces.append(bm.faces.new((end, rings[-1][j], rings[-1][(j + 1) % ring])))
    for f in faces:
        f[part] = 1
        f.smooth = True
        for l in f.loops:  # a small patch of the atlas (the skin material draws no texture), not degenerate
            l[uvl].uv = (.001 + (l.vert.co.x % .01) * .3, .001 + (l.vert.co.z % .01) * .3)
    return faces


# the fingers fill the loops (their holes are about .1 across the radius), come out at the middle joint, run back down the palm side
# a little toward the middle finger, as fingers in a fist do, and tuck their tips into the palm
mid_x = sum(x for x, _ in fingers) / len(fingers)
for i, (fx, ftop) in enumerate(fingers):
    little = i == 3
    r = .082 if little else .094
    inside, opening = bend([(fx, YC, ftop - .12), (fx, YC, ftop)])
    p1 = Vector(opening)
    drop = .12 if little else .15
    p2 = p1 + Vector(((mid_x - fx) * .32, -.015, -drop))
    p3 = p2 + Vector((0, .13, -.02))
    tube([inside, p1, p2, p3], r, r * .9)
tt = Vector(thumb_tip.tolist())
tube([tt - Vector((0, 0, .06)), tt + Vector((.01, -.02, .05)), tt + Vector((.06, -.05, .08))], .08, .072)
bmesh.ops.triangulate(bm, faces=bm.faces[:])
bm.normal_update()
bm.to_mesh(low.data)
bm.free()
low.data.update()

# ---- into glove space and out
cuff_co = np.array([v.co[:] for v in low.data.vertices])
me = low.data
pa = me.attributes["part"].data
cuff_verts = {i for p in me.polygons if pa[p.index].value == 2 for i in p.vertices}
cv = cuff_co[sorted(cuff_verts)]
half_x = float(np.abs(cv[:, 0] - XC).max())
half_y = float(np.abs(cv[:, 1]).max())
sz = FRONT / (front_z - CUT)
SCALE = {"fist": (sz, sz * HAND_DEPTH, sz), "cuff": (CUFF_RX / half_x, CUFF_RY / half_y, sz)}
print("GLOVE scales: fist", np.round(SCALE["fist"], 3), "cuff", np.round(SCALE["cuff"], 3))

me.calc_tangents(uvmap=me.uv_layers.active.name)
uvs = me.uv_layers.active.data
cn = me.corner_normals
meshes = {"fist": {"leather": [], "skin": []}, "cuff": {"strap": []}}
verts = {"fist": ([], {}), "cuff": ([], {})}
for p in me.polygons:
    pid = pa[p.index].value
    mesh = "cuff" if pid == 2 else "fist"
    pname = "strap" if pid == 2 else ("skin" if pid == 1 else "leather")
    sx, sy, sz_ = SCALE[mesh]
    lst, index = verts[mesh]
    tri = []
    for li in p.loop_indices:
        l = me.loops[li]
        co_ = me.vertices[l.vertex_index].co
        n = cn[li].vector
        t = l.tangent
        w = l.bitangent_sign
        uv = uvs[li].uv
        P = (-(co_.x - XC) * sx, co_.y * sy, (co_.z - CUT) * sz_)
        Nn = Vector((-n.x / sx, n.y / sy, n.z / sz_)).normalized()
        Tt = Vector((-t.x * sx, t.y * sy, t.z * sz_)).normalized()
        Bm = n.cross(t) * w
        Bt = Vector((-Bm.x * sx, Bm.y * sy, Bm.z * sz_))
        W = 1.0 if Nn.cross(Tt).dot(Bt) >= 0 else -1.0
        key = (l.vertex_index, round(Nn.x, 4), round(Nn.y, 4), round(Nn.z, 4), round(uv.x, 5), round(uv.y, 5), round(Tt.x, 3), round(Tt.y, 3), round(Tt.z, 3), W)
        if key not in index:
            index[key] = len(lst)
            lst.append((P, Nn[:], (uv.x, uv.y), (Tt.x, Tt.y, Tt.z, W)))
        tri.append(index[key])
    meshes[mesh][pname].append((tri[0], tri[2], tri[1]))  # turned over with the mirror
me.free_tangents()


def text(f, s):
    b = s.encode("utf-8")
    f.write(struct.pack("<i", len(b)))
    f.write(b)


path = os.path.join(OUT, "mma_glove.bytes")
with open(path, "wb") as f:
    f.write(b"OCGL")
    f.write(struct.pack("<ii", 2, len(meshes)))
    for name, parts in meshes.items():
        lst = verts[name][0]
        text(f, name)
        f.write(struct.pack("<i", len(lst)))
        f.write(np.array([v[0] for v in lst], "<f4").tobytes())
        f.write(np.array([v[1] for v in lst], "<f4").tobytes())
        f.write(np.array([v[2] for v in lst], "<f4").tobytes())
        f.write(np.array([v[3] for v in lst], "<f4").tobytes())
        f.write(struct.pack("<i", len(parts)))
        for pname, tris in parts.items():
            text(f, pname)
            idx = np.array(tris, "<i4").ravel()
            f.write(struct.pack("<i", len(idx)))
            f.write(idx.tobytes())
        pos = np.array([v[0] for v in lst])
        print("GLOVE %s: %d vertices, %s, bounds %s .. %s" % (name, len(lst), ", ".join("%s %d tris" % (k, len(t)) for k, t in parts.items()),
                                                         pos.min(0).round(2), pos.max(0).round(2)))
print("GLOVE wrote", path, os.path.getsize(path), "bytes")

# ---- a look at it (Cycles, the baked maps on the low-poly)
if PREVIEW:
    high.hide_render = True

    def look_material(name, tint):
        m = bpy.data.materials.new(name)
        m.use_nodes = True
        nt = m.node_tree
        bsdf = nt.nodes["Principled BSDF"]
        ta = nt.nodes.new('ShaderNodeTexImage'); ta.image = img_albedo
        tn = nt.nodes.new('ShaderNodeTexImage'); tn.image = img_normal
        tm = nt.nodes.new('ShaderNodeTexImage'); tm.image = img_ms
        nm = nt.nodes.new('ShaderNodeNormalMap')
        nt.links.new(tn.outputs["Color"], nm.inputs["Color"])
        nt.links.new(nm.outputs["Normal"], bsdf.inputs["Normal"])
        inv = nt.nodes.new('ShaderNodeMath'); inv.operation = 'SUBTRACT'; inv.inputs[0].default_value = 1
        nt.links.new(tm.outputs["Alpha"], inv.inputs[1])
        nt.links.new(inv.outputs[0], bsdf.inputs["Roughness"])
        if tint is None:
            nt.links.new(ta.outputs["Color"], bsdf.inputs["Base Color"])
        else:  # as the game tints the wrap: Clepto's red (linear)
            mul = nt.nodes.new('ShaderNodeVectorMath'); mul.operation = 'MULTIPLY'; mul.inputs[1].default_value = tint
            nt.links.new(ta.outputs["Color"], mul.inputs[0])
            nt.links.new(mul.outputs[0], bsdf.inputs["Base Color"])
        return m
    look = look_material("glove_look", None)
    strap = look_material("glove_strap", (.51, .02, .036))
    skin = bpy.data.materials.new("glove_skin")
    skin.use_nodes = True
    skin.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (.62, .33, .22, 1)
    me.materials.clear()
    for m in (look, skin, strap):
        me.materials.append(m)
    for p in me.polygons:
        p.material_index = pa[p.index].value
    world = bpy.data.worlds.new("w")
    scene.world = world
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (.35, .35, .37, 1)
    for loc, power in (((2, -3, 3), 600), ((-3, 2, 2), 250)):
        ld = bpy.data.lights.new("l", 'AREA'); ld.energy = power; ld.size = 2
        lo = bpy.data.objects.new("l", ld); lo.location = loc; scene.collection.objects.link(lo)
        lo.rotation_euler = (Vector((0, 0, 0)) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    scene.collection.objects.link(cam)
    scene.camera = cam
    cam.data.type = 'ORTHO'
    cam.data.ortho_scale = 2.4
    scene.render.resolution_x = scene.render.resolution_y = 480
    scene.cycles.samples = 48
    centre = Vector((XC, 0, .05))
    for name, d in (("knuckles", (0, 0, 1)), ("side", (1, 0, 0)), ("palm", (0, -1, .15)), ("three", (.6, -.5, .6)), ("thumb", (-1, -.2, .3))):
        d = Vector(d).normalized()
        cam.location = centre + d * 5
        cam.rotation_euler = (centre - cam.location).to_track_quat('-Z', 'Y').to_euler()
        scene.render.filepath = "%s_%s.png" % (PREVIEW, name)
        bpy.ops.render.render(write_still=True)
    print("GLOVE previews", PREVIEW)
