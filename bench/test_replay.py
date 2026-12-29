"""Regression checks for the standalone checker, using a copy of the C# export."""
import argparse
import json
from pathlib import Path
import sys
import tempfile

sys.path.insert(0, str(Path(__file__).resolve().parent))
from replay import check, formula


def run(source, mixed=None):
    # One group through its first segment keeps deliberate failures cheap.
    manifest = json.loads((source/"replay.json").read_text(encoding="utf-8"))
    segment = manifest["Segments"][0]
    group = segment["Seed"][0]["Name"]
    segment["Seed"] = segment["Seed"][:1]
    segment["Differences"] = segment["Differences"][:1]
    manifest.update(Segments=[segment], LastTime=segment["LastTime"],
                    CommonSteps=segment["LastStep"]-segment["FirstStep"])
    files = {}
    for name in ["observations.csv", "peri.csv", "work.csv"]:
        lines = (source/name).read_text(encoding="utf-8-sig").splitlines(keepends=True)
        subset = [line for line in lines[1:] if line.startswith(f"0,{group},")]
        files[name] = lines[0]+"".join(subset)
        if name == "observations.csv":
            manifest["Rows"] = len(subset)
    files["replay.json"] = json.dumps(manifest)
    rejected = []
    with tempfile.TemporaryDirectory(prefix="aether-replay-") as temp:
        folder = Path(temp)
        for name, text in files.items():
            (folder/name).write_text(text, encoding="utf-8")
        check(folder)

        def reject(name, changed, expected):
            path = folder/name
            path.write_text(changed, encoding="utf-8")
            try:
                check(folder)
            except ValueError as exc:
                if expected not in str(exc):
                    raise
                rejected.append(str(exc))
            else:
                raise AssertionError(f"Failed to reject {expected}")
            finally:
                path.write_text(files[name], encoding="utf-8")

        table = "observations.csv"
        rows = files[table].splitlines(keepends=True)
        reject(table, files[table].replace(",x_L,", ",y_L,", 1), "CSV header")
        reject(table, "".join(rows[:-1]), "missing row")
        reject(table, files[table]+rows[-1], "extra rows")
        for field, value in (("x_L", "123.45"), ("vx_L_T", "nan"), ("source_id", "75")):
            cells = rows[1].split(",")
            cells[rows[0].split(",").index(field)] = value
            reject(table, rows[0]+",".join(cells)+"".join(rows[2:]), field)
        reject("peri.csv", files["peri.csv"]+f"0,{group},0,0,0,0,0\n", "extra rows")
        segment["Differences"][0]["Position"] += 1
        reject("replay.json", json.dumps(manifest), "half-step Position")
        segment["Differences"][0]["Position"] -= 1
        law = segment["Seed"][0]["Law"]
        law["Formula"] = "r.__class__"
        reject("replay.json", json.dumps(manifest), "unsupported formula syntax")
        law["Formula"] = "unknown(r)"
        reject("replay.json", json.dumps(manifest), "unsupported formula term")
        law["Formula"] = ""
        law["Pairs"] = [dict(A=1,B=1,Factor=1)]
        reject("replay.json", json.dumps(manifest), "invalid pair links")
        law["Pairs"] = []
        law["Extras"] = [dict(Id=-1)]
        reject("replay.json", json.dumps(manifest), "invalid drive target")
        law["Extras"] = []
        law["CurveDomain"] = 0
        reject("replay.json", json.dumps(manifest), "invalid law domain")
        if mixed is not None:
            files = {name: (mixed/name).read_text(encoding="utf-8-sig") for name in files}
            for name, contents in files.items():
                (folder/name).write_text(contents, encoding="utf-8")
            check(folder)
            work = files["work.csv"].splitlines(keepends=True)
            reject("work.csv", "".join(work[:-1]), "missing row")
            reject("work.csv", "".join(work)+work[-1], "extra rows")
            for key in ["mechanical", "change", "dissipated", "work", "residual", "drag_power", "drive_power"]:
                row = work[1].strip().split(",")
                row[work[0].strip().split(",").index(key)] = "1234"
                reject("work.csv", work[0]+",".join(row)+"\n"+"".join(work[2:]), key)
            changed = json.loads(files["replay.json"])
            wh = changed["Segments"][0]["Seed"][1]
            wh["Orbit"]["Work"]["Dissipated"] = -1
            reject("replay.json", json.dumps(changed), "invalid mechanical energy log")
            data = files["observations.csv"].splitlines(keepends=True)
            row = data[1].split(",")
            row[data[0].split(",").index("energy_error")] = "0"
            reject(table, data[0]+",".join(row)+"".join(data[2:]), "unavailable values must be empty")
            changed = json.loads(files["replay.json"])
            changed["Segments"][0]["Seed"][0]["Law"]["Formula"] = "1"
            reject("replay.json", json.dumps(changed), "expected")
    f, uses_speed = formula("01+1e-02-2^3^2+v")
    if not uses_speed or abs(f([0,0,0,1,0,1,2,1,0,0]) + 509.99) > 1e-12:
        raise AssertionError("operator and decimal equivalence")
    return {"passed": True, "rejected": rejected}


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("folder", type=Path)
    parser.add_argument("--report", type=Path)
    parser.add_argument("--mixed", type=Path)
    args = parser.parse_args()
    result = run(args.folder, args.mixed)
    if args.report:
        args.report.write_text(json.dumps(result, indent=2), encoding="utf-8")
    print(f"Independent replay correctly rejected {len(result['rejected'])} malformed exports.")
