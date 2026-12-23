"""Build 015: the owner's rebuilt fighters (a Meshy rig with finger bones) -> phone-sized FBX files for Unity Humanoid.

  blender -b --factory-startup --python Tools/meshy_rig_to_fbx.py -- model <base.fbx> <textures dir> <key> <out dir> [triangles]
  blender -b --factory-startup --python Tools/meshy_rig_to_fbx.py -- takes <base.fbx> <out dir> <take>=<Clip_Name>[@inplace|@flat|@flatNN|@still] [...]

The owner's exports (base.fbx, with texture_diffuse/normal/roughness/metallic.png beside it) hold a body of 1 to 1.2 million
triangles on a 59-bone skeleton named as Unity's humanoid bones, with three bones in every finger and the thumb, bound in an
A-pose, and the owner's animations as takes (human_000000, ...).

model: drops the takes and reduces the body to about 40,000 triangles (Blender's collapse decimation keeps the UVs and the
       weights); bakes the full body's surface (its shape and its normal map) into a new normal map for the reduced one; takes the
       arm weights off the thighs and the thigh weights off the hands (the A-pose hands hang against the thighs, as on the Babylon
       bodies, see glb_to_fbx.py); moves the rest pose to the T-pose Unity Humanoid reads (see to_tpose); writes <key>.fbx,
       <key>_albedo.png (2048), <key>_normal.png and <key>_metal_smooth.png (URP Lit: R metallic, A smoothness = 1 - roughness).
       Prints the wrist radius and the skin of the arms for FighterGloves' tables.
takes: one armature-only FBX per take (no mesh, like a Mixamo "without skin" download) on the same T-pose rest, the motion
       unchanged; then reads each file back and prints its worst joint error against the source. @inplace: a cycle that travels
       (a walk) is put on the spot, its sway kept: the hips lose the straight line from where the take starts to where it ends.
       @flat: the hips stay over the spot where they start (a lunge into a kick: the game moves the fighter); @flat30 keeps 30 %
       of the way the hips go (a lunge that must still reach: the step into Roundhouse_Kick__2 is 0.45 m). @still: the hips
       stay where they start, height and all (a leap: the game lifts the fighter). Add those takes to BakeTravel in
       Editor/OctagonArtPipeline.cs: left out, Unity takes the travel out by the centre of mass instead and drags the hips
       against a swinging leg (0.11-0.16 m in the clips015 lab). Add every take to RebuiltTakes there, with its model: Unity
       builds a skin-less take's avatar on its first frame, and the pipeline moves it to the model's T-pose.
"""
import bpy, sys, os, math, pathlib
import numpy as np
from mathutils import Matrix, Vector

FPS = 30
SIDES = (("Left", 1), ("Right", -1))  # Blender: the fighter faces -Y, his left hand is on +X
FINGERS = ("Index", "Middle", "Ring", "Pinky")
REST_FRAME = -10


def fresh():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.render.fps = FPS


def armature():
    return next(o for o in bpy.context.scene.objects if o.type == "ARMATURE")


def forget_folder(path):
    """As glb_to_fbx.py: Blender writes the export folder (with the Windows user name) into the FBX; overwrite it byte for byte."""
    folder = os.path.dirname(os.path.abspath(path)).encode("utf-8")
    with open(path, "rb") as f: data = f.read()
    with open(path, "wb") as f: f.write(data.replace(folder, b"_" * len(folder)))


def finger_name(side, finger, joint):
    return side + finger + joint


def to_tpose(arm):
    """The rest pose Unity Humanoid takes for the T-pose: each arm straight along +/-X (upper arm, forearm and hand: the hand from the
    wrist to the middle knuckle), rolled about that line until the palm faces down, and the fingers straightened in the plane of the
    palm (their spread kept, their curl taken out). The thumb, the legs and the spine keep their rest. Poses the armature; the caller
    bakes it into the mesh and applies it as the rest."""
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode="POSE")
    pbs = arm.pose.bones
    W = arm.matrix_world
    for pb in pbs:
        pb.rotation_mode = "QUATERNION"

    def head(n):
        return W @ pbs[n].head

    def turn(n, about, rot):
        m = Matrix.Translation(about) @ rot.to_4x4() @ Matrix.Translation(-about) @ (W @ pbs[n].matrix)
        pbs[n].matrix = W.inverted() @ m
        bpy.context.view_layer.update()

    bpy.context.view_layer.update()
    report = []
    for side, sign in SIDES:
        want = Vector((sign, 0, 0))
        for b, child in ((side + "UpperArm", side + "LowerArm"), (side + "LowerArm", side + "Hand"), (side + "Hand", side + "MiddleProximal")):
            h = head(b)
            cur = (head(child) - h).normalized()
            report.append("%s %.0f deg" % (b, math.degrees(cur.angle(want))))
            turn(b, h, cur.rotation_difference(want).to_matrix())
        # palm down: the back of the hand (across the knuckles x along the hand) up, by rolling the whole arm about its line
        k = (head(side + "MiddleProximal") - head(side + "Hand")).normalized()
        a = head(side + "IndexProximal") - head(side + "PinkyProximal")
        a = (a - a.dot(k) * k).normalized()
        back = a.cross(k) * sign
        up = Vector((0, 0, 1))
        roll = math.atan2(back.cross(up).dot(k), back.dot(up))
        report.append("%s palm roll %.0f deg" % (side, math.degrees(roll)))
        turn(side + "UpperArm", head(side + "UpperArm"), Matrix.Rotation(roll, 3, k))
        # fingers straight in the plane of the palm (the curl about each joint taken out, the spread kept)
        for f in FINGERS:
            for joint, nxt in (("Proximal", "Intermediate"), ("Intermediate", "Distal")):
                n, c = finger_name(side, f, joint), finger_name(side, f, nxt)
                if n not in pbs or c not in pbs: continue
                h = head(n)
                d = (head(c) - h).normalized()
                flat = Vector((d.x, d.y, 0)).normalized()
                turn(n, h, d.rotation_difference(flat).to_matrix())
    bpy.ops.object.mode_set(mode="OBJECT")
    return report


def bake_pose_into(arm, meshes):
    """As glb_to_fbx.py rebind_tpose: the current pose into the mesh, then the pose becomes the rest."""
    for me in meshes:
        if me.data.shape_keys: me.shape_key_clear()
        mods = [md for md in me.modifiers if md.type == "ARMATURE"]
        if not mods: continue
        bpy.context.view_layer.objects.active = me
        bpy.ops.object.modifier_apply(modifier=mods[0].name)
        md = me.modifiers.new("Armature", "ARMATURE"); md.object = arm
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode="POSE")
    bpy.ops.pose.armature_apply(selected=False)
    bpy.ops.object.mode_set(mode="OBJECT")


def part(name):
    """(side, kind) of a bone: uparm, forearm, hand (and its fingers), leg (and the hips), or other."""
    for s in ("Left", "Right"):
        if name.startswith(s):
            r = name[len(s):]
            if r == "UpperArm": return s, "uparm"
            if r == "LowerArm": return s, "forearm"
            if r == "Hand" or r.startswith(("Thumb", "Index", "Middle", "Ring", "Pinky", "Little")): return s, "hand"
            if r.startswith(("UpperLeg", "LowerLeg", "Foot", "Toes")): return s, "leg"
            return s, "other"
    return None, "leg" if name == "Hips" else "other"


def clean_weights(arm, me):
    """glb_to_fbx.py's two Build 005 fixes for A-pose rigs, for these bone names: (1) a vertex below the chest whose strongest bone is
    not an arm bone loses its arm weights; (2) forearm- and hand-dominant vertices keep only their own arm's weights, and upper-arm-
    dominant vertices lose hip, leg and other-arm weights. The rest are renormalised. Before the T-pose is baked in."""
    chest = arm.data.bones.get("Chest")
    top = (arm.matrix_world @ chest.head_local).z if chest else 1e9
    groups = {vg.index: vg for vg in me.vertex_groups}
    info = {i: part(vg.name) for i, vg in groups.items()}
    chain = ("uparm", "forearm", "hand")
    fixed_low, fixed_arm = 0, 0
    for v in me.data.vertices:
        ws = [(e.weight, e.group) for e in v.groups if e.weight > 1e-6 and e.group in info]
        if not ws: continue
        side, kind = info[max(ws)[1]]
        bad = []
        if kind not in chain and (me.matrix_world @ v.co).z < top:
            bad = [g for _, g in ws if info[g][1] in chain]
            if bad: fixed_low += 1
        elif kind in ("forearm", "hand"):
            bad = [g for _, g in ws if not (info[g][0] == side and info[g][1] in chain)]
            if bad: fixed_arm += 1
        elif kind == "uparm":
            bad = [g for _, g in ws if info[g][1] == "leg" or (info[g][0] not in (None, side) and info[g][1] in chain)]
            if bad: fixed_arm += 1
        if not bad: continue
        for g in bad: groups[g].remove([v.index])
        keep = [(w, g) for w, g in ws if g not in bad]
        total = sum(w for w, _ in keep)
        for w, g in keep: groups[g].add([v.index], w / total, "REPLACE")
    print("OCTAGON-RIG weights: arm weights taken off %d lower-body vertices, stray weights off %d arm vertices" % (fixed_low, fixed_arm))


def image(path, colour):
    img = bpy.data.images.load(path)
    img.colorspace_settings.name = "sRGB" if colour else "Non-Color"
    return img


def pixels(img):
    a = np.empty(img.size[0] * img.size[1] * 4, dtype=np.float32)
    img.pixels.foreach_get(a)
    return a.reshape(img.size[1], img.size[0], 4)


def save(arr, path, colour):
    h, w = arr.shape[0], arr.shape[1]
    img = bpy.data.images.new(os.path.basename(path), width=w, height=h, alpha=True, float_buffer=False)
    img.colorspace_settings.name = "sRGB" if colour else "Non-Color"
    img.pixels.foreach_set(np.ascontiguousarray(arr, dtype=np.float32).ravel())
    img.filepath_raw = path
    img.file_format = "PNG"
    img.save()
    bpy.data.images.remove(img)


def node_material(name, build):
    mat = bpy.data.materials.new(name)
    if hasattr(mat, "use_nodes"): mat.use_nodes = True
    nt = mat.node_tree
    for n in list(nt.nodes): nt.nodes.remove(n)
    build(nt)
    return mat


def bake_normals(high, low, normal_png, size):
    """The full body's shading normal (its shape and its own normal map) as seen from the reduced body, in the reduced body's tangent
    space: Cycles bakes selected-to-active, rays cast inward from a cage 8 mm out."""
    src = image(normal_png, False)

    def high_nodes(nt):
        out = nt.nodes.new("ShaderNodeOutputMaterial")
        bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
        tex = nt.nodes.new("ShaderNodeTexImage"); tex.image = src
        nm = nt.nodes.new("ShaderNodeNormalMap"); nm.space = "TANGENT"; nm.uv_map = high.data.uv_layers[0].name
        nt.links.new(tex.outputs["Color"], nm.inputs["Color"])
        nt.links.new(nm.outputs["Normal"], bsdf.inputs["Normal"])
        nt.links.new(bsdf.outputs[0], out.inputs["Surface"])

    target = bpy.data.images.new("baked_normal", width=size, height=size, alpha=False, float_buffer=True)
    target.colorspace_settings.name = "Non-Color"
    target.generated_color = (0.5, 0.5, 1.0, 1.0)

    def low_nodes(nt):
        out = nt.nodes.new("ShaderNodeOutputMaterial")
        bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
        tex = nt.nodes.new("ShaderNodeTexImage"); tex.image = target
        nt.links.new(bsdf.outputs[0], out.inputs["Surface"])
        nt.nodes.active = tex

    high.data.materials.clear(); high.data.materials.append(node_material("bake_high", high_nodes))
    low.data.materials.clear(); low.data.materials.append(node_material("bake_low", low_nodes))
    for o in (high, low):
        for md in o.modifiers:
            if md.type == "ARMATURE": md.show_render = md.show_viewport = False
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    sc.cycles.device = "CPU"
    sc.cycles.samples = 4
    bk = sc.render.bake
    bk.use_selected_to_active = True
    bk.cage_extrusion = 0.008
    bk.max_ray_distance = 0.03
    bk.margin = 8
    bk.normal_space = "TANGENT"
    bpy.ops.object.select_all(action="DESELECT")
    high.select_set(True); low.select_set(True)
    bpy.context.view_layer.objects.active = low
    bpy.ops.object.bake(type="NORMAL")
    for o in (high, low):
        for md in o.modifiers:
            if md.type == "ARMATURE": md.show_render = md.show_viewport = True
    return pixels(target)


def wrist_radius(arm, me):
    """FighterGloves.WristRadius: the widest forearm section 5-35% of the way from the wrist to the elbow, over the forearm length,
    both arms (the vertices skinned mostly to the forearm, measured across the forearm's line). In the T-pose."""
    groups = {vg.index: vg.name for vg in me.vertex_groups}
    out = []
    for side, _ in SIDES:
        e = arm.matrix_world @ arm.data.bones[side + "LowerArm"].head_local
        w = arm.matrix_world @ arm.data.bones[side + "Hand"].head_local
        ax = (e - w); length = ax.length; ax /= length
        best = 0.0
        bins = {}
        for v in me.data.vertices:
            ws = [(g.weight, groups.get(g.group, "")) for g in v.groups]
            if not ws or max(ws)[1] != side + "LowerArm": continue
            p = me.matrix_world @ v.co
            t = (p - w).dot(ax) / length
            if t < .05 or t > .35: continue
            r = ((p - w) - (p - w).dot(ax) * ax).length
            k = int(t * 20)
            bins[k] = max(bins.get(k, 0.0), r)
        # the widest section, from the largest radius round the line in each 5% slice (a slice's widest vertex is its outline)
        if bins: best = max(bins.values())
        out.append(best / length)
    return out


def skin_tone(arm, me, albedo):
    """FighterGloves.SkinTone, as Tools/glove_skin_tone.py measures it: the face corners of vertices skinned more than 60% to the
    arms and the neck, the albedo (sRGB) under each, the skin-coloured ones (red over .12, over blue by 15%, not under green) when
    there are enough, and the median of each channel."""
    parts = {vg.index for vg in me.vertex_groups if vg.name.endswith(("UpperArm", "LowerArm")) or vg.name == "Neck"}
    wanted = {v.index for v in me.data.vertices if sum(g.weight for g in v.groups if g.group in parts) > .6}
    uv = me.data.uv_layers[0].data
    h, w = albedo.shape[0], albedo.shape[1]
    seen = []
    for poly in me.data.polygons:
        for li in poly.loop_indices:
            if me.data.loops[li].vertex_index not in wanted: continue
            u, vv = uv[li].uv
            x = min(w - 1, max(0, int(u % 1.0 * w))); y = min(h - 1, max(0, int(vv % 1.0 * h)))
            seen.append(tuple(float(c) for c in albedo[y, x, :3]))
    skin = [c for c in seen if c[0] > .12 and c[0] > c[2] * 1.15 and c[0] >= c[1]]
    if len(skin) > 20: seen = skin
    if not seen: return None, 0
    return tuple(sorted(c[k] for c in seen)[len(seen) // 2] for k in range(3)), len(seen)


def model(src, tex_dir, key, out_dir, tris_wanted):
    out_dir = pathlib.Path(out_dir); out_dir.mkdir(parents=True, exist_ok=True)
    fresh()
    bpy.ops.import_scene.fbx(filepath=src)
    arm = armature()
    if arm.animation_data: arm.animation_data_clear()
    for a in list(bpy.data.actions): bpy.data.actions.remove(a)
    for pb in arm.pose.bones: pb.matrix_basis = Matrix.Identity(4)
    bpy.context.view_layer.update()
    meshes = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    if len(meshes) != 1: raise SystemExit("expected one body, found %d meshes" % len(meshes))
    low = meshes[0]
    tris0 = sum(len(p.vertices) - 2 for p in low.data.polygons)
    high = low.copy(); high.data = low.data.copy(); high.name = "high"
    bpy.context.scene.collection.objects.link(high)

    # 1. the reduced body
    dec = low.modifiers.new("reduce", "DECIMATE")
    dec.decimate_type = "COLLAPSE"; dec.ratio = min(1.0, tris_wanted / tris0); dec.use_collapse_triangulate = True
    bpy.context.view_layer.objects.active = low
    bpy.ops.object.modifier_move_to_index(modifier="reduce", index=0)
    bpy.ops.object.modifier_apply(modifier="reduce")
    tris1 = sum(len(p.vertices) - 2 for p in low.data.polygons)
    bpy.ops.object.select_all(action="DESELECT"); low.select_set(True)
    bpy.ops.object.shade_smooth()
    if low.data.has_custom_normals:
        bpy.ops.mesh.customdata_custom_splitnormals_clear()
    print("OCTAGON-RIG %s: %d triangles -> %d, %d vertices" % (key, tris0, tris1, len(low.data.vertices)))

    # 2. textures: the colour at 2048, the bake, metallic and smoothness
    size = 2048
    alb = image(str(pathlib.Path(tex_dir) / "texture_diffuse.png"), True)
    if alb.size[0] != size: alb.scale(size, size)
    albedo = pixels(alb)
    save(albedo, str(out_dir / (key + "_albedo.png")), True)
    nrm = bake_normals(high, low, str(pathlib.Path(tex_dir) / "texture_normal.png"), size)
    nrm[..., 3] = 1.0
    save(nrm, str(out_dir / (key + "_normal.png")), False)
    met = image(str(pathlib.Path(tex_dir) / "texture_metallic.png"), False)
    rough = image(str(pathlib.Path(tex_dir) / "texture_roughness.png"), False)
    for im in (met, rough):
        if im.size[0] != size: im.scale(size, size)
    m, r = pixels(met)[..., 0], pixels(rough)[..., 0]
    ms = np.zeros((size, size, 4), dtype=np.float32)
    ms[..., 0] = ms[..., 1] = ms[..., 2] = m
    ms[..., 3] = 1.0 - r
    save(ms, str(out_dir / (key + "_metal_smooth.png")), False)
    print("OCTAGON-RIG %s: metallic mean %.3f max %.3f, smoothness mean %.3f (5-95%%: %.3f-%.3f)" % (
        key, float(m.mean()), float(m.max()), float(ms[..., 3].mean()), float(np.percentile(ms[..., 3], 5)), float(np.percentile(ms[..., 3], 95))))
    bpy.data.objects.remove(high, do_unlink=True)

    # 3. weights, then the T-pose
    clean_weights(arm, low)
    for line in to_tpose(arm): print("OCTAGON-RIG tpose", line)
    bake_pose_into(arm, [low])

    # 4. names, the material slot, the FBX
    low.name = key + "_Body"; low.data.name = key + "_Body"
    low.data.materials.clear()
    low.data.materials.append(bpy.data.materials.new(key + "_Mat"))
    arm.name = key + "_Armature"
    fbx = str(out_dir / (key + ".fbx"))
    bpy.ops.export_scene.fbx(filepath=fbx, use_selection=False, object_types={"ARMATURE", "MESH"},
                             apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y",
                             add_leaf_bones=False, primary_bone_axis="Y", secondary_bone_axis="X", bake_anim=False,
                             path_mode="STRIP", embed_textures=False, mesh_smooth_type="FACE", use_armature_deform_only=False)
    forget_folder(fbx)
    zs = [(low.matrix_world @ v.co).z for v in low.data.vertices]
    print("OCTAGON-RIG %s: wrote %s, height %.3f m, %d bones" % (key, fbx, max(zs) - min(zs), len(arm.data.bones)))
    wr = wrist_radius(arm, low)
    tone, n = skin_tone(arm, low, albedo)
    print("OCTAGON-RIG %s: wrist radius / forearm L %.3f R %.3f" % (key, wr[0], wr[1]))
    if tone:
        srgb = [min(1.0, max(0.0, c)) for c in tone]
        print("OCTAGON-RIG %s: arm skin (sRGB, %d samples) new Color(%.3ff, %.3ff, %.3ff)" % (key, n, *srgb))


def parents_first(arm):
    out = []
    def walk(b):
        out.append(b.name)
        for c in b.children: walk(c)
    for b in arm.data.bones:
        if b.parent is None: walk(b)
    return out


def takes(src, out_dir, mapping):
    out_dir = pathlib.Path(out_dir); out_dir.mkdir(parents=True, exist_ok=True)
    fresh()
    bpy.ops.import_scene.fbx(filepath=src)
    arm = armature()
    order = parents_first(arm)
    acts = {a.name.split("|")[-1]: a for a in bpy.data.actions}
    how = {t: (name.split("@") + [""])[1] for t, name in mapping.items()}
    for t, h in how.items():
        if h not in ("", "inplace", "flat", "still") and not (h.startswith("flat") and h[4:].isdigit()): raise SystemExit("unknown @%s for %s" % (h, t))
    mapping = {t: name.split("@")[0] for t, name in mapping.items()}
    for t in mapping:
        if t not in acts: raise SystemExit("no take %s in %s (%s)" % (t, src, sorted(acts)))
    # 1. every wanted take: each bone's armature-space matrix, and its world position for the check
    motion = {}
    for t in mapping:
        a = acts[t]
        arm.animation_data.action = a
        if hasattr(a, "slots") and len(a.slots): arm.animation_data.action_slot = a.slots[0]
        f0, f1 = (int(round(x)) for x in a.frame_range)
        frames, world = [], []
        for f in range(f0, f1 + 1):
            bpy.context.scene.frame_set(f)
            frames.append({n: arm.pose.bones[n].matrix.copy() for n in order})
            world.append({n: (arm.matrix_world @ arm.pose.bones[n].matrix).translation.copy() for n in order})
        if how[t]:
            # on the spot (the root, and with it everything): inplace loses the straight run from the first frame to the last;
            # flat holds the hips over where they start; still holds them where they start, height too
            root = order[0]
            start = frames[0][root].translation.copy()
            run = frames[-1][root].translation - start
            run.z = 0
            took = 0.
            mode = how[t].rstrip("0123456789"); keep = int(how[t][len(mode):] or 0) / 100.
            for i, fr in enumerate(frames):
                if mode == "inplace": off = run * (i / max(1, len(frames) - 1))
                else:
                    off = fr[root].translation.copy() - start
                    if mode == "flat": off.z = 0; off *= 1. - keep
                took = max(took, off.length)
                for n in order:
                    fr[n] = Matrix.Translation(-off) @ fr[n]
                for n in order:
                    world[i][n] = world[i][n] - arm.matrix_world.to_3x3() @ off
            print("OCTAGON-CLIP %s %s: took off up to %.2f m" % (mapping[t], how[t], took))
        motion[t] = (frames, world)
    # 2. skeleton only, at rest, then the T-pose as the new rest
    for o in [o for o in bpy.data.objects if o is not arm]: bpy.data.objects.remove(o, do_unlink=True)
    arm.animation_data_clear()
    for a in list(bpy.data.actions): bpy.data.actions.remove(a)
    bpy.context.scene.frame_set(0)
    for pb in arm.pose.bones:
        pb.rotation_mode = "QUATERNION"
        pb.matrix_basis = Matrix.Identity(4)
    bpy.context.view_layer.update()
    to_tpose(arm)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode="POSE")
    bpy.ops.pose.armature_apply(selected=False)
    bpy.ops.object.mode_set(mode="OBJECT")
    arm.name = "Armature"
    rest = {b.name: (b.parent.matrix_local.inverted() @ b.matrix_local) if b.parent else b.matrix_local.copy() for b in arm.data.bones}
    parent = {b.name: b.parent.name if b.parent else None for b in arm.data.bones}
    # 3. each take on the new rest: basis = rest_local^-1 * pose_local; the T-pose keyed ahead of the clip (a skin-less FBX takes the
    # node transforms of the frame it is written on as the rest, see meshy_clip_to_fbx.py). Unity still builds a skin-less take's avatar
    # on its first frame (Build 015: the legs as the take starts), so Editor/OctagonArtPipeline.cs puts every take listed in RebuiltTakes
    # on its model's T-pose: add each new take there
    sc = bpy.context.scene
    for t, name in mapping.items():
        frames, world = motion[t]
        action = bpy.data.actions.new(name)
        arm.animation_data_create().action = action
        last = {}
        for i, frame in enumerate(frames):
            for n in order:
                local = frame[parent[n]].inverted() @ frame[n] if parent[n] else frame[n]
                basis = rest[n].inverted() @ local
                pb = arm.pose.bones[n]
                q = basis.to_quaternion()
                if n in last and q.dot(last[n]) < 0: q.negate()
                last[n] = q.copy()
                pb.rotation_quaternion = q
                pb.keyframe_insert("rotation_quaternion", frame=i)
                if parent[n] is None:
                    pb.location = basis.to_translation()
                    pb.keyframe_insert("location", frame=i)
        for n in order:
            pb = arm.pose.bones[n]
            pb.rotation_quaternion = (1, 0, 0, 0)
            pb.keyframe_insert("rotation_quaternion", frame=REST_FRAME)
            if parent[n] is None:
                pb.location = (0, 0, 0)
                pb.keyframe_insert("location", frame=REST_FRAME)
        sc.frame_start, sc.frame_end = 0, len(frames) - 1
        sc.frame_set(REST_FRAME)
        out = str(out_dir / (name + ".fbx"))
        bpy.ops.export_scene.fbx(filepath=out, use_selection=False, object_types={"ARMATURE"}, apply_unit_scale=True,
                                 apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y", add_leaf_bones=False,
                                 primary_bone_axis="Y", secondary_bone_axis="X", bake_anim=True, bake_anim_use_all_bones=True,
                                 bake_anim_use_nla_strips=False, bake_anim_use_all_actions=False, bake_anim_force_startend_keying=True,
                                 bake_anim_simplify_factor=0.0, path_mode="STRIP", embed_textures=False)
        forget_folder(out)
        arm.animation_data.action = None
        bpy.data.actions.remove(action)
    # 4. check: every file plays its source motion
    for t, name in mapping.items():
        frames, world = motion[t]
        fresh()
        bpy.ops.import_scene.fbx(filepath=str(out_dir / (name + ".fbx")), automatic_bone_orientation=False)
        a2 = armature()
        g0 = int(round(a2.animation_data.action.frame_range[0]))
        worst, where = 0.0, ""
        for i, frame in enumerate(world):
            bpy.context.scene.frame_set(g0 + i)
            for n, p in frame.items():
                e = ((a2.matrix_world @ a2.pose.bones[n].matrix).translation - p).length
                if e > worst: worst, where = e, "%s frame %d" % (n, i)
        ua = a2.matrix_world @ a2.data.bones["LeftLowerArm"].head_local - a2.matrix_world @ a2.data.bones["LeftUpperArm"].head_local
        ua.normalize()
        print("OCTAGON-CLIP %s.fbx: take %s, %d frames (%.2f s), worst joint error %.1f mm (%s), rest upper arm (%.2f %.2f %.2f)" % (
            name, t, len(world), (len(world) - 1) / FPS, worst * 1000, where, ua.x, ua.y, ua.z))


argv = sys.argv[sys.argv.index("--") + 1:]
if argv[0] == "model":
    model(argv[1], argv[2], argv[3], argv[4], int(argv[5]) if len(argv) > 5 else 40000)
elif argv[0] == "takes":
    takes(argv[1], argv[2], dict(a.split("=", 1) for a in argv[3:]))
else:
    raise SystemExit("model or takes")
