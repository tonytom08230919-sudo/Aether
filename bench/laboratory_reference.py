"""Independent continuous reference for the classroom. No C# solver or replay.py.

Read the retained ICs and measurement times only. The force models here are
the specified classroom models, not a general-purpose expression evaluator.
Integrate the full Cartesian ODE with DOP853. For drag, integrate dissipation
as an extra state. Also compare positions and velocities at nine checkpoints.
"""
import json
from pathlib import Path
import math
import platform

import numpy as np
import scipy
from scipy.integrate import solve_ivp

BASE = Path("artifacts/evidence")
RTOL = 3e-12
ATOL = 8e-14
TAU = 2 * math.pi
DAY_SCALE = 5022566.95133688 / 86400


def require(condition, message):
    if not condition:
        raise ValueError(message)


def norm(row):
    return np.linalg.norm(row, axis=-1)


def dot(x, y):
    return (x * y).sum(axis=-1)


def vec(v):
    return [v[k] for k in "XYZ"]


def array(bodies, key):
    return np.array([vec(b[key]) for b in bodies], dtype=float)


def solve(seed, times, case, rtol=RTOL, atol=ATOL):
    bodies, law = seed["Bodies"], seed["Law"]
    n = len(bodies)
    initial = np.r_[array(bodies, "R").ravel(), array(bodies, "U").ravel(), 0.]
    masses = np.array([b["Mass"] if b["Mode"] == 0 else 0. for b in bodies])
    ids = [b["Id"] for b in bodies]
    charge = masses[None, :]
    eye = np.eye(n)
    field = np.asarray(vec(law["Field"]), dtype=float)
    extra = np.zeros((n, 3))
    for a in law["Extras"]:
        extra[ids.index(a["Id"])] = vec(a["Acceleration"])
    drag = law["Drag"]
    require(not seed["Tree"] and law["G"] == 1 and not law["Pairs"] and not law["SignedPairs"]
            and not any(law[k] for k in ("Soft", "Range", "RepelRadius"))
            and all(b["Mode"] in (0, 1) for b in bodies), "Unexpected baseline interactions")
    require(case == "mixed" or not (np.any(field) or np.any(extra) or law["Wave"]), "Unexpected drive")
    p = law["P"]
    if case == "formula" and law["Formula"]:
        require(p == 0 and law["Formula"] == "(r0/r)^2", "Newton reference mismatch")
        # The independent model is exactly inverse square at all r0.
        p = 2
    elif case == "mixed":
        require(law["Formula"] == "(m1+2*m2)/(1+0.12*v^2)+0.03*cos(t)" and
                law["Wave"] == .12 and law["Period"] == 2.3 and drag == .04, "Mixed experiment")
    else:
        require(not law["Formula"], "Unknown expression")
    require(p == 2 or (case == "precession" and law["R0"] == 1), "Unspecified exponent")
    k = np.array(law["Curve"])
    if k.size:
        require(case == "brush" and len(k) == 129 and law["CurveDomain"] == 2, "Curve shape")
        center = k[64]
        require(np.allclose(k, 1 + (center - 1) * np.maximum(0, 1 - np.abs(np.arange(129) - 64) / 32),
                            rtol=0, atol=2e-15), "Unexpected curve")
    nonstandard = k.size or case == "mixed" or drag
    field = field + extra
    power = -(p + 1) * .5

    def ode(t, state):
        r, v = state[:-1].reshape(2, n, 3)
        d = r[None, :, :] - r[:, None, :]
        sq = np.einsum("ijk,ijk->ij", d, d) + eye
        weight = charge * sq ** power
        loss = 0.
        if nonstandard:
            if k.size:
                weight *= 1 + (center - 1) * np.maximum(0, 1 - np.abs(np.sqrt(sq) - 1) / .5)
            if case == "mixed":
                rel = v[1] - v[0]
                speed_term = (masses[0] + 2 * masses[1]) / (1 + .12 * (rel @ rel))
                weight *= (speed_term + .03 * math.cos(t)) * (1 + .12 * math.sin(TAU * t / 2.3))
            loss = drag * np.einsum("i,ij,ij", masses, v, v)
        acc = np.einsum("ij,ijk->ik", weight, d)
        if nonstandard:
            acc += field - drag * v
        out = np.empty_like(state)
        out[:3*n], out[3*n:-1], out[-1] = v.ravel(), acc.ravel(), loss
        return out

    def peri(t, state):
        r, v = state[:-1].reshape(2, n, 3)
        return (r[1] - r[0]) @ (v[1] - v[0])

    peri.direction = 1
    sol = solve_ivp(ode, [0, times[-1]], initial, t_eval=times, method="DOP853",
                    rtol=rtol, atol=atol, events=peri if case == "precession" else None)
    require(sol.success and len(sol.t) == len(times), f"{case} ODE failed")
    pos, vel = sol.y[:-1].T.reshape(-1, 2, n, 3).transpose(1, 0, 2, 3)
    angle, event_times = None, None
    if case == "precession":
        event_times = sol.t_events[0]
        require(event_times[0] == 0 and len(event_times) >= 10, "Periapsis events")
        events = sol.y_events[0][:, :-1].reshape(-1, 2, n, 3)
        dr = events[:, 0, 1] - events[:, 0, 0]
        angle = np.degrees(np.unwrap(np.arctan2(dr[:, 1], dr[:, 0])))
    return dict(r=pos, v=vel, loss=sol.y[-1], mass=masses, ids=ids, angle=angle,
                events=event_times, evals=sol.nfev)


def relative(sol, i=1):
    return tuple(sol[k][:, i] - sol[k][:, 0] for k in ("r", "v"))


def elements(sol, i):
    dr, dv = relative(sol, i)
    mu = sol["mass"][i] + sol["mass"][0]
    d = norm(dr)
    u = dot(dv, dv)
    h = np.cross(dr, dv)
    e = ((u - mu / d)[:, None] * dr - dot(dr, dv)[:, None] * dv) / mu
    return d, .5 * u - mu / d, norm(e), e, norm(h)


def period(sol, i):
    mu = sol["mass"][i] + sol["mass"][0]
    energy = elements(sol, i)[1]
    return TAU * mu / (-2 * energy) ** 1.5


def angle(vecs):
    return np.arctan2(vecs[:, 1], vecs[:, 0])


def mean_longitude(sol, i):
    dr, dv = relative(sol, i)
    d, energy, ecc, peri, h = elements(sol, i)
    # Solve for the true anomaly from the polar angle and use the
    # half-angle transformation to obtain the eccentric anomaly.
    nu = angle(dr) - angle(peri)
    anomaly = 2 * np.arctan2(np.sqrt(1-ecc) * np.sin(nu/2), np.sqrt(1+ecc) * np.cos(nu/2))
    return np.where(ecc < 1e-11, angle(dr), anomaly - ecc * np.sin(anomaly) + angle(peri))


def read(case, value, times, sols):
    a, z = sols[0], sols[-1]
    r, v, m = a["r"], a["v"], a["mass"]
    dr, dv = relative(a)
    if case == "ellipse":
        return norm(dr), norm(dv), .5 * norm(np.cross(dr, dv))
    if case == "launch":
        d, energy, ecc, _, _ = elements(a, 1)
        return energy, ecc, d
    if case == "binary":
        center = np.average(r, weights=m, axis=1)
        ra, rb = norm(r[:, 0]-center), norm(r[:, 1]-center)
        return ra, rb, np.abs(ra*m[0] - rb*m[1])
    if case in ("triangle", "eight"):
        sides = norm(np.roll(r, 1, axis=1)-r)
        criterion = norm(r[:, 0] - r[0, 0]) if case == "eight" else np.ptp(sides, axis=1)
        return criterion, sides.min(axis=1), sides.max(axis=1)
    if case == "lagrange":
        def deviation(i):
            x = relative(a, i)[0]
            local = (x[:, 0] + 1j * x[:, 1]) * np.exp(-1j * angle(dr))
            return np.abs(local - (local[0] - value))
        return deviation(2), deviation(5), norm(dr)
    if case == "slingshot":
        rx, vx = relative(a, 2)
        energy = .5 * dot(vx, vx) - m[0] / norm(rx)
        return norm(vx), norm(v[:, 2]-v[:, 1]), energy - energy[0]
    if case == "resonance":
        _, _, ecc, peri, _ = elements(a, 1)
        phase = 2*mean_longitude(a, 2) - mean_longitude(a, 1) - angle(peri)
        phase = np.unwrap(np.angle(np.exp(1j*phase)))
        return np.degrees(phase), period(a, 2)/period(a, 1), ecc
    if case == "precession":
        b = sols[1]
        indices = np.minimum(*(np.searchsorted(q["events"], times, "right")-1 for q in [a, b]))
        return b["angle"][indices]-a["angle"][indices], indices, norm(relative(b)[0]-dr)
    if case == "solar":
        x, u = relative(a, 3)
        axis = np.cross(x[0], u[0])
        v0 = x[0] / norm(x[0])
        v1 = np.cross(axis/norm(axis), v0)
        return period(a, 3)*DAY_SCALE, period(a, 5)*DAY_SCALE, np.degrees(np.unwrap(np.arctan2(x@v1, x@v0)))
    if case == "chaos":
        return norm(relative(sols[1])[0]-dr), norm(relative(sols[3])[0]-dr), norm(r[:, 1]-r[:, 2])
    r1, v1 = relative(z)
    if case == "formula":
        return norm(r1-dr), norm(v1-dv), norm(r1)
    if case == "brush":
        return 1+(value-1)*np.maximum(0, 1-2*np.abs(norm(r1)-1)), norm(r1-dr), norm(r1)
    if case == "damping":
        energy = .5 * np.einsum("i,tij,tij->t", m, z["v"], z["v"]) - m.prod()/norm(r1)
        return energy-energy[0], z["loss"], energy-energy[0]+z["loss"]
    raise ValueError(case)

def audit_run(run, card):
    case, which = run["Id"], run["choice"]
    value = card["Values"][which]
    t = np.array([q["Time"] for q in run["points"]])
    t_check = np.array([q["Time"] for q in run["stops"]])
    require(t[0] == 0 and np.all(np.diff(t) > 0) and len(t) >= 240 and
            abs(t[-1]-run["Target"]*run["dt"]) < 1e-9 and len(t_check) == 9, "Sampling")
    times = np.unique(np.r_[t, t_check])
    sols = [solve(seed, times, case) for seed in run["seed"]]
    errors = np.zeros((len(sols), 2))
    for stop, j in zip(run["stops"], np.searchsorted(times, t_check), strict=True):
        for h, (state, sol) in enumerate(zip(stop["states"], sols, strict=True)):
            ids = [sol["ids"].index(b["Id"]) for b in state]
            for k, key in enumerate("RU"):
                err = norm(sol["rv"[k]][j, ids] - array(state, key)).max()
                errors[h, k] = max(errors[h, k], err)
    expect = np.column_stack(read(case, value, times, sols))[np.searchsorted(times, t)]
    observed = np.array([[p[k] for k in "ABC"] for p in run["points"]])
    delta = np.abs(expect-observed)
    require(np.isfinite(delta).all() and np.isfinite(errors).all(), f"{case} nonfinite")
    maxima = delta.max(axis=0)
    state = errors.max(axis=0)
    limits = np.array(LIMITS[case])
    require(np.all(np.r_[state, maxima] <= limits), f"{case}/{which} reference guard failed: {state} {maxima}")
    print(case, which, *(f"{f:.5g}" for f in (*state, *maxima)), flush=True)
    return dict(id=case, choice=which, planar=run["planar"], groups=len(sols), samples=len(t), checkpoints=len(t_check),
                state=errors.tolist(), observedMax=maxima.tolist(), lastDifference=delta[-1].tolist(),
                functionCalls=sum(s["evals"] for s in sols), reference=expect.tolist())


def velocity(data):
    end = data[0]["Time"]
    times = np.array([0, end])
    sol = solve(data[0]["seed"], times, "mixed")
    tight = solve(data[0]["seed"], times, "mixed", 3e-13, 1e-14)
    gap = max(norm(sol[k][-1]-tight[k][-1]).max() for k in "rv")
    errors = np.array([[norm(array(q["Bodies"], k) - tight[t][-1]).max()
                        for k, t in zip("RU", "rv")] for q in data])
    orders = np.log2(errors[:-1]/errors[1:])
    require(gap < 1e-9 and np.max(abs(orders-2)) < .08 and gap < errors[-1].min() * .001,
            f"mixed convergence: {gap}, {orders}")
    return dict(steps=[q["Steps"] for q in data], endTime=end, errors=errors.tolist(),
                orders=orders.tolist(), referenceGap=gap)


def probe(data):
    checks = data["curve"]
    require(len(checks) == 273 and data["dr"] < 5e-9 and data["dv"] < 5e-9
            and abs(data["angle"]) < 1e-6 and data["reference"]["N"] == data["custom"]["N"] == 100,
            "Newton baseline or sample count")
    radii = np.arange(1, 274) / 128.
    coeff = np.interp(radii, [0., .5, 1., 1.5, 2.], [1., 1., .65, 1., 1.])
    expected = .9 * .1 * coeff / radii**2
    force_error = np.abs([a["RadialForce"] for a in checks]-expected)
    mult_error = np.abs([a["Curve"] for a in checks]-coeff)
    require(np.array_equal(radii, [a["Radius"] for a in checks]) and max(mult_error) < 3e-15
            and max(force_error/expected) < 1e-13, "piecewise linear force")
    return dict(samples=len(checks), maxK=max(mult_error), maxRelativeForce=max(force_error/expected))


def main():
    def load(name):
        return json.loads((BASE / (name+".json")).read_text(encoding="utf-8-sig"))
    data = load("lab-catalog")
    cards = {c["Id"]: c for c in data["cards"]}
    required = {(name, i, flat) for name in cards for i in range(3) for flat in (True, False)}
    require(len(required) == len(data["runs"]) == 84 and
            required == {(r["Id"], r["choice"], r["planar"]) for r in data["runs"]}, "experiment coverage")
    runs = [audit_run(r, cards[r["Id"]]) for r in data["runs"]]
    mix = velocity(load("velocity-study"))
    curve = probe(load("force-review"))
    result = dict(passed=True, python=platform.python_version(), numpy=np.__version__,
                  scipy=scipy.__version__, method="DOP853", rtol=RTOL, atol=ATOL,
                  groups=sum(r["groups"] for r in runs), readings=3*sum(r["samples"] for r in runs),
                  checks=sum(r["checkpoints"]*r["groups"] for r in runs), runs=runs,
                  limits=LIMITS, mixed=mix, curve=curve)
    print(result["groups"], "orbits,", result["readings"], "readings,", result["checks"], "state checkpoints")
    print(mix)
    print(curve)
    (BASE / "lab-reference.json").write_text(json.dumps(result, allow_nan=False, separators=(",", ":")), encoding="utf-8")


# Regression tolerances on the classroom's finite windows, expressed in L,
# L/T, then the three displayed units for that chapter. These are not global
# error bounds. The event index is discrete and should agree exactly.
LIMITS = {
    "ellipse":    (5e-6, 5e-6, 2e-6, 2e-6, 1e-9),
    "launch":     (1e-6, 1e-6, 1e-7, 5e-7, 5e-7),
    "binary":     (1e-6, 1e-6, 2e-7, 2e-7, 1e-12),
    "eight":      (1e-6, 1e-6, 5e-7, 5e-7, 5e-7),
    "triangle":   (1e-6, 1e-6, 1e-7, 5e-7, 5e-7),
    "lagrange":   (1e-6, 1e-6, 1e-7, 1e-7, 1e-7),
    "slingshot":  (1e-7, 5e-7, 5e-7, 5e-7, 5e-7),
    "resonance":  (1e-4, 1e-4, .01, 1e-5, 1e-5),
    "precession": (5e-5, 5e-5, 5e-5, 0, 2e-6),
    "solar":      (2e-5, 5e-5, 1e-5, 1e-5, 5e-5),
    "chaos":      (1e-7, 5e-5, 1e-8, 5e-8, 5e-8),
    "formula":    (5e-6, 5e-6, 1e-11, 1e-11, 1e-6),
    "brush":      (5e-6, 5e-6, 1e-6, 2e-6, 2e-6),
    "damping":    (1e-5, 5e-5, 5e-7, 5e-7, 5e-7),
}

if __name__ == "__main__":
    main()
