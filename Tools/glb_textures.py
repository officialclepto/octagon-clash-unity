"""Extract the three PBR textures of each staged GLB as PNG (base colour, normal, metallic-roughness)."""
import io, json, struct, sys, pathlib
from PIL import Image
src, out = pathlib.Path(sys.argv[1]), pathlib.Path(sys.argv[2])
for f in sorted(src.glob("*.glb")):
    key = f.stem.rsplit("-", 1)[0]
    raw = f.read_bytes(); n, = struct.unpack_from("<I", raw, 12); m = json.loads(raw[20:20 + n])
    binoff = 20 + n + 8
    def img(tex_index):
        t = m["textures"][tex_index]; si = t.get("source", t.get("extensions", {}).get("EXT_texture_webp", {}).get("source"))
        bv = m["bufferViews"][m["images"][si]["bufferView"]]
        data = raw[binoff + bv.get("byteOffset", 0): binoff + bv.get("byteOffset", 0) + bv["byteLength"]]
        return Image.open(io.BytesIO(data))
    mat = m["materials"][0]; d = out / key; d.mkdir(parents=True, exist_ok=True)
    pbr = mat["pbrMetallicRoughness"]
    a = img(pbr["baseColorTexture"]["index"]); a.save(d / f"{key}_albedo.png")
    nm = img(mat["normalTexture"]["index"]); nm.convert("RGB").save(d / f"{key}_normal.png")
    mr = img(pbr["metallicRoughnessTexture"]["index"]).convert("RGB")
    # Unity URP Lit wants metallic in R and smoothness in A: build that map from glTF (G = roughness, B = metallic).
    r, g, b = mr.split(); smooth = g.point(lambda v: 255 - v)
    Image.merge("RGBA", (b, b, b, smooth)).save(d / f"{key}_metal_smooth.png")
    print(key, a.size, a.mode, nm.size, mr.size)
