"""Recompute the two-body brush exercise from stored nodes in three real UI runs."""
import argparse
import csv
import gzip
import json
import math
from pathlib import Path
import re
import struct


def require(test, message):
    if not test:
        raise ValueError(message)


def vector(item):
    return [item[axis] for axis in "XYZ"]


def f32(value):
    return struct.unpack("<f", struct.pack("<f", value))[0]


def stroke(width, height):
    # Reproduce screen coordinate precision in the three test gestures only.
    # Do not round the saved nodes or feed this reconstruction to the solver.
    scale = min(2.25, max(f32(.78), min(f32(width/1270), f32(height/838))))
    top = f32(f32(f32(f32(height/scale)/2 - 742/2) + 176) + 40)
    def sample(k):
        target = f32(top + f32(225 * f32((2-k)/4)))
        received = f32(f32(target*scale)/scale)
        return 2 - 4 * f32(received-top) / 225
    nodes = [1.0] * 129
    left, centre = sample(1), sample(.65)
    for index in range(33):
        nodes[32+index] = left + (centre-left)*index/32
        nodes[64+index] = centre + (left-centre)*index/32
    nodes[64] = .65  # The classroom test confirms this node by exact input.
    return nodes


def orbit(nodes, h):
    # Use relative coordinates and mu = 1. This avoids the two inertial
    # particle updates used by the app. Interpolate the raw saved k(r).
    r, v = (1., 0.), (0., math.sqrt(1.05))
    def multiplier(distance):
        if not nodes:
            return 1.
        q = min(128., 64*distance)
        lo = min(math.floor(q), 127)
        return nodes[lo]*(lo+1-q) + nodes[lo+1]*(q-lo)
    def acceleration(r):
        length = math.hypot(*r)
        return [-multiplier(length)*x/length**3 for x in r]
    a = acceleration(r)
    for step in range(3073):
        if step % 6 == 0:
            yield r, multiplier(math.hypot(*r))
        if step == 3072:
            break
        half = [v[j]+a[j]*h*.5 for j in range(2)]
        r = [r[j]+half[j]*h for j in range(2)]
        a = acceleration(r)
        v = [half[j]+a[j]*h*.5 for j in range(2)]


def validate_start(world, name):
    require(world["Name"] == name and world["Steps"] == world["Time"] == 0 and world["Dt"] == 1/1024
            and world["Planar"] and not world["Tree"] and world["Contact"] == 1, "incorrect initial world")
    law = world["Law"]
    require(law["G"] == law["R0"] == 1 and law["P"] == 2 and not any(vector(law["Field"])) and
            not any(law[k] for k in ["Soft","Wave","Range","RepelRadius","Drag","Extras","Pairs","Formula","SignedPairs"]),
            "unexpected force setting")
    a, b = world["Bodies"]
    for obj, id_, mass, x in [(a, 1, .9, -.1), (b, 2, .1, .9)]:
        require(obj["Id"] == id_ and obj["Mass"] == mass and obj["Mode"] == 0 and
                vector(obj["R"]) == [x, 0, 0] and math.dist(vector(obj["U"]), [0, x*math.sqrt(1.05), 0]) < 1e-15,
                "wrong binary initial data")
    nodes = law["Curve"]
    if name == "A":
        require(not nodes, "reference law must remain unmodified")
    else:
        require(len(nodes) == 129 and law["CurveDomain"] == 2 and nodes[64] == .65 and
                all(math.isfinite(x) for x in nodes), "invalid manually edited curve")
    return nodes


def trial_files(directory):
    saved = directory/"brush.aether"
    if not saved.is_file():
        saved, = directory.glob("*/Universes/续存 · 手绘一条力曲线*.aether")
    return {"brush.aether": saved, "brush.csv": directory/"brush.csv", "result.json": directory/"result.json"}


def read_project(path):
    limit = 16*1024*1024
    with path.open("rb") as file:
        require(file.read(9) == b"AETHER01\n", "bad project magic")
        with gzip.GzipFile(fileobj=file) as stream:
            data = stream.read(limit+1)
    require(len(data) <= limit, "unexpectedly large teaching project")
    return json.loads(data)


def compare(files, expected_shape):
    ui = json.loads(files["result.json"].read_text(encoding="utf-8-sig"))
    require(ui["passed"] and ui["run"] == "lawlesson" and ui["inputIsolated"] and ui["unfocusable"], "unverified window")
    dims = re.fullmatch(r"\((\d+), (\d+)\)", ui["viewport"])
    require(dims, "invalid canvas dimensions")
    size = tuple(map(int, dims.groups()))
    require((size == expected_shape if expected_shape else size[0] > 1280 and size[1] >= 720), "unexpected viewport")
    x = read_project(files["brush.aether"])
    require(x["Format"] in (3, 4, 5) and x["Scenario"] == "brush" and x["Lab"]["Choice"] == 0 and
            x["Lab"]["Id"] == "brush" and x["Lab"]["Ready"] and x["Lab"]["Target"] == 3072, "wrong lesson")
    start = x["Now"]["Frames"][0]["Worlds"]
    require(len(start) == len(x["Now"]["Worlds"]) == 2, "two groups required")
    curves = []
    for w, end, name in zip(start, x["Now"]["Worlds"], "AB", strict=True):
        curves.append(validate_start(w, name))
        require(w["Law"] == end["Law"] and end["Time"] == 3 and end["Steps"] == 3072, "law or time changed")
    k = curves[1]
    ideal = [1 - .35*max(0, 1-abs(i-64)/32) for i in range(129)]
    gesture = max(abs(a-b) for a, b in zip(k, stroke(*size), strict=True))
    require(gesture <= 1e-14, "stroke differs from input coordinates")
    with files["brush.csv"].open(encoding="utf-8-sig", newline="") as f:
        rows = list(csv.reader(f))
    require(len(rows) == 514 and rows[0][-4:] == ["时间_T","当前曲线乘子_1","相对位置差_L","B 组间距_L"],
            "wrong classroom export")
    errors = [0., 0., 0.]
    h = 1/1024
    for n, ((a, _), (b, coeff), row, sample) in enumerate(zip(
            orbit(curves[0], h), orbit(k, h), rows[1:], x["Lab"]["Samples"], strict=True)):
        require(row[:5] == ["手绘一条力曲线","2D","本次","中点乘子 k","0.65"] and sample["Time"] == float(row[5]) == n*6*h,
                "sample times or metadata changed")
        for j, (field, reading, ref) in enumerate(zip("ABC", row[6:], (coeff, math.dist(a,b), math.hypot(*b)), strict=True)):
            require(float(reading) == sample[field] and math.isfinite(ref), "stored and exported readings differ")
            errors[j] = max(errors[j], abs(ref-float(reading)))
    require(max(errors) < 1e-12, "independent relative orbit differs from saved readings")
    return dict(viewport=ui["viewport"], steps=3072, samples=513, nodes=len(k), midpoint=k[64],
                maxInputError=gesture, maxDeviationFromIdeal=max(abs(v-u) for v,u in zip(k,ideal,strict=True)),
                maxAbsolute=errors)


TRIALS = {"lawlesson": None, "lawlesson-small": (1000,660), "brush-720": (1280,720)}


def audit(directories):
    reports = {label:compare(trial_files(directories[label]), shape) for label, shape in TRIALS.items()}
    return dict(passed=True, trials=reports, samples=sum(r["samples"] for r in reports.values()),
                maxAbsolute=max(max(r["maxAbsolute"]) for r in reports.values()))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--results", type=Path, default=Path("results"))
    parser.add_argument("--report", type=Path)
    args = parser.parse_args()
    result = audit({part:args.results/part for part in TRIALS})
    for k, r in result["trials"].items():
        print(k, r["viewport"], "gesture", r["maxInputError"], "vs ideal", r["maxDeviationFromIdeal"],
              "orbit and k(r)", r["maxAbsolute"])
    if args.report:
        args.report.write_text(json.dumps(result, indent=2, allow_nan=False), encoding="utf-8")
