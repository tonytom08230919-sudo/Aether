"""Recompute Aether 0.3's supplied two-timeline encounter. Python 3.9+, stdlib only.

The archive provides the initial state, checkpoints to check, and the two results.
No engine code is loaded. We integrate the two paths separately, find contacts
by bisection of the separation during drift, and add spin as angular momentum.
This is a test of the stated discrete model, not convergence to a continuum.
"""
import argparse
import copy
import gzip
import itertools
import json
import math
from dataclasses import dataclass
from pathlib import Path

H = 1 / 1024
FORK, HIT, END = 287, 647, 1280
ABS = 2e-11
ZERO = (0., 0., 0.)


def require(test, message):
    if not test:
        raise ValueError(message)


def load(path):
    with path.open("rb") as f:
        require(f.read(9) == b"AETHER01\n", "unrecognized project header")
        with gzip.GzipFile(fileobj=f) as data:
            raw = data.read(32 * 1024 * 1024 + 1)
    require(len(raw) <= 32 * 1024 * 1024, "only use the small encounter project")
    return json.loads(raw.decode("utf-8"), parse_constant=lambda value: require(False, value))


def xyz(vector):
    return tuple(vector[k] for k in "XYZ")


def add(a, b):
    return tuple(x + y for x, y in zip(a, b))


def sub(a, b):
    return tuple(x - y for x, y in zip(a, b))


def scale(a, k):
    return tuple(x * k for x in a)


def dot(a, b):
    return math.fsum(x * y for x, y in zip(a, b))


def cross(a, b):
    x, y, z = a
    u, v, w = b
    return (y*w - z*v, z*u - x*w, x*v - y*u)


def total(vectors):
    return tuple(math.fsum(v) for v in zip(*vectors))


@dataclass
class Sphere:
    id: int
    m: float
    r: float
    x: tuple
    v: tuple
    spin: tuple

    @classmethod
    def read(cls, data):
        require(data["Mode"] == 0 and data["Charge"] == 1, "expected mutually gravitating spheres")
        t, a = data["Tilt"], data["AxisAzimuth"]
        axis = (math.sin(t)*math.cos(a), math.sin(t)*math.sin(a), math.cos(t))
        m, r = data["Mass"], data["Radius"]
        return cls(data["Id"], m, r, xyz(data["R"]), xyz(data["U"]),
                   scale(axis, 0.4*m*r*r*data["Spin"]))


def kick(bodies):
    # Accelerations are summed independently for each target.
    for b in bodies:
        acc = total(scale(sub(c.x, b.x), c.m / math.dist(c.x, b.x)**3)
                    for c in bodies if c.id != b.id)
        b.v = add(b.v, scale(acc, H/2))


def intersection(a, b, limit, factor=1):
    x, v, r = sub(b.x, a.x), sub(b.v, a.v), factor*(a.r + b.r)
    if dot(x, x) <= r*r or dot(x, v) >= 0:
        return None
    low, high = 0., min(limit, -dot(x, v)/dot(v, v))
    if math.hypot(*add(x, scale(v, high))) > r:
        return None
    for _ in range(60):
        middle = (low + high) * 0.5
        if math.hypot(*add(x, scale(v, middle))) <= r:
            high = middle
        else:
            low = middle
    return high


def angular(bodies):
    return total(add(scale(cross(b.x, b.v), b.m), b.spin) for b in bodies)


def momentum(bodies):
    return total(scale(b.v, b.m) for b in bodies)


def merge(a, b):
    mass = a.m + b.m
    com = scale(add(scale(a.x, a.m), scale(b.x, b.m)), 1 / mass)
    v = scale(momentum([a, b]), 1 / mass)
    reduced = a.m*b.m / mass
    dr, dv = sub(b.x, a.x), sub(b.v, a.v)
    normal = scale(dr, 1 / math.hypot(*dr))
    spin = add(add(a.spin, b.spin), scale(cross(dr, dv), reduced))
    merged = Sphere(a.id if a.m >= b.m else b.id, mass, (a.r**3 + b.r**3)**(1/3), com, v, spin)
    return merged, dict(center=com, velocity=v, normal=normal, normalSpeed=-dot(dv, normal),
                        kineticChange=-0.5*reduced*dot(dv, dv),
                        contactGap=abs(math.hypot(*dr)-a.r-b.r),
                        momentumResidual=math.dist(momentum([merged]), momentum([a, b])),
                        angularResidual=math.dist(angular([merged]), angular([a, b])),
                        volumeResidual=abs(merged.r**3-a.r**3-b.r**3)*4*math.pi/3)


def integrate(initial, diverted):
    state = copy.deepcopy(initial)
    snapshots = {}
    near, impacts = [], []
    closest = math.inf
    for step in range(END+1):
        if step == FORK and diverted:
            state[2].v = (-0.95, *state[2].v[1:])
        snapshots[step] = [Sphere(b.id, b.m, b.r, b.x, b.v, b.spin) for b in state]
        if step == END:
            break
        kick(state)
        hits = []
        for a, b in itertools.combinations(state, 2):
            approach = intersection(a, b, H, 3)
            if approach is not None:
                near.append((a.id, b.id, step+1, step*H+approach))
            entry = intersection(a, b, H)
            if entry is not None:
                hits.append((entry, a, b))
            if a.id == 2 and b.id == 3:
                x, v = sub(a.x, b.x), sub(a.v, b.v)
                t = max(0., min(H, -dot(x, v)/dot(v, v)))
                closest = min(closest, math.hypot(*add(x, scale(v, t)))-a.r-b.r)
        remaining = H
        if hits:
            t, a, b = min(hits, key=lambda h: h[0])
            require((a.id, b.id) == (2, 3) and not impacts, "unexpected collision sequence")
            for body in state:
                body.x = add(body.x, scale(body.v, t))
            merged, info = merge(a, b)
            impacts.append(dict(info, step=step+1, time=step*H+t))
            state = [state[0], merged]
            remaining -= t
        for body in state:
            body.x = add(body.x, scale(body.v, remaining))
        kick(state)
    return snapshots, near, impacts, closest


def validate(project, include_path=False):
    require(project["Scenario"] == "impact" and (project["Format"],project["Model"]) in
            ((2,"power-vv1"),(3,"power-vv2"),(4,"power-vv2"),(5,"power-vv2")), "this verifier is specific to the encounter")
    lines = sorted([project["Now"], *project["Branches"]], key=lambda t: t["Line"])
    require(len(lines) == 2 and lines[1]["ParentLine"] == lines[0]["Line"] and
            lines[0]["ParentLine"] == 0, "broken timeline lineage")
    original, diversion = lines
    require(len(original["BeforeImpacts"]) == len(diversion["BeforeEdits"]) == 1 and
            not original["BeforeEdits"] and not diversion["BeforeImpacts"], "unexpected branch history")

    def world(container):
        require(len(container["Worlds"]) == 1, "expected a single group")
        w = container["Worlds"][0]
        require(container.get("Time", w["Time"]) == w["Time"] == w["Steps"]*H, "clock mismatch")
        return w

    seed = world(original["Frames"][0])
    law = seed["Law"]
    require(seed["Steps"] == 0 and law["G"] == 1 and law["P"] == 2 and
            all(law[k] == 0 for k in ("Soft", "Drag", "Wave", "Range", "RepelRadius")) and
            not (law["SignedPairs"] or law["Formula"] or law["Curve"] or law.get("Extras") or law.get("Pairs")) and xyz(law["Field"]) == ZERO,
            "requires direct Newtonian gravity without external forces")
    initial = [Sphere.read(b) for b in seed["Bodies"]]
    require([(b.id, b.m, b.r) for b in initial] ==
            [(1, .24, .092), (2, .00065, .083), (3, .00034, .069)], "unexpected input masses or radii")
    tilt = 0 if seed["Planar"] else .24
    for b, x, y, u, v in [(initial[1], .95, -.6, .06, .82), (initial[2], 1.04, .6, -.12, -.79)]:
        require(math.dist(sub(b.x, initial[0].x), (x, y*math.cos(tilt), y*math.sin(tilt))) < ABS and
                math.dist(sub(b.v, initial[0].v), (u, v*math.cos(tilt), v*math.sin(tilt))) < ABS,
                "wrong encounter input")
    require(math.hypot(*momentum(initial)) < ABS and
            math.hypot(*total(scale(b.x, b.m) for b in initial)) < ABS, "not in barycentric frame")
    before = world(diversion["BeforeEdits"][0])
    after = world(diversion["Frames"][0])
    preimpact = world(original["BeforeImpacts"][0])
    require(before["Steps"] == after["Steps"] == FORK and preimpact["Steps"] == HIT-1,
            "wrong edit or pre-impact step")
    expected = copy.deepcopy(before["Bodies"])
    old_vx = expected[2]["U"]["X"]
    expected[2]["U"]["X"] = -.95
    require(expected == after["Bodies"] and old_vx != -.95, "edit must only change red planet vx")
    traces = []
    comparisons = []
    for i, line in enumerate(lines):
        path, near, hits, gap = integrate(initial, i == 1)
        require(len(hits) == 1-i and (i == 0 or gap > 0), "unexpected contact in integration")
        traces.append(path)
        end = world(line)
        require(end["Steps"] == END, "incorrect endpoint")
        require(all(a["Time"] < b["Time"] for a, b in zip(line["Frames"], line["Frames"][1:])),
                "unordered checkpoints")
        checks = [world(f) for f in line["Frames"]] + [end]
        if i == 0:
            checks += [before, preimpact]
        errors = dict(position=0., velocity=0., mass=0., radius=0., spinMomentum=0.)
        for w in checks:
            require(w["Law"] == law and not w["Tree"] and w["Contact"] == 4 and w["Dt"] == H and
                    w["Planar"] == seed["Planar"] and w["Seed"] == 42 and w["NextId"] == 4,
                    "time step, seed, next ID or physics changed")
            ref = path[w["Steps"]]
            require(len(ref) == len(w["Bodies"]), "body count mismatch")
            for s, d in zip(ref, w["Bodies"]):
                b = Sphere.read(d)
                require(b.id == s.id, "product identity mismatch")
                for key, diff in zip(errors, (math.dist(b.x, s.x), math.dist(b.v, s.v),
                                              abs(b.m-s.m), abs(b.r-s.r), math.dist(b.spin, s.spin))):
                    require(diff <= ABS, f"line {i+1}, step {w['Steps']}, {key} error {diff}")
                    errors[key] = max(errors[key], diff)
        events = end["Events"]
        require([e["Serial"] for e in events] == list(range(1, len(events)+1)), "invalid event order")
        observed = [e for e in events if e["Kind"] == "近遇"]
        require(len(observed) == len(near), "near approach count")
        for e, (a, b, step, t) in zip(observed, near):
            require((e["A"], e["B"], e["Step"]) == (a, b, step) and abs(e["Time"]-t) <= ABS,
                    "near approach timing")
        contacts = [e for e in events if e.get("Impact") or e["Kind"] in ("合并", "破碎", "碰撞", "接触暂停")]
        require(len(contacts) == 1-i, "contact count")
        if i == 0:
            event, audit = contacts[0], hits[0]
            hit = event["Impact"]
            require(event["Kind"] == "合并" and (event["A"], event["B"]) == (2, 3) and
                    event["Step"] == audit["step"] == HIT and event["Before"] == (HIT-1)*H and
                    event["After"] == HIT*H and abs(event["Time"]-audit["time"]) <= ABS and
                    hit["Products"] == [2] and hit["Rule"] == 4 and hit["Seed"] == 42 and
                    hit["Restitution"] == 0 and abs(hit["Mass"]-path[HIT][1].m) < ABS, "merge record mismatch")
            for key in ("Center", "Velocity", "Normal"):
                require(math.dist(xyz(hit[key]), audit[key.lower()]) <= ABS, "contact " + key)
            for key in ("MassChange", "MomentumChange", "VolumeChange", "AngularChange"):
                require(abs(hit[key]) <= ABS, "failed conservation " + key)
            require(abs(hit["NormalSpeed"]-audit["normalSpeed"]) <= ABS and
                    abs(hit["KineticChange"]-audit["kineticChange"]) <= ABS, "impact energy mismatch")
            audit["timeDifference"] = abs(event["Time"]-audit["time"])
        else:
            edits = [e for e in events if e["Kind"] in ("编辑", "外观", "步长")]
            require(len(edits) == 1 and edits[0]["Time"] == FORK*H and edits[0]["Step"] == FORK,
                    "edit count or time")
        comparisons.append(dict(line=line["Line"], checkedStates=len(checks), errors=errors,
                                bodies=len(path[END]), near=len(near), impacts=len(hits),
                                momentumDrift=math.dist(momentum(path[FORK]), momentum(path[END])),
                                angularDrift=math.dist(angular(path[FORK]), angular(path[END]))))
        require(max(comparisons[-1]["momentumDrift"], comparisons[-1]["angularDrift"]) < ABS,
                "drift in momentum or angular momentum")
    result = dict(passed=True, model="Newton KDK + separation bisection", h=H, tolerance=ABS,
                  forkStep=FORK, oldVx=old_vx, newVx=-.95, time=END*H, endStep=END,
                  merge=audit, alternateSurfaceGap=gap, lines=comparisons)
    if include_path:
        # Samples for the offline report come from the independent integrations.
        steps = sorted(set(range(0, END+1, 4)) | {FORK, HIT-1, HIT})
        result["tracks"] = [[s, *[[[b.id, *[round(z, 10) for z in b.x], round(b.r, 9)]
                                    for b in trace[s]] for trace in traces]] for s in steps]
    return result


def negative_cases(project):
    samples = [
        ("impact time", lambda a, b: a["Worlds"][0]["Events"][1].update(Time=.6317)),
        ("second changed component", lambda a, b: b["Frames"][0]["Worlds"][0]["Bodies"][2]["U"].update(Y=.12)),
        ("alternate endpoint", lambda a, b: b["Worlds"][0]["Bodies"][2]["R"].update(X=.1)),
        ("pre-impact velocity", lambda a, b: a["BeforeImpacts"][0]["Worlds"][0]["Bodies"][1]["U"].update(Y=.1)),
        ("wrong spin", lambda a, b: a["Worlds"][0]["Bodies"][1].update(Spin=0)),
        ("wrong parent", lambda a, b: b.update(ParentLine=0)),
        ("different law", lambda a, b: b["Frames"][1]["Worlds"][0]["Law"].update(P=2.1)),
        ("missing approach", lambda a, b: b["Worlds"][0]["Events"].pop(1)),
    ]
    failures = {}
    for name, mutate in samples:
        p = copy.deepcopy(project)
        mutate(*sorted([p["Now"], *p["Branches"]], key=lambda t: t["Line"]))
        try:
            validate(p)
        except ValueError as err:
            failures[name] = str(err)
        else:
            raise ValueError("accepted invalid example: " + name)
    return failures


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("project", type=Path)
    parser.add_argument("--report", type=Path)
    parser.add_argument("--tracks", action="store_true")
    parser.add_argument("--negative", action="store_true")
    args = parser.parse_args()
    try:
        project = load(args.project)
        report = validate(project, args.tracks)
        if args.negative:
            report["rejected"] = negative_cases(project)
    except (OSError, EOFError, ArithmeticError, ValueError, TypeError, KeyError, IndexError) as err:
        parser.exit(1, "FAIL: " + str(err) + "\n")
    if args.report:
        args.report.write_text(json.dumps(report, ensure_ascii=False, indent=2, allow_nan=False), encoding="utf-8")
    print("PASS: 2 independent paths; merge t=%.16g; alternate clearance=%.9g L" %
          (report["merge"]["time"], report["alternateSurfaceGap"]))


if __name__ == "__main__":
    main()
