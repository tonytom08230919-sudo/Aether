"""Independently recompute timing totals and rates from an Aether review folder."""
import argparse
from fractions import Fraction
import json
import math
from pathlib import Path


def require(ok, message):
    if not ok:
        raise ValueError(message)


def load(file):
    return json.loads(file.read_text(encoding="utf-8-sig"))


def validate_intervals(info, values):
    """Check integer counter ticks before considering any percentile or tolerance."""
    ticks, hz = info["elapsedTicks"], info["frequency"]
    require(type(ticks) is int and type(hz) is int and ticks > 0 and hz > 0, "invalid clock")
    elapsed = info["duration"] if "duration" in info else info["elapsed"]
    require(math.isclose(elapsed, ticks/hz, rel_tol=0, abs_tol=1e-12), "incorrect timestamp span")
    parts = [v*hz/1000 for v in values]
    require(all(v > 0 and math.isfinite(v) and abs(v-round(v)) < 1e-4 for v in parts), "invalid frame interval")
    require(sum(round(v) for v in parts) == ticks, "missing or duplicated time")
    pauses = info["pauses"]
    ids = [p["frame"] for p in pauses]
    require(ids == sorted(set(ids)) and all(type(i) is int and 1 <= i <= len(values) for i in ids) and
            all(0 < p["milliseconds"] < math.inf for p in pauses), "invalid pause counters")


def recompute(info, values, minimum=60):
    validate_intervals(info, values)
    ticks, hz = info["elapsedTicks"], info["frequency"]
    require(ticks >= minimum*hz and info["frames"] == len(values), "incomplete sequence")
    ranked = sorted(values)
    # Nearest rank, using integer arithmetic even when N*q is an integer.
    for key, percent in (("median", 50), ("p95", 95), ("p99", 99), ("max", 100)):
        require(ranked[(percent*len(values)-1)//100] == info[key], "bad "+key)
    steps = info["steps"]
    require(type(steps) is int and steps > 0 and info["h"] == 1/1024 and info["requested"] == 1.5, "unexpected settings")
    rate = float(Fraction(steps*hz, 1024*ticks))
    require(abs(rate - info["actual"]) < 1e-8, "wrong simulation rate")
    require(info["withinOnePercent"] == (abs(rate/1.5-1) <= .01) and
            info.get("passesFrameTarget", info.get("meetsTarget")) == (info["p95"] <= 16.7), "wrong pass flags")
    over = {n for n, ms in enumerate(values, 1) if ms > 16.7}
    pauses = {p["frame"] for p in info["pauses"]}
    return dict(frames=len(values), clockTicks=ticks, elapsed=ticks/hz, p95=info["p95"], p99=info["p99"],
                longest=info["max"], over=len(over), withPause=len(over & pauses), actual=rate)


def negative_cases(info, values):
    """Exercise the checks on copies only, including a first-frame omission."""
    cases = [
        ("omitted first callback", {"frames": len(values)-1}, values[1:]),
        ("off by one timer tick", {}, [values[0]+1000/info["frequency"], *values[1:]]),
        ("duplicated last callback", {"frames": len(values)+1}, [*values, values[-1]]),
        ("fractional tick", {}, [values[0]+500/info["frequency"], *values[1:]]),
        ("falsified p95", {"p95": info["p95"]+.002}, values),
        ("inconsistent simulation time", {"steps": info["steps"]+1}, values),
        ("uncounted pause", {"pauses": [{"frame": 0, "milliseconds": 1}]}, values),
    ]
    failed = []
    for name, overrides, raw in cases:
        try:
            recompute({**info, **overrides}, raw)
        except ValueError:
            failed.append(name)
        else:
            raise ValueError("accepted invalid measurement: "+name)
    return failed


def audit(folder, first, profile_names):
    require(type(first) is int and first >= 1 and profile_names, "invalid range")
    results = {}
    tokens = []
    for n in range(1, first+3):
        key = f"perf-{n}"
        path = folder(key)
        info, values = load(path/"performance.json"), load(path/"frame-times.json")
        ui = load(path/"result.json")
        require(info["worlds"] == 4 and info["bodies"] == 2 and info["quality"] == 1
                and info["renderer"] == "forward_plus" and info["initialTexture"] == "(2560, 1440)"
                and ui["inputIsolated"] and ui["unfocusable"], "unexpected measurement "+key)
        results[key] = recompute(info, values)
        initial = next(line for line in (path/"godot.log").read_text(encoding="utf-8-sig").splitlines()
                       if line.startswith("Initial client "))
        valid = (ui["passed"] and info["unchanged"] and info["resolution"] == info["texture"] == info["initialTexture"]
                 and f"display pixels {info['display']} " in initial
                 and f"scale {info['scale']:g} dpi {info['dpi']}" in initial)
        tokens.append(tuple(info[k] for k in ("display","scale","dpi","client","gpu")) if valid else None)
    comparable = [i+1 for i, t in enumerate(tokens[:-2]) if t and tokens[i+1] == tokens[i+2] == t]
    require(comparable == [first], "expected first consecutive comparable series")
    rejected = negative_cases(info, values)
    for i, name in enumerate(profile_names):
        require(name == ("profile" if i == 0 else f"profile-{i+1}"), "missing profile attempt")
        path = folder(name)
        profile, series = load(path/"profile.json"), load(path/"frame-times.json")
        ui = load(path/"result.json")
        require(profile["texture"] == "(2560, 1440)" and profile["unchanged"] == (i == len(profile_names)-1)
                and ui["inputIsolated"] and ui["unfocusable"] and (not profile["unchanged"] or ui["passed"]), "profile state")
        require([m["mode"] for m in profile["reports"]] == ["split","phase","separation"], "incomplete profile")
        for info in profile["reports"]:
            mode = info["mode"]
            results[name+"/"+mode] = recompute(info, series[mode], 35)
    selected = [f"perf-{i}" for i in range(first, first+3)] + [profile_names[-1]+"/"+m for m in series]
    require(len(selected) == 6 and all(results[k]["p95"] <= 16.7 and abs(results[k]["actual"]/1.5-1) <= .01
                                      for k in selected), "frame or rate target missed")
    return dict(passed=True, accepted=selected, runs=results, rejected=rejected)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--report", type=Path)
    options = parser.parse_args()
    base = Path(__file__).resolve().parent/"results"
    summary = load(base/"delivery"/"metrics.json")
    check = audit(lambda label: base/label, summary["first"], summary["profiles"])
    for run in check["accepted"]:
        values = check["runs"][run]
        print(f"{run:22} {values['frames']} frames  P95 {values['p95']:.4f} ms  {values['actual']:.6f} T/s")
    print("PASS", len(check["rejected"]), "altered traces or summaries rejected")
    if options.report:
        options.report.write_text(json.dumps(check, indent=2, allow_nan=False), encoding="utf-8")
