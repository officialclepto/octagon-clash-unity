"""Build 008: Clepto's photo was taken in a gym. This cuts him out and stands him on a dark studio backdrop like the other eight
photo cards, without touching him: GrabCut from a hand-drawn outline (the numbers are pixels in his 1125 x 2000 photo), a
second GrabCut pass at full size along the edge, soft edges from a guided filter (He et al.), and the colours at the very edge
pulled in from inside him so no gym shows through. Then Tools/photo_cards.py makes his portrait and pose cards.

python -I Tools/photo_cutout.py <his photo> <out jpg> <preview png>        (Python 3 + numpy + OpenCV)
"""
import sys, time, numpy as np, cv2
t0 = time.time()
src, out, prev = sys.argv[1:4]
im = cv2.imread(src); H, W = im.shape[:2]
S = .5
sm = cv2.resize(im, (int(W * S), int(H * S)), interpolation=cv2.INTER_AREA)
def P(pts): return (np.array(pts, np.float32) * S).astype(np.int32)
outline = [(470, 95), (645, 95), (695, 180), (688, 262), (705, 330), (765, 395), (835, 435), (885, 515), (915, 640), (940, 760), (938, 805),
           (870, 825), (775, 870), (770, 960), (812, 1120), (822, 1245), (805, 1290), (795, 1400), (835, 1550), (868, 1700), (872, 1785),
           (930, 1870), (928, 1955), (772, 1955), (766, 1800), (690, 1610), (662, 1490), (628, 1400), (595, 1312), (555, 1296), (515, 1292),
           (482, 1322), (458, 1420), (452, 1520), (438, 1640), (448, 1715), (452, 1800), (205, 1800), (200, 1742), (300, 1688), (318, 1600),
           (298, 1480), (288, 1330), (292, 1265), (305, 1215), (345, 1060), (382, 950), (385, 880), (365, 795), (330, 775), (240, 762),
           (233, 650), (278, 520), (298, 478), (318, 398), (358, 365), (442, 362), (432, 330), (395, 330), (388, 280), (430, 200)]
mask = np.full(sm.shape[:2], cv2.GC_BGD, np.uint8)
cv2.fillPoly(mask, [P(outline)], cv2.GC_PR_FGD)
def fg_poly(pts): cv2.fillPoly(mask, [P(pts)], cv2.GC_FGD)
def fg_line(pts, th):
    p = P(pts); cv2.polylines(mask, [p], False, cv2.GC_FGD, max(1, int(th * S)))
fg_poly([(480, 140), (630, 140), (640, 222), (470, 232)])          # cap
fg_poly([(492, 262), (598, 262), (598, 385), (505, 385)])          # face
fg_poly([(425, 560), (730, 560), (718, 860), (432, 860)])          # torso
fg_poly([(425, 900), (720, 900), (758, 1195), (600, 1225), (522, 1225), (342, 1195)])  # shorts
fg_line([(390, 1290), (380, 1450), (380, 1650), (382, 1725)], 50)  # left leg
fg_line([(262, 1762), (400, 1758)], 26)                           # left foot
fg_line([(705, 1290), (712, 1420), (760, 1600), (806, 1760), (842, 1880)], 46)  # right leg
fg_line([(332, 540), (286, 712)], 34)                             # left arm
cv2.circle(mask, tuple(P([(392, 452)])[0]), int(40 * S), cv2.GC_FGD, -1)   # left glove
cv2.circle(mask, tuple(P([(690, 590)])[0]), int(40 * S), cv2.GC_FGD, -1)   # right glove
fg_line([(820, 520), (880, 730)], 34); fg_line([(870, 742), (772, 662)], 26)  # right arm
def bg_poly(pts): cv2.fillPoly(mask, [P(pts)], cv2.GC_BGD)
def bg_line(pts, th): cv2.polylines(mask, [P(pts)], False, cv2.GC_BGD, max(1, int(th * S)))
bg_poly([(355, 668), (396, 640), (418, 668), (425, 810), (346, 752)])      # cage between the left arm and the body
bg_poly([(562, 1172), (529, 1258), (596, 1262)])                           # between the legs, under the shorts
bg_poly([(705, 346), (746, 346), (746, 379), (712, 379)])                  # the ceiling light beside the locs
bg_poly([(318, 1781), (446, 1786), (446, 1748), (428, 1745), (400, 1743), (360, 1751), (330, 1767)]) # the shadow under the left arch
bg_line([(433, 680), (436, 800)], 4)                                        # the cage right beside the left ribs
bg_poly([(722, 398), (742, 398), (745, 414), (726, 416)])                  # the ceiling between the locs and the right shoulder
# the light shows between the locs: anything that bright and grey beside the head is the light
hsv = cv2.cvtColor(sm, cv2.COLOR_BGR2HSV)
y0, y1, x0, x1 = int(320 * S), int(400 * S), int(670 * S), int(760 * S)
lit = (hsv[y0:y1, x0:x1, 2] > 175) & (hsv[y0:y1, x0:x1, 1] < 70)
mask[y0:y1, x0:x1][lit] = cv2.GC_BGD
bg_line([(707, 1500), (719, 1570), (733, 1600), (751, 1660), (766, 1730), (774, 1790)], 6)  # floor along the right shin
bgd = np.zeros((1, 65), np.float64); fgd = np.zeros((1, 65), np.float64)
cv2.grabCut(sm, mask, None, bgd, fgd, 8, cv2.GC_INIT_WITH_MASK)
hard = np.where((mask == cv2.GC_FGD) | (mask == cv2.GC_PR_FGD), 1, 0).astype(np.uint8)
# keep the body (the biggest piece), fill small holes
n, lab, stats, _ = cv2.connectedComponentsWithStats(hard, 8)
if n > 1: hard = (lab == 1 + np.argmax(stats[1:, cv2.CC_STAT_AREA])).astype(np.uint8)
inv = 1 - hard; n2, lab2, st2, _ = cv2.connectedComponentsWithStats(inv, 4)
for k in range(1, n2):
    if st2[k, cv2.CC_STAT_AREA] < 60 * S * S * 4: hard[lab2 == k] = 1
print('grabcut', round(time.time() - t0, 1), 's')
# a second pass at full size, only in a band along the edge
up = cv2.resize(hard, (W, H), interpolation=cv2.INTER_LINEAR)
k = np.ones((13, 13), np.uint8)
fm = np.full((H, W), cv2.GC_PR_BGD, np.uint8)
fm[up > 0] = cv2.GC_PR_FGD
fm[cv2.erode(up, k) > 0] = cv2.GC_FGD
fm[cv2.dilate(up, k) == 0] = cv2.GC_BGD
big = cv2.resize(mask, (W, H), interpolation=cv2.INTER_NEAREST)
fm[big == cv2.GC_BGD] = cv2.GC_BGD     # the hand-drawn background marks hold
bgd = np.zeros((1, 65), np.float64); fgd = np.zeros((1, 65), np.float64)
cv2.grabCut(im, fm, None, bgd, fgd, 4, cv2.GC_INIT_WITH_MASK)
hard = np.where((fm == cv2.GC_FGD) | (fm == cv2.GC_PR_FGD), 1, 0).astype(np.uint8)
n, lab, stats, _ = cv2.connectedComponentsWithStats(hard, 8)
if n > 1: hard = (lab == 1 + np.argmax(stats[1:, cv2.CC_STAT_AREA])).astype(np.uint8)
inv = 1 - hard; n2, lab2, st2, _ = cv2.connectedComponentsWithStats(inv, 4)
for k2 in range(1, n2):
    if st2[k2, cv2.CC_STAT_AREA] < 240: hard[lab2 == k2] = 1
print('full-size pass', round(time.time() - t0, 1), 's')
# soft edges: a guided filter (He et al.) on the image itself
a = hard.astype(np.float32)
I = im.astype(np.float32) / 255
def box(x, r): return cv2.boxFilter(x, -1, (2 * r + 1, 2 * r + 1))
def guided(I, p, r, eps):
    g = cv2.cvtColor(I, cv2.COLOR_BGR2GRAY)
    mI, mp = box(g, r), box(p, r); cov = box(g * p, r) - mI * mp; var = box(g * g, r) - mI * mI
    A = cov / (var + eps); B = mp - A * mI
    return box(A, r) * g + box(B, r)
alpha = np.clip(guided(I, a, 3, 1e-3), 0, 1)
alpha = np.clip((alpha - .08) / .84, 0, 1)
# far from the cut line the matte is the hard mask
near = cv2.dilate(a, np.ones((9, 9))) - cv2.erode(a, np.ones((9, 9)))
alpha = np.where(near > .01, alpha, a)
# colours at the edge from inside the body (push the inner colours outward)
trusted = cv2.erode((alpha > .5).astype(np.uint8), np.ones((5, 5), np.uint8)) > 0
w = trusted.astype(np.float32)
F = I * w[..., None]; num = F.copy(); den = w.copy()
for r in (2, 4, 8, 16, 32):
    num2 = cv2.GaussianBlur(F, (0, 0), r); den2 = cv2.GaussianBlur(w, (0, 0), r)
    fill = den < .5
    num[fill] = num2[fill]; den[fill] = den2[fill]
Fext = num / np.maximum(den[..., None], 1e-4)
Fg = np.where(trusted[..., None], I, Fext)
# the backdrop: dark warm grey, a soft glow behind the upper body, a lighter floor, mottled like a painted studio cloth
rng = np.random.default_rng(8)
yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
def mottle(scale, amp):
    n = rng.standard_normal((H // scale + 2, W // scale + 2)).astype(np.float32)
    n = cv2.resize(n, (W, H), interpolation=cv2.INTER_CUBIC); return cv2.GaussianBlur(n, (0, 0), scale * .35) * amp
m = mottle(170, 1.0) + mottle(70, .7) + mottle(28, .45) + mottle(9, .2) + mottle(3, .08)
m = m / (np.abs(m).max() + 1e-6)
wall = np.array([36, 40, 41], np.float32) / 255   # BGR: a dark olive grey like the other eight cards
glow = np.array([50, 58, 62], np.float32) / 255
floor = np.array([57, 62, 65], np.float32) / 255
g = np.exp(-(((xx - W * .5) / (W * .42)) ** 2 + ((yy - H * .36) / (H * .34)) ** 2))
bg = wall + (glow - wall) * g[..., None]
hz = H * .80   # where the cloth meets the floor (a soft sweep)
f = 1 / (1 + np.exp(-(yy - hz) / (H * .035)))
bg = bg * (1 - f[..., None]) + (floor + (glow - floor) * .25 * g[..., None]) * f[..., None]
bg = bg * (1 + .30 * m[..., None])
# vignette like the others
v = 1 - .42 * np.clip((((xx - W * .5) / (W * .62)) ** 2 + ((yy - H * .45) / (H * .62)) ** 2), 0, 1.6)
bg = bg * v[..., None]
# a soft shadow under the feet
for (cx, cy, rx, ry) in ((330, 1782, 150, 26), (850, 1935, 110, 22)):
    sh = np.exp(-(((xx - cx) / rx) ** 2 + ((yy - cy) / ry) ** 2))
    bg = bg * (1 - .55 * sh[..., None])
bg = np.clip(bg, 0, 1)
comp = Fg * alpha[..., None] + bg * (1 - alpha[..., None])
cv2.imwrite(out, np.clip(comp * 255 + .5, 0, 255).astype(np.uint8), [cv2.IMWRITE_JPEG_QUALITY, 95])
# preview: the cut-out on magenta, then the result
mag = np.array([.8, .1, .9], np.float32)
check = Fg * alpha[..., None] + mag * (1 - alpha[..., None])
pv = np.concatenate([check, comp], 1)
pv = cv2.resize(pv, (pv.shape[1] // 2, pv.shape[0] // 2), interpolation=cv2.INTER_AREA)
cv2.imwrite(prev, np.clip(pv * 255, 0, 255).astype(np.uint8))
cv2.imwrite(prev.replace('.png', '_alpha.png'), (alpha * 255).astype(np.uint8))
print('done', round(time.time() - t0, 1), 's')
