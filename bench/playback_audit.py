"""Offline, standard library verification of Aether's two 0.6 examples and UI cursor.

Supply a trusted copy of the companion collision_audit.py from the same source
archive. No engine components are loaded. The optional chart data contains the
independently reconstructed state at every full step of the merging experiment.
"""
import argparse
import copy
import hashlib
import json
import math
from pathlib import Path
import runpy
from types import SimpleNamespace

model = SimpleNamespace(**runpy.run_path(str(Path(__file__).with_name('collision_audit.py'))))
need, xyz, H = model.require, model.xyz, model.H
TOLERANCE = 2e-10


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def single(doc, scene, steps):
    need(doc["Scenario"] == scene and doc["Format"] == 5 and doc["Model"] == "power-vv2", "wrong example")
    t = doc["Now"]
    need(not doc["Branches"] and t["Line"] == 1 and t["ParentLine"] == 0 and doc["NextLine"] == 2,
         "unexpected parallel line")
    need(not t.get("Trial") and len(t["Worlds"]) == 1 and doc["Active"] == 0 and doc["Card"]["Timelines"] == 1,
         "unexpected group")
    w = t["Worlds"][0]
    need(w["Steps"] == steps and w["Time"] == steps * H and
         [f["Time"] for f in t["Frames"]] == [k*H for k in range(0, steps+1, 128)], "altered clock")
    for g in [w, *(f["Worlds"][0] for f in t["Frames"])]:
        law = g["Law"]
        need(g["Dt"] == H and not g["Tree"] and law["P"] == 2 and law["G"] == 1 and
             all(law[k] == 0 for k in ("Soft", "Drag", "Wave", "Range", "RepelRadius")) and
             not any(law[k] for k in ("SignedPairs", "Formula", "Curve", "Extras", "Pairs")) and
             xyz(law["Field"]) == model.ZERO, "wrong solver")
    return t, w, t["Frames"][0]["Worlds"][0]["Bodies"]


def compare(group, reference):
    step = group["Steps"]
    need(group["Time"] == step*H and step in reference, "clock mismatch")
    bodies = group["Bodies"]
    truth = reference[step]
    need(len(bodies) == len(truth), "body count mismatch")
    worst = 0.
    for b, expected in zip(bodies, truth):
        need(b["Id"] == expected.id and abs(b["Mass"]-expected.m) < 1e-14 and
             abs(b["Radius"]-expected.r) < 1e-14, "object properties")
        worst = max(worst, math.dist(xyz(b["R"]), expected.x), math.dist(xyz(b["U"]), expected.v))
    need(worst < TOLERANCE, "dynamical state mismatch")
    return worst


def merger(doc, cursor, chart=None):
    t, w, seed = single(doc, "impact", 1280)
    point, card = doc["Cursor"], doc["Card"]
    need(point == dict(Step=cursor, Time=cursor*H, Edit=-1, Event=-1, Group=0, Before=False)
         and card["Step"] == cursor and card["Time"] == cursor*H and card["Bodies"] == 3 and
         card["EndStep"] == 1280 and card["Planar"] and not t["BeforeEdits"], "incorrect resume point")
    need(w["Planar"] and w["Contact"] == 4 and len(t["BeforeImpacts"]) == 1 and
         t["BeforeImpacts"][0]["Worlds"][0]["Steps"] == 646, "incorrect impact anchor")
    need([(b["Id"],b["Mass"],b["Radius"]) for b in seed] ==
         [(1,.24,.092),(2,.00065,.083),(3,.00034,.069)], "wrong initial spheres")
    states, near, hits, _ = model.integrate([model.Sphere.read(b) for b in seed], False)
    need(len(hits)==1 and hits[0]["step"] == 647 and near[0][2] == 463, "wrong contact sequence")
    events = w["Events"]
    need([(e["Kind"],e["Step"],e["A"],e["B"]) for e in events] ==
         [("近遇",463,2,3), ("合并",647,2,3)], "wrong event labels")
    clock_error = max(abs(events[0]["Time"]-near[0][3]), abs(events[1]["Time"]-hits[0]["time"]))
    need(clock_error < TOLERANCE, "shifted event")
    worst = max(compare(g, states) for g in [w, *(f["Worlds"][0] for f in t["Frames"]+t["BeforeImpacts"])])
    if chart is not None:
        chart["frames"] = [[[round(b.x[0],9),round(b.x[1],9),round(b.r,9)] for b in states[k]] for k in range(1281)]
    return dict(step=cursor, end=1280, branches=0, contact=hits[0]["step"], time=hits[0]["time"],
                clockError=clock_error, maximum=worst, checkpoints=len(t["Frames"])+1,
                cursorPositions=[b.x for b in states[cursor]])


def pair(doc, chart=None):
    t, w, seed = single(doc, "haven", 2300)
    need(doc.get("Cursor") is None and doc["Card"].get("Step") is None and doc["View"]["Selected"] == 4
         and not w["Planar"] and len(seed) == 5 and len(t["BeforeEdits"]) == 1, "wrong pair setup")
    for g in [w, *(f["Worlds"][0] for f in t["Frames"])]:
        need(g["Watch"] == {"Origin":3, "Target":4} and g["Orbit"]["Source"] == 3 and
             g["Orbit"]["Target"] == 4, "unexpected observer")
    state = [model.Sphere.read(b) for b in seed]
    need([b.id for b in state] == [1,2,3,4,5], "bodies reordered")
    truth = {}
    samples = []
    for k in range(2301):
        if k%128==0 or k==2300:
            truth[k] = copy.deepcopy(state)
        if k%12 == 0:
            a,b = state[2:4]
            samples.append((k, model.sub(b.x, a.x), model.sub(b.v, a.v)))
        if k!=2300:
            model.kick(state)
            for b in state:
                b.x = model.add(b.x,model.scale(b.v,H))
            model.kick(state)
    worst = max(compare(g,truth) for g in [w, *(f["Worlds"][0] for f in t["Frames"])])
    series = w["Orbit"]["Series"]
    need(len(series)==len(samples)==192, "missing observations")
    error = 0.
    for raw,(step,r,v) in zip(series,samples):
        need(raw["Time"]==step*H and raw["Step"]==H, "incorrect sampling clock")
        error=max(error,math.dist(r,xyz(raw["R"])),math.dist(v,xyz(raw["U"])))
    need(error < TOLERANCE, "relative displacement or velocity mismatch")
    if chart is not None:
        chart["pair"] = [[step,round(math.hypot(*r),10),round(math.hypot(*v),10)] for step,r,v in samples]
    return dict(step=2300, origin=3, target=4, samples=len(series), maximum=worst, vectorError=error)


def negative(impact, observer):
    failures=[]
    def reject(name, doc, test, change):
        bad=copy.deepcopy(doc)
        change(bad)
        try:
            test(bad)
        except ValueError:
            failures.append(name)
        else:
            raise ValueError("alteration not rejected: "+name)
    def check(d):
        merger(d,400)
    reject("step",impact,check,lambda d:d["Cursor"].update(Step=401))
    reject("time",impact,check,lambda d:d["Cursor"].update(Time=.5))
    reject("new branch",impact,check,lambda d:d["Branches"].append(d["Now"]))
    reject("shelf",impact,check,lambda d:d["Card"].update(Bodies=2))
    reject("endpoint",impact,check,lambda d:d["Now"]["Worlds"][0]["Bodies"][1]["U"].update(Y=.4))
    reject("contact",impact,check,lambda d:d["Now"]["Worlds"][0]["Events"][1].update(Step=646))
    reject("observer",observer,pair,lambda d:d["Now"]["Worlds"][0]["Watch"].update(Target=2))
    reject("anchor",observer,pair,lambda d:d["Now"]["Frames"][4]["Worlds"][0]["Watch"].update(Origin=1))
    reject("relative displacement",observer,pair,lambda d:d["Now"]["Worlds"][0]["Orbit"]["Series"][7]["R"].update(X=0))
    reject("relative velocity",observer,pair,lambda d:d["Now"]["Worlds"][0]["Orbit"]["Series"][80]["U"].update(Z=1))
    return failures


def audit(folder, saved, chart=None):
    start, targets = folder/"时间轴 · 合并前回放.aether", folder/"天体观测 · 任意配对.aether"
    impact, observer=model.load(start),model.load(targets)
    ui=model.load(saved)
    step=ui["Cursor"]["Step"]
    need(421<=step<=423, "UI drag did not release at 33 percent")
    result=dict(passed=True, tolerance=TOLERANCE,
                sha256={p.name:digest(p) for p in [start,targets,saved]},
                sample=merger(impact,400,chart), saved=merger(ui,step), pair=pair(observer,chart),
                negative=negative(impact,observer))
    need(ui["Now"]==impact["Now"], "saving at a different position changed the original recording")
    return result


if __name__ == "__main__":
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("examples",type=Path)
    parser.add_argument("cursor",type=Path)
    parser.add_argument("--report",type=Path)
    parser.add_argument("--chart",type=Path)
    args=parser.parse_args()
    chart={}
    data=audit(args.examples,args.cursor,chart if args.chart else None)
    if args.report:
        args.report.write_text(json.dumps(data,indent=2,allow_nan=False)+"\n",encoding="utf-8")
    if args.chart:
        args.chart.write_text(json.dumps(chart,separators=(',',':'),allow_nan=False),encoding="utf-8")
    print("PASS two unbranched cursors, 1280 steps, 192 independent pair observations,",len(data["negative"]),"negative cases")
