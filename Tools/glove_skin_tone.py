# Build 008: the skin colour of each fighter's arms, for the bare fingers of the MMA gloves (FighterGloves.SkinTone).
#
#   "C:/Program Files/Blender Foundation/Blender 4.2/blender.exe" -b --factory-startup -P Tools/glove_skin_tone.py -- Assets/TBC/Octagon/Art/Fighters
#
# For every <key>/<key>.fbx: the corners of the faces skinned mostly to the arm and neck bones (most models have gloves painted on
# their hands, so not the hands), the albedo under each, the skin-coloured ones of those (so tattoos and painted gloves don't
# count), and their median. Prints the C# table, in sRGB like the texture (Material.SetColor takes sRGB).
import bpy, sys, os

root = os.path.abspath(sys.argv[sys.argv.index("--") + 1])
rows = []
for key in sorted(os.listdir(root)):
    fbx = os.path.join(root, key, key + ".fbx")
    png = os.path.join(root, key, key + "_albedo.png")
    if key == "belt" or not os.path.isfile(fbx) or not os.path.isfile(png):
        continue
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=fbx)
    img = bpy.data.images.load(png)
    w, h = img.size
    px = img.pixels[:]
    def at(u, v):
        x = min(w - 1, max(0, int(u % 1.0 * w))); y = min(h - 1, max(0, int(v % 1.0 * h)))
        i = (y * w + x) * 4
        return (px[i], px[i + 1], px[i + 2])
    seen = []
    for ob in bpy.context.scene.objects:
        if ob.type != "MESH" or not ob.data.uv_layers:
            continue
        parts = [g.index for g in ob.vertex_groups if any(k in g.name.lower() for k in ("forearm", "lowerarm", "upperarm", "neck")) or g.name.lower().endswith("arm")]
        if not parts:
            continue
        me = ob.data
        wanted = {v.index for v in me.vertices if sum(g.weight for g in v.groups if g.group in parts) > .6}
        uv = me.uv_layers.active.data
        for poly in me.polygons:
            for li in poly.loop_indices:
                if me.loops[li].vertex_index in wanted:
                    seen.append(at(uv[li].uv.x, uv[li].uv.y))
    skin = [c for c in seen if c[0] > .12 and c[0] > c[2] * 1.15 and c[0] >= c[1]]
    if len(skin) > 20:
        seen = skin
    if not seen:
        print(f"GLOVESKIN {key}: no arm found")
        continue
    med = tuple(sorted(c[k] for c in seen)[len(seen) // 2] for k in range(3))
    rows.append((key, med, len(seen)))
    print(f"GLOVESKIN {key}: {med[0]:.3f} {med[1]:.3f} {med[2]:.3f} from {len(seen)} corners")
print("GLOVESKIN table:")
for key, (r, g, b), n in rows:
    print(f'GLOVESKIN             {{ "{key}", new Color({r:.3f}f, {g:.3f}f, {b:.3f}f) }},')
