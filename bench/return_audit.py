"""Check the six timelines in a returned copy of the shared halo challenge."""
import argparse
import copy
import hashlib
import json
from pathlib import Path
import sys

sys.path.insert(0, str(Path(__file__).resolve().parent))
from solution_audit import H, EPS, MASSES, load, need, states, verify


def inspect(source, returned):
    old, end = source["Branches"], source["Now"]
    branches, edit = returned["Branches"], returned["Now"]
    need(len(old) == 2 and len(branches) == 5 and returned["Card"]["Timelines"] == 6
         and old == branches[:2], "lost original trials")
    lines = [*branches, edit]
    need([(row["Line"], row["ParentLine"]) for row in lines] == [(i+1, i) for i in range(6)],
         "broken ancestry")
    continued, replayed, rewound = branches[2:]
    trials = [verify(row) for row in (old[0], old[1], end, replayed, rewound)]
    need([row["won"] for row in trials] == [False, True, True, True, True]
         and all(row["stop"] == 2217 for row in trials[1:]), "first hit changed")
    need(all(row["Trial"] == end["Trial"] for row in branches[1:]), "journal or score changed")
    saved = len(end["Frames"])
    need(continued["Frames"][:saved] == end["Frames"] and len(continued["Frames"]) == saved+1,
         "continued history changed")
    sample = continued["Frames"][-1]
    need(sample["Time"] == 2240*H and sample["Score"] == dict(Step=2217, Time=2217*H, Error=end["Trial"]["Best"]),
         "first hit not preserved after continuing")

    # Independently advance 72 steps past the verified hit using the relative orbit
    # and linear centre-of-mass motion. Do not reuse the endpoint as the next input.
    r, u = states(end["Worlds"][0])
    x, v = r[1]-r[0], u[1]-u[0]
    a, b = MASSES
    center, drift = a*r[0]+b*r[1], a*u[0]+b*u[1]
    errors = []
    for n in range(1, 73):
        v -= .5*H*x/abs(x)**3
        x += H*v
        v -= .5*H*x/abs(x)**3
        if n in (23, 72):
            w, = (sample if n == 23 else continued)["Worlds"]
            need(w["Steps"] == 2217+n and w["Time"] == w["Steps"]*H, "wrong continuation duration")
            at = center+n*H*drift
            expected = [at-b*x, at+a*x, drift-b*v, drift+a*v]
            pos, vel = states(w)
            errors.append(max(abs(i-j) for i, j in zip(expected, pos+vel)))
    need(max(errors) < EPS, "continued position or velocity differs")
    q = edit["Trial"]
    need(q["Name"] == "缩小目标区" and q["Type"] == 4 and q["Tolerance"] == .02 and
         q["Series"] != end["Trial"]["Series"] and q["Started"] == 2217*H
         and not (q["Tries"] or q["Won"] or q["Moves"]) and q["EndStep"] == q["BestStep"] == -1
         and all(q[k] == end["Trial"][k] for k in ("Goal", "Center", "Allowed", "Limit", "Until", "Deadline", "RequireMove")),
         "new challenge inherited a result or wrong target")
    need(len(edit["Frames"]) == 1 and not edit["BeforeEdits"], "new history is not clean")
    for item in (q["Origin"], edit["Worlds"][0], edit["Frames"][0]["Worlds"][0]):
        need(item["Steps"] == 2217 and item["Time"] == 2217*H and states(item) == states(rewound["Worlds"][0]),
             "new challenge does not start from the replay")
    return dict(passed=True, timelines=6, firstHit=2217, advanced=72, continuedTo=2289,
                replayed=[trials[-2]["stop"], trials[-1]["stop"]], newRadius=q["Tolerance"],
                maxError=max(errors+[row["maxComponentError"] for row in trials]))


def audit(source, returned):
    original, edited = load(source), load(returned)
    report = inspect(original, edited)
    rejected = []
    for label, keys, value in [
            ("ancestry", ("Now", "ParentLine"), 0),
            ("continued position", ("Branches", 2, "Worlds", 0, "Bodies", 1, "R", "Y"), .127),
            ("pre-hit score", ("Branches", 2, "Frames", -1, "Score", "Step"), 2216),
            ("rewound arrival", ("Branches", 4, "Trial", "EndStep"), 2218),
            ("edited radius", ("Now", "Trial", "Tolerance"), .04),
            ("credited before starting", ("Now", "Trial", "Won"), True)]:
        broken = copy.deepcopy(edited)
        target = broken
        for k in keys[:-1]:
            target = target[k]
        target[keys[-1]] = value
        try:
            inspect(original, broken)
        except ValueError:
            rejected.append(label)
        else:
            raise ValueError("tampering went undetected: "+label)
    report.update(original=hashlib.sha256(source.read_bytes()).hexdigest(),
                  edited=hashlib.sha256(returned.read_bytes()).hexdigest(), rejected=rejected)
    return report


if __name__ == "__main__":
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("returned", type=Path, nargs="?", default=Path("return.aether"))
    cli.add_argument("--source", type=Path, default=Path("shared.aether"))
    cli.add_argument("--report", type=Path)
    args = cli.parse_args()
    result = audit(args.source, args.returned)
    if args.report:
        args.report.write_text(json.dumps(result, indent=2, allow_nan=False), encoding="utf-8")
    print("PASS", result["timelines"], "timelines, two replays,", result["advanced"],
          "extra steps, peak state error", result["maxError"], "and", len(result["rejected"]), "tamper checks")
