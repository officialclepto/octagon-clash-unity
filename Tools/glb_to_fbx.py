# Blender (background) script: GLB -> FBX for Unity Humanoid import. Geometry + skin + armature only; textures are extracted separately.
import bpy, sys, os, pathlib

from mathutils import Vector, Matrix

def forget_folder(path):
    """Blender writes the full path of the export folder (with the Windows user name) into the FBX's texture nodes, even with
    path_mode STRIP. Overwrite it with the same number of bytes, so the binary file's string lengths stay right."""
    folder = os.path.dirname(os.path.abspath(path)).encode("utf-8")
    with open(path, "rb") as f: data = f.read()
    with open(path, "wb") as f: f.write(data.replace(folder, b"_" * len(folder)))

def clean_arm_weights(arm, meshes):
    """Build 005 fix: the rigs in the Babylon GLBs gave hundreds of thigh/shorts vertices on some bodies (cf_lean, cf_mid, cf_ath,
    cf_heavy) 30-47% weight on the arm, forearm and hand bones, because the A-pose hands hang beside the thighs. Raising the
    arms (the T-pose rebind below, and every guard pose in game) then drags flaps of shorts toward the elbows.
    Any vertex below Spine1 whose strongest bone is not an arm bone loses its arm weights; the rest are renormalised.
    Must run before rebind_tpose, which bakes the current deformation into the mesh."""
    def is_arm(name):
        n = name.replace("mixamorig:", "")
        return any(n.startswith(s + "Arm") or n.startswith(s + "ForeArm") or n.startswith(s + "Hand") for s in ("Left", "Right"))
    spine1 = arm.data.bones.get("mixamorig:Spine1")
    if spine1 is None: return 0
    top = (arm.matrix_world @ spine1.head_local).z
    cleaned = 0
    for me in meshes:
        groups = {vg.index: vg for vg in me.vertex_groups}
        arm_groups = {i for i, vg in groups.items() if is_arm(vg.name)}
        for v in me.data.vertices:
            ws = [(e.weight, e.group) for e in v.groups if e.weight > 1e-6]
            if not ws or max(ws)[1] in arm_groups or (me.matrix_world @ v.co).z >= top: continue
            bad = [g for _, g in ws if g in arm_groups]
            if not bad: continue
            for g in bad: groups[g].remove([v.index])
            keep = [(w, g) for w, g in ws if g not in arm_groups]
            total = sum(w for w, _ in keep)
            for w, g in keep: groups[g].add([v.index], w / total, "REPLACE")
            cleaned += 1
    print("OCTAGON-FBX cleaned arm weights on", cleaned, "lower-body vertices")
    return cleaned

def clean_hand_weights(arm, meshes):
    """Build 005 fix, the mirror of clean_arm_weights: on the same bodies, forearm and hand vertices carried up to 43% weight on
    the thigh they rested against (and some upper-arm vertices on the hips). Raising the guard then pulled strips of the hands
    and wrists back toward the thighs. Forearm- and hand-dominant vertices keep only their own arm's weights; upper-arm-dominant
    vertices lose hip, leg and other-arm weights (torso and shoulder weights at the armpit stay). Must run before rebind_tpose."""
    def part(name):
        n = name.replace("mixamorig:", "")
        for s in ("Left", "Right"):
            if n.startswith(s):
                r = n[len(s):]
                if r == "Arm": return s, "uparm"
                if r == "ForeArm": return s, "forearm"
                if r.startswith("Hand"): return s, "hand"
                if r.startswith(("UpLeg", "Leg", "Foot", "Toe")): return s, "leg"
                return s, "other"
        return None, "leg" if n.startswith("Hips") else "other"
    chain = ("uparm", "forearm", "hand")
    cleaned = 0
    for me in meshes:
        groups = {vg.index: vg for vg in me.vertex_groups}
        info = {i: part(vg.name) for i, vg in groups.items()}
        for v in me.data.vertices:
            ws = [(e.weight, e.group) for e in v.groups if e.weight > 1e-6]
            if not ws: continue
            side, kind = info[max(ws)[1]]
            if kind in ("forearm", "hand"):
                bad = [g for _, g in ws if not (info[g][0] == side and info[g][1] in chain)]
            elif kind == "uparm":
                bad = [g for _, g in ws if info[g][1] == "leg" or (info[g][0] not in (None, side) and info[g][1] in chain)]
            else: continue
            if not bad: continue
            for g in bad: groups[g].remove([v.index])
            keep = [(w, g) for w, g in ws if g not in bad]
            total = sum(w for w, _ in keep)
            for w, g in keep: groups[g].add([v.index], w / total, "REPLACE")
            cleaned += 1
    print("OCTAGON-FBX cleaned hand weights on", cleaned, "arm vertices")
    return cleaned

def rebind_tpose(arm, meshes):
    """Babylon rigs are bound in an A-pose (upper arms ~60 deg down). Unity Humanoid treats the bind pose as the T-pose,
    so pose the arms horizontal (shoulder -> arm -> forearm -> hand along +/-X), bake that into the mesh and make it the rest pose."""
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode="POSE")
    pbs = arm.pose.bones
    for side, sign in (("Left", 1), ("Right", -1)):
        for name in ("Arm", "ForeArm", "Hand"):
            pb = pbs.get("mixamorig:" + side + name)
            if pb is None: continue
            bpy.context.view_layer.update()
            head = arm.matrix_world @ pb.head; tail = arm.matrix_world @ pb.tail
            cur = (tail - head).normalized()
            want = Vector((sign, 0, 0)) if name != "Hand" else Vector((sign, 0, 0))
            rot = cur.rotation_difference(want).to_matrix().to_4x4()
            m = arm.matrix_world @ pb.matrix
            m = Matrix.Translation(head) @ rot @ Matrix.Translation(-head) @ m
            pb.matrix = arm.matrix_world.inverted() @ m
    bpy.context.view_layer.update()
    bpy.ops.object.mode_set(mode="OBJECT")
    for me in meshes:
        if me.data.shape_keys:
            me.shape_key_clear()
        mods = [md for md in me.modifiers if md.type == "ARMATURE"]
        if not mods: continue
        bpy.context.view_layer.objects.active = me
        name = mods[0].name
        bpy.ops.object.modifier_apply(modifier=name)
        md = me.modifiers.new("Armature", "ARMATURE"); md.object = arm
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode="POSE")
    bpy.ops.pose.armature_apply(selected=False)
    bpy.ops.object.mode_set(mode="OBJECT")
    la = arm.data.bones.get("mixamorig:LeftArm"); lf = arm.data.bones.get("mixamorig:LeftForeArm")
    print("OCTAGON-FBX tpose", arm.name, "LeftArm head", tuple(round(x, 3) for x in la.head_local), "LeftForeArm head", tuple(round(x, 3) for x in lf.head_local))

argv = sys.argv[sys.argv.index("--") + 1:]
src, out = pathlib.Path(argv[0]), pathlib.Path(argv[1])
for f in sorted(src.glob("*.glb")):
    key = f.stem.rsplit("-", 1)[0]
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=str(f), import_shading="NORMALS")
    for a in list(bpy.data.actions): bpy.data.actions.remove(a)
    for o in bpy.data.objects:
        if o.animation_data: o.animation_data_clear()
    arm = [o for o in bpy.data.objects if o.type == "ARMATURE"]
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    if arm:
        # Babylon GLBs carry an unskinned helper icosphere (r = 1 m); a rigged character keeps only skinned meshes
        for m in [m for m in meshes if not m.vertex_groups or not any(md.type == "ARMATURE" for md in m.modifiers)]:
            print("OCTAGON-FBX dropped unskinned mesh", m.name, tuple(round(x, 2) for x in m.dimensions))
            bpy.data.objects.remove(m, do_unlink=True)
        meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    d = out / key; d.mkdir(parents=True, exist_ok=True)
    for m in meshes:
        m.name = key + "_Body" if arm else key
        for s in m.material_slots:
            if s.material: s.material.name = key + "_Mat"
    if arm:
        arm[0].name = key + "_Armature"
        if arm[0].pose:
            for pb in arm[0].pose.bones: pb.location = (0, 0, 0); pb.rotation_quaternion = (1, 0, 0, 0); pb.scale = (1, 1, 1)
        clean_arm_weights(arm[0], meshes)
        clean_hand_weights(arm[0], meshes)
        rebind_tpose(arm[0], meshes)
    bpy.ops.export_scene.fbx(filepath=str(d / (key + ".fbx")), use_selection=False, object_types={"ARMATURE", "MESH", "EMPTY"},
                             apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y",
                             add_leaf_bones=False, primary_bone_axis="Y", secondary_bone_axis="X", bake_anim=False,
                             path_mode="STRIP", embed_textures=False, mesh_smooth_type="FACE", use_armature_deform_only=False)
    forget_folder(str(d / (key + ".fbx")))
    dims = max((m.dimensions.z for m in meshes), default=0)
    print("OCTAGON-FBX", key, "armature" if arm else "static", "verts", sum(len(m.data.vertices) for m in meshes), "height %.3f" % dims,
          "bones", len(arm[0].data.bones) if arm else 0)
