"""Compares two runs of the handaxes015 lab (Logs/OctagonCI/handaxes015.txt), one made before a change to the hands' bones and one after.

    python Tools/compare_hand_axes.py before.txt after.txt

For each body it prints, over every clip and moment both runs share, how far the hand turned differently against the forearm, the
forearm against the upper arm and the glove against the forearm (degrees: the largest, and the median), and how far the hand moved
(cm), with the clip where each was largest; then the bind-pose lines that changed (finger bones, hand length, glove size and frame).
"""
import math
import sys


def angle(a, b):
    na, nb = math.sqrt(sum(x * x for x in a)), math.sqrt(sum(x * x for x in b))  # the lab writes five decimals: unit length again first
    d = abs(sum(x * y for x, y in zip(a, b))) / (na * nb)
    return math.degrees(2 * math.acos(min(1.0, d)))


def read(path):
    bind, samples = {}, {}
    with open(path, encoding='utf-8') as f:
        for line in f:
            if line.startswith('#') or not line.strip():
                continue
            parts = [p.split() for p in line.split('|')]
            head = parts[0]
            if head[0] == 'bind':
                bind[(head[1], head[2])] = (head[3:], [float(x) for x in parts[1]])
            else:
                key = (head[0], head[1], head[2], head[3])
                samples[key] = [[float(x) for x in p] for p in parts[1:]]
    return bind, samples


def median(xs):
    xs = sorted(xs)
    return xs[len(xs) // 2] if xs else 0.0


def main(before_path, after_path):
    b_bind, b = read(before_path)
    a_bind, a = read(after_path)
    shared = sorted(set(b) & set(a))
    print(f'{len(shared)} samples in both runs ({len(b)} before, {len(a)} after)')
    names = ['hand in forearm', 'forearm in upper arm', 'glove in forearm']
    bodies = sorted({k[0] for k in shared})
    print(f"{'body':10s} " + ' | '.join(f'{n:>22s}' for n in names) + ' | hand moved (cm)')
    for body in bodies:
        keys = [k for k in shared if k[0] == body]
        cols = []
        for c in range(3):
            diffs = [(angle(b[k][c], a[k][c]), k) for k in keys]
            worst = max(diffs)
            cols.append(f'{worst[0]:6.2f} max {median([d for d, _ in diffs]):5.2f} med')
        moved = [(math.dist(b[k][3], a[k][3]) * 100, k) for k in keys]
        far = max(moved)
        print(f'{body:10s} ' + ' | '.join(f'{c:>22s}' for c in cols) + f' | {far[0]:5.2f} max ({far[1][2]})')
        worst_glove = max((angle(b[k][2], a[k][2]), k) for k in keys)
        if worst_glove[0] > 1:
            print(f'           the glove turned most in {worst_glove[1][2]} moment {worst_glove[1][3]} side {worst_glove[1][1]}: {worst_glove[0]:.2f} deg')
    print()
    for key in sorted(set(b_bind) | set(a_bind)):
        was, now = b_bind.get(key), a_bind.get(key)
        if was is None or now is None:
            print('bind', key, 'only in', 'after' if was is None else 'before')
            continue
        turn = angle(was[1], now[1])
        if was[0] != now[0] or turn > .01:
            print(f'bind {key[0]} side {key[1]}: fingers/length/unit/mirrored {was[0]} -> {now[0]}, glove frame turned {turn:.3f} deg')


if __name__ == '__main__':
    if len(sys.argv) != 3:
        sys.exit(__doc__)
    main(sys.argv[1], sys.argv[2])
