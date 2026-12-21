# Build 009: the people in the stands, rendered in Blender from the game's own create-a-fighter bodies (no downloads, nobody real).
#
#   "C:/Program Files/Blender Foundation/Blender 4.2/blender.exe" -b --factory-startup -P Tools/make_crowd.py -- <Art/Fighters> <work folder> <people.png> [first n]
#
# 48 people, each twice: calm (sitting, arms crossed, hands together, filming with a phone) and cheering (arms up, a fist, clapping). A body gets a
# shirt or a hoodie (the skin of trunk and arms pushed out, smoothed and coloured), a skin tone, hair, a cap or a beanie, a chair in the dark and the
# light of the cage from the front with a cool edge from behind. Cells of 128 x 170 pixels, 16 x 6 of them: person p is in the cells 2p (calm) and 2p + 1
# (cheering), counted from the top left. A cell shows 1.42 m from 0.93 m above the floor of somebody who stands (CrowdRenderer.Cell* in ArenaBuilder.cs).
import bpy, bmesh, sys, os, math, random
import numpy as np
from mathutils import Vector, Matrix

argv = sys.argv[sys.argv.index("--") + 1:]
ART, WORK, OUT = argv[0], argv[1], argv[2]
ONLY = int(argv[3]) if len(argv) > 3 else 48
os.makedirs(WORK, exist_ok=True)
CW, CH, COLS, ROWS, SS = 128, 170, 16, 6, 3  # cell, grid, supersampling
LOW, TALL = .93, 1.42                         # metres above the floor at the bottom of a cell, metres in a cell
P = "mixamorig:"
rng = random.Random(9)

SHIRTS = [(.012, .012, .014), (.012, .012, .014), (.02, .022, .03), (.02, .03, .075), (.02, .03, .075), (.10, .105, .115), (.24, .25, .27), (.55, .55, .56),
          (.60, .59, .56), (.36, .02, .02), (.36, .02, .02), (.16, .012, .02), (.03, .10, .36), (.03, .10, .36), (.05, .075, .04), (.20, .13, .07)]
HAIRS = [(.012, .009, .007), (.02, .012, .008), (.05, .028, .014), (.10, .055, .025), (.30, .19, .08), (.23, .22, .21)]
CAPS = [(.014, .014, .016), (.30, .015, .018), (.02, .05, .20), (.45, .45, .45), (.02, .03, .06)]
TONES = [(1, 1, 1), (.98, .90, .84), (.80, .66, .55), (.62, .47, .37), (.40, .285, .22), (.30, .21, .165)]
BODIES = ["cf_ath", "cf_fem", "cf_heavy", "cf_lean", "cf_mid"]
CALM = ["rest", "crossed", "clasped", "phone", "rest", "lean"]
CHEER = ["both", "fist", "clap", "both", "point", "mouth"]


def mat(name, color, rough=.85, emit=0.0):
    m = bpy.data.materials.new(name); m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Roughness"].default_value = rough; b.inputs["Specular IOR Level"].default_value = .25
    b.inputs["Base Color"].default_value = (*color, 1)
    if emit:
        b.inputs["Emission Color"].default_value = (*color, 1); b.inputs["Emission Strength"].default_value = emit
    return m


def person_mat(who, hand):
    """The body's own texture in the skin tone, over it the bare hands, the shirt, its print and the hair, each where its attribute is over a half:
    the attributes run evenly across an edge, so the edges are clean lines and not the zigzag of the triangles."""
    m = bpy.data.materials.new("person"); m.use_nodes = True
    nt = m.node_tree; b = nt.nodes["Principled BSDF"]
    b.inputs["Roughness"].default_value = .7; b.inputs["Specular IOR Level"].default_value = .25
    t = nt.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(os.path.join(ART, who["body"], who["body"] + "_albedo.png"), check_existing=True)
    mul = nt.nodes.new("ShaderNodeMix"); mul.data_type = "RGBA"; mul.blend_type = "MULTIPLY"; mul.inputs["Factor"].default_value = 1
    nt.links.new(t.outputs["Color"], mul.inputs["A"]); mul.inputs["B"].default_value = (*who["tone"], 1)
    last = mul.outputs["Result"]
    for name, color in (("hand", tuple(h * k for h, k in zip(hand, who["tone"]))), ("cloth", who["shirt"]), ("print", who["print"]), ("hair", who["hair"])):
        at = nt.nodes.new("ShaderNodeAttribute"); at.attribute_name = name
        st = nt.nodes.new("ShaderNodeMath"); st.operation = "GREATER_THAN"; st.inputs[1].default_value = .5
        nt.links.new(at.outputs["Fac"], st.inputs[0])
        mix = nt.nodes.new("ShaderNodeMix"); mix.data_type = "RGBA"
        nt.links.new(st.outputs["Value"], mix.inputs["Factor"]); nt.links.new(last, mix.inputs["A"]); mix.inputs["B"].default_value = (*color, 1)
        last = mix.outputs["Result"]
    nt.links.new(last, b.inputs["Base Color"])
    return m


def aim(arm, bone, child, d):
    """Turns a bone so that its child lies in direction d (armature space)."""
    pb = arm.pose.bones[P + bone]
    bpy.context.view_layer.update()
    m = pb.matrix.copy(); head = m.translation.copy()
    cur = (arm.pose.bones[P + child].matrix.translation - head).normalized()
    q = cur.rotation_difference(Vector(d).normalized())
    pb.matrix = Matrix.Translation(head) @ q.to_matrix().to_4x4() @ m.to_3x3().to_4x4()
    bpy.context.view_layer.update()


def turn(arm, bone, axis, deg):
    pb = arm.pose.bones[P + bone]
    bpy.context.view_layer.update()
    m = pb.matrix.copy(); head = m.translation.copy()
    pb.matrix = Matrix.Translation(head) @ Matrix.Rotation(math.radians(deg), 4, axis) @ m.to_3x3().to_4x4()
    bpy.context.view_layer.update()


def pose(arm, name, r):
    """Left is +X (the person looks along -Y, at the camera)."""
    j = lambda a: r.uniform(-a, a)
    turn(arm, "Spine1", "X", {"lean": 14, "clasped": 8}.get(name, 2) + j(3)); turn(arm, "Spine2", "Z", j(9))
    for s, k in (("Left", 1), ("Right", -1)):
        up, fore = None, None
        if name in ("rest", "lean"): up, fore = (.30 * k, -.18, -1), (-.10 * k, -.75, -.55)
        elif name == "crossed": up, fore = (.34 * k, -.30, -1), (-1 * k, -.42, .10 + .14 * k)
        elif name == "clasped": up, fore = (.26 * k, -.42, -1), (-.62 * k, -.80, .30)
        elif name == "phone":
            if s == "Right": up, fore = (.32 * k, -.80, -.42), (-.28 * k, -.55, .95)
            else: up, fore = (.28 * k, -.25, -1), (-.35 * k, -.75, -.25)
        elif name == "both": up, fore = (.62 * k + j(.15), -.18, .78 + j(.2)), (.10 * k + j(.2), -.20, 1)
        elif name == "fist":
            if s == "Right": up, fore = (.42 * k, -.25, .95), (.02, -.15, 1)
            else: up, fore = (.42 * k, -.25, -1), (.10 * k, -.95, .35)
        elif name == "clap": up, fore = (.48 * k, -.72, .22), (-.62 * k, -.45, .86)
        elif name == "point":
            if s == "Left": up, fore = (.50 * k, -.80, .40), (.20 * k, -1, .30)
            else: up, fore = (.60 * k, -.18, .62), (.05, -.20, 1)
        elif name == "mouth": up, fore = (.62 * k, -.55, .02), (-.86 * k, -.42, .52)
        aim(arm, s + "Arm", s + "ForeArm", (up[0] + j(.05), up[1] + j(.05), up[2] + j(.05)))
        aim(arm, s + "ForeArm", s + "Hand", (fore[0] + j(.05), fore[1] + j(.05), fore[2] + j(.05)))
    turn(arm, "Head", "Z", j(16)); turn(arm, "Head", "X", 4 + j(5)); turn(arm, "Neck", "Y", j(4))


def arm_colour(me, img):
    """The average colour of the bare forearms in the body's texture, linear (the hands wear gloves in it)."""
    w, h = img.size; px = np.array(img.pixels[:], np.float32).reshape(h, w, -1)
    names = {i for i, n in enumerate(me["dom"]) if n in ("LeftForeArm", "RightForeArm")}
    uv = me["mesh"].uv_layers.active.data; pick = []
    for p in me["mesh"].polygons:
        if all(v in names for v in p.vertices):
            for li in p.loop_indices: pick.append(px[int(uv[li].uv.y % 1 * (h - 1)), int(uv[li].uv.x % 1 * (w - 1)), :3])
    c = np.median(np.array(pick), 0)
    return tuple(float(x) for x in np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4))


def dress(body, arm, who):
    me = body.data
    bm = bmesh.new(); bm.from_mesh(me); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=2e-4); bm.to_mesh(me); bm.free()  # the model is cut along its texture seams
    names = {g.index: g.name.replace(P, "") for g in body.vertex_groups}
    dom = [max(((g.weight, names[g.group]) for g in v.groups), default=(0, ""))[1] for v in me.vertices]
    co = [body.matrix_world @ v.co for v in me.vertices]
    at = lambda b: arm.matrix_world @ arm.data.bones[P + b].head_local
    head = [i for i, n in enumerate(dom) if n in ("Head", "HeadTop_End", "headfront")]; inhead = set(head)
    top = max(co[i].z for i in head); back = max(co[i].y for i in head); front = min(co[i].y for i in head)
    shoulder, elbow, wrist, neck = abs(at("LeftArm").x), abs(at("LeftForeArm").x), abs(at("LeftHand").x), at("Neck").z
    sleeve = {"tee": shoulder + (elbow - shoulder) * .66, "tank": shoulder + .015, "hoodie": wrist - .015}[who["cut"]]
    edge = lambda d, soft: min(1.0, max(0.0, .5 + d / soft))
    cloth, hair, hand, prnt = [], [], [], []
    chest = at("Spine2").z + .045
    for i, c in enumerate(co):
        collar = neck + (.055 if who["cut"] == "hoodie" else .03 if who["cut"] == "tee" else -.005) - (.035 if c.y < 0 else 0) * max(0, 1 - abs(c.x) / .10)
        cl = 0.0 if i in inhead else min(edge(sleeve - abs(c.x), .05), edge(collar - c.z, .03) if abs(c.x) < shoulder + .03 else 1.0)
        cloth.append(cl)
        hand.append(edge(abs(c.x) - wrist + .035, .02))   # from the wrist on: they wear no gloves
        prnt.append(min(edge(who["mark"][0] - abs(c.x), .01), edge(who["mark"][1] - abs(c.z - chest), .01)) if who["mark"] and c.y < 0 and cl > .9 else 0.0)
        h = 0.0
        if i in inhead and not who["bald"]:
            t = (c.y - front) / max(1e-4, back - front)     # 0 the nose, 1 the back of the head
            line = top - (.072 if who["hat"] else .050) - .135 * max(0, (t - .34) / .66) ** .8   # the hairline: high at the forehead, down to the nape
            h = min(edge(c.z - line, .02), edge(t - .10, .04))
        hair.append(h)
    img = bpy.data.images.load(os.path.join(ART, who["body"], who["body"] + "_albedo.png"), check_existing=True)
    tone = arm_colour({"dom": dom, "mesh": me}, img)
    for name, vals in (("cloth", cloth), ("hair", hair), ("hand", hand), ("print", prnt)):
        a = me.attributes.new(name, "FLOAT", "POINT"); a.data.foreach_set("value", vals)
    for name, vals in (("g cloth", cloth), ("g hair", hair)):
        g = body.vertex_groups.new(name=name)
        for i, v in enumerate(vals):
            if v > 0: g.add([i], v, "REPLACE")
    me.materials.clear(); me.materials.append(person_mat(who, tone))
    for p in me.polygons: p.material_index = 0; p.use_smooth = True
    loose = who["cut"] == "hoodie"
    s = body.modifiers.new("cloth smooth", "SMOOTH"); s.vertex_group = "g cloth"; s.factor = .5; s.iterations = 30 if loose else 16
    d = body.modifiers.new("cloth", "DISPLACE"); d.vertex_group = "g cloth"; d.strength = .034 if loose else .020; d.mid_level = 0
    d = body.modifiers.new("hair", "DISPLACE"); d.vertex_group = "g hair"; d.strength = .02 if who["hat"] else who["hairy"]; d.mid_level = 0
    # the brim of a cap, long hair, a hood on the back: parts of their own
    parts = []; hairm = mat("hair", who["hair"], .8)
    hz, hy = top - .105, (front + back) * .5
    def ball(at, size, tilt, m, bone):
        bpy.ops.mesh.primitive_uv_sphere_add(segments=24, ring_count=12, radius=1, location=at); o = bpy.context.object
        o.scale = size; o.rotation_euler = (math.radians(tilt), 0, 0); parts.append((o, m, bone))
    if who["hat"] == "cap": ball((0, front + .010, hz + .040), (.076, .085, .009), -12, hairm, "Head")
    if who["long"]:
        ball((0, hy + .050, hz - .06), (.112, .060, .17), 0, hairm, "Head"); ball((0, hy + .062, hz - .20), (.125, .050, .13), 0, hairm, "Head")
    if loose: ball((0, back - .01, neck + .035), (.125, .075, .06), 0, mat("hood", who["shirt"], .9), "Spine2")
    if who["pose"] == "phone":
        h = arm.pose.bones[P + "RightHand"].matrix.translation
        bpy.ops.mesh.primitive_cube_add(size=1, location=(h.x + .01, h.y - .05, h.z + .10)); o = bpy.context.object
        o.scale = (.075, .010, .15); o.rotation_euler = (math.radians(12), 0, 0); o.data.materials.append(mat("phone", (.55, .75, 1), .4, 1.6))
    for o, m, bone in parts:
        for poly in o.data.polygons: poly.use_smooth = True
        o.data.materials.append(m); bpy.context.view_layer.update()
        c = o.constraints.new("CHILD_OF"); c.target = arm; c.subtarget = P + bone
        c.inverse_matrix = (arm.matrix_world @ arm.data.bones[P + bone].matrix_local).inverted()


def light(name, loc, target, size, power, color):
    d = bpy.data.lights.new(name, "AREA"); d.size = size; d.energy = power; d.color = color
    o = bpy.data.objects.new(name, d); bpy.context.collection.objects.link(o)
    o.location = loc; o.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()


def scene(who, path):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"; sc.cycles.samples = 24; sc.cycles.use_denoising = False; sc.cycles.device = "CPU"; sc.cycles.max_bounces = 2
    sc.render.film_transparent = True; sc.view_settings.view_transform = "Standard"
    sc.render.resolution_x, sc.render.resolution_y, sc.render.resolution_percentage = CW * SS, CH * SS, 100
    sc.render.image_settings.file_format = "PNG"; sc.render.image_settings.color_mode = "RGBA"
    w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = (.05, .06, .09, 1); w.node_tree.nodes["Background"].inputs[1].default_value = 1
    bpy.ops.import_scene.fbx(filepath=os.path.join(ART, who["body"], who["body"] + ".fbx"))
    arm = next(o for o in bpy.data.objects if o.type == "ARMATURE"); body = next(o for o in bpy.data.objects if o.type == "MESH")
    bpy.context.view_layer.objects.active = arm
    if arm.animation_data: arm.animation_data_clear()
    r = random.Random(who["seed"] + (1 if who["pose"] == who["cheer"] else 0))
    pose(arm, who["pose"], r)
    dress(body, arm, who)
    light("cage", (r.uniform(-.8, .8), -4.2, 4.6), (0, 0, 1.4), 2.2, 330, (1, .96, .90))
    light("edge", (-1.6 if who["seed"] % 2 else 1.6, 2.6, 3.4), (0, 0, 1.55), 1.0, 150, (.45, .62, 1))
    cam = bpy.data.cameras.new("c"); cam.type = "ORTHO"; cam.ortho_scale = TALL; cam.sensor_fit = "VERTICAL"
    co = bpy.data.objects.new("c", cam); sc.collection.objects.link(co); sc.camera = co
    co.location = (0, -6, LOW + TALL / 2); co.rotation_euler = (math.radians(90), 0, 0)
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)


people = []
for i in range(48):
    body = BODIES[i % 5] if i % 5 != 1 or i % 2 else BODIES[(i // 5) % 5]
    if i % 3 == 1: body = "cf_fem" if i % 2 else body
    hat = rng.choice([None, None, None, "cap", "cap", "beanie"]) if body != "cf_fem" else rng.choice([None, None, None, None, "cap"])
    shirt = SHIRTS[(i * 7 + rng.randrange(3)) % len(SHIRTS)]
    people.append(dict(seed=i * 10, body=body, tone=TONES[(i * 5 + 2) % len(TONES)] if i % 4 else TONES[0], shirt=shirt, hat=hat,
                       hair=rng.choice(CAPS) if hat else rng.choice(HAIRS), hairy=rng.choice([.010, .018, .03, .045]), bald=not hat and body != "cf_fem" and rng.random() < .12,
                       long=body == "cf_fem" or (not hat and rng.random() < .06), cut=rng.choice(["tee", "tee", "tee", "hoodie", "hoodie", "tank"]) if body != "cf_heavy" else rng.choice(["tee", "hoodie"]),
                       mark=rng.choice([None, None, (.10, .022), (.085, .05), (.15, .018)]), print=rng.choice([(.62, .62, .62), (.45, .03, .03), (.04, .16, .5), (.6, .42, .06)]),
                       calm=CALM[(i * 5 + 1) % len(CALM)], cheer=CHEER[(i * 5 + 3) % len(CHEER)]))

atlas = np.zeros((ROWS * CH, COLS * CW, 4), np.float32)
for i, who in enumerate(people[:ONLY]):
    for k, what in enumerate(("calm", "cheer")):
        path = os.path.join(WORK, f"p{i:02d}_{what}.png")
        if not os.path.exists(path):
            who["pose"] = who[what]
            scene(who, path)
        im = bpy.data.images.load(path); a = np.array(im.pixels[:], np.float32).reshape(im.size[1], im.size[0], 4); bpy.data.images.remove(im)
        # down to the cell with the colour weighted by its alpha (no dark or light edges)
        a = a.reshape(CH, SS, CW, SS, 4); w = a[..., 3:4]
        rgb = (a[..., :3] * w).sum((1, 3)) / np.maximum(w.sum((1, 3)), 1e-5); al = w.mean((1, 3))
        cell = np.concatenate([rgb, al], -1)
        n = i * 2 + k; col, row = n % COLS, n // COLS
        atlas[(ROWS - 1 - row) * CH:(ROWS - row) * CH, col * CW:(col + 1) * CW] = cell
    print("person", i + 1, "of", ONLY, who["body"], who["calm"], who["cheer"], flush=True)
# colour under the clear parts, so that filtering and smaller mips never pull in black: spread the nearest colours outwards
for _ in range(10):
    solid = atlas[..., 3:4] > .02; c = atlas[..., :3] * solid; n = solid.astype(np.float32); s, m = np.zeros_like(c), np.zeros_like(n)
    for dy in (-1, 0, 1):
        for dx in (-1, 0, 1): s += np.roll(c, (dy, dx), (0, 1)); m += np.roll(n, (dy, dx), (0, 1))
    fill = (m > 0) & ~solid
    atlas[..., :3] = np.where(fill, s / np.maximum(m, 1e-5), atlas[..., :3]); atlas[..., 3:4] = np.where(fill, .0201, atlas[..., 3:4])
atlas[..., 3] = np.where(atlas[..., 3] < .021, 0, atlas[..., 3])
# a grade for the whole house: in the dark, colours are duller than in the shop (bright red and blue shirts drew the eye off the fighters)
grey = (atlas[..., :3] * np.array([.30, .59, .11], np.float32)).sum(-1, keepdims=True); atlas[..., :3] = grey + (atlas[..., :3] - grey) * .62
full = np.zeros((1024, 2048, 4), np.float32); full[1024 - ROWS * CH:, :] = atlas
im = bpy.data.images.new("people", 2048, 1024, alpha=True); im.alpha_mode = "STRAIGHT"; im.pixels = full.ravel(); im.filepath_raw = OUT; im.file_format = "PNG"; im.save()
print("wrote", OUT)
