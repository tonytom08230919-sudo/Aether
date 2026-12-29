"""Compare step timings and state digests of the preview and current solver."""
import argparse
import json
from pathlib import Path
from statistics import median, median_low
import sys

sys.path.insert(0, str(Path(__file__).resolve().parent))
from direct_audit import CASES, need


def read(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def audit(folder, direct):
    run = read(folder/"run.json")
    base = read(direct/"native.json")
    need(run["previous"] == "4e0d65e5eda80a1abf2de0d919b255eda234aea18c555de81f0a7567b5d8892b"
         and run["current"] == base["assembly"] != run["previous"] and len(run["harness"]) == 64
         and run["order"] == ["old1", "new1", "new2", "old2", "old3", "new3"], "solver identities")
    rows = []
    for label in run["order"]:
        trial = read(folder/(label+".json"))
        need(label == trial["profile"] and trial["assembly"] == run["previous" if label.startswith("old") else "current"]
             and trial["cores"] == base["cores"] and trial["bits"] == base["bits"]
             and [(t["count"], t["dim"], t["steps"]) for t in trial["records"]] == CASES,
             "inconsistent profile "+label)
        rows.append(trial)
    results = []
    for i, (count, dim, steps) in enumerate(CASES):
        ref = base["records"][i]
        ms = {"old": [], "new": []}
        peak = 0.
        for trial in rows:
            row = trial["records"][i]
            tag = trial["profile"][:3]
            for field in ("seed", "h", "g", "r0", "epsilon", "path", "state", "events", "log", "kinetic"):
                need(row[field] == ref[field], f"trajectory or setting mismatch {count} {dim} {field}")
            if tag == "new":
                need(row["full"] == ref["full"], "release state mismatch")
            scale = abs(ref["potential"])+abs(ref["kinetic"])
            delta = abs(row["potential"]-ref["potential"])/scale
            need(delta < 5e-13 and abs(row["energy0"]-ref["energy0"])/scale < 5e-13, "energy mismatch")
            peak = max(peak, delta)
            samples = row["samples"]
            need(len(samples) == steps-4 and all(0<t<100000 for t in samples)
                 and row["median"] == median_low(samples), "timing mismatch")
            ms[tag].append(row["median"])
        old, new = median(ms["old"]), median(ms["new"])
        results.append(dict(n=count, dim=dim, steps=steps, ms=ms, before=old, after=new,
                            factor=old/new, events=ref["events"], potentialDelta=peak))
    return dict(passed=True, cores=base["cores"], bits=base["bits"], cases=results, **run)


if __name__ == "__main__":
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("change", type=Path, nargs="?", default=Path("change"))
    cli.add_argument("direct", type=Path, nargs="?", default=Path("direct"))
    cli.add_argument("--report", type=Path)
    args = cli.parse_args()
    data = audit(args.change, args.direct)
    if args.report:
        args.report.write_text(json.dumps(data, indent=2, allow_nan=False), encoding="utf-8")
    for r in data["cases"]:
        print(f"{r['dim']}D {r['n']:4d}: {r['before']:9.4f} -> {r['after']:7.4f} ms per step, {r['factor']:.2f}x")
    print("PASS matching trajectories, events and final states in each run")
