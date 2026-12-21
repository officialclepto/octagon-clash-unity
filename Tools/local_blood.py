# Build 008: the canvas blood from the owner's own Asset Store purchase, for game builds made on the owner's PC only.
#
#   python -I Tools/local_blood.py [path to "Blood splatter decal package.unitypackage"]
#
# Reads the package from Unity's Asset Store download cache (%APPDATA%/Unity/Asset Store-5.x/...) unless a path is given,
# takes three of its droplet splatters, cleans the faint tint some of them carry over the whole square, and writes them at
# 512 x 512 into Assets/TBC/Octagon/Local/Resources/OctagonLocal/Blood/. That folder is git-ignored: the Asset Store's Standard
# EULA lets the game ship them inside a build, not as files in a public repository. FightFx uses them for the canvas stains
# when they are there, and its own drawn stains when they are not (a clone from GitHub). The iPhone CI builds the IPA from the
# Xcode project exported on this PC, so it has them too.
# Needs Pillow (pip install pillow).
import hashlib, io, os, re, sys, tarfile

PICK = ["blood1.tif", "blood3.tif", "blood2.tif"]  # the droplet sprays; the long smears are too much for "a little blood"
HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, ".."))
LOCAL = os.path.join(ROOT, "Assets", "TBC", "Octagon", "Local")
OUT = os.path.join(LOCAL, "Resources", "OctagonLocal", "Blood")
TEMPLATE = os.path.join(ROOT, "Assets", "TBC", "Octagon", "Resources", "Octagon", "UI", "banner.png.meta")

def guid(path):
    """The same GUID every time for the same file, so a project copy synced from this one keeps its imports."""
    rel = os.path.relpath(path, ROOT).replace("\\", "/")
    return hashlib.md5(("octagon-local:" + rel).encode()).hexdigest()

def meta(path, body):
    with open(path + ".meta", "w", encoding="utf-8", newline="\n") as f:
        f.write(f"fileFormatVersion: 2\nguid: {guid(path)}\n" + body)

FOLDER = "folderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n"
TEXT = "TextScriptImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n"

def texture_meta():
    """A plain texture of the game's own, made for a decal: alpha as transparency, clamped, at most 512."""
    t = open(TEMPLATE, encoding="utf-8").read().split("\n", 2)[2]  # without fileFormatVersion and guid
    t = t.replace("alphaIsTransparency: 0", "alphaIsTransparency: 1")
    t = re.sub(r"wrap([UV]): 0", r"wrap\1: 1", t)
    t = re.sub(r"maxTextureSize: \d+", "maxTextureSize: 512", t)
    return t

def main():
    try:
        from PIL import Image
    except ImportError:  # python -I leaves the user's own site-packages out
        import site
        sys.path.append(site.getusersitepackages())
        from PIL import Image
    pkg = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.environ.get("APPDATA", ""), "Unity", "Asset Store-5.x",
        "NorSat Entertainment", "Textures MaterialsDecals", "Blood splatter decal package.unitypackage")
    if not os.path.isfile(pkg):
        sys.exit(f"not found: {pkg} (download it in Unity's Package Manager, My Assets, first)")
    found = {}
    with tarfile.open(pkg, "r:gz") as t:
        paths, assets = {}, {}
        for m in t.getmembers():
            parts = m.name.strip("./").split("/")
            if len(parts) != 2 or not m.isfile(): continue
            if parts[1] == "pathname": paths[parts[0]] = t.extractfile(m).read().decode("utf-8", "replace").splitlines()[0]
            elif parts[1] == "asset": assets[parts[0]] = m
        for g, p in paths.items():
            name = os.path.basename(p)
            if name in PICK and g in assets: found[name] = t.extractfile(assets[g]).read()
    os.makedirs(OUT, exist_ok=True)
    for i, name in enumerate(PICK):
        if name not in found: sys.exit(f"{name} is not in {pkg}")
        im = Image.open(io.BytesIO(found[name])).convert("RGBA")
        r, g, b, a = im.split()
        a = a.point(lambda v: 0 if v < 14 else v)  # the faint tint over the whole square
        im = Image.merge("RGBA", (r, g, b, a)).resize((512, 512), Image.LANCZOS)
        dst = os.path.join(OUT, f"blood_{'abc'[i]}.png")
        im.save(dst)
        meta(dst, texture_meta())
        print("wrote", os.path.relpath(dst, ROOT))
    note = os.path.join(LOCAL, "LOCAL-ONLY.txt")
    with open(note, "w", encoding="utf-8") as f:
        f.write("The owner's own Asset Store content (Standard EULA). Git-ignored: it goes into game builds made on this PC,\n"
                "never into the public repository. Blood: 'Blood splatter decal package' by NorSat / Saturn Entertainment,\n"
                "written here by Tools/local_blood.py.\n")
    meta(note, TEXT)
    for d in (LOCAL, os.path.dirname(os.path.dirname(OUT)), os.path.dirname(OUT), OUT):
        meta(d, FOLDER)

if __name__ == "__main__":
    main()
