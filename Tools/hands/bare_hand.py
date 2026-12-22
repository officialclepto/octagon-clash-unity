# Build 014: the officials' hands (the referee and the ringside doctor) - "black plastic gloves with fingers", the owner's words.
#
#   "<blender>/4.2/python/bin/python.exe" Tools/hands/bare_hand.py <work_dir> <out_dir>
#
# The Build 010 hand (hand_rig.py) is only fingers: its palm, the back of the hand and the ball of the thumb are the owner's MMA glove.
# This keeps that hand's fingers, thumb, nails, bones and nine poses exactly, and models what the glove covered: the palm and the
# back of the hand as one soft box from under the cuff to the knuckle row (closed over the finger bases), and the ball of the thumb
# along its first bone. The game draws all of it in black nitrile, with a thin rolled cuff on the forearm in place of the glove's wrap.
#
# Writes <out_dir>/bare_hands.bytes, the same "OCGL" version 3 file as mma_hands.bytes (see hand_rig.py): the "hand" mesh (parts
# "skin" and "nail") with the same bones, joints and poses, each pose with its corrective shape, and the rigid "cuff" (part "cuff").
# It reads <work_dir>/leather.npz only for hand_rig.py's scale (the gloved fist's front), so both files put every bone in the same
# place: the game poses both hands with one rig.
import os, sys, struct
import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import hand_rig as H   # noqa: E402 (reads <work_dir> and <out_dir> from sys.argv as well)

AROUND = 32


def ring(cx, cy, a, bd, bp, n_back, n_palm):
    """A section across the hand: a superellipse, flatter over the back than under the palm (x across, y toward the back)."""
    out = []
    for i in range(AROUND):
        ph = 2 * np.pi * i / AROUND
        c, s = np.cos(ph), np.sin(ph)
        n = n_back if s >= 0 else n_palm
        out.append((cx + a * np.copysign(abs(c) ** (2 / n), c), cy + (bd if s >= 0 else bp) * np.copysign(abs(s) ** (2 / n), s)))
    return out


def tube(stations):
    """Rings along +z (each: z and its points), the triangles facing out as hand_rig.digit's, closed at both ends."""
    V, T = [], []
    for z, pts in stations:
        for x, y in pts:
            V.append((x, y, z))
    rings = len(stations)
    for r in range(rings - 1):
        for i in range(AROUND):
            a0, a1 = r * AROUND + i, r * AROUND + (i + 1) % AROUND
            T += [(a0, a1, a1 + AROUND), (a0, a1 + AROUND, a0 + AROUND)]
    front = len(V)
    last = stations[-1]
    V.append((np.mean([p[0] for p in last[1]]), np.mean([p[1] for p in last[1]]), last[0] + .004))
    for i in range(AROUND):
        T.append(((rings - 1) * AROUND + i, (rings - 1) * AROUND + (i + 1) % AROUND, front))
    back = len(V)
    first = stations[0]
    V.append((np.mean([p[0] for p in first[1]]), np.mean([p[1] for p in first[1]]), first[0] - .004))
    for i in range(AROUND):
        T.append((i, back, (i + 1) % AROUND))
    return np.array(V, float), np.array(T, int)


def lerp_keys(keys, z):
    zs = [k[0] for k in keys]
    return [float(np.interp(z, zs, [k[j] for k in keys])) for j in range(1, len(keys[0]))]


def palm():
    """The palm and the back of the hand. Measured on the glove (leather.npz, model units): its wrap is .80 across and .60 thick, so
    the wrist under it is about .77 by .52; the knuckle row (the finger loops) runs from x -.50 to .63. The front closes over the
    finger bases, whose tubes start just behind the knuckle joints (z .555 - .595)."""
    left = H.FINGERS[0][1][0] - H.FINGERS[0][3][0] * .5 - .015
    right = H.FINGERS[-1][1][0] + H.FINGERS[-1][3][0] * .5 + .01
    mid, half = (left + right) * .5, (right - left) * .5
    # z, centre x, half width, back half height, palm half height
    keys = [(-.62, H.XC, .365, .235, .245), (-.30, H.XC, .380, .240, .255), (0.0, .5 * (H.XC + mid), .470, .185, .225),
            (.30, mid, half - .01, .150, .200), (.52, mid, half, .140, .165)]
    stations = []
    for z in (-.62, -.50, -.40, -.30, -.20, -.10, 0.0, .10, .20, .30, .40, .48, .52):
        cx, a, bd, bp = lerp_keys(keys, z)
        stations.append((z, ring(cx, 0.0, a, bd, bp, 2.9, 2.5)))
    # the front: rounded down over the knuckles (most of all over the back and under the palm, a little at the sides)
    cx, a, bd, bp = lerp_keys(keys, .52)
    for t in (.25, .45, .62, .76, .87, .95, 1.0):
        z = .52 + .17 * t
        k = np.sqrt(max(0.0, 1 - t * t))
        stations.append((z, ring(cx, 0.0, a * (1 - .10 * t * t), max(.012, bd * k), max(.012, bp * k), 2.9, 2.5)))
    return tube(stations)


def thenar():
    """The ball of the thumb round its first bone (CMC to the knuckle, which the glove's thumb sleeve covered): from inside the palm to
    just over the base of the thumb's own skin, which starts at its knuckle."""
    ch = H.CHAINS["thumb"]
    c, m = H.THUMB_CMC, H.THUMB_MCP
    d = H.norm(m - c)
    n = H.norm(ch["dorsal"] - d * np.dot(ch["dorsal"], d))
    lat = H.norm(np.cross(n, d))
    L = float(np.linalg.norm(m - c))
    V, S, T = [], [], []
    ts = [-.20, -.05, .10, .25, .40, .55, .70, .82, .92, 1.0, 1.06, 1.10]
    for t in ts:
        r = float(np.interp(t, [-.2, .3, .8, 1.0, 1.1], [.215, .225, .185, .150, .075]))
        for x, y in H.section(r, r * .86, r * 1.0, 2.2):
            V.append(c + d * (t * L) + lat * x + n * y)
            S.append(t)
    N = H.AROUND
    for k in range(len(ts) - 1):
        for i in range(N):
            a0, a1 = k * N + i, k * N + (i + 1) % N
            T += [(a0, a1, a1 + N), (a0, a1 + N, a0 + N)]
    tip = len(V)
    V.append(c + d * (1.13 * L))
    S.append(1.13)
    last = (len(ts) - 1) * N
    for i in range(N):
        T.append((last + i, last + (i + 1) % N, tip))
    cap = len(V)
    V.append(c + d * (-.22 * L))
    S.append(-.22)
    for i in range(N):
        T.append((i, cap, (i + 1) % N))
    return np.array(V, float), np.array(T, int), np.array(S, float)


def cuff():
    """A thin nitrile cuff on the forearm, a touch tighter than the glove's padded wrap (.80 by .60), with a rolled edge at the top."""
    stations = []
    for z, a, b in ((-1.10, .392, .272), (-1.085, .412, .292), (-1.065, .418, .298), (-1.045, .410, .290), (-1.02, .400, .280),
                    (-.85, .395, .277), (-.65, .392, .274), (-.45, .390, .272), (-.32, .388, .270), (-.27, .382, .262)):
        stations.append((z, ring(H.XC, 0.0, a, b, b, 2.6, 2.6)))
    V, T = [], []
    for z, pts in stations:
        for x, y in pts:
            V.append((x, y, z))
    for r in range(len(stations) - 1):
        for i in range(AROUND):
            a0, a1 = r * AROUND + i, r * AROUND + (i + 1) % AROUND
            T += [(a0, a1, a1 + AROUND), (a0, a1 + AROUND, a0 + AROUND)]
    return np.array(V, float), np.array(T, int)


def gloved_scale():
    """hand_rig.main's scale: the gloved StrikeFist's front at FRONT wrist radii from the wrist."""
    L = np.load(os.path.join(H.WORK, "leather.npz"))
    LP = L["P"].astype(float)
    used = np.unique(L["hand"])
    (SV, ST, SW), (NV, NT, NW) = H.build_skin()
    HP = np.concatenate([LP[used], SV, NV])
    HW = np.clip(np.concatenate([H.leather_weights(LP[used]), SW, NW]), 0, None)
    HW /= HW.sum(1, keepdims=True)
    idx4, w4 = H.top4(HW)
    W4 = np.zeros_like(HW)
    np.put_along_axis(W4, idx4, w4, 1)
    rots, _ = H.pose_rots("StrikeFist")
    P = H.dq_pose(HP, W4, H.world(rots))[0]
    front = float(P[:, 2].max())
    return H.FRONT / (front - H.CUT)


def main():
    S = gloved_scale()
    print("BARE scale %.4f per model unit (as hand_rig.py)" % S)
    (SV, ST, SW), (NV, NT, NW) = H.build_skin()
    PV, PT = palm()
    TV, TT, TS = thenar()
    # the palm on the root; the ball of the thumb on its first bone, from the root inside the palm, and onto the next at its knuckle
    PW = np.zeros((len(PV), len(H.NAMES)))
    PW[:, H.NAMES.index("root")] = 1
    TW = np.zeros((len(TV), len(H.NAMES)))
    w1 = H.smooth((TS - .10) / .50)
    w2 = H.smooth((TS - .97) / .10)
    TW[:, H.NAMES.index("thumb1")] = w1 - w2
    TW[:, H.NAMES.index("thumb2")] = w2
    TW[:, H.NAMES.index("root")] = 1 - w1
    HP = np.concatenate([PV, TV, SV, NV])
    HT_ = np.concatenate([PT, TT + len(PV)])
    skin_tris = np.concatenate([HT_, ST + len(PV) + len(TV)])
    nail_tris = NT + len(PV) + len(TV) + len(SV)
    HN = np.concatenate([H.vertex_normals(PV, PT), H.vertex_normals(TV, TT), H.vertex_normals(SV, ST), H.vertex_normals(NV, NT)])
    HW = np.clip(np.concatenate([PW, TW, SW, NW]), 0, None)
    HW /= HW.sum(1, keepdims=True)
    idx4, w4 = H.top4(HW)
    W4 = np.zeros_like(HW)
    np.put_along_axis(W4, idx4, w4, 1)
    HTan = np.zeros((len(HP), 4))
    HTan[:, 0] = 1
    HTan[:, 3] = 1
    HUV = np.full((len(HP), 2), .002, np.float32)
    print("BARE palm %d vertices, ball of the thumb %d, fingers %d, nails %d; %d skin and %d nail triangles"
          % (len(PV), len(TV), len(SV), len(NV), len(skin_tris), len(nail_tris)))

    poses = {}
    for pose in H.POSE_ORDER:
        rots, thumb = H.pose_rots(pose)
        w = H.world(rots)
        Pp, Np, Tp = H.dq_pose(HP, W4, w, HN, HTan[:, :3])
        poses[pose] = dict(rots=rots, w=w, P=Pp, N=Np, T=Tp, thumb=thumb)
    corrective = {}
    for pose, d in poses.items():
        M, tau = H.lbs_mats(W4, d["w"])
        Minv = np.linalg.inv(M)
        dP = np.einsum("vij,vj->vi", Minv, d["P"] - tau) - HP
        nn = np.einsum("vij,vj->vi", Minv, d["N"])
        nn /= np.linalg.norm(nn, axis=1, keepdims=True)
        dN = nn - HN
        tt = np.einsum("vij,vj->vi", Minv, d["T"])
        tt /= np.maximum(np.linalg.norm(tt, axis=1, keepdims=True), 1e-9)
        dT = tt - HTan[:, :3]
        moved = np.where((np.linalg.norm(dP, axis=1) > 2e-4) | (np.linalg.norm(dN, axis=1) > 4e-3))[0]
        corrective[pose] = (moved, dP, dN, dT)
        lo, hi = d["P"].min(0), d["P"].max(0)
        print("BARE pose %-15s bounds %s .. %s, corrective moves %d" % (pose, lo.round(3), hi.round(3), len(moved)))
    if H.OUT is None:
        return

    def to_glove(p):
        q = np.array(p, float, copy=True)
        q[:, 0] = -(q[:, 0] - H.XC)
        q[:, 2] = q[:, 2] - H.CUT
        return q * S

    def dir_glove(v):
        q = np.array(v, float, copy=True)
        q[:, 0] = -q[:, 0]
        return q

    def rot_glove(q):
        return np.array([q[0], q[1], -q[2], -q[3]])

    def text(f, s):
        b = s.encode("utf-8")
        f.write(struct.pack("<i", len(b)))
        f.write(b)
    os.makedirs(H.OUT, exist_ok=True)
    path = os.path.join(H.OUT, "bare_hands.bytes")
    CV, CT = cuff()
    CN = H.vertex_normals(CV, CT)
    with open(path, "wb") as f:
        f.write(b"OCGL")
        f.write(struct.pack("<ii", 3, 2))
        text(f, "hand")
        f.write(struct.pack("<i", len(HP)))
        f.write(to_glove(HP).astype("<f4").tobytes())
        f.write(dir_glove(HN).astype("<f4").tobytes())
        f.write(HUV.astype("<f4").tobytes())
        f.write(np.concatenate([dir_glove(HTan[:, :3]), -HTan[:, 3:4]], 1).astype("<f4").tobytes())
        f.write(struct.pack("<i", 2))
        for pname, tris in (("skin", skin_tris), ("nail", nail_tris)):
            text(f, pname)
            idx = tris[:, [0, 2, 1]].astype("<i4").ravel()
            f.write(struct.pack("<i", len(idx)))
            f.write(idx.tobytes())
        f.write(struct.pack("<i", len(H.BONES)))
        for b in H.BONES:
            text(f, b.name)
            pi = H.NAMES.index(b.parent) if b.parent else -1
            f.write(struct.pack("<i", pi))
            head = to_glove(b.head[None])[0]
            local = head - (to_glove(H.BY[b.parent].head[None])[0] if b.parent else 0)
            f.write(local.astype("<f4").tobytes())
            for ax in H.bone_axes(b):
                f.write(np.array([ax[0], -ax[1], -ax[2]], "<f4").tobytes())
        f.write(idx4.astype("<i4").tobytes())
        f.write(w4.astype("<f4").tobytes())
        f.write(struct.pack("<i", len(H.JOINTS)))
        for j in H.JOINTS:
            text(f, j)
        f.write(struct.pack("<i", len(H.POSE_ORDER)))
        for pose in H.POSE_ORDER:
            text(f, pose)
            f.write(np.array(H.pose_angles(pose, poses[pose]["thumb"]), "<f4").tobytes())
            for n in H.NAMES:
                q = rot_glove(poses[pose]["rots"].get(n, H.ID))
                f.write(np.array([q[1], q[2], q[3], q[0]], "<f4").tobytes())
            moved, dP, dN, dT = corrective[pose]
            f.write(struct.pack("<i", len(moved)))
            f.write(moved.astype("<i4").tobytes())
            f.write((dir_glove(dP[moved]) * S).astype("<f4").tobytes())
            f.write(dir_glove(dN[moved]).astype("<f4").tobytes())
            f.write(dir_glove(dT[moved]).astype("<f4").tobytes())
        text(f, "cuff")
        f.write(struct.pack("<i", len(CV)))
        f.write(to_glove(CV).astype("<f4").tobytes())
        f.write(dir_glove(CN).astype("<f4").tobytes())
        f.write(np.full((len(CV), 2), .002, "<f4").tobytes())
        ct = np.zeros((len(CV), 4))
        ct[:, 0] = 1
        ct[:, 3] = 1
        f.write(np.concatenate([dir_glove(ct[:, :3]), -ct[:, 3:4]], 1).astype("<f4").tobytes())
        f.write(struct.pack("<i", 1))
        text(f, "cuff")
        idx = CT[:, [0, 2, 1]].astype("<i4").ravel()
        f.write(struct.pack("<i", len(idx)))
        f.write(idx.tobytes())
        f.write(struct.pack("<i", 0))
    print("BARE wrote %s, %d bytes" % (path, os.path.getsize(path)))


if __name__ == "__main__":
    main()
