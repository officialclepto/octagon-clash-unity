"""Owner's Meshy venue GLBs -> game-ready FBX (Build 007).

blender -b --factory-startup -P Tools/venue_glb_to_fbx.py -- <arena.glb> <cage.glb> <out dir> [arena tris] [cage tris]

Writes arena.fbx, cage.fbx and venue_layout.json into <out dir>. The models are placed in Blender so that, after the
FBX export below (forward -Z, up Y) and Unity's import, they sit around the fight simulation's octagon with an identity
transform: Unity (x, y, z) = (-blender x, blender z, -blender y) (checked in Unity: the arena's world bounds).

Measurements (tools in the Build 007 notes; Blender Z-up after the glTF import):
  cage  : fence rail centre (0, 0.0899), rail apothem 0.7659 (flat sides on the axes), mat z -0.1255, base z -0.2458,
          stairs on -Y. Scaled so the rail line is the game's fence line (Arena.FenceApothem 4.45 m) and turned 22.5 deg
          so its flat sides match the simulation's octagon and its stairs face the red corner's ramp.
  arena : stage centre (0, -0.1146), stage apothem 0.465 (flat sides at 22.5 deg, as in the simulation), stage top
          z -0.1458, floor z -0.2746; two walkout ramps toward +Y. Scaled 12x so the stage holds the cage platform;
          stage top 1 cm under the cage base; turned 180 deg so the ramps come in behind the cage (Unity +Z, away from
          the broadcast side). Ramp "right" (blender +X before the turn) is the blue corner's (Unity x > 0).
"""
import bpy, bmesh, sys, os, json, math
import numpy as np

argv = sys.argv[sys.argv.index("--") + 1:]
ARENA, CAGE, OUT = argv[0], argv[1], argv[2]
ARENA_TRIS = int(argv[3]) if len(argv) > 3 else 150000
CAGE_TRIS = int(argv[4]) if len(argv) > 4 else 70000

FENCE_APOTHEM = 4.45
CAGE_CENTRE, CAGE_RAIL, CAGE_MAT_Z, CAGE_BASE_Z = (0.0, 0.08988), 0.76592, -0.12553, -0.24579
CAGE_SCALE = FENCE_APOTHEM / CAGE_RAIL
CAGE_TURN_DEG = 22.5
CAGE_TURN = math.radians(CAGE_TURN_DEG)
ARENA_CENTRE, ARENA_STAGE_Z, ARENA_FLOOR_Z, ARENA_STAGE_AP = (0.0, -0.11457), -0.14584, -0.27463, 0.465
ARENA_SCALE = 12.0
CAGE_BASE_Y = (CAGE_BASE_Z - CAGE_MAT_Z) * CAGE_SCALE          # about -0.70 m: the cage platform stands here
STAGE_Y = CAGE_BASE_Y - .01
# walkout ramps (arena model units): PCA centre line of each ramp's up-facing faces
RAMPS = {"right": ((0.52659, 0.51456), (0.43990, 0.89805), (-0.42, 0.33)),
         "left": ((-0.52691, 0.51454), (-0.43294, 0.90142), (-0.44, 0.33))}


def load(path):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=path)
    objs = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    o = objs[0]
    # bake the import transform into the vertices before the helper objects go
    m = o.matrix_world.copy()
    o.parent = None
    o.data.transform(m); o.matrix_world.identity()
    for x in list(bpy.context.scene.objects):
        if x is not o: bpy.data.objects.remove(x, do_unlink=True)
    bpy.context.view_layer.objects.active = o
    o.select_set(True)
    if o.data.has_custom_normals: bpy.ops.mesh.customdata_custom_splitnormals_clear()
    return o


def verts(me):
    co = np.empty(len(me.vertices) * 3); me.vertices.foreach_get("co", co); return co.reshape(-1, 3)


def set_verts(me, co):
    me.vertices.foreach_set("co", co.astype(np.float32).ravel()); me.update()


def octagon(p, phase):
    a = np.arange(8) * math.pi / 4 + phase
    n = np.stack([np.cos(a), np.sin(a)], 1)
    return (p[:, :2] @ n.T).max(1)


def delete_faces(o, pick):
    """pick(centres, normals) -> bool mask of the faces to delete."""
    me = o.data
    n = len(me.polygons)
    ctr = np.empty(n * 3); me.polygons.foreach_get("center", ctr); ctr = ctr.reshape(-1, 3)
    nrm = np.empty(n * 3); me.polygons.foreach_get("normal", nrm); nrm = nrm.reshape(-1, 3)
    kill = np.nonzero(pick(ctr, nrm))[0]
    bm = bmesh.new(); bm.from_mesh(me); bm.faces.ensure_lookup_table()
    bmesh.ops.delete(bm, geom=[bm.faces[i] for i in kill], context="FACES")
    bm.to_mesh(me); bm.free(); me.update()
    return len(kill)


def shrink(m, k):
    """Erode a mask by k cells, square neighbourhood."""
    m = m.copy()
    for _ in range(k):
        n = m.copy()
        n[1:] &= m[:-1]; n[:-1] &= m[1:]; n[:, 1:] &= m[:, :-1]; n[:, :-1] &= m[:, 1:]
        m = n
    return m


def grow(m, k): return ~shrink(~m, k)


def trim_net(o):
    """The model's own net was cut out of its eight panels, but stubs of it were left sticking out of the frames all round, and the game draws
    its chain-link there. Seen from the front of a panel the frames, posts and door are at least 8 cm thick and a wire is 1 to 3 cm: whatever
    disappears when the front view is eroded by 3 cm and grown back is wire. The small holes where the stubs met the frames are closed."""
    me = o.data
    n = len(me.polygons)
    ctr = np.empty(n * 3); me.polygons.foreach_get("center", ctr); ctr = ctr.reshape(-1, 3)
    me.calc_loop_triangles()
    tri = np.empty(len(me.loop_triangles) * 3, int); me.loop_triangles.foreach_get("vertices", tri)
    t = verts(me)[tri.reshape(-1, 3)]
    longest = np.sqrt(np.max([((t[:, i] - t[:, i - 1]) ** 2).sum(1) for i in range(3)], axis=0))
    # points on every triangle, closer together than a cell whatever its size
    grids = [([(i / k, j / k, 1 - (i + j) / k) for i in range(k + 1) for j in range(k + 1 - i)], (longest >= lo) & (longest < hi))
             for k, lo, hi in ((3, 0, .02), (12, .02, .10), (60, .10, .5), (400, .5, 99))]
    kill = np.zeros(n, bool)
    cell, half, low, high = .01, 1.9, -.2, 2.5
    w, h = int(round(2 * half / cell)), int(round((high - low) / cell))
    for k in range(8):
        a = k * math.pi / 4 + math.pi / 8
        nx, ny = math.cos(a), math.sin(a)
        d = ctr[:, 0] * nx + ctr[:, 1] * ny; u = -ctr[:, 0] * ny + ctr[:, 1] * nx; z = ctr[:, 2]
        near = np.nonzero((np.abs(d - FENCE_APOTHEM) < .35) & (np.abs(u) < half) & (z > low) & (z < high))[0]
        x = ((u[near] + half) / cell).astype(int).clip(0, w - 1); y = ((z[near] - low) / cell).astype(int).clip(0, h - 1)
        front = np.abs(t[:, 0, 0] * nx + t[:, 0, 1] * ny - FENCE_APOTHEM) < .4
        seen = np.zeros((h + 20, w + 20), bool)
        for grid, size in grids:
            here = t[front & size]
            for g in grid if len(here) else ():
                q = here[:, 0] * g[0] + here[:, 1] * g[1] + here[:, 2] * g[2]
                qu = -q[:, 0] * ny + q[:, 1] * nx
                inside = (np.abs(qu) < half) & (q[:, 2] > low) & (q[:, 2] < high)
                seen[((q[inside, 2] - low) / cell).astype(int) + 10, ((qu[inside] + half) / cell).astype(int) + 10] = True
        solid = grow(shrink(seen, 3), 4)                   # frames, posts, the door (and 1 cm round them)
        wire = ~solid[y + 10, x + 10] & (np.abs(u[near]) < 1.72) & (z[near] > .1) & (z[near] < 2.0)
        kill[near[wire]] = True
    gone = int(kill.sum())
    bm = bmesh.new(); bm.from_mesh(me); bm.faces.ensure_lookup_table()
    faces = [bm.faces[i] for i in np.nonzero(kill)[0]]
    rim = {v for f in faces for v in f.verts}
    bmesh.ops.delete(bm, geom=faces, context="FACES")
    edges = [e for e in bm.edges if e.is_valid and e.is_boundary and e.verts[0] in rim and e.verts[1] in rim]
    filled = bmesh.ops.holes_fill(bm, edges=edges, sides=400)["faces"]
    bmesh.ops.triangulate(bm, faces=filled)
    loose = [v for v in bm.verts if not v.link_faces]
    bmesh.ops.delete(bm, geom=loose, context="VERTS")
    bm.to_mesh(me); bm.free(); me.update()
    return gone, len(filled)


def decimate(o, tris):
    me = o.data
    me.calc_loop_triangles()
    have = len(me.loop_triangles)
    if have > tris:
        m = o.modifiers.new("decimate", "DECIMATE")
        m.decimate_type = "COLLAPSE"; m.ratio = tris / have; m.use_collapse_triangulate = True
        bpy.ops.object.modifier_apply(modifier=m.name)
    me.calc_loop_triangles()
    return have, len(me.loop_triangles)


def forget_folder(path):
    """Blender writes the full path of the export folder (with the Windows user name) into the FBX's texture nodes, even with
    path_mode STRIP. Overwrite it with the same number of bytes, so the binary file's string lengths stay right."""
    folder = os.path.dirname(os.path.abspath(path)).encode("utf-8")
    with open(path, "rb") as f: data = f.read()
    with open(path, "wb") as f: f.write(data.replace(folder, b"_" * len(folder)))


def finish(o, name, path):
    o.name = name; o.data.name = name
    bpy.ops.object.shade_smooth_by_angle(angle=math.radians(40))
    bpy.ops.export_scene.fbx(filepath=path, use_selection=False, object_types={"MESH"}, apply_unit_scale=True,
                             apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y", path_mode="STRIP",
                             embed_textures=False, mesh_smooth_type="FACE", use_mesh_modifiers=True)
    forget_folder(path)


def unity(p):  # blender world -> unity world
    return [round(-float(p[0]), 4), round(float(p[2]), 4), round(-float(p[1]), 4)]


layout = {}

# ------------------------------------------------------------------ cage
o = load(CAGE)
co = verts(o.data)
co[:, 0] -= CAGE_CENTRE[0]; co[:, 1] -= CAGE_CENTRE[1]; co[:, 2] -= CAGE_MAT_Z
co *= CAGE_SCALE
c, s = math.cos(CAGE_TURN), math.sin(CAGE_TURN)
co[:, :2] = co[:, :2] @ np.array([[c, s], [-s, c]])
set_verts(o.data, co)
# the game draws its own mat (owner's printed logo, a few mm up) and chain-link fence: drop the model's flat mat faces
# inside the fence line; the padding and posts round the fence (mostly vertical faces from 4.26 m out) stay whole
gone = delete_faces(o, lambda p, n: (octagon(p, math.pi / 8) < FENCE_APOTHEM) & (p[:, 2] < .03) & (n[:, 2] > .85))
wires, closed = trim_net(o)
before, after = decimate(o, CAGE_TRIS)
finish(o, "Cage", OUT + "/cage.fbx")
layout["cage"] = dict(scale=CAGE_SCALE, turn_deg=CAGE_TURN_DEG, mat_faces_removed=gone, net_faces_removed=wires, holes_closed=closed, tris_before=before, tris=after,
                      base_y=round(CAGE_BASE_Y, 4), top_y=round(float(co[:, 2].max()), 4))
print("cage", layout["cage"])

# ------------------------------------------------------------------ arena
o = load(ARENA)
me = o.data
co = verts(me)
co[:, 0] -= ARENA_CENTRE[0]; co[:, 1] -= ARENA_CENTRE[1]; co[:, 2] -= ARENA_STAGE_Z
co *= ARENA_SCALE
co[:, :2] *= -1  # turn 180 deg: ramps behind the cage
co[:, 2] += STAGE_Y
set_verts(me, co)
# walk paths before decimation: median height of the up-facing ramp surface along each centre line
n = len(me.polygons)
ctr = np.empty(n * 3); me.polygons.foreach_get("center", ctr); ctr = ctr.reshape(-1, 3)
nrm = np.empty(n * 3); me.polygons.foreach_get("normal", nrm); nrm = nrm.reshape(-1, 3)
up = (nrm[:, 2] > .9) & (ctr[:, 2] > STAGE_Y - .6) & (ctr[:, 2] < STAGE_Y + .4)
upc = ctr[up]
paths = {}
for side, (mid, d, (t0, t1)) in RAMPS.items():
    pts = []
    for t in np.linspace(t1, t0, 15):
        mx = -(mid[0] + d[0] * t - ARENA_CENTRE[0]) * ARENA_SCALE  # the 180 deg turn
        my = -(mid[1] + d[1] * t - ARENA_CENTRE[1]) * ARENA_SCALE
        near = np.hypot(upc[:, 0] - mx, upc[:, 1] - my) < .45
        z = float(np.median(upc[near, 2])) if near.sum() > 3 else None
        pts.append(dict(t=round(float(t), 3), unity=unity((mx, my, z if z is not None else STAGE_Y)), samples=int(near.sum())))
    paths[side] = pts
layout["walk"] = paths
# arena footprint (any geometry above the floor), 1 m cells in unity x/z over [-24, 24): '#' = occupied
floor_y = (ARENA_FLOOR_Z - ARENA_STAGE_Z) * ARENA_SCALE + STAGE_Y
grid = [["." for _ in range(48)] for _ in range(48)]
occ = ctr[ctr[:, 2] > floor_y + .25]
for p in occ[:: max(1, len(occ) // 400000)]:
    ux, uz = -p[0], -p[1]
    i, j = int(math.floor(uz + 24)), int(math.floor(ux + 24))
    if 0 <= i < 48 and 0 <= j < 48: grid[i][j] = "#"
layout["footprint"] = dict(origin=[-24, -24], cell=1.0, rows_from_min_z=["".join(r) for r in grid])
layout["arena"] = dict(scale=ARENA_SCALE, stage_y=round(STAGE_Y, 4), floor_y=round(floor_y, 4),
                       stage_apothem=round(ARENA_STAGE_AP * ARENA_SCALE, 3),
                       bounds_unity_min=unity((co[:, 0].max(), co[:, 1].max(), co[:, 2].min())),
                       bounds_unity_max=unity((co[:, 0].min(), co[:, 1].min(), co[:, 2].max())))
# under the cage: the stage top is hidden by the cage platform
platform = (.85 - .02) * CAGE_SCALE
gone = delete_faces(o, lambda p, n: (octagon(p, math.pi / 8) < platform - .3) & (p[:, 2] > STAGE_Y - .05))
before, after = decimate(o, ARENA_TRIS)
layout["arena"].update(hidden_faces_removed=gone, tris_before=before, tris=after)
finish(o, "Arena", OUT + "/arena.fbx")
print("arena", layout["arena"])
json.dump(layout, open(OUT + "/venue_layout.json", "w"), indent=1)
print("done")
