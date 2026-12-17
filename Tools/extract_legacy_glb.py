"""Extract embedded source GLBs safely to a separate staging folder. Python 3."""
import argparse, base64, hashlib, json, pathlib, re, struct, sys

def extract(source, out):
    files = [source / name for name in ("model.js", "cast.js", "flight.js")] + sorted((source / "www" / "models").glob("*.js"))
    files = [f for f in files if f.is_file()]
    paths = []
    for f in files:
        if f.name not in {"model.js", "cast.js", "flight.js"} and f.parent.name != "models":
            continue
        text = f.read_text(encoding="utf-8")
        for idx, match in enumerate(re.finditer(r'["\'](Z2xURg[A-Za-z0-9+/=]+)["\']', text)):
            raw = base64.b64decode(match.group(1), validate=True)
            magic, version, length = struct.unpack_from("<4sII", raw)
            if magic != b"glTF" or version != 2 or length != len(raw):
                raise ValueError(f"Invalid GLB header: {f}:{idx}")
            offset, model = 12, None
            while offset < length:
                count, kind = struct.unpack_from("<II", raw, offset); offset += 8
                if offset + count > length: raise ValueError(f"Invalid GLB chunk: {f}:{idx}")
                if kind == 0x4E4F534A: model = json.loads(raw[offset:offset+count])
                offset += count
            if model is None or offset != length: raise ValueError(f"Missing GLB JSON: {f}:{idx}")
            name = f"{f.stem}-{idx}.glb"
            target = out / name
            checksum=hashlib.sha256(raw).hexdigest()
            if target.exists() and hashlib.sha256(target.read_bytes()).hexdigest()!=checksum:
                raise FileExistsError(f"Refusing to replace {target}")
            target.write_bytes(raw)
            paths.append(dict(source=str(f.relative_to(source)),file=name,sha256=checksum,bytes=len(raw),
                              skins=len(model.get("skins",[])),meshes=len(model.get("meshes",[])),
                              animations=[a.get("name","unnamed") for a in model.get("animations",[])],
                              extensions=model.get("extensionsUsed",[])))
    if not paths: raise RuntimeError("No legacy GLBs found. Check source folder.")
    (out/"manifest.json").write_text(json.dumps(paths,indent=2),encoding="utf-8")
    return paths

if __name__ == "__main__":
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument("source",type=pathlib.Path,help="Original game checkout (not Unity project)")
    p.add_argument("output",type=pathlib.Path,help="Separate staging directory outside repository")
    a=p.parse_args();source=a.source.resolve();out=a.output.resolve()
    if not source.is_dir(): p.error("Source directory does not exist")
    if out==source or source in out.parents: p.error("Output must be outside the original checkout")
    out.mkdir(parents=True,exist_ok=True)
    print(f"Extracted {len(extract(source,out))} GLBs. Inspect manifest.json before import.")
