"""Check the three runtime records and independently solve the narrower target.

Only the Python standard library is required. The original return verification
measures every body and trail. This script cross-checks its counters and
reintegrates the revised two-body problem from the transported starting state.
"""
import argparse
import hashlib
import json
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
from solution_audit import load, beginning, xy, need, states, H, CENTER, UNTIL, DEADLINE


def narrower(directory):
    blank = load(directory/"narrow-question.aether")
    solved = load(directory/"narrow-solution.aether")
    b, s = blank["Now"], solved["Now"]
    p, q = b["Trial"], s["Trial"]
    need(not blank["Branches"] and not solved["Branches"] and not p["Moves"] and
         not b["BeforeEdits"] and not b["Worlds"][0]["Events"] and not p["Won"] and
         len(b["Frames"]) == 1 and p["Tries"] == 0 and p["EndStep"] == -1, "not blank")
    for a in (p, q):
        need(a["Allowed"] == 1 and a["Type"] == 4 and a["RequireMove"] and a["Limit"] == 1
             and a["Tolerance"] == .02 and a["Until"] == UNTIL and a["Deadline"] == DEADLINE
             and xy(a["Center"]) == CENTER and not a["Legacy"], "unexpected challenge rules")
    need(p["Series"] == q["Series"] and p["Origin"] == q["Origin"] and q["Won"] and
         q["Tries"] == len(q["Moves"]) == 1, "different exercises or interventions")
    beginning(b["Worlds"][0])
    r, v = beginning(q["Origin"])
    move, = q["Moves"]
    need(move["Step"] == move["Time"] == 0 and move["Power"] is None and move["Changes"] is None, "launch")
    v[1] = xy(move["Velocity"])
    need(v[1] == .9954451150103322j, "velocity")
    # Total mass is one. Integrate only the relative coordinate. Translate
    # back to the inertial frame before testing the gate in absolute space.
    c, u = .9*r[0]+.1*r[1], .9*v[0]+.1*v[1]
    d, w = r[1]-r[0], v[1]-v[0]
    previous = abs(r[1]-CENTER)
    for k in range(1, int(DEADLINE/H)+1):
        w -= .5*H*d/abs(d)**3
        d += H*w
        w -= .5*H*d/abs(d)**3
        t = k*H
        distance = abs(c+t*u+.9*d-CENTER)
        if t >= UNTIL and distance <= .02:
            end, = s["Worlds"]
            need(k == q["EndStep"] == q["BestStep"] == end["Steps"] and t == q["EndTime"] == end["Time"]
                 and abs(q["EndValue"]-distance) < 1e-10 and previous > .02, "unexpected first hit")
            x, speed = states(end)
            delta = max(abs(x[i]-c-t*u-f*d) for i, f in enumerate((-.1, .9)))
            du = max(abs(speed[i]-u-f*w) for i, f in enumerate((-.1, .9)))
            need(max(delta, du) < 1e-10, "recomputed state mismatch")
            return dict(step=k, time=t, previous=previous, distance=distance, radius=.02,
                        positionError=delta, speedError=du)
        previous = distance
    raise ValueError("the narrower challenge was not solved")


def audit(directory):
    phases = [json.loads((directory/(role+".json")).read_text(encoding="utf-8-sig"))
              for role in ("send", "receive", "return")]
    need([v["role"] for v in phases] == ["send", "receive", "return"] and all(v["passed"] for v in phases)
         and [v["cores"] for v in phases] == [4,1,4] and not phases[1]["vector"] and
         [v["culture"] for v in phases] == ["zh-CN","fr-FR","zh-CN"] and
         len({v["assembly"] for v in phases}) == 1, "wrong runtime profiles")
    checks = []
    expected = {"bloom":6,"cluster":2048,"shared":2,"belt":60002}
    for group in zip(*(v["rows"] for v in phases), strict=True):
        a, b, c = group
        need(a["id"] == b["id"] == c["id"] and a["count"] == b["count"] == c["count"] == expected[a["id"]]
             and a["branches"] == b["branches"] == c["branches"] and a["start"]+16 == a["stop"] == b["start"]
             and b["start"]+48 == b["stop"] == c["start"] and c["start"]+32 == c["stop"], "handoff counts")
        for key, step in (("before",c["start"]), ("after",c["stop"])):
            row = c[key]
            need(step == row["step"] and row["points"] >= 0 and 0 <= row["maxTrackGap"] < 1e-10 and
                 all(0 <= row["gap"][axis] < 1e-10 for axis in ("PositionMax","SpeedMax","PositionRms","SpeedRms")),
                 "invalid return measurements")
        checks.append(dict(id=a["id"], bodies=a["count"], start=a["start"], stop=c["stop"], before=c["before"], after=c["after"]))
    need([x["id"] for x in checks] == list(expected), "transfer coverage")
    revised = narrower(directory)
    need(revised["step"] == phases[-1]["revised"]["hit"] > 2217, "edited problem replay")
    return dict(passed=True, assembly=phases[0]["assembly"], checks=checks, narrow=revised,
                sha256={p.name:hashlib.sha256(p.read_bytes()).hexdigest() for p in sorted(directory.glob("narrow-*.aether"))})


if __name__ == "__main__":
    cli=argparse.ArgumentParser(description=__doc__)
    cli.add_argument("directory", type=Path, nargs="?", default=Path("results/transfer"))
    cli.add_argument("--report", type=Path)
    args=cli.parse_args()
    result=audit(args.directory)
    if args.report:
        args.report.write_text(json.dumps(result, indent=2,allow_nan=False)+"\n",encoding="utf-8")
    print("PASS 3 processes, 4 projects and edited challenge", result["narrow"])
