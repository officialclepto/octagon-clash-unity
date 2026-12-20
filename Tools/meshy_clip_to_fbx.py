"""One animation out of a Meshy character GLB -> an armature-only FBX clip for Unity Humanoid (Build 007).

blender -b --factory-startup -P Tools/meshy_clip_to_fbx.py -- <character.glb> <action name> <out.fbx>

Meshy's "animate" exports hold a character with several named actions ("Walking", "Running", ...). Their rig is bound in an
A-pose, and Unity Humanoid reads the bind pose as the T-pose, so the arms would play about 60 degrees too high. This
tool samples every bone of one action, turns the arms of the rest pose horizontal (as Tools/glb_to_fbx.py does for the
bodies), and writes the same motion back on the new rest pose. No mesh is exported, like a Mixamo "without skin" download.
It then re-imports the FBX and prints the worst joint error against the source.
"""
import bpy, sys, pathlib
from mathutils import Matrix, Vector

argv = sys.argv[sys.argv.index("--") + 1:]
SRC, ACTION, OUT = argv[0], argv[1], pathlib.Path(argv[2])
FPS = 30  # Meshy's clips are keyed at 30 fps
PREFIX = "mixamorig:"


def fresh():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.render.fps = FPS


def armature():
    return next(o for o in bpy.context.scene.objects if o.type == "ARMATURE")


def parents_first(arm):
    out = []
    def walk(b):
        out.append(b.name)
        for c in b.children: walk(c)
    for b in arm.data.bones:
        if b.parent is None: walk(b)
    return out


fresh()
bpy.ops.import_scene.gltf(filepath=SRC)
arm = armature()
names = [a.name for a in bpy.data.actions]
act = next((a for a in bpy.data.actions if a.name == ACTION), None) or \
      next((a for a in bpy.data.actions if a.name.startswith(ACTION + "_")), None)
if act is None: raise SystemExit("no action %r in %s" % (ACTION, names))
for t in list(arm.animation_data.nla_tracks): arm.animation_data.nla_tracks.remove(t)
arm.animation_data.action = act
f0, f1 = (int(round(x)) for x in act.frame_range)
order = parents_first(arm)

# 1. the motion: every bone's armature-space matrix on every frame
motion, world = [], []
for f in range(f0, f1 + 1):
    bpy.context.scene.frame_set(f)
    motion.append({n: arm.pose.bones[n].matrix.copy() for n in order})
    world.append({n: (arm.matrix_world @ arm.pose.bones[n].matrix).translation.copy() for n in order})

# 2. skeleton only, back at rest, then the arms along +/-X as the new rest pose
for o in [o for o in bpy.data.objects if o is not arm and o.type != "EMPTY"]: bpy.data.objects.remove(o, do_unlink=True)
arm.animation_data_clear()
for a in list(bpy.data.actions): bpy.data.actions.remove(a)
bpy.context.scene.frame_set(0)
for pb in arm.pose.bones:
    pb.rotation_mode = "QUATERNION"
    pb.matrix_basis = Matrix.Identity(4)
bpy.context.view_layer.objects.active = arm
bpy.ops.object.mode_set(mode="POSE")
for side, sign in (("Left", 1), ("Right", -1)):
    for part in ("Arm", "ForeArm", "Hand"):
        pb = arm.pose.bones.get(PREFIX + side + part)
        if pb is None: continue
        bpy.context.view_layer.update()
        head, tail = arm.matrix_world @ pb.head, arm.matrix_world @ pb.tail
        rot = (tail - head).normalized().rotation_difference(Vector((sign, 0, 0))).to_matrix().to_4x4()
        m = Matrix.Translation(head) @ rot @ Matrix.Translation(-head) @ arm.matrix_world @ pb.matrix
        pb.matrix = arm.matrix_world.inverted() @ m
bpy.context.view_layer.update()
bpy.ops.pose.armature_apply(selected=False)
bpy.ops.object.mode_set(mode="OBJECT")

# 3. the same motion on the new rest pose. basis = rest_local^-1 * pose_local, so no bone needs its parent evaluated first
rest = {b.name: (b.parent.matrix_local.inverted() @ b.matrix_local) if b.parent else b.matrix_local.copy() for b in arm.data.bones}
parent = {b.name: b.parent.name if b.parent else None for b in arm.data.bones}
action = bpy.data.actions.new(OUT.stem)
arm.animation_data_create().action = action
last = {}
for i, frame in enumerate(motion):
    for n in order:
        local = frame[parent[n]].inverted() @ frame[n] if parent[n] else frame[n]
        basis = rest[n].inverted() @ local
        pb = arm.pose.bones[n]
        q = basis.to_quaternion()
        if n in last and q.dot(last[n]) < 0: q.negate()  # no flips between keys
        last[n] = q.copy()
        pb.rotation_quaternion = q
        pb.keyframe_insert("rotation_quaternion", frame=i)
        if parent[n] is None:
            pb.location = basis.to_translation()
            pb.keyframe_insert("location", frame=i)
# a skin-less FBX carries no bind pose, so importers (Unity too) take the node transforms as the rest pose, and Blender
# writes those from the current frame: key the T-pose ahead of the clip and export while standing on that frame
REST_FRAME = -10
for n in order:
    pb = arm.pose.bones[n]
    pb.rotation_quaternion = (1, 0, 0, 0)
    pb.keyframe_insert("rotation_quaternion", frame=REST_FRAME)
    if parent[n] is None:
        pb.location = (0, 0, 0)
        pb.keyframe_insert("location", frame=REST_FRAME)
sc = bpy.context.scene
sc.frame_start, sc.frame_end = 0, len(motion) - 1
sc.frame_set(REST_FRAME)
arm.name = "Armature"
OUT.parent.mkdir(parents=True, exist_ok=True)
bpy.ops.export_scene.fbx(filepath=str(OUT), use_selection=False, object_types={"ARMATURE"}, apply_unit_scale=True,
                         apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y", add_leaf_bones=False,
                         primary_bone_axis="Y", secondary_bone_axis="X", bake_anim=True, bake_anim_use_all_bones=True,
                         bake_anim_use_nla_strips=False, bake_anim_use_all_actions=False, bake_anim_force_startend_keying=True,
                         bake_anim_simplify_factor=0.0, path_mode="STRIP", embed_textures=False)

# 4. check: the FBX plays the source motion
fresh()
bpy.ops.import_scene.fbx(filepath=str(OUT), automatic_bone_orientation=False)
arm = armature()
g0 = int(round(arm.animation_data.action.frame_range[0]))
worst, where = 0.0, ""
for i, frame in enumerate(world):
    bpy.context.scene.frame_set(g0 + i)
    for n, p in frame.items():
        pb = arm.pose.bones.get(n)
        if pb is None: raise SystemExit("bone lost in the FBX: " + n)
        e = ((arm.matrix_world @ pb.matrix).translation - p).length
        if e > worst: worst, where = e, "%s frame %d" % (n, i)
la = arm.data.bones[PREFIX + "LeftArm"]
d = (la.tail_local - la.head_local).normalized()
if abs(d.x) < .99: raise SystemExit("the FBX rest pose is not a T-pose: upper arm (%.2f %.2f %.2f)" % tuple(d))
print("OCTAGON-CLIP %s: %s, %d frames at %d fps (%.2f s), %d bones, worst joint error %.1f mm (%s), rest upper arm (%.2f %.2f %.2f)" % (
    OUT.name, ACTION, len(world), FPS, (len(world) - 1) / FPS, len(order), worst * 1000, where, *d))
