# Blender (background) script: GLB -> FBX for Unity Humanoid import. Geometry + skin + armature only; textures are extracted separately.
import bpy, sys, pathlib

from mathutils import Vector, Matrix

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
        rebind_tpose(arm[0], meshes)
    bpy.ops.export_scene.fbx(filepath=str(d / (key + ".fbx")), use_selection=False, object_types={"ARMATURE", "MESH", "EMPTY"},
                             apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y",
                             add_leaf_bones=False, primary_bone_axis="Y", secondary_bone_axis="X", bake_anim=False,
                             path_mode="STRIP", embed_textures=False, mesh_smooth_type="FACE", use_armature_deform_only=False)
    dims = max((m.dimensions.z for m in meshes), default=0)
    print("OCTAGON-FBX", key, "armature" if arm else "static", "verts", sum(len(m.data.vertices) for m in meshes), "height %.3f" % dims,
          "bones", len(arm[0].data.bones) if arm else 0)
