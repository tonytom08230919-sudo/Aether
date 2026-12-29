"""Independent replay of the shipped two-body 'Through the halo' problem.

Python 3.10+ only. Rebuild the inertial path from the public starting conditions
and the timed commands, without consulting the saved trajectory or the engine.
This checks the included lesson, not arbitrary challenge types or law plug-ins.
"""
import argparse
import copy
import gzip
import hashlib
import json
import math
from pathlib import Path

H = 1/512
CENTER = complex(-1.35, .042)
RADIUS = .04
UNTIL, DEADLINE = 4.25, 4.55
MASSES = [.9, .1]
EPS = 1e-10


def need(ok, message):
    if not ok:
        raise ValueError(message)


def load(path):
    with path.open("rb") as stream:
        need(stream.read(9) == b"AETHER01\n", "wrong signature")
        with gzip.GzipFile(fileobj=stream) as unpacked:
            raw = unpacked.read(16*1024*1024+1)
    need(len(raw) <= 16*1024*1024, "unexpectedly large exercise")
    doc = json.loads(raw)
    need(doc["Format"] in (4, 5) and doc["Model"] == "power-vv2", "unsupported format")
    return doc


def xy(v):
    need(v["Z"] == 0 and math.isfinite(v["X"]+v["Y"]), "non-planar state")
    return complex(v["X"], v["Y"])


def states(w):
    b = w["Bodies"]
    need(len(b) == 2 and [x["Id"] for x in b] == [1, 2] and
         [x["Mass"] for x in b] == MASSES and not any(x["Mode"] for x in b),
         "mass, identity or gravity mode changed")
    law = w["Law"]
    need(w["Dt"] == H and w["Planar"] and not w["Tree"] and w["Contact"] == 1
         and law["G"] == law["R0"] == 1 and law["P"] == 2
         and not any(law.get(k) for k in ("Soft", "Wave", "Formula", "Curve",
                     "Drag", "RepelRadius", "Pairs", "Range", "Extras", "SignedPairs"))
         and xy(law["Field"]) == 0, "different physics")
    return [xy(x["R"]) for x in b], [xy(x["U"]) for x in b]


def beginning(w):
    r, v = states(w)
    need(w["Steps"] == w["Time"] == 0 and r == [-.1, .9]
         and abs(v[0] + .1j) < 1e-15 and abs(v[1]-.9j) < 1e-15, "initial state changed")
    return r, v


def verify(line, blank=False):
    q = line["Trial"]
    origin = q["Origin"]
    need(not q["Legacy"] and q["Type"] == 4 and q["Allowed"] == 1 and q["Limit"] == 2
         and q["Started"] == q["Goal"] == 0 and q["RequireMove"]
         and xy(q["Center"]) == CENTER and q["Tolerance"] == RADIUS and
         q["Until"] == UNTIL and q["Deadline"] == DEADLINE, "not the halo problem")
    r, u = beginning(origin)
    end, = line["Worlds"]
    moves = q["Moves"]
    if blank:
        need(not moves and not q["Tries"] and not q["Won"] and q["BestStep"] == q["EndStep"] == -1
             and not end["Events"] and not line["BeforeEdits"] and not line["BeforeImpacts"]
             and len(line["Frames"]) == 1, "blank exercise contains results")
        beginning(end)
        beginning(line["Frames"][0]["Worlds"][0])
        return
    need(1 <= len(moves) == q["Tries"] <= 2, "incorrect intervention count")
    events = [e for e in end["Events"] if e["Kind"] == "编辑"]
    need(len(events) == len(moves), "edit count disagrees with journal")
    last = -1
    for move, event in zip(moves, events):
        need(move["Step"] >= last and move["Time"] == move["Step"]*H and move["Changes"] is None
             and move["Power"] is None and all(move[k] == event[k] for k in ("Step", "Time", "Serial")),
             "misplaced intervention")
        last = move["Step"]
    samples = {}
    for frame in line["Frames"]:
        w, = frame["Worlds"]
        need(frame["Time"] == w["Steps"]*H == w["Time"] and w["Steps"] not in samples, "frame clock")
        samples[w["Steps"]] = states(w), frame.get("Score")
    def check_sample(step):
        state, score = samples.pop(step)
        if math.isinf(best):
            need(score is None, "premature score")
        else:
            need(score is not None and abs(score["Error"]-best) < EPS and score["Step"] == best_step
                 and score["Time"] == best_step*H, "wrong score at checkpoint")
        return error_at(state)
    def error_at(state):
        return max(abs(a-b) for a, b in zip(r+u, state[0]+state[1]))
    def acceleration():
        delta = r[1]-r[0]
        need(abs(delta) > .00809, "unsupported contact")
        field = delta / abs(delta)**3
        return MASSES[1]*field, -MASSES[0]*field

    cursor = best_step = 0
    best = math.inf
    peak = 0
    path = []
    for step in range(math.floor(DEADLINE/H)+2):
        time = step*H
        gap = abs(r[1]-CENTER)
        if step and cursor and UNTIL <= time <= DEADLINE and gap < best:
            best, best_step = gap, step
        hit = best <= RADIUS
        if step % 8 == 0 or hit or time > DEADLINE:
            path.append([step, r[1].real, r[1].imag, gap])
        if hit or time > DEADLINE:
            break
        while cursor < len(moves) and moves[cursor]["Step"] == step:
            u[1] = xy(moves[cursor]["Velocity"])
            cursor += 1
        if step in samples:
            peak = max(peak, check_sample(step))
        # Kick, drift, kick in complex coordinates, entirely in the inertial frame.
        u = [v+.5*H*a for v, a in zip(u, acceleration())]
        r = [x+H*v for x, v in zip(r, u)]
        u = [v+.5*H*a for v, a in zip(u, acceleration())]
    if step in samples:
        peak = max(peak, check_sample(step))
    peak = max(peak, error_at(states(end)))
    need(cursor == len(moves) and not samples and peak < EPS, "checkpoint or final state mismatch")
    need(step == q["EndStep"] == end["Steps"] and time == q["EndTime"] == end["Time"]
         and hit == q["Won"] and best_step == q["BestStep"] and best_step*H == q["BestTime"]
         and abs(best - q["Best"]) < EPS, "incorrect first hit, expiry or closest approach")
    need((hit and abs(gap-q["EndValue"]) < EPS) or (not hit and q["EndValue"] is None),
         "score disagrees with independent replay")
    return dict(line=line["Line"], won=hit, stop=step, time=time, closest=best, closestStep=best_step,
                velocityY=moves[0]["Velocity"]["Y"], checkpoints=len(line["Frames"]),
                maxComponentError=peak, track=path)


def review(archive, question=None, negative=False):
    doc = load(archive)
    lines = [*doc["Branches"], doc["Now"]]
    need(2 <= len(lines) <= 16 and len({l["Trial"]["Series"] for l in lines}) == 1,
         "expected a set of attempts at the same exercise")
    rows = [verify(line) for line in lines]
    need(not rows[0]["won"] and rows[-1]["won"], "expected both a miss and a hit")
    if question is not None:
        other = load(question)
        need(not other["Branches"], "blank problem contains saved attempts")
        verify(other["Now"], True)
        need(other["Now"]["Trial"]["Origin"] == lines[-1]["Trial"]["Origin"],
             "problem and solution origins disagree")
    rejected = []
    if negative:
        for name, keys, bad in (
            ("origin", ("Trial", "Origin", "Bodies", 0, "Mass"), .92),
            ("command", ("Trial", "Moves", 0, "Velocity", "Y"), .934),
            ("clock", ("Trial", "Moves", 0, "Time"), .125),
            ("checkpoint", ("Frames", 6, "Worlds", 0, "Bodies", 1, "R", "X"), -.1),
            ("closest", ("Trial", "BestStep"), 2215),
            ("goal", ("Trial", "Tolerance"), .05),
            ("score", ("Trial", "EndValue"), .006),
            ("hit", ("Trial", "EndStep"), 2218)):
            changed = copy.deepcopy(lines[-1])
            node = changed
            for key in keys[:-1]:
                node = node[key]
            node[keys[-1]] = bad
            try:
                verify(changed)
            except ValueError:
                rejected.append(name)
            else:
                raise ValueError("modified evidence accepted: "+name)
    return dict(passed=True, exercise="穿过光环", sha256=hashlib.sha256(archive.read_bytes()).hexdigest(),
                blankVerified=question is not None, negative=rejected, dt=H, gate=[UNTIL, DEADLINE],
                center=[CENTER.real, CENTER.imag], radius=RADIUS, attempts=rows)


if __name__ == "__main__":
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("archive", type=Path)
    p.add_argument("--question", type=Path)
    p.add_argument("--negative", action="store_true")
    p.add_argument("--report", type=Path)
    args = p.parse_args()
    results = review(args.archive, args.question, args.negative)
    if args.report:
        args.report.write_text(json.dumps(results, ensure_ascii=False, indent=2)+"\n", encoding="utf-8")
    for row in results["attempts"]:
        print({k:v for k, v in row.items() if k != "track"})
    print("PASS / rejected", len(results["negative"]), "edits / blank checked", results["blankVerified"])
