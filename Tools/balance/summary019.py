"""Build 019 fairness summary: what the combat-balance-audit tool does not measure for Octagon Clash.

Reads the JSONL written by OctagonCI.RunBalance019 (Unity batch) and prints, per lineup:
finish methods (KO, TKO, submission, decision, draw), flash knockouts, the finishing blows,
landed strikes per knockout, the weak lineup's results and the difficulty ladder.
Targets (Docs/Balance/intent-019.json notes them, written before the first run):
  par: decisions 20-50 %, KO+TKO 35-65 %, submissions 8-25 %, draws under 3 %, flash KOs under 25 % of KOs
  weak (power, speed, chin, cardio at 70 %): loses at least 80 %
  hard (a Hard CPU against an Easy one): Hard wins at least 70 %
Usage: python -I Tools/balance/summary019.py LOG.jsonl [--json]
"""
import json, sys, collections

TARGETS = {
    "decision": (0.20, 0.50), "ko_tko": (0.35, 0.65), "submission": (0.08, 0.25),
    "draw": (0.0, 0.03), "flash_of_kos": (0.0, 0.25), "weak_loses": (0.80, 1.0), "hard_wins": (0.70, 1.0),
}

def main(path, as_json=False):
    starts, ends, hits = {}, {}, collections.defaultdict(lambda: collections.Counter())
    moves = collections.Counter()
    with open(path, encoding="utf-8") as f:
        for line in f:
            e = json.loads(line)
            b = e.get("battle")
            if e["type"] == "start": starts[b] = e
            elif e["type"] == "end": ends[b] = e
            elif e["type"] == "hit":
                hits[b][e["dst"]] += 1
                if starts[b]["lineup"] == "par": moves[e.get("skill", "?")] += 1
    out = {}
    for lineup in sorted({s["lineup"] for s in starts.values()}):
        ids = [b for b, s in starts.items() if s["lineup"] == lineup and b in ends]
        n = len(ids)
        m = collections.Counter(ends[b]["method"] for b in ids)
        kos = [b for b in ids if ends[b]["method"] in ("KO", "TKO")]
        flash = sum(1 for b in ids if ends[b]["method"] == "KO" and ends[b].get("flash"))
        r = {"fights": n, "methods": {k: round(v / n, 3) for k, v in m.most_common()}}
        r["ko_tko"] = round(len(kos) / n, 3)
        r["flash_of_kos"] = round(flash / max(1, m.get("KO", 0)), 3)
        rounds = collections.Counter(ends[b]["round"] for b in ids if ends[b]["method"] not in ("Decision", "Draw"))
        r["finish_round"] = dict(sorted(rounds.items()))
        # landed strikes the loser took before a knockout
        took = sorted(hits[b]["B" if ends[b]["winner"] == "a" else "A"] for b in kos)
        if took: r["hits_to_ko"] = {"p10": took[len(took) // 10], "median": took[len(took) // 2], "p90": took[len(took) * 9 // 10]}
        fin = collections.Counter(ends[b].get("finish") or ends[b]["method"] for b in ids if ends[b]["method"] != "Decision")
        r["finishes"] = dict(fin.most_common(8))
        if lineup == "weak":
            lost = sum(1 for b in ids if ends[b]["winner"] not in (starts[b]["weak_seat"], "draw"))
            r["weak_loses"] = round(lost / n, 3)
        if lineup == "hard":
            won = sum(1 for b in ids if ends[b]["winner"] == starts[b]["weak_seat"])
            r["hard_wins"] = round(won / n, 3)
        out[lineup] = r
    total = sum(moves.values())
    out["par_landed_by_move"] = {k: round(v / total, 3) for k, v in moves.most_common(12)} if total else {}
    if as_json:
        print(json.dumps(out, indent=1)); return
    def judge(name, v):
        lo, hi = TARGETS[name]
        return "ok " if lo <= v <= hi else "OFF"
    for lineup, r in out.items():
        if lineup == "par_landed_by_move": continue
        print(f"== {lineup}: {r['fights']} fights")
        print("   methods " + ", ".join(f"{k} {v:.0%}" for k, v in r["methods"].items()))
        if lineup == "par":
            md = r["methods"]
            for name, v in (("decision", md.get("Decision", 0)), ("ko_tko", r["ko_tko"]), ("submission", md.get("Submission", 0)), ("draw", md.get("Draw", 0)), ("flash_of_kos", r["flash_of_kos"])):
                print(f"   {judge(name, v)} {name:13} {v:.0%}  target {TARGETS[name][0]:.0%}-{TARGETS[name][1]:.0%}")
        if "hits_to_ko" in r: print(f"   strikes taken before a KO: {r['hits_to_ko']}")
        print(f"   finished in round {r['finish_round']}")
        print(f"   finishes {r['finishes']}")
        for name in ("weak_loses", "hard_wins"):
            if name in r: print(f"   {judge(name, r[name])} {name:13} {r[name]:.0%}  target at least {TARGETS[name][0]:.0%}")
    print("== par, landed strikes by move: " + ", ".join(f"{k} {v:.0%}" for k, v in out["par_landed_by_move"].items()))

if __name__ == "__main__":
    main(sys.argv[1], "--json" in sys.argv)
