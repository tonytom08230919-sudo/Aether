"""Verify direct orbits across processor profiles. No third-party modules."""
from pathlib import Path
from hashlib import sha256
from math import fsum, hypot, isfinite
from statistics import median_low
from struct import iter_unpack, unpack_from
import argparse
import json

PROFILES = ("native", "single", "compact", "narrow", "scalar")
CASES = [(129, 3, 64), (257, 2, 64), (641, 3, 64), (2048, 3, 48), (6000, 2, 24), (6000, 3, 24)]


def need(ok, text):
    if not ok:
        raise ValueError(text)


def reference(blob, row):
    n = row["count"]
    mass = unpack_from("<%dd" % n, blob)
    state = list(iter_unpack("<6d", blob[8*n:]))
    need(len(state) == n and all(m > 0 and isfinite(m) for m in mass), "invalid state")
    positions = [(x,y,z,m) for (x,y,z,*_),m in zip(state,mass)]
    energy = fsum(m*hypot(*q[3:])**2 for m,q in zip(mass,state)) / 2
    g, r0, eps = row["g"], row["r0"], row["epsilon"]
    # hypot avoids unnecessary intermediate underflow/overflow. fsum retains
    # small terms discarded by an ordinary vector or scalar reduction.
    def terms():
        for i,(x,y,z,a) in enumerate(positions):
            for j in range(i):
                u,v,w,b = positions[j]
                r = hypot(u-x,v-y,w-z,eps)
                yield a*b*g*(r-r0)/(r*r0)
    return fsum(terms()), energy


def audit(folder):
    evidence = {key:json.loads((folder/(key+".json")).read_text(encoding="utf-8-sig")) for key in PROFILES}
    control = evidence["native"]
    assembly = control["assembly"]
    profiles, cases = [], []
    for name, data in evidence.items():
        bits = data["bits"]
        need(data["profile"] == name and data["assembly"] == assembly and
             data["cores"] == (1 if name=="single" else 4), "wrong process "+name)
        need(bits in (0,128,256,512) and bits <= control["bits"] and
             (name!="single" or bits==control["bits"]) and (name!="compact" or bits<=256) and
             (name!="narrow" or bits<=128) and (name!="scalar" or bits==0), "wrong hardware path "+name)
        need([(t["count"],t["dim"],t["steps"]) for t in data["records"]] == CASES, "incomplete run")
        profiles.append(dict(name=name,bits=bits,cores=data["cores"]))
    for i,row in enumerate(control["records"]):
        n,dim,steps = CASES[i]
        expected = (.71,2.4,0) if n==129 else (-.42,.67,.018) if n==257 else (1,1,.018)
        need(row["seed"]==42 and row["h"]==(1/1024 if n<=512 else 1/512)
             and (row["g"],row["r0"],row["epsilon"])==expected, "changed system")
        ms = {}
        for name,data in evidence.items():
            test = data["records"][i]
            for field in row:
                if field not in ("samples","median"):
                    need(test[field] == row[field], f"{name} {n} {dim}d {field}")
            times = test["samples"]
            need(len(times) == steps-4 and all(0<t<100000 for t in times) and test["median"] == median_low(times),
                 "invalid timing")
            ms[name] = test["median"]
        file = f"state-{dim}d-{n}.bin"
        blob = (folder/file).read_bytes()
        need(file == row["file"] and len(blob)==56*n and sha256(blob).hexdigest()==row["state"], file)
        potential, kinetic = reference(blob,row)
        delta = abs(potential-row["potential"])+abs(kinetic-row["kinetic"])
        scale = abs(potential)+kinetic
        need(scale>0 and delta/scale < 5e-13, "independent energy "+file)
        cases.append(dict(n=n,dim=dim,steps=steps,events=row["events"],milliseconds=ms,
                          state=row["state"],path=row["path"],potential=potential,kinetic=kinetic,
                          observedPotential=row["potential"],observedKinetic=row["kinetic"],
                          relative=delta/scale,integrationDrift=abs(kinetic+potential-row["energy0"])/scale))
    return dict(passed=True,assembly=assembly,profiles=profiles,cases=cases,
                maxRelative=max(c["relative"] for c in cases),
                states=sum(c["n"]*c["steps"] for c in cases))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("folder",type=Path,nargs="?",default=Path("direct"))
    parser.add_argument("--report",type=Path)
    args = parser.parse_args()
    result = audit(args.folder)
    if args.report:
        args.report.write_text(json.dumps(result,indent=2)+"\n",encoding="utf-8")
    print("PASS",result["states"],"body steps per profile, maximum energy readout error",result["maxRelative"])
