# Zip a Unity iOS Xcode export made on Windows so a Mac unzips it ready to build:
# scripts (#!) and Mach-O tools get Unix mode 755, everything else 644 (Windows zips carry no exec bits -> "Permission denied" in Xcode).
import os, sys, zipfile, stat
src, out = os.path.abspath(sys.argv[1]), sys.argv[2]
root = os.path.basename(src.rstrip("\\/"))
MACHO = {b"\xcf\xfa\xed\xfe", b"\xce\xfa\xed\xfe", b"\xfe\xed\xfa\xcf", b"\xfe\xed\xfa\xce", b"\xca\xfe\xba\xbe", b"\xbe\xba\xfe\xca"}
nexec = nfiles = 0; total = 0
with zipfile.ZipFile(out, "w", zipfile.ZIP_DEFLATED, compresslevel=6, allowZip64=True) as z:
    for dp, dns, fns in os.walk(src):
        dns.sort()
        rel = os.path.relpath(dp, src)
        arc_dir = root if rel == "." else root + "/" + rel.replace("\\", "/")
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
print(f"zipped {nfiles} files ({total/1e6:.0f} MB), {nexec} marked executable -> {out} ({os.path.getsize(out)/1e6:.0f} MB)")
