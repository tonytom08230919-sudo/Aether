"""Independent interval replay for Aether's direct power-law solver.

Run: python replay.py PATH_TO_EXPORT [--report report.json]
Only the Python 3.10+ standard library is used. No application code is loaded.
The manifest, not the CSV, supplies all initial states and integration settings.
"""
import argparse
import ast
import csv
import functools
import json
import math
import operator
import re
from pathlib import Path
import sys
from collections import defaultdict

ATOL = 2e-9
EVENT_TOL = 2e-7
ZERO = (0., 0., 0.)
HEADERS = {
    "observations": ("step time_T h_T source_id target_id x_L y_L z_L vx_L_T vy_L_T vz_L_T r_L v_L_T radial_L_T "
                     "energy_ML2_T2 angular_ML2_T momentum_ML_T energy_error center_x_L center_y_L center_z_L "
                     "drift_x_L_T drift_y_L_T drift_z_L_T p G r0_L soft_L metres_per_L kg_per_M seconds_per_T").split(),
    "peri": "peri_number time_T peri_L speed_L_T drift_degrees".split(),
    "work": "step time_T mechanical change dissipated work residual drag_power drive_power".split(),
}


def require(test, message):
    if not test:
        raise ValueError(message)


def vec(d):
    return (float(d["X"]), float(d["Y"]), float(d["Z"]))


def add(x, y):
    return (x[0]+y[0], x[1]+y[1], x[2]+y[2])


def sub(x, y):
    return (x[0]-y[0], x[1]-y[1], x[2]-y[2])


def mul(x, s):
    return (x[0]*s, x[1]*s, x[2]*s)


def dot(x, y):
    return x[0]*y[0] + x[1]*y[1] + x[2]*y[2]


def norm(r):
    return math.sqrt(dot(r, r))


def cross(x, y):
    return (x[1]*y[2]-x[2]*y[1], x[2]*y[0]-x[0]*y[2], x[0]*y[1]-x[1]*y[0])


@functools.lru_cache(maxsize=64)
def formula(source):
    """Parse arithmetic into a bounded allow-list. Never run a Python expression."""
    require(len(source) <= 320 and re.fullmatch(r"[A-Za-z0-9(),.+*/^ \t-]+", source)
            and "**" not in source and "//" not in source and "0x" not in source.lower()
            and "0o" not in source.lower() and "0b" not in source.lower(), "unsupported formula syntax")
    try:
        # Aether interprets decimal literals such as 01 in base ten.
        normalized = re.sub(r"(?<![A-Za-z0-9_.])0+(?=[0-9])", "", source.strip().lower())
        tree = ast.parse(normalized.replace("^", "**"), mode="eval")
    except SyntaxError as exc:
        raise ValueError("invalid formula") from exc
    require(sum(1 for _ in ast.walk(tree)) <= 550, "formula too long")
    binary = {ast.Add: operator.add, ast.Sub: operator.sub, ast.Mult: operator.mul,
              ast.Div: operator.truediv, ast.Pow: math.pow}
    funcs = dict(sin=math.sin, cos=math.cos, exp=math.exp, log=math.log, sqrt=math.sqrt,
                 tanh=math.tanh, abs=abs, min=min, max=max)
    names = ("r", "m1", "m2", "v", "t", "r0", "p", "g", "pi", "e")

    def build(node, depth=0):
        require(depth < 185, "formula too deep")
        if type(node) is ast.Constant and type(node.value) in (int, float):
            value = float(node.value)
            require(math.isfinite(value), "nonfinite literal")
            return lambda _: value
        if type(node) is ast.Name and node.id in names:
            index = names.index(node.id)
            return lambda args: args[index]
        if type(node) is ast.UnaryOp and type(node.op) in (ast.USub, ast.UAdd):
            operand = build(node.operand, depth+1)
            return (lambda args: -operand(args)) if type(node.op) is ast.USub else operand
        if type(node) is ast.BinOp and type(node.op) in binary:
            op = binary[type(node.op)]
            left, right = build(node.left, depth+1), build(node.right, depth+1)
            fn = lambda args: op(left(args), right(args))
        elif type(node) is ast.Call and type(node.func) is ast.Name and node.func.id in funcs:
            op = funcs[node.func.id]
            require(not node.keywords and len(node.args) == (2 if op in (min, max) else 1), "wrong argument count")
            parts = [build(child, depth+1) for child in node.args]
            fn = lambda args: op(*(f(args) for f in parts))
        else:
            raise ValueError("unsupported formula term")

        def finite(args):
            result = fn(args)
            require(math.isfinite(result), "formula overflow")
            return result
        return finite
    return build(tree.body), any(isinstance(n, ast.Name) and n.id == "v" for n in ast.walk(tree))


def pair_sign(law, a, b):
    ids = sorted([a["Id"], b["Id"]])
    for pair in law.get("Pairs", []):
        if ids == [pair["A"], pair["B"]]:
            return pair["Factor"]
    return a["Charge"]*b["Charge"] if law["SignedPairs"] else 1


def drives(seed):
    law = seed["Law"]
    field = vec(law["Field"])
    extra = {d["Id"]: vec(d["Acceleration"]) for d in law.get("Extras", [])}
    out = [add(field, extra.get(b["Id"], ZERO)) for b in seed["Bodies"]]
    return [d[:2]+(0.,) for d in out] if seed["Planar"] else out


def acceleration(seed, positions, t, velocities=None):
    law = seed["Law"]
    g = law["G"] * (1 + law["Wave"] * math.sin(math.tau*t/law["Period"]))
    power, radius = law["P"], law["R0"]
    expression = formula(law["Formula"])[0] if law["Formula"] else None
    # Accumulate each target separately, unlike the paired updates in the app.
    bodies = seed["Bodies"]
    out = drives(seed)
    for i, target in enumerate(bodies):
        if target["Mode"] == 2:
            continue
        for j, source in enumerate(bodies):
            if i == j or source["Mode"] != 0:
                continue
            d = sub(positions[j], positions[i])
            d2 = dot(d, d)
            distance = math.sqrt(d2)
            if law["Range"] and distance > law["Range"]:
                continue
            sign = pair_sign(law, target, source)
            if not sign or not g and not expression:
                continue
            softened = math.sqrt(d2 + law["Soft"]**2)
            k = sign*g * (radius / softened)**power / (radius*radius*softened)
            if distance < law["RepelRadius"]:
                k = -k
            curve = law["Curve"]
            if len(curve) > 1:
                u = min(1., distance/law["CurveDomain"])*(len(curve)-1)
                q = min(int(u), len(curve)-2)
                k *= curve[q] + (u-q)*(curve[q+1]-curve[q])
            if expression:
                first, second = sorted((target, source), key=lambda body: body["Id"])
                speed = norm(sub(velocities[i], velocities[j]))
                k *= expression((distance, first["Mass"], second["Mass"], speed, t,
                                radius, power, law["G"], math.pi, math.e))
            out[i] = add(out[i], mul(d, k*source["Mass"]))
    return out


def invariants(seed, r, v, mechanical=False):
    law = seed["Law"]
    valid = mechanical or not any((law["Range"], law["RepelRadius"], law["Curve"], law["Formula"],
                                   law["Wave"], law["Drag"], law.get("Extras"), norm(vec(law["Field"]))))
    energy, mass = 0., 0.
    p = h = com = ZERO
    sources = [(i, b) for i, b in enumerate(seed["Bodies"]) if b["Mode"] == 0]
    for idx, (i, b) in enumerate(sources):
        m = b["Mass"]
        mass += m
        p = add(p, mul(v[i], m))
        h = add(h, mul(cross(r[i], v[i]), m))
        com = add(com, mul(r[i], m))
        energy += .5*m*dot(v[i], v[i])
        if valid:
            for j, c in sources[:idx]:
                sign = pair_sign(law, b, c)
                if not sign or not law["G"]:
                    continue
                length = math.hypot(norm(sub(r[i], r[j])), law["Soft"])
                log_r = math.log(length/law["R0"])
                exponent = 1-law["P"]
                pot = math.expm1(exponent*log_r)/exponent if exponent else log_r
                energy += sign*m*c["Mass"]*law["G"]/law["R0"]*pot
    orbit = seed["Orbit"]
    center = [*mul(com, 1/mass), *mul(p, 1/mass)] if mass else [None]*6
    return [energy if valid else None, norm(h), norm(p),
            (energy-orbit["Energy0"])/orbit["Scale"] if valid else None, *center]


def hermite(r, u, q, v, h, s):
    # Endpoint Hermite basis. Solve for the radial turning point independently.
    a, b, c, d = 2*s**3-3*s*s+1, s**3-2*s*s+s, 3*s*s-2*s**3, s**3-s*s
    ra, rb, rc, rd = (6*s*s-6*s)/h, 3*s*s-4*s+1, (6*s-6*s*s)/h, 3*s*s-2*s
    return (add(add(mul(r, a), mul(u, h*b)), add(mul(q, c), mul(v, h*d))),
            add(add(mul(r, ra), mul(u, rb)), add(mul(q, rc), mul(v, rd))))


class Apsides:
    def __init__(self, seed):
        log = seed["Orbit"]
        self.enabled = log["Available"] and not log["Circular"]
        self.start = log["StartTime"]
        self.normal = vec(log["Normal"])
        self.phase = log["Azimuth"]
        self.initial = log["InitialAzimuth"]
        self.last = log["Peri"][-1] if log["Peri"] else None
        self.events = []
        if self.last and self.last["Time"] == seed["Time"]:
            p = self.last
            self.events.append([p["N"], p["Time"], p["Distance"], p["Speed"], math.degrees(p["Angle"])])

    def angle(self, a, b):
        n = self.normal
        return math.atan2(dot(n, cross(a, b)), dot(a, b)-dot(a, n)*dot(b, n))

    def step(self, t, h, r, u, q, v):
        if not self.enabled:
            return
        if dot(r, u) < 0 <= dot(q, v):
            lo, hi = 0., 1.
            for _ in range(42):
                s = (lo+hi)/2
                x, w = hermite(r, u, q, v, h, s)
                if dot(x, w) < 0:
                    lo = s
                else:
                    hi = s
            at = t+h*s
            if at-self.start >= .2*h and (not self.last or at-self.last["Time"] >= 1.1*h):
                n = self.last["N"]+1 if self.last else 0
                phase = self.phase+self.angle(r, x)
                if not self.last:
                    self.initial = phase
                self.events.append([n, at, norm(x), norm(w), math.degrees(phase-self.initial-n*math.tau)])
                self.last = {"N": n, "Time": at}
        self.phase += self.angle(r, q)


def trajectory(seed, steps, subdivisions, balance=None):
    """Re-integrate from a segment seed. Yield every substep, including both endpoints."""
    bodies = seed["Bodies"]
    r, v = [vec(b["R"]) for b in bodies], [vec(b["U"]) for b in bodies]
    t, h = seed["Time"], seed["Dt"]/subdivisions
    law = seed["Law"]
    damp = math.exp(-law["Drag"]*h/2)
    coupled = law["Formula"] and formula(law["Formula"])[1]
    implicit = coupled and not law.get("LegacyVelocity", False)
    external = drives(seed)
    a = acceleration(seed, r, t, v)
    yield t, r, v
    for _ in range(steps*subdivisions):
        if implicit and damp != 1:
            a = acceleration(seed, r, t, [mul(u, damp) for u in v])
        half = [add(mul(u, damp), mul(g, h/2)) for u, g in zip(v, a)]
        old_r, r = r, [add(x, mul(u, h)) for x, u in zip(r, half)]
        a = acceleration(seed, r, t+h, half)
        end = [add(u, mul(g, h/2)) for u, g in zip(half, a)]
        if implicit:
            for _ in range(24):
                a = acceleration(seed, r, t+h, end)
                trial = [add(u, mul(g, h/2)) for u, g in zip(half, a)]
                error = max((norm(sub(x,y))/max(1.,norm(y)) for x,y in zip(end,trial)), default=0.)
                end = trial
                if error <= 1e-14:
                    break
            else:
                raise ValueError("velocity iteration failed")
        if balance is not None:
            for i, body in enumerate(bodies):
                if body["Mode"] == 0:
                    mass = body["Mass"]
                    balance[0] += .5*mass*(1-damp**2)*(dot(v[i], v[i])+dot(end[i], end[i]))
                    balance[1] += mass*dot(external[i], sub(r[i], old_r[i]))
        v = [mul(u, damp) for u in end]
        if coupled:
            a = acceleration(seed, r, t+h, v)
        t += h
        yield t, r, v


def replay(seed, segment, units, refine):
    require(not seed["Tree"], "tree solutions require a separate verifier")
    bodies = seed["Bodies"]
    h, law = seed["Dt"], seed["Law"]
    begin, end, spacing = seed["Steps"], segment["LastStep"], segment["Stride"]
    require(0 < spacing and 0 <= end-begin <= 2_000_000 and h > 0, "invalid step range")
    require(seed["Time"] == segment["FirstTime"] and begin == segment["FirstStep"], "wrong segment origin")
    events = Apsides(seed)
    previous = None
    if law["Formula"]:
        formula(law["Formula"])
    ids = {b["Id"] for b in bodies}
    source_index, target_index = 0, 1
    if seed.get("Watch"):
        watch = seed["Watch"]
        require(watch["Origin"] in ids and watch["Target"] in ids and watch["Origin"] != watch["Target"],
                "invalid tracked pair")
        source_index, target_index = (next(i for i, b in enumerate(bodies) if b["Id"] == watch[key])
                                      for key in ("Origin", "Target"))
        require((seed["Orbit"]["Source"], seed["Orbit"]["Target"]) ==
                (watch["Origin"], watch["Target"]), "orbit pair mismatch")
    links = law.get("Pairs", [])
    extra = law.get("Extras", [])
    require(len(ids) == len(bodies) and len(links) == len({(p["A"], p["B"]) for p in links}) <= 128
            and all(p["A"] < p["B"] and p["A"] in ids and p["B"] in ids and p["Factor"] in (-1,0,1)
                    for p in links), "invalid pair links")
    require(len(extra) == len({d["Id"] for d in extra}) <= 128 and all(d["Id"] in ids for d in extra),
            "invalid drive target")
    require(all(math.isfinite(law[key]) for key in ("G", "P", "R0", "Period", "Wave", "Drag", "Range",
                                                      "Soft", "RepelRadius", "CurveDomain"))
            and all(math.isfinite(x) for x in law["Curve"]) and
            all(math.isfinite(norm(d)) for d in drives(seed)), "invalid numerical input")
    require(min(law["Soft"], law["Range"], law["RepelRadius"]) >= 0 and
            0 <= law["Drag"] and 0 < law["Period"] and 0 < law["R0"] and 0 < law["CurveDomain"]
            and len(law["Curve"]) not in (1,) and len(law["Curve"]) <= 1024, "invalid law domain")
    log = seed["Orbit"].get("Work")
    budget = [log["Dissipated"], log["Work"]] if log else None
    if log:
        require((law["Drag"] or norm(vec(law["Field"])) or extra) and
                log["Dissipated"] >= 0 and all(math.isfinite(log[k]) for k in ("Energy0", "Work", "Dissipated"))
                and not any((law["Range"],law["RepelRadius"],law["Curve"],law["Formula"],law["Wave"])),
                "invalid mechanical energy log")
    for step, (t, r, v) in enumerate(trajectory(seed, end-begin, 1, budget), begin):
        if len(bodies) >= 2:
            rel, speed = sub(r[target_index], r[source_index]), sub(v[target_index], v[source_index])
            if previous is not None:
                events.step(previous[0], h, previous[1], previous[2], rel, speed)
            previous = t, rel, speed
        if not (step-begin) % spacing or step == end:
            ids = [bodies[k]["Id"] if k < len(bodies) else None for k in (source_index, target_index)]
            relative = ([*rel, *speed, norm(rel), norm(speed), dot(rel, speed)/norm(rel) if norm(rel) else None]
                        if len(bodies) >= 2 else [None]*9)
            yield "observations", [step, t, h, *ids, *relative, *invariants(seed, r, v),
                                   law["P"], law["G"], law["R0"], law["Soft"],
                                   units["Meters"], units["Kilograms"], units["Seconds"]]
            if log:
                energy = invariants(seed, r, v, mechanical=True)[0]
                change = energy-log["Energy0"]
                drive = drag = 0.
                for body, u, field in zip(bodies, v, drives(seed)):
                    if body["Mode"] == 0:
                        drag -= law["Drag"]*body["Mass"]*dot(u,u)
                        drive += body["Mass"]*dot(u,field)
                yield "work", [step,t,energy,change,*budget,change+budget[0]-budget[1],drag,drive]
    require(t == segment["LastTime"], "unexpected final time")
    for values in events.events:
        yield "peri", values
    if refine and end > begin:
        for fine_time, fine_r, fine_v in trajectory(seed, end-begin, 2):
            pass
        require(abs(t-fine_time) <= max(abs(t)*1e-9, h*1e-4), "half-step time drift")
        def maximum_distance(first, second):
            return max((norm(sub(a, b)) for a, b in zip(first, second)), default=0.)
        yield "differences", [maximum_distance(r, fine_r), maximum_distance(v, fine_v)]


def check(folder):
    manifest = json.loads((folder/"replay.json").read_text(encoding="utf-8"))
    require((manifest["Model"],manifest["Version"]) in (("power-vv1",1),("power-vv2",2)), "unsupported study version")
    segments = manifest["Segments"]
    require(segments and segments[0]["FirstTime"] == manifest["FirstTime"] and
            segments[-1]["LastTime"] == manifest["LastTime"], "mismatched study bounds")
    require(sum(s["LastStep"]-s["FirstStep"] for s in segments) == manifest["CommonSteps"],
            "mismatched common step count")
    tables = defaultdict(list)
    for table, fields in HEADERS.items():
        if table == "work" and manifest["Version"] == 1:
            continue
        with (folder/(table+".csv")).open(encoding="utf-8-sig", newline="") as stream:
            reader = csv.reader(stream)
            require(next(reader, None) == ["segment", "group", *fields], f"{table}: unexpected CSV header")
            for idx, group, *cells in reader:
                tables[int(idx), group, table].append(cells)
    worst = defaultdict(float)
    counts = defaultdict(int)
    for i, segment in enumerate(segments):
        require(i == segment["Index"] and manifest["RequestedFrom"] <= segment["FirstTime"]
                <= segment["LastTime"] <= manifest["RequestedTo"], "segment outside interval")
        if i:
            require(manifest["Segments"][i-1]["LastTime"] < segment["FirstTime"], "overlapping segments")
        groups = [seed["Name"] for seed in segment["Seed"]]
        require(1 <= len(groups) <= 4 and len(set(groups)) == len(groups), "missing or duplicate group")
        checked = groups if manifest["Refined"] and segment["LastStep"] > segment["FirstStep"] else []
        differences = segment["Differences"]
        require([row["Group"] for row in differences] == checked, "half-step report group mismatch")
        for seed in segment["Seed"]:
            if manifest["Version"] == 1:
                require(not (seed["Law"].get("Pairs") or seed["Law"].get("Extras") or seed["Orbit"].get("Work")),
                        "unexpected new law in old manifest")
                seed["Law"]["LegacyVelocity"] = True
            group = seed["Name"]
            used = defaultdict(int)
            for table, values in replay(seed, segment, manifest["Units"], manifest["Refined"]):
                if table == "differences":
                    row = differences[groups.index(group)]
                    for field, expected in zip(("Position", "Velocity"), values):
                        delta = abs(row[field]-expected)
                        require(math.isfinite(expected) and delta <= ATOL*max(1., abs(expected)),
                                f"segment {i} {group}: half-step {field} discrepancy")
                        worst[table+"."+field] = max(worst[table+"."+field], delta)
                    counts[table] += 1
                    continue
                pos = used[table]
                label = f"{table} segment {i} {group} row {pos}"
                rows = tables[i, group, table]
                require(pos < len(rows), f"{label}: missing row")
                cells = rows[pos]
                require(len(cells) == len(HEADERS[table]) == len(values), f"{label}: wrong column count")
                for field, cell, expected in zip(HEADERS[table], cells, values):
                    if expected is None:
                        require(not cell, f"{label} {field}: unavailable values must be empty")
                        continue
                    actual = float(cell)
                    delta = abs(actual-expected)
                    tol = EVENT_TOL if table == "peri" else ATOL*max(1., abs(expected))
                    if field in ("step", "source_id", "target_id", "peri_number", "h_T", "p", "G", "r0_L", "soft_L",
                                 "metres_per_L", "kg_per_M", "seconds_per_T") or (table in ("observations", "work") and field == "time_T"):
                        tol = 0.
                    require(math.isfinite(actual) and delta <= tol,
                            f"{label} {field}: expected {expected}, got {actual}, tolerance {tol}")
                    worst[table+"."+field] = max(worst[table+"."+field], delta)
                counts[table] += 1
                used[table] += 1
            for table in HEADERS:
                require(used[table] == len(tables.pop((i, group, table), [])), f"extra rows in {table} {group}")
    require(not tables and counts["observations"] == manifest["Rows"] > 0, "unknown group or row count mismatch")
    return dict(passed=True, method="Independent Python velocity Verlet and Hermite event search",
                tolerance=ATOL, event_abs_tolerance=EVENT_TOL, segments=len(manifest["Segments"]),
                observations=counts["observations"], periapses=counts["peri"], work_rows=counts["work"],
                half_step_checks=counts["differences"], max_absolute_error=dict(worst))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("folder", type=Path)
    parser.add_argument("--report", type=Path)
    args = parser.parse_args()
    try:
        result = check(args.folder)
    except (ValueError, ArithmeticError, OSError, KeyError, IndexError, TypeError, StopIteration, csv.Error) as exc:
        result = dict(passed=False, error=str(exc))
    report = json.dumps(result, indent=2)
    if args.report:
        args.report.write_text(report, encoding="utf-8")
    print(report)
    sys.exit(0 if result["passed"] else 1)
