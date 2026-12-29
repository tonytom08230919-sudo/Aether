"""Independent scalar reduced problem, solved in radius, radial velocity, angle.
No Godot or C# functions, state, or event times are used to generate the reference.
Run from the repository root after Aether.Checks --bench.
"""
import json
from pathlib import Path
import math
import numpy as np
import scipy
from scipy.integrate import solve_ivp

out = Path("artifacts/evidence")
runs = json.loads((out / "numerical.json").read_text(encoding="utf-8"))
ps = (2, 2.001, 2.01, 2.1)
assert len(runs) == 16 and set(row["p"] for row in runs) == set(ps)
momentum = math.sqrt(1.05)

def solve(p, tol, bound):
    def rhs(t, y):
        r, radial_speed, theta = y
        return radial_speed, 1.05 / r**3 - r**(-p), momentum/r**2

    def peri(t, y):
        return y[1]

    peri.direction = 1
    peri.terminal = 101
    result = solve_ivp(rhs, (0, 950), (1., 0., 0.), method="DOP853", events=peri,
                       rtol=tol, atol=tol/100, max_step=bound)
    count = len(result.t_events[0])
    assert result.success and count == 101, (p, result.message, count)
    return dict(angle=float(result.y_events[0][100, 2] - 200*math.pi),
                time=float(result.t_events[0][100]), evaluations=result.nfev)

refs = {p: solve(p, 3e-13, 0.09) for p in ps}
checks = {p: solve(p, 2e-12, 0.18) for p in ps}
signal = abs(refs[2.001]["angle"] - refs[2]["angle"])
assert 0.28 < signal < 0.36
limit = signal/100
report = dict(method="SciPy DOP853 / reduced radial problem", version=scipy.__version__,
              periods=100, unit="rad", signal=signal, threshold=limit,
              reference=refs, cross_check=checks, cases=[])
passed = True
for p in ps:
    rows = sorted([r for r in runs if r["p"] == p], key=lambda v:-v["h"])
    assert [r["h"] for r in rows] == [1/128,1/256,1/512,1/1024]
    exact = refs[p]["angle"]
    ref_err = abs(exact-checks[p]["angle"])
    errors = [abs(row["angle"]-exact) for row in rows]
    orders = [math.log2(a/b) for a,b in zip(errors,errors[1:])]
    precision = {}
    for index in (2, 3):
        step = rows[index]["h"]
        gap = abs(rows[index]["angle"]-rows[index-1]["angle"])
        valid = (max(errors[index],gap) < limit and (p!=2 or abs(rows[index]["angle"]) < limit)
                 and min(orders) > 1.75 and max(orders) < 2.25 and ref_err < limit/10
                 and all(row["periods"] == 100 for row in rows))
        precision[str(step)] = dict(ok=valid, error=errors[index], convergence_gap=gap)
    passed &= precision[str(1/1024)]["ok"]
    report["cases"].append(dict(p=p, angle_degrees=math.degrees(exact),
                                reference_delta=ref_err, errors=errors, orders=orders,
                                precision=precision))
    print(f'p={p:<6} angle={math.degrees(exact):12.7f} deg    errors(deg)='+
          ' '.join(f"{math.degrees(e):.7g}" for e in errors)+f'  order={orders[-1]:.4f}')
report["passed"] = passed
(out/"convergence.json").write_text(json.dumps(report,indent=2),encoding="utf-8")
print("threshold (degrees)", math.degrees(limit), "PASS" if passed else "FAIL")
if not passed:
    raise SystemExit(1)
