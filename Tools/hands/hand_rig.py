# Build 010, step 2 of the fighter hands: an anatomical hand with real finger bones inside the owner's glove, nine hand poses,
# and the game file. Pure numpy (run it with Blender's own Python, which has numpy):
#
#   "<blender>/4.2/python/bin/python.exe" Tools/hands/hand_rig.py <work_dir> <out_dir>
#
# Reads <work_dir>/leather.npz (Tools/hands/glove_leather.py) and writes <out_dir>/mma_hands.bytes, plus posed meshes for
# Tools/hands/hand_preview.py in <work_dir>/posed_<pose>.npz.
#
# Why: no fighter model has finger bones (each has 28 Mixamo bones; the hand's only child is an end marker, and every hand vertex is
# weighted to the one hand bone), so no clip or script could ever bend a finger, and Build 006-009 hid the hands and drew a rigid
# fist. This hand has its own skeleton - a root and three bones for each finger and the thumb - which the game poses (FighterHandPose),
# outside the Animator, so nothing else drives them.
#
# The hand: fingers with anatomical phalanx lengths, widths that taper from the knuckles to the tips, soft rounded sections, the
# pads fuller than the backs, the knuckles a little proud, creases under the joints, nails; a thumb that leaves the glove's
# sleeve at its knuckle. The glove: the owner's model, open as it was made, skinned to the same bones - the finger loops ride on
# the first finger bones, the knuckle pad bends over the knuckles, the sleeve turns with the thumb.
# Poses: each is built exactly here by dual-quaternion skinning (which keeps a bent joint's volume); the game skins linearly (all
# Unity offers), so each pose carries a corrective shape, the difference between the two, applied before skinning: at each pose
# the game draws exactly the shape made here, between poses a blend of them.
#
# Spaces: built in the glove model's space (+z from the wrist toward the fingers, +y the back of the hand, the thumb on -x), then
# written in glove space (FighterGloves: units of the wrist radius, +Z from the wrist joint toward the knuckles, +Y the back of
# the hand, the thumb on +X - mirrored, as Build 009's glove: a left glove; the game mirrors it for the right hand).
#
# File "OCGL" version 3: as version 2 (the count of meshes; each: name, vertex count, positions, normals, uvs, tangents x y z w,
# the count of parts, each part's name and triangle indices), then for each mesh: the count of bones (0 for a rigid mesh); for
# each bone its name, parent index (-1 for the root), rest position in its parent's frame (rest rotations are identity), and its
# flexion, back-of-the-finger and lengthwise axes (as rotation axes in glove space); per vertex four bone indices (int32) and four
# weights; the count of joint angles and their names (index.mcp ... thumb.ip); the count of poses; for each pose its name, its
# joint angles in degrees, each bone's local rotation (x y z w), and its corrective shape: the count of vertices it moves, their
# indices, then position, normal and tangent deltas. All little-endian.
import os, sys, math, struct
import numpy as np

WORK = os.path.abspath(sys.argv[1])
OUT = os.path.abspath(sys.argv[2]) if len(sys.argv) > 2 else None
CUT = -.30      # the top of the wrap: the wrist joint in glove space
XC = .085       # the middle of the wrist across
FRONT = 2.72    # the front of the punching fist from the wrist, in wrist radii (FighterGloves.Ball: 1.5 ahead + 1.22)


# ---------------------------------------------------------------- quaternions (w, x, y z), right-handed, as numbers
def norm(v):
    v = np.asarray(v, float)
    return v / np.linalg.norm(v)


def qmul(a, b):
    w1, x1, y1, z1 = a
    w2, x2, y2, z2 = b
    return np.array([w1 * w2 - x1 * x2 - y1 * y2 - z1 * z2, w1 * x2 + x1 * w2 + y1 * z2 - z1 * y2,
                     w1 * y2 - x1 * z2 + y1 * w2 + z1 * x2, w1 * z2 + x1 * y2 - y1 * x2 + z1 * w2])


def qaxis(axis, deg):
    a = norm(axis)
    h = math.radians(deg) / 2
    return np.array([math.cos(h), *(a * math.sin(h))])


def qrot(q, v):
    v = np.asarray(v, float)
    u = np.asarray(q[1:], float)
    t = 2 * np.cross(u, v)
    return v + q[0] * t + np.cross(u, t)


def qmat(q):
    w, x, y, z = q
    return np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - w * z), 2 * (x * z + w * y)],
                     [2 * (x * y + w * z), 1 - 2 * (x * x + z * z), 2 * (y * z - w * x)],
                     [2 * (x * z - w * y), 2 * (y * z + w * x), 1 - 2 * (x * x + y * y)]])


ID = np.array([1.0, 0, 0, 0])


def smooth(t):
    t = np.clip(t, 0, 1)
    return t * t * (3 - 2 * t)


# ---------------------------------------------------------------- the skeleton, fitted to the glove
# name, knuckle (MCP) joint, phalanx lengths (to the tip), widths at the knuckle, middle joint, end joint and tip; the joints sit on
# the axes of the glove's finger loops (measured on the model: the loops run straight up the hand, y 0), under the knuckle pad
FINGERS = [
    ("index", (-0.365, 0.0, 0.600), (0.565, 0.335, 0.275), (0.262, 0.252, 0.226, 0.202)),
    ("middle", (-0.075, 0.0, 0.615), (0.615, 0.380, 0.290), (0.270, 0.260, 0.232, 0.208)),
    ("ring", (0.220, 0.0, 0.605), (0.580, 0.365, 0.280), (0.256, 0.246, 0.220, 0.196)),
    ("little", (0.515, -0.005, 0.575), (0.450, 0.265, 0.245), (0.232, 0.220, 0.198, 0.178)),
]
# the thumb: the base (CMC) joint deep in the ball of the thumb, its knuckle (MCP) just inside the glove's thumb sleeve, which runs
# up the side of the hand; lengths of the proximal and distal phalanges; widths at the base, knuckle, end joint, tip
THUMB_CMC = np.array([-0.320, -0.100, -0.270])
THUMB_MCP = np.array([-0.585, -0.200, 0.255])
THUMB_LEN = (0.440, 0.340)
THUMB_W = (0.220, 0.280, 0.268, 0.230)
THUMB_NAIL = np.array([-0.92, 0.28, 0.0])   # where the nail faces, the thumb laid along the side of the hand


JOINT_PALMAR = 0.0   # how far toward the palm the middle and end joints turn, as a share of the finger's half thickness


class Bone:
    def __init__(self, name, parent, head, tail, flex, dorsal):
        self.name, self.parent = name, parent
        self.head, self.tail = np.asarray(head, float), np.asarray(tail, float)
        self.flex, self.dorsal = norm(flex), norm(dorsal)
        self.dir = norm(self.tail - self.head)


def skeleton():
    bones = [Bone("root", None, (XC, 0, CUT), (XC, 0, CUT + .5), (1, 0, 0), (0, 1, 0))]
    chains = {}
    for name, mcp, lens, widths in FINGERS:
        d = np.array([0.0, 0, 1])
        j = [np.asarray(mcp, float)]
        for L in lens:
            j.append(j[-1] + d * L)
        off = [np.zeros(3)] + [np.array([0.0, -JOINT_PALMAR * .43 * widths[k], 0]) for k in (1, 2)] + [np.zeros(3)]
        names = []
        for k in range(3):
            nm = "%s%d" % (name, k + 1)
            bones.append(Bone(nm, "root" if k == 0 else names[-1], j[k] + off[k], j[k + 1] + off[k + 1], (1, 0, 0), (0, 1, 0)))
            names.append(nm)
        chains[name] = dict(bones=names, joints=j, dir=d, flex=np.array([1.0, 0, 0]), dorsal=np.array([0.0, 1, 0]),
                            widths=widths, lens=lens, thumb=False)
    d1 = norm(THUMB_MCP - THUMB_CMC)
    d2 = norm(d1 + np.array([0.0, 0.05, 0.35]))     # the bare thumb a little straighter up the hand than its sleeve
    n = norm(THUMB_NAIL - d2 * np.dot(THUMB_NAIL, d2))
    a = norm(np.cross(n, d2))                         # flexion: + bends toward the pad (-n)
    j = [THUMB_CMC, THUMB_MCP, THUMB_MCP + d2 * THUMB_LEN[0]]
    j.append(j[2] + d2 * THUMB_LEN[1])
    off = [np.zeros(3), -n * (JOINT_PALMAR * .40 * THUMB_W[1]), -n * (JOINT_PALMAR * .40 * THUMB_W[2]), np.zeros(3)]
    names = []
    for k in range(3):
        nm = "thumb%d" % (k + 1)
        bones.append(Bone(nm, "root" if k == 0 else names[-1], j[k] + off[k], j[k + 1] + off[k + 1], a, n))
        names.append(nm)
    chains["thumb"] = dict(bones=names, joints=j, dir=d2, flex=a, dorsal=n, widths=THUMB_W,
                           lens=(float(np.linalg.norm(THUMB_MCP - THUMB_CMC)),) + THUMB_LEN, thumb=True)
    return bones, chains


BONES, CHAINS = skeleton()
NAMES = [b.name for b in BONES]
BY = {b.name: b for b in BONES}


# ---------------------------------------------------------------- poses
# fingers: (MCP, PIP, DIP) flexion in degrees and the spread at the knuckle (+ toward the little finger); a fist's fingers lean
# together so the middle bones touch. thumb: either joint angles (CMC flexion across the palm, CMC abduction in front of the palm,
# CMC pronation, MCP, IP) or a target solved on the fingers (the thumb laid across the middle bones of the index and middle fingers)
POSES = {
    "Open": dict(f={"index": (4, 5, 3, -5), "middle": (3, 5, 3, -1.5), "ring": (4, 5, 3, 2), "little": (5, 6, 4, 6)}, t=(-8, 10, 0, 4, 4)),
    "Relaxed": dict(f={"index": (20, 28, 16, -2), "middle": (24, 33, 19, 0), "ring": (28, 36, 20, 1), "little": (33, 40, 22, 3)},
                    t=(8, 8, 10, 14, 12)),
    "GuardFist": dict(f={"index": (84, 100, 60, 4.5), "middle": (88, 102, 62, 1.5), "ring": (91, 102, 62, -1.5), "little": (94, 100, 60, -5.5)},
                      t="wrap"),
    "StrikeFist": dict(f={"index": (90, 106, 66, 4.5), "middle": (93, 108, 68, 1.5), "ring": (96, 108, 68, -1.5), "little": (99, 106, 66, -5.5)},
                       t="wrap"),
    "Parry": dict(f={"index": (8, 12, 6, -3), "middle": (8, 12, 6, -1), "ring": (10, 14, 8, 1), "little": (12, 16, 8, 3)}, t=(0, 6, 4, 8, 6)),
    "ClinchGrip": dict(f={"index": (48, 70, 40, 0), "middle": (51, 73, 42, 0), "ring": (54, 75, 42, 0), "little": (58, 78, 44, 0)},
                       t=(22, 26, 30, 22, 16)),
    "GrappleGrip": dict(f={"index": (38, 86, 50, -1), "middle": (40, 88, 52, 0), "ring": (43, 90, 52, 1), "little": (46, 90, 52, 2)},
                        t=(18, 30, 24, 18, 14)),
    "SubmissionGrip": dict(f={"index": (64, 86, 50, 1.5), "middle": (67, 88, 52, .5), "ring": (70, 90, 52, -.5), "little": (73, 90, 52, -1.5)},
                           t=(28, 34, 30, 26, 22)),
    "KnockoutRelaxed": dict(f={"index": (28, 38, 22, -3), "middle": (32, 42, 24, -1), "ring": (36, 45, 25, 1), "little": (41, 48, 27, 4)},
                            t=(6, 12, 14, 18, 16)),
}
POSE_ORDER = ["Open", "Relaxed", "GuardFist", "StrikeFist", "Parry", "ClinchGrip", "GrappleGrip", "SubmissionGrip", "KnockoutRelaxed"]


def finger_rots(pose):
    rots = {"root": ID}
    for name, (m, p, d, sp) in POSES[pose]["f"].items():
        ch = CHAINS[name]
        q1 = qaxis(ch["flex"], m)
        if sp:
            q1 = qmul(qaxis(ch["dorsal"], sp), q1)    # about +y: + takes +z toward +x, the little finger's side
        rots[ch["bones"][0]] = q1
        rots[ch["bones"][1]] = qaxis(ch["flex"], p)
        rots[ch["bones"][2]] = qaxis(ch["flex"], d)
    return rots


def thumb_rots(cf, ca, ct, mf, ipf):
    ch = CHAINS["thumb"]
    d1 = norm(THUMB_MCP - THUMB_CMC)
    # CMC: flexion across the palm, abduction in front of the palm (the tip toward -y), pronation (the nail turns out)
    q = qmul(qaxis(ch["flex"], cf), qmul(qaxis(ch["dorsal"], -ca), qaxis(d1, -ct)))
    return {"thumb1": q, "thumb2": qaxis(ch["flex"], mf), "thumb3": qaxis(ch["flex"], ipf)}


def world(local):
    """World rotation and translation per bone (rest rotations identity): x_posed = q x_rest + t."""
    out = {}
    for b in BONES:
        q = local.get(b.name, ID)
        if b.parent is None:
            out[b.name] = (q, b.head - qrot(q, b.head))
            continue
        pq, pt = out[b.parent]
        wq = qmul(pq, q)
        head = qrot(pq, b.head) + pt
        out[b.name] = (wq, head - qrot(wq, b.head))
    return out


def at(w, name, tail=False):
    b = BY[name]
    q, t = w[name]
    return qrot(q, b.tail if tail else b.head) + t


def nelder_mead(f, x0, step, iters=500):
    n = len(x0)
    pts = [np.array(x0, float)] + [np.array(x0, float) + np.eye(n)[i] * step[i] for i in range(n)]
    vals = [f(p) for p in pts]
    for _ in range(iters):
        o = np.argsort(vals)
        pts = [pts[i] for i in o]
        vals = [vals[i] for i in o]
        if vals[-1] - vals[0] < 1e-10:
            break
        c = np.mean(pts[:-1], 0)
        xr = c + (c - pts[-1])
        fr = f(xr)
        if fr < vals[0]:
            xe = c + 2 * (c - pts[-1])
            fe = f(xe)
            pts[-1], vals[-1] = (xe, fe) if fe < fr else (xr, fr)
        elif fr < vals[-2]:
            pts[-1], vals[-1] = xr, fr
        else:
            xc = c + .5 * (pts[-1] - c)
            fc = f(xc)
            if fc < vals[-1]:
                pts[-1], vals[-1] = xc, fc
            else:
                pts = [pts[0]] + [pts[0] + .5 * (p - pts[0]) for p in pts[1:]]
                vals = [vals[0]] + [f(p) for p in pts[1:]]
    i = int(np.argmin(vals))
    return pts[i], vals[i]


def solve_thumb(pose, loose=False):
    """The thumb across a fist: its pad on the backs of the middle bones of the index and middle fingers, its nail facing out."""
    rots = finger_rots(pose)
    w = world(rots)
    ch = CHAINS["thumb"]

    def surface(name, frac, lift):
        b = BY[name]
        q, t = w[name]
        h, tl = qrot(q, b.head) + t, qrot(q, b.tail) + t
        out = qrot(q, b.dorsal)
        width = CHAINS[name[:-1]]["widths"][1]
        return h + (tl - h) * frac + out * (width * .40 + lift), out
    tw = ch["widths"]
    lift = .03 if loose else 0.0
    ip_t, out_i = surface("index2", .38, tw[2] * .47 + lift)
    tip_t, out_m = surface("middle2", .42, tw[3] * .47 + lift)
    out = norm(out_i + out_m)

    def f(x):
        r = thumb_rots(*x)
        q1 = r["thumb1"]
        t1 = BY["thumb1"].head - qrot(q1, BY["thumb1"].head)
        q2 = qmul(q1, r["thumb2"])
        h2 = qrot(q1, BY["thumb2"].head) + t1
        t2 = h2 - qrot(q2, BY["thumb2"].head)
        q3 = qmul(q2, r["thumb3"])
        h3 = qrot(q2, BY["thumb3"].head) + t2
        t3 = h3 - qrot(q3, BY["thumb3"].head)
        tip = qrot(q3, BY["thumb3"].tail) + t3
        nail = qrot(q3, ch["dorsal"])
        e = 4 * np.sum((h3 - ip_t) ** 2) + 4 * np.sum((tip - tip_t) ** 2) + .03 * (1 - np.dot(nail, out))
        for v, lo, hi in zip(x, (-10, -5, -15, 0, 0), (75, 75, 95, 65, 75)):
            e += 2e-3 * (max(0, lo - v) + max(0, v - hi)) ** 2
        return e
    best = None
    for x0 in ((40, 35, 40, 40, 30), (20, 50, 60, 30, 20), (55, 25, 20, 50, 40), (30, 60, 80, 20, 10)):
        x, v = nelder_mead(f, x0, (8, 8, 10, 8, 8))
        if best is None or v < best[1]:
            best = (x, v)
    print("RIG thumb %-15s CMC flex %5.1f abd %5.1f pron %5.1f  MCP %5.1f  IP %5.1f   miss %.4f" % (pose, *best[0], math.sqrt(best[1] / 8)))
    return best[0]


def pose_rots(pose):
    r = finger_rots(pose)
    t = POSES[pose]["t"]
    if isinstance(t, str):
        t = solve_thumb(pose, loose=t == "wrap_loose")
    r.update(thumb_rots(*t))
    return r, tuple(float(v) for v in t)


JOINTS = [f + "." + j for f in ("index", "middle", "ring", "little") for j in ("mcp", "pip", "dip", "spread")] + \
         ["thumb.cmcFlex", "thumb.cmcAbd", "thumb.cmcPron", "thumb.mcp", "thumb.ip"]


def pose_angles(pose, thumb):
    a = []
    for f in ("index", "middle", "ring", "little"):
        m, p, d, sp = POSES[pose]["f"][f]
        a += [m, p, d, sp]
    return a + list(thumb)


def bone_axes(b):
    """A bone's flexion axis, its back-of-the-finger axis and its own direction (the thumb's base turns about the sleeve's)."""
    along = norm(THUMB_MCP - THUMB_CMC) if b.name == "thumb1" else b.dir
    return b.flex, b.dorsal, along


# ---------------------------------------------------------------- the skin: fingers, thumb, nails
AROUND = 12


def section(a, bd, bp, n=2.3):  # noqa: the default is SE
    out = []
    for i in range(AROUND):
        ph = 2 * math.pi * i / AROUND
        c, s = math.cos(ph), math.sin(ph)
        out.append((a * math.copysign(abs(c) ** (2 / n), c), (bd if s >= 0 else bp) * math.copysign(abs(s) ** (2 / n), s)))
    return out


def layout(ch):
    """The digit's segments along its straight axis s (from the knuckle; the thumb's from its MCP), joints, widths, the tip's start."""
    w = ch["widths"] if not ch["thumb"] else ch["widths"][1:] + (ch["widths"][3],)
    if ch["thumb"]:   # two phalanges: knuckle -> end joint -> tip
        L1, L2 = ch["lens"][1], ch["lens"][2]
        segs = [(0.0, L1), (L1, L1 + L2)]
        joints = [0.0, L1]
        s_end = L1 + L2
        widths = [(0.0, w[0]), (L1, w[1]), (s_end, w[2])]
    else:
        L1, L2, L3 = ch["lens"]
        segs = [(0.0, L1), (L1, L1 + L2), (L1 + L2, L1 + L2 + L3)]
        joints = [0.0, L1, L1 + L2]
        s_end = L1 + L2 + L3
        widths = [(0.0, w[0]), (L1, w[1]), (L1 + L2, w[2]), (s_end, w[3])]
    tip0 = s_end - (0.10 if not ch["thumb"] else 0.115)
    j0 = ch["joints"][0] if not ch["thumb"] else ch["joints"][1]
    return dict(segs=segs, joints=joints, s_end=s_end, widths=widths, tip0=tip0, j0=j0, L12=(L1, L2))


def profile(ch, lay, s):
    """At s along the digit: the section's centre, half width, back (dorsal) and pad (palmar) half heights."""
    ww = float(np.interp(s, [p for p, _ in lay["widths"]], [q for _, q in lay["widths"]]))
    pad = 0.0
    for a_, b_ in lay["segs"]:
        if a_ <= s <= b_:
            pad = math.sin(math.pi * (s - a_) / (b_ - a_))
    a = ww * .5
    bd = ww * (.40 if not ch["thumb"] else .37)
    bp = ww * ((.44 if not ch["thumb"] else .42) + .05 * pad)
    for js in lay["joints"][1:]:
        k = math.exp(-((s - js) / .075) ** 2)
        bd *= 1 + .04 * k     # the knuckle a little proud on the back
        bp *= 1 - .09 * k     # a crease underneath
        a *= 1 + .03 * k
    tip0, s_end = lay["tip0"], lay["s_end"]
    t = min(1.0, max(0.0, (s - tip0) / (s_end - tip0)))
    if t > 0:                 # the rounded end: the pad reaches further than the nail
        sh = math.sqrt(max(0.0, 1 - t ** 1.7))
        a *= sh ** .8
        bd *= sh ** 1.15
        bp *= sh ** .7
    centre = lay["j0"] + ch["dir"] * s - ch["dorsal"] * (ww * .07) * t
    return centre, a, bd, bp


SE = 2.3   # the sections' superellipse exponent: soft, rounded
PAD_LEAD, PAD_SPREAD = float(os.environ.get("PAD_LEAD", ".15")), float(os.environ.get("PAD_SPREAD", ".22"))
PALM_LEAD, PALM_SPREAD = float(os.environ.get("PALM_LEAD", ".12")), float(os.environ.get("PALM_SPREAD", ".25"))


def digit(ch, start):
    lay = layout(ch)
    d, n = ch["dir"], ch["dorsal"]
    lat = norm(np.cross(n, d))
    tip0, s_end = lay["tip0"], lay["s_end"]
    knots = list(np.linspace(start, -0.02, 3))
    for a_, b_ in lay["segs"]:
        for t in np.linspace(0, 1, 6)[1:]:
            knots.append(a_ + (b_ - a_) * t)
    for js in lay["joints"][1:]:   # dense rings round the bending joints, so a joint bent 100 degrees keeps a round knuckle
        knots += [js + o for o in (-.085, -.055, -.03, -.01, .01, .03, .055, .085)]
    knots = [k for k in knots if k <= tip0] + [tip0 + (s_end - tip0) * math.sin(math.pi / 2 * k / 6) for k in range(1, 6)]
    knots = sorted(set(round(float(k), 5) for k in knots))
    V, S = [], []
    for s in knots:
        centre, a, bd, bp = profile(ch, lay, s)
        for x, y in section(a, bd, bp, SE):
            V.append(centre + lat * x + n * y)
            S.append(s)
    rings = len(knots)
    T = []
    for r in range(rings - 1):
        for i in range(AROUND):
            a0 = r * AROUND + i
            a1 = r * AROUND + (i + 1) % AROUND
            T += [(a0, a1, a1 + AROUND), (a0, a1 + AROUND, a0 + AROUND)]
    tip = len(V)
    V.append(lay["j0"] + d * s_end - n * (lay["widths"][-1][1] * .07))
    S.append(s_end)
    last = (rings - 1) * AROUND
    for i in range(AROUND):
        T.append((last + i, last + (i + 1) % AROUND, tip))
    cap0 = len(V)                 # close the start (inside the glove)
    V.append(lay["j0"] + d * knots[0])
    S.append(knots[0])
    for i in range(AROUND):
        T.append((i, cap0, (i + 1) % AROUND))
    return np.array(V), np.array(T), np.array(S), lat, s_end, lay["L12"]


def digit_weights(ch, S):
    """Weights on [parent, b1, b2, b3] along a digit (s from its first skinned joint); joints blend over short zones."""
    if ch["thumb"]:
        L1 = ch["lens"][1]
        f2 = smooth((S + .08) / .16)          # thumb1 -> thumb2 at the knuckle (s = 0)
        f3 = smooth((S - L1 + .075) / .15)    # thumb2 -> thumb3 at the end joint
        return np.stack([np.zeros_like(S), 1 - f2, f2 * (1 - f3), f2 * f3], 1)
    L1, L2 = ch["lens"][0], ch["lens"][1]
    f1 = smooth((S + .10) / .20)
    f2 = smooth((S - L1 + .09) / .18)
    f3 = smooth((S - L1 - L2 + .065) / .13)
    return np.stack([1 - f1, f1 * (1 - f2), f1 * f2 * (1 - f3), f1 * f2 * f3], 1)


def nail(ch, s_end, L12):
    """The nail: a thin plate a hair above the back of the last phalanx, following its curve over the rounded tip."""
    lay = layout(ch)
    d, n = ch["dir"], ch["dorsal"]
    lat = norm(np.cross(n, d))
    base = lay["joints"][-1]
    Ld = s_end - base
    s0, s1 = base + .38 * Ld, s_end - .012
    U, Vn = 6, 7
    V, S = [], []
    for jj in range(Vn + 1):
        s = s0 + (s1 - s0) * (1 - (1 - jj / Vn) ** 1.4)
        centre, a, bd, bp = profile(ch, lay, s)
        for i in range(U + 1):
            u = (-1 + 2 * i / U) * .80
            y = bd * max(0.0, 1 - abs(u) ** SE) ** (1 / SE) + .0045
            V.append(centre + lat * (u * a) + n * y)
            S.append(s)
    T = []
    for jj in range(Vn):
        for i in range(U):
            a_ = jj * (U + 1) + i
            T += [(a_, a_ + U + 1, a_ + U + 2), (a_, a_ + U + 2, a_ + 1)]
    return np.array(V), np.array(T), np.array(S)


def build_skin():
    V, T, W, NV, NT, NW = [], [], [], [], [], []
    for name in ("index", "middle", "ring", "little", "thumb"):
        ch = CHAINS[name]
        v, t, s, _, s_end, L12 = digit(ch, -.05 if ch["thumb"] else .04)
        base = sum(len(x) for x in V)
        V.append(v)
        T.append(t + base)
        wb = digit_weights(ch, s)
        wm = np.zeros((len(v), len(NAMES)))
        cols = [NAMES.index("root" if not ch["thumb"] else "thumb1")] + [NAMES.index(b) for b in ch["bones"]]
        if ch["thumb"]:
            cols = [NAMES.index("root"), NAMES.index("thumb1"), NAMES.index("thumb2"), NAMES.index("thumb3")]
        for k, c in enumerate(cols):
            wm[:, c] += wb[:, k]
        W.append(wm)
        nv, nt, ns = nail(ch, s_end, L12)
        nbase = sum(len(x) for x in NV)
        NV.append(nv)
        NT.append(nt + nbase)
        nw = np.zeros((len(nv), len(NAMES)))
        wb = digit_weights(ch, ns)
        for k, c in enumerate(cols):
            nw[:, c] += wb[:, k]
        NW.append(nw)
    for na, nb in WEB_PAIRS:
        v, t, w = web(CHAINS[na], CHAINS[nb])
        base = sum(len(x) for x in V)
        V.append(v)
        T.append(t + base)
        W.append(w)
    return (np.concatenate(V), np.concatenate(T), np.concatenate(W)), (np.concatenate(NV), np.concatenate(NT), np.concatenate(NW))


WEB_PAIRS = (("index", "middle"), ("middle", "ring"), ("ring", "little"))


def web(cha, chb):
    """The skin between two fingers' bases: a soft fold from inside the hand out along the first phalanges, a little toward the palm,
    its free edge a U (further up the fingers at their sides than between them). Without it a curled fist showed a slit between the
    finger loops that the eye went straight through. Its two edges lie inside the fingers and its start inside the glove."""
    la, lb = layout(cha), layout(chb)
    L1 = min(cha["lens"][0], chb["lens"][0])
    n = cha["dorsal"]
    lat = norm(np.cross(n, cha["dir"]))
    K, M, s0 = 7, 8, -.08
    V, SU = [], []
    for side in (1.0, -1.0):          # the back of the web, then its palm side
        for k in range(K + 1):
            sig = k / K
            for j in range(M + 1):
                u = j / M
                margin = L1 * (.26 + .16 * (2 * u - 1) ** 2)
                s_ = s0 + sig * (margin - s0)
                ca, aa, bda, bpa = profile(cha, la, s_)
                cb, ab, bdb, bpb = profile(chb, lb, s_)
                pa, pb = ca + lat * (aa * .78), cb - lat * (ab * .78)
                h = .42 * min(bda, bpa, bdb, bpb) * math.sqrt(max(0.0, 1 - sig ** 2.2))
                off = -.12 * (bpa + bpb) / 2
                V.append(pa * (1 - u) + pb * u + n * (off + side * h))
                SU.append((s_, u))
    rowlen, half = M + 1, (K + 1) * (M + 1)
    T = []
    for k in range(K):
        for j in range(M):
            a_, b_ = k * rowlen + j, k * rowlen + j + 1
            c_, d_ = (k + 1) * rowlen + j + 1, (k + 1) * rowlen + j
            T += [(a_, c_, b_), (a_, d_, c_)]                                          # the back faces +dorsal
            T += [(half + a_, half + b_, half + c_), (half + a_, half + c_, half + d_)]  # the palm side faces -dorsal
    SU = np.array(SU)
    wa, wb = digit_weights(cha, SU[:, 0]), digit_weights(chb, SU[:, 0])
    W = np.zeros((len(V), len(NAMES)))
    for k, name in enumerate(["root"] + list(cha["bones"])):
        W[:, NAMES.index(name)] += wa[:, k] * (1 - SU[:, 1])
    for k, name in enumerate(["root"] + list(chb["bones"])):
        W[:, NAMES.index(name)] += wb[:, k] * SU[:, 1]
    return np.array(V), np.array(T), W


# ---------------------------------------------------------------- the glove's weights
def leather_weights(P):
    W = np.zeros((len(P), len(NAMES)))
    x, y, z = P[:, 0], P[:, 1], P[:, 2]
    # the thumb: the sleeve round its first bone, the knuckle beyond
    c, m = BY["thumb1"].head, BY["thumb1"].tail
    ax = m - c
    L = np.linalg.norm(ax)
    t = (P - c) @ ax / (L * L)
    dist = np.linalg.norm((P - c) - np.outer(np.clip(t, 0, 1), ax), axis=1)
    near = 1 - smooth((dist - .15) / .12)
    w_thumb = near * smooth((t - .10) / .50)
    w_t2 = near * smooth((t - .97) / .10)
    W[:, NAMES.index("thumb1")] = w_thumb - w_t2
    W[:, NAMES.index("thumb2")] = w_t2
    # the fingers: the loops on their first bones, the knuckle pad blending over the knuckles; neighbours share across the gaps
    xs = np.array([f[1][0] for f in FINGERS])
    zs = np.array([f[1][2] for f in FINGERS])
    g = np.exp(-((x[:, None] - xs[None, :]) / .13) ** 2)
    g[x < xs[0], 0] = 1
    g[x > xs[-1], 3] = 1
    g /= g.sum(1, keepdims=True)
    jz = g @ zs
    # the bend over the knuckles: narrow under the finger (the crease), spread out on the padded back, where the leather is far from
    # the joint and has to stretch round it (a narrow blend there folded the pad through itself in a fist)
    h = np.clip((y - .02) / .25, 0, 1)
    # and under it the palm crease, where the curled finger's underside swings back into the palm: spread out too, the leather
    # bunches smoothly instead of folding through itself
    hp = np.clip((-y - .02) / .13, 0, 1)
    along = smooth((z - jz + .09 + PAD_LEAD * h + PALM_LEAD * hp) / (.20 + PAD_SPREAD * h + PALM_SPREAD * hp))
    free = 1 - w_thumb - w_t2
    for i, (name, *_) in enumerate(FINGERS):
        W[:, NAMES.index(name + "1")] = g[:, i] * along * free
    W[:, NAMES.index("root")] = 1 - W.sum(1)
    return W


# ---------------------------------------------------------------- posing
def dq_pose(V, W, w, normals=None, tangents=None):
    Q = np.array([w[n][0] for n in NAMES])
    Tt = np.array([w[n][1] for n in NAMES])
    D = np.array([.5 * qmul(np.array([0.0, *t]), q) for q, t in zip(Q, Tt)])
    sgn = np.where(Q @ Q[0] < 0, -1.0, 1.0)
    Q, D = Q * sgn[:, None], D * sgn[:, None]
    bq, bd = W @ Q, W @ D
    ln = np.linalg.norm(bq, axis=1, keepdims=True)
    bq, bd = bq / ln, bd / ln

    def rot(v):
        u = bq[:, 1:]
        t = 2 * np.cross(u, v)
        return v + bq[:, :1] * t + np.cross(u, t)
    w0, x1, y1, z1 = bd.T
    w2, x2, y2, z2 = bq[:, 0], -bq[:, 1], -bq[:, 2], -bq[:, 3]
    trans = 2 * np.stack([w0 * x2 + x1 * w2 + y1 * z2 - z1 * y2, w0 * y2 - x1 * z2 + y1 * w2 + z1 * x2, w0 * z2 + x1 * y2 - y1 * x2 + z1 * w2], 1)
    out = [rot(V) + trans]
    if normals is not None:
        out.append(rot(normals))
    if tangents is not None:
        out.append(rot(tangents))
    return out


def lbs_mats(W, w):
    """Per vertex the blended matrix M and translation tau of linear skinning: x -> M x + tau."""
    R = np.array([qmat(w[n][0]) for n in NAMES])
    Tt = np.array([w[n][1] for n in NAMES])
    M = np.einsum("vb,bij->vij", W, R)
    tau = W @ Tt
    return M, tau


def vertex_normals(V, T):
    n = np.zeros_like(V)
    a, b, c = V[T[:, 0]], V[T[:, 1]], V[T[:, 2]]
    fn = np.cross(b - a, c - a)
    for k in range(3):
        np.add.at(n, T[:, k], fn)
    return n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9)


def top4(W):
    idx = np.argsort(-W, 1)[:, :4]
    wt = np.take_along_axis(W, idx, 1)
    wt /= wt.sum(1, keepdims=True)
    return idx.astype(np.int32), wt


# ---------------------------------------------------------------- main
def main():
    L = np.load(os.path.join(WORK, "leather.npz"))
    LP, LN, LUV, LT = L["P"].astype(float), L["N"].astype(float), L["UV"], L["T"].astype(float)
    hand_tris, cuff_tris = L["hand"], L["cuff"]
    used = np.unique(hand_tris)
    cuff_used = np.unique(cuff_tris)
    print("RIG leather: %d vertices (hand %d, cuff %d)" % (len(LP), len(used), len(cuff_used)))
    (SV, ST, SW), (NV, NT, NW) = build_skin()
    SN, NN = vertex_normals(SV, ST), vertex_normals(NV, NT)
    print("RIG skin %d vertices %d tris, nails %d vertices %d tris, %d bones" % (len(SV), len(ST), len(NV), len(NT), len(NAMES)))
    # the hand mesh: leather (its hand part), skin, nails, one vertex list
    remap = -np.ones(len(LP), int)
    remap[used] = np.arange(len(used))
    HP = np.concatenate([LP[used], SV, NV])
    HN = np.concatenate([LN[used], SN, NN])
    HUV = np.concatenate([LUV[used], np.full((len(SV) + len(NV), 2), .002, np.float32)])
    skT = np.zeros((len(SV) + len(NV), 4))
    skT[:, 0] = 1
    skT[:, 3] = 1
    HT = np.concatenate([LT[used], skT])
    parts = {"leather": remap[hand_tris], "skin": ST + len(used), "nail": NT + len(used) + len(SV)}
    HW = np.concatenate([leather_weights(LP[used]), SW, NW])
    HW = np.clip(HW, 0, None)
    HW /= HW.sum(1, keepdims=True)
    idx4, w4 = top4(HW)
    W4 = np.zeros_like(HW)
    np.put_along_axis(W4, idx4, w4, 1)

    poses = {}
    for pose in POSE_ORDER:
        rots, thumb = pose_rots(pose)
        w = world(rots)
        Pp, Np, Tp = dq_pose(HP, W4, w, HN, HT[:, :3])
        poses[pose] = dict(rots=rots, w=w, P=Pp, N=Np, T=Tp, thumb=thumb)
        lo, hi = Pp.min(0), Pp.max(0)
        print("RIG pose %-15s bounds %s .. %s" % (pose, lo.round(3), hi.round(3)))
    # the scale into glove space: the punching fist's front at FRONT wrist radii from the wrist
    fist = poses["StrikeFist"]["P"]
    front = float(fist[:, 2].max())
    S = FRONT / (front - CUT)
    print("RIG scale %.4f per model unit (fist front at z %.3f)" % (S, front))

    def to_glove(p):
        q = np.array(p, float, copy=True)
        q[:, 0] = -(q[:, 0] - XC)
        q[:, 2] = q[:, 2] - CUT
        return q * S

    def dir_glove(v):
        q = np.array(v, float, copy=True)
        q[:, 0] = -q[:, 0]
        return q

    def rot_glove(q):
        return np.array([q[0], q[1], -q[2], -q[3]])   # x -> -x: the axis keeps x, flips y and z

    # previews: every pose in model space
    for pose, d in poses.items():
        np.savez(os.path.join(WORK, "posed_%s.npz" % pose), P=d["P"], N=d["N"], UV=HUV, leather=parts["leather"], skin=parts["skin"],
                 nail=parts["nail"], cuffP=LP, cuffT=cuff_tris, cuffUV=LUV, cuffN=LN)
    if OUT is None:
        return
    # correctives: at each pose, what linear skinning in the game must add (in the rest space) to give the dual-quaternion shape
    corrective = {}
    for pose, d in poses.items():
        M, tau = lbs_mats(W4, d["w"])
        Minv = np.linalg.inv(M)
        dP = np.einsum("vij,vj->vi", Minv, d["P"] - tau) - HP
        nn = np.einsum("vij,vj->vi", Minv, d["N"])
        nn /= np.linalg.norm(nn, axis=1, keepdims=True)
        dN = nn - HN
        tt = np.einsum("vij,vj->vi", Minv, d["T"])
        tt /= np.maximum(np.linalg.norm(tt, axis=1, keepdims=True), 1e-9)
        dT = tt - HT[:, :3]
        moved = np.where((np.linalg.norm(dP, axis=1) > 2e-4) | (np.linalg.norm(dN, axis=1) > 4e-3))[0]
        corrective[pose] = (moved, dP, dN, dT)
        print("RIG corrective %-15s moves %5d vertices, largest %.4f model units" % (pose, len(moved), np.linalg.norm(dP, axis=1).max()))

    def text(f, s):
        b = s.encode("utf-8")
        f.write(struct.pack("<i", len(b)))
        f.write(b)
    os.makedirs(OUT, exist_ok=True)
    path = os.path.join(OUT, "mma_hands.bytes")
    with open(path, "wb") as f:
        f.write(b"OCGL")
        f.write(struct.pack("<ii", 3, 2))
        # the hand
        gP = to_glove(HP)
        gN = dir_glove(HN)
        gT = dir_glove(HT[:, :3])
        gW = np.array(HT[:, 3:4], float)
        text(f, "hand")
        f.write(struct.pack("<i", len(gP)))
        f.write(gP.astype("<f4").tobytes())
        f.write(gN.astype("<f4").tobytes())
        f.write(HUV.astype("<f4").tobytes())
        f.write(np.concatenate([gT, -gW], 1).astype("<f4").tobytes())   # the mirror turns the bitangent over
        f.write(struct.pack("<i", 3))
        for pname in ("leather", "skin", "nail"):
            text(f, pname)
            idx = parts[pname][:, [0, 2, 1]].astype("<i4").ravel()       # turned over with the mirror
            f.write(struct.pack("<i", len(idx)))
            f.write(idx.tobytes())
        f.write(struct.pack("<i", len(BONES)))
        for b in BONES:
            text(f, b.name)
            pi = NAMES.index(b.parent) if b.parent else -1
            f.write(struct.pack("<i", pi))
            head = to_glove(b.head[None])[0]
            local = head - (to_glove(BY[b.parent].head[None])[0] if b.parent else 0)
            f.write(local.astype("<f4").tobytes())
            for ax in bone_axes(b):    # rotation axes mirror as axial vectors: x kept, y and z turned over
                f.write(np.array([ax[0], -ax[1], -ax[2]], "<f4").tobytes())
        f.write(idx4.astype("<i4").tobytes())
        f.write(w4.astype("<f4").tobytes())
        f.write(struct.pack("<i", len(JOINTS)))
        for j in JOINTS:
            text(f, j)
        f.write(struct.pack("<i", len(POSE_ORDER)))
        for pose in POSE_ORDER:
            text(f, pose)
            f.write(np.array(pose_angles(pose, poses[pose]["thumb"]), "<f4").tobytes())
            for n in NAMES:
                q = rot_glove(poses[pose]["rots"].get(n, ID))
                f.write(np.array([q[1], q[2], q[3], q[0]], "<f4").tobytes())
            moved, dP, dN, dT = corrective[pose]
            f.write(struct.pack("<i", len(moved)))
            f.write(moved.astype("<i4").tobytes())
            f.write((dir_glove(dP[moved]) * S).astype("<f4").tobytes())
            f.write(dir_glove(dN[moved]).astype("<f4").tobytes())
            f.write(dir_glove(dT[moved]).astype("<f4").tobytes())
        # the cuff, rigid on the forearm (as Build 009, the same scale)
        cu = np.unique(cuff_tris)
        rm = -np.ones(len(LP), int)
        rm[cu] = np.arange(len(cu))
        text(f, "cuff")
        f.write(struct.pack("<i", len(cu)))
        f.write(to_glove(LP[cu]).astype("<f4").tobytes())
        f.write(dir_glove(LN[cu]).astype("<f4").tobytes())
        f.write(LUV[cu].astype("<f4").tobytes())
        f.write(np.concatenate([dir_glove(LT[cu, :3]), -LT[cu, 3:4]], 1).astype("<f4").tobytes())
        f.write(struct.pack("<i", 1))
        text(f, "strap")
        idx = rm[cuff_tris][:, [0, 2, 1]].astype("<i4").ravel()
        f.write(struct.pack("<i", len(idx)))
        f.write(idx.tobytes())
        f.write(struct.pack("<i", 0))
    print("RIG wrote %s, %d bytes" % (path, os.path.getsize(path)))


if __name__ == "__main__":
    main()
