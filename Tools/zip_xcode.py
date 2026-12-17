# Zip a Unity iOS Xcode export made on Windows so a Mac unzips it ready to build:
# scripts (#!) and Mach-O tools get Unix mode 755, everything else 644 (Windows zips carry no exec bits -> "Permission denied" in Xcode).
#
#   python Tools/zip_xcode.py <export-folder> <out.zip>
#       One zip of the whole export, for a Mac.
#   python Tools/zip_xcode.py --ci <export-folder> <build-repo>/xcode
#       For the private iPhone build repository, whose Apple-silicon GitHub runner turns the export into an unsigned IPA.
#       Leaves out the Intel IL2CPP tools (deploy_x86_64) and dSYMs, removes the old parts, splits the zip into 45 MiB parts
#       (GitHub refuses files over 100 MB) and writes the zip's SHA-256 to zip.sha256, which the runner checks.
import argparse, glob, hashlib, os, stat, tempfile, zipfile

MACHO = {b"\xcf\xfa\xed\xfe", b"\xce\xfa\xed\xfe", b"\xfe\xed\xfa\xcf", b"\xfe\xed\xfa\xce", b"\xca\xfe\xba\xbe", b"\xbe\xba\xfe\xca"}
CI_SKIP = ("/Il2CppOutputProject/IL2CPP/build/deploy_x86_64/", ".dSYM/")
CI_ROOT = "iOS-Xcode"  # the runner builds in iOS-Xcode/
CI_PART = "OctagonClash-iOS-Xcode.zip.part"
PART_SIZE = 45 << 20


def write_zip(src, out, root, skip=()):
    nexec = nfiles = total = 0
    with zipfile.ZipFile(out, "w", zipfile.ZIP_DEFLATED, compresslevel=6, allowZip64=True) as z:
        for dp, dns, fns in os.walk(src):
            rel = os.path.relpath(dp, src)
            arc_dir = root if rel == "." else root + "/" + rel.replace("\\", "/")
            dns[:] = sorted(d for d in dns if not any(s in "/" + arc_dir + "/" + d + "/" for s in skip))
            zi = zipfile.ZipInfo(arc_dir + "/"); zi.create_system = 3; zi.external_attr = (stat.S_IFDIR | 0o755) << 16 | 0x10
            z.writestr(zi, b"")
            for fn in sorted(fns):
                p = os.path.join(dp, fn)
                with open(p, "rb") as f: head = f.read(4)
                ex = head[:2] == b"#!" or head in MACHO or fn.endswith((".sh", ".command"))
                zi = zipfile.ZipInfo.from_file(p, arc_dir + "/" + fn)
                zi.create_system = 3; zi.external_attr = (stat.S_IFREG | (0o755 if ex else 0o644)) << 16
                zi.compress_type = zipfile.ZIP_DEFLATED
                with open(p, "rb") as f, z.open(zi, "w", force_zip64=True) as w:
                    while True:
                        b = f.read(1 << 20)
                        if not b: break
                        w.write(b)
                nfiles += 1; nexec += ex; total += os.path.getsize(p)
                if ex: print("exec", arc_dir + "/" + fn)
    return nfiles, nexec, total


def split(zip_path, outdir):
    os.makedirs(outdir, exist_ok=True)
    for old in glob.glob(os.path.join(outdir, CI_PART + "*")): os.remove(old)
    h = hashlib.sha256(); n = 0
    with open(zip_path, "rb") as f:
        while True:
            b = f.read(PART_SIZE)
            if not b: break
            h.update(b)
            with open(os.path.join(outdir, CI_PART + "%02d" % n), "wb") as o: o.write(b)
            n += 1
    with open(os.path.join(outdir, "zip.sha256"), "w", newline="\n") as f: f.write(h.hexdigest() + "\n")
    return n, h.hexdigest()


def main():
    ap = argparse.ArgumentParser(description="Zip a Unity iOS Xcode export with Unix permissions.")
    ap.add_argument("--ci", action="store_true", help="slim split upload for the private iPhone build repository")
    ap.add_argument("export", help="the Xcode export folder")
    ap.add_argument("out", help="the zip to write, or with --ci the build repository's xcode folder")
    a = ap.parse_args()
    src = os.path.abspath(a.export)
    if not os.path.isfile(os.path.join(src, "Unity-iPhone.xcodeproj", "project.pbxproj")):
        raise SystemExit(f"{src} is not a Unity iOS Xcode export (no Unity-iPhone.xcodeproj)")
    if not a.ci:
        nfiles, nexec, total = write_zip(src, a.out, os.path.basename(src.rstrip("\\/")))
        print(f"zipped {nfiles} files ({total/1e6:.0f} MB), {nexec} marked executable -> {a.out} ({os.path.getsize(a.out)/1e6:.0f} MB)")
        return
    fd, tmp = tempfile.mkstemp(suffix=".zip"); os.close(fd)
    try:
        nfiles, nexec, total = write_zip(src, tmp, CI_ROOT, CI_SKIP)
        size = os.path.getsize(tmp)
        parts, digest = split(tmp, a.out)
    finally:
        os.remove(tmp)
    print(f"zipped {nfiles} files ({total/1e6:.0f} MB), {nexec} marked executable; {size/1e6:.0f} MB in {parts} parts -> {a.out}, sha256 {digest}")


if __name__ == "__main__":
    main()
