# Build 010, the fighter hands: renders posed hands (Tools/hands/hand_rig.py) in their glove, five views each (Cycles).
#   blender -b --factory-startup -P Tools/hands/hand_preview.py -- <work_dir> <out_dir> <pose,pose,...> [skin r,g,b]
# Views (the left glove): knuckles (the front of the fist), palm, thumb (its side), three (three-quarters from the thumb side),
# back (the back of the hand). The wrap is tinted red as Clepto's.
import bpy, sys, os, math
import numpy as np
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:]
WORK, OUT = os.path.abspath(argv[0]), os.path.abspath(argv[1])
POSES = argv[2].split(",")
SKIN = tuple(float(v) for v in argv[3].split(",")) if len(argv) > 3 else (.55, .33, .23)
RES = int(os.environ.get("RES", "300"))
os.makedirs(OUT, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
sc.render.engine = 'CYCLES'
sc.cycles.device = 'CPU'
sc.cycles.samples = int(os.environ.get("SAMPLES", "16"))
sc.cycles.use_denoising = True
sc.render.resolution_x = sc.render.resolution_y = RES
sc.view_settings.view_transform = 'Standard'
world = bpy.data.worlds.new("w")
sc.world = world
world.use_nodes = True
world.node_tree.nodes["Background"].inputs[0].default_value = (.32, .32, .34, 1)
for loc, power in (((2.5, 3, 4), 650), ((-3, -2.5, 2), 320), ((0, -3, -2.5), 140), ((3, -1, -1), 120)):
    ld = bpy.data.lights.new("l", 'AREA'); ld.energy = power; ld.size = 2.5
    lo = bpy.data.objects.new("l", ld); lo.location = loc; sc.collection.objects.link(lo)
    lo.rotation_euler = (Vector((0, 0, .3)) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()


def img(name):
    return bpy.data.images.load(os.path.join(WORK, name + ".png"))


A, Nm, MS = img("mma_hands_albedo"), img("mma_hands_normal"), img("mma_hands_metal_smooth")
Nm.colorspace_settings.name = 'Non-Color'
MS.colorspace_settings.name = 'Non-Color'


def leather(name, tint):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    b = nt.nodes["Principled BSDF"]
    ta = nt.nodes.new('ShaderNodeTexImage'); ta.image = A
    tn = nt.nodes.new('ShaderNodeTexImage'); tn.image = Nm
    tm = nt.nodes.new('ShaderNodeTexImage'); tm.image = MS
    nm = nt.nodes.new('ShaderNodeNormalMap')
    nt.links.new(tn.outputs["Color"], nm.inputs["Color"])
    nt.links.new(nm.outputs["Normal"], b.inputs["Normal"])
    inv = nt.nodes.new('ShaderNodeMath'); inv.operation = 'SUBTRACT'; inv.inputs[0].default_value = 1
    nt.links.new(tm.outputs["Alpha"], inv.inputs[1])
    nt.links.new(inv.outputs[0], b.inputs["Roughness"])
    if tint is None:
        nt.links.new(ta.outputs["Color"], b.inputs["Base Color"])
    else:
        mul = nt.nodes.new('ShaderNodeVectorMath'); mul.operation = 'MULTIPLY'; mul.inputs[1].default_value = tint
        nt.links.new(ta.outputs["Color"], mul.inputs[0])
        nt.links.new(mul.outputs[0], b.inputs["Base Color"])
    return m


def plain(name, rgb, rough, sss=0.0):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*rgb, 1)
    b.inputs["Roughness"].default_value = rough
    if sss:
        b.inputs["Subsurface Weight"].default_value = sss
        b.inputs["Subsurface Radius"].default_value = (.9, .35, .2)
        b.inputs["Subsurface Scale"].default_value = .04
    return m


LEATHER, STRAP = leather("leather", None), leather("strap", (.51, .02, .036))
SKINM = plain("skin", SKIN, .5, .2)
NAILM = plain("nail", tuple(min(1, c * 1.25 + .08) for c in SKIN), .3, .05)
cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
sc.collection.objects.link(cam)
sc.camera = cam
cam.data.type = 'ORTHO'


def mesh(name, P, tris_by_mat, uv=None, normals=None):
    me = bpy.data.meshes.new(name)
    faces, mats = [], []
    for mi, (m, tr) in enumerate(tris_by_mat):
        faces += [tuple(int(i) for i in t) for t in tr]
        mats += [mi] * len(tr)
        me.materials.append(m)
    me.from_pydata([tuple(p) for p in P], [], faces)
    for poly, mi in zip(me.polygons, mats):
        poly.material_index = mi
        poly.use_smooth = True
    if uv is not None:
        ul = me.uv_layers.new(name="uv")
        li = np.empty(len(me.loops), np.int32)
        me.loops.foreach_get("vertex_index", li)
        ul.data.foreach_set("uv", uv[li].ravel())
    me.validate()
    if normals is not None:
        me.normals_split_custom_set_from_vertices([tuple(n) for n in normals])
    ob = bpy.data.objects.new(name, me)
    sc.collection.objects.link(ob)
    return ob


made = []
for pose in POSES:
    for ob in made:
        bpy.data.objects.remove(ob)
    d = np.load(os.path.join(WORK, "posed_%s.npz" % pose))
    P = d["P"]
    made = [mesh("hand", P, [(LEATHER, d["leather"]), (SKINM, d["skin"]), (NAILM, d["nail"])], d["UV"], d["N"]),
            mesh("cuff", d["cuffP"], [(STRAP, d["cuffT"])], d["cuffUV"], d["cuffN"])]
    lo, hi = P.min(0), P.max(0)
    centre = Vector(((lo + hi) / 2).tolist())
    centre.z = max(centre.z, .15)
    cam.data.ortho_scale = float(max(hi - lo)) * 1.08
    for view, dv in (("knuckles", (0, .3, 1)), ("palm", (0, -1, .12)), ("thumb", (-1, -.2, .15)), ("three", (-.55, -.5, .7)), ("back", (0, 1, .1))):
        dv = Vector(dv).normalized()
        cam.location = centre + dv * 6
        cam.rotation_euler = (centre - cam.location).to_track_quat('-Z', 'Y' if abs(dv.y) < .9 else 'Z').to_euler()
        sc.render.filepath = os.path.join(OUT, "%s_%s.png" % (pose, view))
        bpy.ops.render.render(write_still=True)
    print("PREVIEW", pose)
