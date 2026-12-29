"""Match six openings against full direct and independent half-step trajectories.

The timing series here measures physics alone. See scale_frames.py for the
actual application with drawing, frame pacing, timeline and input enabled.
"""
import argparse
import hashlib
import json
from pathlib import Path
import statistics
import sys

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parent))
from horizon_audit import distribution, need

ANGLES = [.20, .30, .40, .55, .70, .85]


def read(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def states(path, expected, shape):
    with path.open("rb") as data:
        need(hashlib.file_digest(data, "sha256").hexdigest() == expected, path.name+" hash mismatch")
    a = np.fromfile(path, dtype="<f8").reshape(shape).swapaxes(-2, -3)
    need(np.isfinite(a).all(), path.name+" nonfinite")
    return a


def audit(directory, horizon):
    clocks = read(directory/"clocks.json")
    truth = read(horizon/"result.json")
    freq = clocks["frequency"]
    # Earlier runs measured the six trees only. Releases also include a
    # synchronised direct control, marked 0 in the trial ledger.
    control = any(r["angle"] == 0 for r in clocks["rows"])
    schedule = [0]+ANGLES if control else ANGLES
    need(truth["passed"] and clocks["assembly"] == truth["assembly"] and len(clocks["rows"]) == len(schedule)*12
         and freq > 0 and len(truth["rows"]) == 4, "benchmark basis")
    groups = []
    for ref in truth["rows"]:
        n, dim, h = ref["n"], ref["dim"], ref["h"]
        label = f"{dim}d-{n}"
        marks = [0]+[t["step"] for t in ref["times"]]
        need(marks[-1] == 1024 and h == 1/512 and ref["theta"] == .55, label)
        samples = states(horizon/f"track-{label}.bin", ref["sha256"], (len(marks), 3, n, 2, 3))
        trials = []
        direct = None
        for index, angle in enumerate(schedule):
            name = f"angle-{label}-{round(angle*100)}.bin"
            rows = [r for r in clocks["rows"] if r["dim"] == dim and r["count"] == n and r["angle"] == angle]
            need([r["pass"] for r in rows] == [0,1,2] and len({r["hash"] for r in rows}) == 1, name+" repeats")
            durations = []
            for j, run in enumerate(rows):
                need(run["file"] == name and run["index"] == (index-2*j)%len(schedule) and run["epochs"] == marks
                     and len(run["ticks"]) == len(marks) and min(run["ticks"][1:]) > 0, name+" timing")
                durations.append(sum(run["ticks"][1:])/freq)
            data = states(directory/name, rows[0]["hash"], (len(marks), n, 2, 3))
            need(np.array_equal(data[0], samples[0,0]) and (dim != 2 or not np.count_nonzero(data[...,2])),
                 name+" initial conditions and plane")
            if angle == ref["theta"]:
                need(np.array_equal(data, samples[:,0]), name+" production replay")
            ms = 1000*statistics.median(durations)/marks[-1]
            if not angle:
                need(np.array_equal(data, samples[:,1]), name+" direct control")
                direct = dict(seconds=durations, costMs=ms, physicsRate=h*1000/ms)
                continue
            trace = []
            for i, step in enumerate(marks[1:], 1):
                entry = dict(step=step, time=step*h, opening=distribution(data[i], samples[i,1]),
                             combined=distribution(data[i], samples[i,2]))
                if angle == ref["theta"]:
                    need(all(entry[k] == ref["times"][i-1][k] for k in ("opening","combined")), name+" error metrics")
                trace.append(entry)
            trials.append(dict(theta=angle, seconds=durations, costMs=ms, physicsRate=h*1000/ms, points=trace))
        record = dict(dim=dim, n=n, h=h, angles=trials)
        if control:
            need(direct is not None, "missing pair timing")
            record["direct"] = direct
            print(label, f"direct {direct['costMs']:.3f}ms", flush=True)
        groups.append(record)
        print(label, "   ".join(f"{t['theta']:.2f} {t['costMs']:.3f}ms {t['points'][-1]['combined']['PositionRelative']:.5%}"
                                 for t in trials), flush=True)
    return dict(passed=True, assembly=clocks["assembly"], cores=clocks["cores"], trials=3, groups=groups)


if __name__ == "__main__":
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("directory", type=Path, nargs="?", default=Path("openings"))
    cli.add_argument("horizon", type=Path, nargs="?", default=Path("horizon"))
    cli.add_argument("--report", type=Path)
    args = cli.parse_args()
    result = audit(args.directory, args.horizon)
    if args.report:
        args.report.write_text(json.dumps(result, indent=2, allow_nan=False)+"\n", encoding="utf-8")
    controls = " plus direct control" if "direct" in result["groups"][0] else ""
    print(f"PASS 4 systems x (6 openings{controls}) x 3 repeats, matched full trajectories and epochs")
