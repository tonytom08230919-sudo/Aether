"""Build a portable, offline experiment reader from the published solver's samples."""
import argparse
import hashlib
import json
from pathlib import Path
import re

HERE = Path(__file__).resolve().parent
ROOT = HERE.parent


def compact(value):
    return json.dumps(value, allow_nan=False, ensure_ascii=False, separators=(",", ":")).replace("<", r"\u003c")


def glossary():
    source = (ROOT / "engine/Parameters.cs").read_text(encoding="utf-8")
    groups = json.loads(re.search(r"Topics=(\[.*?\]);", source).group(1))
    terms = [json.loads("[" + line + "]") for line in re.findall(r"^\s*new\((\d+,.*)\),?\s*$", source, re.M)]
    keys = [k for t in terms for k in t[1].split()]
    if len(groups) != 13 or len(terms) != 106 or len(keys) != len(set(keys)):
        raise ValueError("Incomplete parameters")
    if set(range(len(groups))) != {t[0] for t in terms} or not all(len(t) == 6 and all(t[1:]) for t in terms):
        raise ValueError("Incomplete parameter examples")
    return groups, terms


def prepare(base):
    def load(file):
        return json.loads((base / (file+".json")).read_text(encoding="utf-8-sig"))
    ref = load("lab-reference")
    lab = load("lab-catalog")
    law = load("force-review")
    groups, terms = glossary()
    if not ref["passed"] or len(ref["runs"]) != len(lab["runs"]) or len(ref["runs"]) != 84:
        raise ValueError("The classroom reference must be complete")
    guides = [c["Guide"] for c in lab["cards"]]
    if len(guides) != 14 or not all(len(g["Meanings"]) == 3 and len(g["Answers"]) == 2
                                   and g["Correct"] in (0, 1) and g["Explanation"] for g in guides):
        raise ValueError("Missing reading guide")
    series = {}
    for trial, check in zip(lab["runs"], ref["runs"], strict=True):
        identity = trial["Id"], trial["choice"], trial["planar"]
        if identity != (check["id"], check["choice"], check["planar"]):
            raise ValueError("Reference order")
        key = "%s-%s-%d" % (identity[0], identity[1], 2 if identity[2] else 3)
        points = [[p[k] for k in ("Time", "A", "B", "C")] for p in trial["points"]]
        paths = trial["paths"]
        if not all(row[0] == point[0] for row, point in zip(paths[::4 if trial["Id"] == "resonance" else 1], points, strict=True)):
            raise ValueError("Time cursor does not align")
        # Positions are for the interactive diagram only. Export and all
        # numerical comparisons retain the original float64 observations.
        bodies = [[g["Name"], i, b["Name"], b["Color"], b["Mass"], b["Mode"]]
                  for g in trial["seed"] for i, b in enumerate(g["Bodies"])]
        if any(len(row) != 1 + 3 * len(bodies) for row in paths):
            raise ValueError("Missing body coordinates")
        series[key] = dict(dt=trial["dt"], steps=trial["Target"], points=points,
                           reference=check["reference"], maximum=check["observedMax"], errors=check["state"],
                           note=trial["conclusion"], frame=trial["Frame"], bodies=bodies,
                           paths=[[round(v, 9) for v in row[1:]] for row in paths])
    if len(series) != 84:
        raise ValueError("Missing example")
    detail = {k: v for k, v in ref.items() if k != "runs"}
    return dict(cards=lab["cards"], series=series, groups=groups, terms=terms, summary=detail, law=law)


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def render(data, path, report=None):
    title = "课堂手册" if report is None else "第四阶段验收报告"
    template = (HERE / "Study4.html").read_text(encoding="utf-8")
    script = (HERE / "Study4.js").read_text(encoding="utf-8")
    supplement = "" if report is None else (HERE / "Review4.inc").read_text(encoding="utf-8")
    output = (template.replace("@@TITLE@@", title)
              .replace("<!--EXTRA-->", supplement)
              .replace("/*SCRIPT*/", script)
              .replace("/*REPORT*/", compact(report))
              .replace("/*DATA*/", compact(data)))
    path.write_text(output, encoding="utf-8", newline="\n")
    result = dict(file=path.name, bytes=path.stat().st_size, sha256=digest(path), cards=len(data["cards"]),
                  definitions=sum(len(c["Guide"]["Meanings"]) for c in data["cards"]),
                  terms=len(data["terms"]), runs=len(data["series"]), readings=data["summary"]["readings"])
    print(result)
    return result


if __name__ == "__main__":
    args = argparse.ArgumentParser(description=__doc__)
    args.add_argument("folder", type=Path)
    base = args.parse_args().folder
    proof = render(prepare(base), base / "实验手册.html")
    (base / "handbook.json").write_text(compact(proof), encoding="utf-8")
