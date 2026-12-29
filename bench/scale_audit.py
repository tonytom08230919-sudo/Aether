"""Independent blocked direct gravity, orbit replay and small-system DOP853 reference."""
import argparse
import json
from pathlib import Path

import numpy as np
from scipy.integrate import solve_ivp


def need(ok, msg):
    if not ok:
        raise ValueError(msg)


def xyz(rows, field):
    a = np.array([[r[field][k] for k in "XYZ"] for r in rows], dtype=np.float64)
    need(np.isfinite(a).all(), field + " nonfinite")
    return a


def phase(rows):
    return np.array([xyz(rows, "R"), xyz(rows, "U")])


def norm(v):
    return np.linalg.norm(v, axis=-1)


def rms(v):
    return float(np.sqrt(np.mean(norm(v)**2)))


def gap(a, b):
    dr, dv = a - b
    return dict(PositionRms=rms(dr), SpeedRms=rms(dv), PositionMax=float(norm(dr).max()), SpeedMax=float(norm(dv).max()))


def close(a, b, msg):
    need(np.allclose(a, b, rtol=2.e-10, atol=3.e-13), msg)


def accelerations(r, m, g, eps):
    # Each row corresponds to a target. Chunk the direct sum to bound RSS.
    a = np.empty_like(r)
    for start in range(0, len(r), 128):
        x = r[start:start+128]
        disp = r[None, :len(m)] - x[:, None, :]
        sq = np.einsum("ijk,ijk->ij", disp, disp) + eps**2
        k = np.arange(start, min(start+len(x), len(m)))
        sq[k-start, k] = np.inf
        need((sq > 0).all(), "point collision")
        f = (g*m) / (sq * np.sqrt(sq))
        a[start:start+len(x)] = np.einsum("ij,ijk->ik", f, disp)
    return a


def solve(y, m, g, eps, h, stops):
    r, u = y.copy()
    a = accelerations(r, m, g, eps)
    for i in range(1, max(stops)+1):
        r += h*u + .5*h*h*a
        b = accelerations(r, m, g, eps)
        u += (.5*h)*(a+b)
        a = b
        if i in stops:
            yield np.array([r, u])


def accurate(y, m, g, eps, t):
    def fun(_, flat):
        r, u = flat.reshape(y.shape)
        return np.stack([u, accelerations(r, m, g, eps)]).ravel()
    result = solve_ivp(fun, (0., t), y.ravel(), method="DOP853", rtol=3e-12, atol=5e-14, max_step=1/512)
    need(result.success and result.t[-1] == t, result.message)
    return result.y[:, -1].reshape(y.shape)


def cluster(data, n, dim):
    h, g, eps = data["Dt"], data["G"], data["Soft"]
    points = data["starts"]
    need(len(points) == n == data["n"] and g == 1 and eps == .018 and data["Seed"] == 42 and
         data["planar"] == (dim == 2) and h == (1/2048 if n <= 128 else 1/512), "cluster configuration")
    need([p["Id"] for p in points] == [p["id"] for p in data["vectors"]] == list(range(1, n+1)), "target identities")
    y = phase(points)
    m = np.array([p["Mass"] for p in points])
    need((m > 0).all() and (dim != 2 or np.max(abs(y[:, :, 2])) == 0), "mass/plane")
    direct = accelerations(y[0], m, g, eps)
    base = xyz(data["vectors"], "reference")
    test = xyz(data["vectors"], "approximate")
    close(direct, base, "independent force reference")
    scale = norm(test - direct)
    relative = scale/norm(direct)
    stats = dict(RelativeRms=rms(test-direct)/rms(direct), PeakAbsolute=float(max(scale)),
                 P95Relative=float(np.sort(relative)[int(np.ceil(.95*n))-1]), PeakRelative=float(max(relative)),
                 NetResidual=float(np.linalg.norm(np.dot(m, test))/np.dot(m, norm(test))))
    mono, precise, selected, loose = data["audits"]
    initial = xyz(data["vectors"], "initial")
    levels = np.asarray([row["level"] for row in data["vectors"]])
    need(np.isin(levels, [1, 2, 4]).all() and np.array_equal(initial[levels==1], test[levels==1])
         and (levels>1).sum() == selected["Refined"] and (levels==4).sum() == selected["DeepRefined"]
         and not mono["Refined"], "weak-field replay selection")
    stats.update(InitialPeakRelative=float(np.max(norm(initial-direct)/norm(direct))),
                 InitialRelativeRms=rms(initial-direct)/rms(direct),
                 Refined=int((levels>1).sum()), DeepRefined=int((levels==4).sum()))
    need([(a["Quadrupole"], a["Opening"]) for a in data["audits"]] ==
         [(False, .55), (True, .30), (True, .55), (True, .8)], "opening/algorithm")
    for name, value in stats.items():
        close(selected[name], value, name)
    need(selected["RelativeCount"] == selected["Targets"] == n and stats["RelativeRms"] < .002 and
         stats["P95Relative"] < .008 and stats["PeakRelative"] < .03, "snapshot tolerance")
    if n >= 768:
        need(precise["RelativeRms"] < selected["RelativeRms"] < loose["RelativeRms"] and
             selected["RelativeRms"] < mono["RelativeRms"] / 4, "opening/correction")
    report = data["review"]
    steps = report["Steps"]
    need(steps == {64: 768, 768: 48, 2048: 8, 6000: 4}[n] and report["H"] == h and
         report["Theta"] == .55 and report["Quadrupole"] and report["Start"] == 0, "replay setup")
    stops = [record["step"] for record in data["end"]]
    need(stops == [1, steps//2, steps], "step checks")
    worst = 0.
    t = steps*h
    for key, multiplier in (("direct", 1), ("half", 2), ("legacy", 128*h)):
        reference_steps = [int(s*multiplier) for s in stops] if key != "legacy" else [int(t*128)]
        samples = [data["legacy"]] if key == "legacy" else [state[key] for state in data["end"]]
        for computed, stored in zip(solve(y, m, g, eps, h/multiplier, reference_steps), samples, strict=True):
            err = float(norm(computed-phase(stored)).max())
            need(err < 3e-10, key + " stepper " + str(err))
            worst = max(worst, err)
    sample = data["end"][-1]
    need(all(k["time"] == h*k["step"] for k in data["end"]), "common clocks")
    tree, pair, half, old = [phase(sample[k]) for k in ("tree", "direct", "half")] + [phase(data["legacy"])]
    for key, a, b in (("OpeningGap", tree, pair), ("StepGap", pair, half), ("CombinedGap", tree, half)):
        for field, v in gap(a, b).items():
            close(report[key][field], v, key + "." + field)
    close(report["MomentumDrift"], np.linalg.norm(m @ (tree[1]-y[1])), "momentum")
    close(report["AngularDrift"], np.linalg.norm(m @ (np.cross(*tree)-np.cross(*y))), "angular")
    old_gap = gap(old, half)
    need(report["StepGap"]["PositionRms"] < old_gap["PositionRms"]*.2, "fixed step refinement")
    follow = data["follow"]
    if n >= 768:
        need([row["Time"] for row in follow] == [.25, .5, 1, 2], "follow-up times")
        for row in follow:
            check = row["measured"]
            need(row["Time"] == row["Steps"]*h and check["Targets"] == n and check["Quadrupole"] and
                 check["RelativeRms"] < .005 and check["PeakRelative"] < .05 and check["Opening"] == .55, "evolving cluster accuracy")
    dop = None
    if n == 64:
        ref = accurate(y, m, g, eps, t)
        dop = {name: gap(q, ref) for name, q in (("old", old), ("direct", pair), ("half", half), ("tree", tree))}
        for axis in ("PositionRms", "SpeedRms"):
            need(dop["half"][axis] < .35*dop["direct"][axis] < .035*dop["old"][axis], "DOP853 convergence")
    return dict(dim=dim, n=n, h=h, end=t, force=stats, monopole=mono["RelativeRms"], precise=precise["RelativeRms"],
                loose=loose["RelativeRms"], maxReferenceForce=float(norm(base-direct).max()), maxReplay=worst,
                step=report, oldGap=old_gap, evolving=follow, dop853=dop)


def belt(data):
    records = data["captures"]
    need([v["Steps"] for v in records] == list(range(0, 257, 32)) and data["count"] == 60000 and
         data["sources"] == 2 and data["noBackReactionSteps"] == 256 and data["expanded"] < 192*2**20 and
         data["continuedSteps"] == 12 and data["splitStep"] == 256 and data["Dt"] == 1/256, "probe experiment")
    for row in records:
        need(row["Steps"] == row["Time"]*256 and [p["Mode"] for p in row["values"]] == [0, 0]+[1]*9 and
             [p["Id"] for p in row["values"]] == [1, 2, 3, 6, 102, 512, 9004, 15798, 39011, 57003, 60002], "probe roles")
    y = phase(records[0]["values"])
    m = np.array([p["Mass"] for p in records[0]["values"][:2]])
    error = max(float(norm(x-phase(k["values"])).max()) for x, k in zip(
        solve(y, m, 1, 0, 1/256, range(32, 257, 32)), records[1:], strict=True))
    need(error < 1e-12, "independent passive trajectories")
    ref = accurate(y, m, 1., 0., 1.)
    drift = gap(phase(records[-1]["values"])[0:2, 2:], ref[:, 2:])
    need(drift["PositionMax"] < 1.e-4 and drift["SpeedMax"] < 4.e-4, "DOP853 probes")
    return dict(**{k: v for k, v in data.items() if k != "captures"}, probeSamples=9, times=len(records),
                replayError=error, dop853=drift)


def run(base, output):
    def read(key):
        return json.loads((base/(key+".json")).read_text(encoding="utf-8"))
    groups = []
    for dim in (2, 3):
        for n in (64, 768, 2048, 6000):
            row = cluster(read(f"cluster-{dim}d-{n}"), n, dim)
            print(f"{dim}D {n:4d}   normalized RMS {row['force']['RelativeRms']:.6g}    replay {row['maxReplay']:.5g}", flush=True)
            groups.append(row)
    probes = belt(read("belt"))
    output.write_text(json.dumps(dict(passed=True, groups=groups, belt=probes), indent=2, allow_nan=False), encoding="utf-8")
    print("PASS direct sums, finite horizons, softened DOP853, test particles and capture clocks")


if __name__ == "__main__":
    cli = argparse.ArgumentParser()
    cli.add_argument("base", type=Path)
    cli.add_argument("output", type=Path)
    opt = cli.parse_args()
    run(opt.base, opt.output)
