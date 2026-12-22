# Build 010, step 1 of the fighter hands: the owner's MMA glove model made into game leather, OPEN (as modelled), for skinning.
#
#   blender -b --factory-startup -P Tools/hands/glove_leather.py -- <owner_glove.glb> <work_dir>
#
# Unlike Tools/fit_owner_glove.py (Build 009), nothing is bent here: the glove keeps the open hand it was modelled on, and
# Tools/hands/hand_rig.py skins it to the new hand's finger bones, so the finger loops, the knuckle pad and the thumb sleeve bend
# with the fingers in every pose. This script:
#   1. reads the model (about 1.9M triangles, 4K maps) and makes a low-poly copy, welded and decimated;
#   2. cuts it at the top of the wrap: the hand above (skinned), the cuff below (on the forearm);
#   3. unwraps it and bakes the model's colour, normals and roughness onto it (Cycles);
#   4. turns the wrap's red into grey (the game tints it in each fighter's colour), smoothness into the alpha as URP Lit reads it;
#   5. adds the sleeve under the hand (it slides inside the cuff when the wrist bends) and rims in the cuff's mouths;
#   6. writes <work_dir>/leather.npz (model space: +z up the hand, +y the back of the hand, the thumb on -x) and the three maps.
import bpy, bmesh, sys, os, math
import numpy as np

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
SRC = os.path.abspath(argv[0])
OUT = os.path.abspath(argv[1])
TRIS = int(os.environ.get("HANDS_TRIS", "7000"))   # the hand and the cuff together, before the rims
TEX = int(os.environ.get("HANDS_TEX", "1024"))
CUT = -.30    # the top of the wrap's upper rim
XC = .085     # the middle of the wrist across
os.makedirs(OUT, exist_ok=True)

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

# ---- the low-poly copy: welded (the model is split along its UV seams), its UVs dropped, decimated
low = high.copy()
low.data = high.data.copy()
low.name = "leather"
scene.collection.objects.link(low)
low.data.materials.clear()
while low.data.uv_layers:
    low.data.uv_layers.remove(low.data.uv_layers[0])
bm = bmesh.new()
bm.from_mesh(low.data)
bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-4)
bmesh.ops.triangulate(bm, faces=bm.faces[:])
before = len(bm.faces)
bm.to_mesh(low.data)
bm.free()
dec = low.modifiers.new("decimate", 'DECIMATE')
dec.ratio = TRIS / before
layer.objects.active = low
bpy.ops.object.select_all(action='DESELECT')
low.select_set(True)
bpy.ops.object.modifier_apply(modifier=dec.name)
print("LEATHER decimated %d -> %d faces" % (before, len(low.data.polygons)))

# ---- cut at the top of the wrap; parts: 0 the hand's leather, 2 the cuff
bm = bmesh.new()
bm.from_mesh(low.data)
bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=(0, 0, CUT), plane_no=(0, 0, 1))
bmesh.ops.triangulate(bm, faces=bm.faces[:])
on_cut = [e for e in bm.edges if all(abs(v.co.z - CUT) < 1e-5 for v in e.verts)]
bmesh.ops.split_edges(bm, edges=on_cut)
part = bm.faces.layers.int.new("part")
for f in bm.faces:
    f[part] = 2 if f.calc_center_median().z < CUT else 0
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
mat = bpy.data.materials.new("bake")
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
    print("LEATHER baked", kind)
    return px.reshape(TEX, TEX, 4)


albedo = baked('DIFFUSE', "albedo", 'sRGB')
normal = baked('NORMAL', "normal", 'Non-Color')
rough = baked('ROUGHNESS', "roughness", 'Non-Color')
r, g, b = albedo[..., 0], albedo[..., 1], albedo[..., 2]
red = (r > .18) & (r > g * 2.2) & (r > b * 2.0)
ref = float(np.percentile(r[red], 90)) if red.any() else 1.0
grey = np.clip(r / ref * .95, 0, 1)
for c in range(3):
    albedo[..., c] = np.where(red, grey, albedo[..., c])
ms = np.zeros_like(rough)
ms[..., 3] = 1 - rough[..., 0]
print("LEATHER wrap texels %.1f%%, smoothness mean %.3f" % (red.mean() * 100, ms[..., 3].mean()))


def save(px, name, colour, alpha):
    img = bpy.data.images.new(name, TEX, TEX, alpha=alpha)
    img.colorspace_settings.name = colour
    img.pixels.foreach_set(px.ravel())
    img.filepath_raw = os.path.join(OUT, name + ".png")
    img.file_format = 'PNG'
    img.save()


save(albedo, "mma_hands_albedo", 'sRGB', False)
save(normal, "mma_hands_normal", 'Non-Color', False)
save(ms, "mma_hands_metal_smooth", 'Non-Color', True)

# ---- the sleeve under the hand and the cuff's rims (as Build 009)
bm = bmesh.new()
bm.from_mesh(low.data)
part = bm.faces.layers.int.get("part")
uvl = bm.loops.layers.uv.active


def skirt(edges, centre, shrink, depth, pid):
    made = {}

    def far(v):
        if v not in made:
            c = v.co
            made[v] = bm.verts.new((centre[0] + (c.x - centre[0]) * shrink, centre[1] + (c.y - centre[1]) * shrink, c.z + depth))
        return made[v]
    out = []
    for e in edges:
        l = next(l for l in e.link_loops)
        a, b_ = l.vert, l.link_loop_next.vert
        ua, ub = l[uvl].uv.copy(), l.link_loop_next[uvl].uv.copy()
        f = bm.faces.new((b_, a, far(a), far(b_)))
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
skirt(hand_base, (hc[0], hc[1]), .90, -.18, 0)
inner = skirt(cuff_top, (XC, 0), .74, 0, 2)
skirt(inner, (XC, 0), 1.0, -.08, 2)
if others:
    rim = skirt(others, (XC, 0), .74, 0, 2)
    skirt(rim, (XC, 0), 1.0, .08, 2)
bmesh.ops.triangulate(bm, faces=bm.faces[:])
bm.normal_update()
bm.to_mesh(low.data)
bm.free()
low.data.update()

# ---- out: one vertex per (position, normal, uv, tangent), as the game draws them
me = low.data
me.calc_tangents(uvmap=me.uv_layers.active.name)
uvs = me.uv_layers.active.data
cn = me.corner_normals
pa = me.attributes["part"].data
index, P, N, UV, T, src = {}, [], [], [], [], []
tris = {0: [], 2: []}
for p in me.polygons:
    tri = []
    for li in p.loop_indices:
        l = me.loops[li]
        n = cn[li].vector
        t = l.tangent
        uv = uvs[li].uv
        key = (l.vertex_index, round(n.x, 4), round(n.y, 4), round(n.z, 4), round(uv.x, 5), round(uv.y, 5), round(t.x, 3), round(t.y, 3), round(t.z, 3), l.bitangent_sign)
        if key not in index:
            index[key] = len(P)
            P.append(me.vertices[l.vertex_index].co[:])
            N.append(n[:])
            UV.append((uv.x, uv.y))
            T.append((t.x, t.y, t.z, l.bitangent_sign))
            src.append(l.vertex_index)
        tri.append(index[key])
    tris[pa[p.index].value].append(tri)
np.savez(os.path.join(OUT, "leather.npz"), P=np.array(P, np.float32), N=np.array(N, np.float32), UV=np.array(UV, np.float32),
         T=np.array(T, np.float32), src=np.array(src, np.int32), hand=np.array(tris[0], np.int32), cuff=np.array(tris[2], np.int32))
print("LEATHER wrote %d vertices, hand %d tris, cuff %d tris" % (len(P), len(tris[0]), len(tris[2])))
