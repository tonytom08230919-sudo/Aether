"""Continuous Newtonian reference for the 0.3 encounter, separate from the discrete replay.

Integrate in the initial orbital plane, which is invariant. Locate the first
surface crossing with dense output and restart with the exact barycentric
merger state. The other path instead changes vx at 287 / 1024. The C# series
is only read after solving the continuous problem at two tolerances.
"""
import json
import math
from pathlib import Path

import numpy as np
import scipy
from scipy.integrate import solve_ivp


def reference(tol, maximum):
    masses = np.array([.24, .00065, .00034])
    radii = np.array([.092, .083, .069])
    initial = np.array([[-.95, 0, 0, 0], [0, -.6, .06, .82], [.09, .6, -.12, -.79]])
    initial -= np.average(initial, axis=0, weights=masses)

    def propagate(start, end, state, m, detect=False):
        def rhs(t, y):
            data = y.reshape(-1, 4)
            x = data[:, :2]
            displacement = x[None, :, :] - x[:, None, :]
            distance = np.linalg.norm(displacement, axis=2)
            np.fill_diagonal(distance, np.inf)
            acceleration = np.sum(displacement * (m[None, :] / distance**3)[:, :, None], axis=1)
            return np.column_stack((data[:, 2:], acceleration)).ravel()

        def surface(t, y):
            x = y.reshape(-1, 4)[:, :2]
            return float(np.linalg.norm(x[1]-x[2]) - radii[1] - radii[2])

        surface.direction = -1
        surface.terminal = True
        result = solve_ivp(rhs, (start, end), state.ravel(), method="DOP853",
                           events=surface if detect else None, max_step=maximum, rtol=tol, atol=tol/100)
        if not result.success:
            raise ValueError(result.message)
        return float(result.t[-1]), result.y[:, -1].reshape(-1, 4)

    hit, meeting = propagate(0, 1.25, initial, masses, True)
    if not .62 < hit < .64:
        raise ValueError("first surface crossing not found")
    merged = np.vstack([meeting[0], np.average(meeting[1:], axis=0, weights=masses[1:])])
    _, original = propagate(hit, 1.25, merged, np.array([masses[0], masses[1:].sum()]))
    fork = 287 / 1024
    _, before = propagate(0, fork, initial, masses, True)
    before[2, 2] = -.95
    end, alternative = propagate(fork, 1.25, before, masses, True)
    if end != 1.25:
        raise ValueError("unexpected alternate contact")
    return hit, original, alternative


def xyz(states, vector):
    return np.array([[body[vector][k] for k in "XYZ"] for body in states])


def compare(states, truth):
    # Rotate the independent planar solution into the release's spatial frame.
    projection = np.array([[1., 0., 0.], [0., math.cos(.24), math.sin(.24)]])
    if [b["Id"] for b in states] != list(range(1, len(truth)+1)):
        raise ValueError("body count or identities changed")
    return [float(np.linalg.norm(xyz(states, key)-xy@projection, axis=1).max())
            for key, xy in [("R", truth[:, :2]), ("U", truth[:, 2:])]]


def main():
    tight = reference(7e-14, .005)
    coarse = reference(2e-12, .02)
    ref_delta = max(float(np.max(np.abs(a-b))) for a, b in zip(tight, coarse))
    directory = Path("artifacts/evidence")
    data = json.loads((directory / "encounter-refine.json").read_text(encoding="utf-8"))
    if [row["h"] for row in data] != [1/1024, 1/2048, 1/4096, 1/8192]:
        raise ValueError("expected four successive step sizes")
    rows = []
    for row in data:
        x, v = compare(row["original"], tight[1])
        ax, av = compare(row["alternative"], tight[2])
        rows.append(dict(h=row["h"], hit=row["Time"], hitError=abs(row["Time"]-tight[0]),
                         position=x, velocity=v, alternatePosition=ax, alternateVelocity=av))
    keys = ("hitError", "position", "velocity", "alternatePosition", "alternateVelocity")
    # These are specific engineering checks for this short, regular example.
    # An impulse can interrupt smooth convergence of the endpoint velocities.
    passed = bool(ref_delta < 1e-10 and rows[0]["hitError"] < 1e-6 and
                  all(rows[0][k] < 2e-5 and rows[-1][k] < rows[0][k] / 2 for k in keys))
    report = dict(method="SciPy DOP853 in the invariant plane, dense contact and restart",
                  scipy=scipy.__version__, reference=round(tight[0], 16), referenceChange=ref_delta,
                  fork=287/1024, end=1.25, cases=rows, passed=passed)
    (directory / "encounter-reference.json").write_text(json.dumps(report, indent=2), encoding="utf-8")
    print(f"Continuous contact {tight[0]:.16g}, h=1/1024 time error {rows[0]['hitError']:.5g}, "
          f"reference change {ref_delta:.3g}, " + ("PASS" if passed else "FAIL"))
    if not passed:
        raise SystemExit(1)


if __name__ == "__main__":
    main()
