"""Replay the 0.4 release UI exports against the catalog and a hand-computed radial law."""
import argparse
import csv
import json
import math
from pathlib import Path


def require(condition, msg):
    if not condition:
        raise ValueError(msg)


def read(path):
    with path.open(encoding="utf-8-sig", newline="") as stream:
        return list(csv.reader(stream))


def number(value):
    x = float(value)
    require(math.isfinite(x), "non-finite CSV value")
    return x


def force_table(table):
    # Real UI operation: one V-shaped stroke, an undo and two exact edits.
    require(len(table) == 130 and table[0] == [
        "node", "r_L", "k", "midpoint_r_L", "midpoint_k", "target_id", "source_id",
        "speed_L_T", "time_T", "F_ML_T2", "midpoint_F_ML_T2", "status", "midpoint_status"], "curve shape")
    ideal = [1 - .75 * max(0, 1 - abs(i - 64) / 32) for i in range(129)]
    ideal[64:66] = [.5, 1.]
    errors, force_errors = [], []
    for i, row in enumerate(table[1:]):
        require(len(row) == 13 and row[0] == str(i) and row[5:7] == ["2", "1"], "node identifiers")
        v, t = map(number, row[7:9])
        require(t == 0 and abs(v - .9902960539706315) < 1e-12, "probe input")
        # Haven at t=0, with f=1+0.1*cos(t)/(1+v^2)+0.05*m2/(m1+m2).
        factor = 1 + .1 * math.cos(t) / (1 + v*v) + .05 * .0003 / 1.0003
        for pos in (0, 1):
            if pos and i == 128:
                require(row[3] == row[4] == row[10] == row[12] == "", "extra midpoint")
                continue
            r, k = map(number, row[1+2*pos:3+2*pos])
            require(r == (i + .5*pos)/64, "incorrect radius")
            expected = (ideal[i]+ideal[i+pos])*.5
            errors.append(abs(k-expected))
            status = row[11+pos]
            if r == 0:
                require(status == "undefined" and row[9+pos] == "", "singular node must be blank")
                continue
            require(status == "active", "inactive probe")
            actual = number(row[9+pos])
            reference = .0003 * factor * k / (r*r)
            force_errors.append(abs(actual-reference) / abs(reference))
    # Mouse input comes from the renderer in float32. Check the draw separately
    # from evaluating the resulting stored, double-precision interpolant.
    require(max(errors) <= 1e-5 and max(force_errors) < 1e-13, "curve or force mismatch")
    require(len(errors) == 257 and len(force_errors) == 256, "sample count")
    return dict(samples=len(errors), finite=len(force_errors), maxK=max(errors), maxRelativeForce=max(force_errors))


def verify(folder, catalog, suffix=""):
    cards = {c["Id"]: c for c in catalog["cards"]}
    states = {(a["Id"], a["choice"], a["planar"]): a["points"] for a in catalog["runs"]}
    require(len(states) == 84 and len(cards) == 14, "incomplete catalog")
    checks = []
    for name in list(cards) + ["overlay"]:
        id_ = "slingshot" if name == "overlay" else name
        card = cards[id_]
        source = "lawlesson" if card["IsLaw"] else "classroom"
        path = folder(source+suffix)/(name+".csv")
        data = read(path)
        header = ["实验", "维度", "记录", "参数", "参数值", "时间_T"]
        header += [q+"_"+u for q, u in zip(card["Quantities"], card["Units"], strict=True)]
        multiple = name == "overlay"
        require(len(data) == (1027 if multiple else 514) and data[0] == header, name+" columns or length")
        for series, choice in enumerate([1, 0] if multiple else [0]):
            planar = id_ not in ("eight", "solar")
            expected = states[id_, choice, planar]
            block = data[series*513+1:series*513+514]
            labels = [card["Title"], "2D" if planar else "3D", "本次" if series == 0 else "上次", card["Parameter"]]
            differences = [0., 0., 0.]
            for i, (row, point) in enumerate(zip(block, expected, strict=True)):
                require(len(row) == 9 and row[:4] == labels and number(row[4]) == card["Values"][choice],
                        f"{name} row {i} metadata")
                require(number(row[5]) == point["Time"], f"{name} time {i}")
                for q, field in enumerate("ABC"):
                    difference = abs(number(row[6+q]) - point[field])
                    differences[q] = max(differences[q], difference)
                    # Manual pointer locations in the brush task allow tiny pixel-rounding changes.
                    require(difference <= (1e-5 if id_ == "brush" else 1e-12), f"{name} {field} at row {i}")
            checks.append(dict(file=path.name, data=labels[2], choice=choice, rows=len(block), maxAbsolute=differences))
    curve = force_table(read(folder("laws"+suffix)/"samples.csv"))
    return dict(checks=checks, rows=sum(r["rows"] for r in checks), curve=curve)


def audit(file, folder):
    catalog = json.loads(file.read_text(encoding="utf-8-sig"))
    return dict(passed=True, normal=verify(folder, catalog), small=verify(folder, catalog, "-small"))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--catalog", type=Path, default=Path("artifacts/evidence/lab-catalog.json"))
    parser.add_argument("--results", type=Path, default=Path("results"))
    parser.add_argument("--report", type=Path)
    args = parser.parse_args()
    result = audit(args.catalog, lambda x: args.results/x)
    output = json.dumps(result, ensure_ascii=False, indent=2, allow_nan=False)
    if args.report:
        args.report.write_text(output, encoding="utf-8")
    print("Matched", result["normal"]["rows"]+result["small"]["rows"], "UI rows and two drawn laws")
