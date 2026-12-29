"""Check local archives, then independently replay the contents of the evidence pack."""
import argparse
import hashlib
import json
import math
import os
from pathlib import Path, PurePosixPath
import subprocess
import sys
import tempfile
from zipfile import ZipFile

ROOT = Path(__file__).resolve().parents[1]
DIST = ROOT / "dist"
WIN = DIST / "Aether-v050"


def verify(test, message):
    if not test:
        raise ValueError(message)


def digest(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def contents(archive, paths, base):
    expected = {"Aether/" + p.relative_to(base).as_posix(): p for p in paths}
    verify(set(archive.namelist()) == set(expected),
           "file inventory differs " + str(set(archive.namelist()) ^ set(expected)))
    for key, path in expected.items():
        verify(hashlib.sha256(archive.read(key)).hexdigest() == digest(path), "changed file " + str(path))
    return len(expected)


def source():
    for name in ("global.json", ".gitignore", ".gitattributes", "NuGet.Config", "Directory.Build.props", "README.md"):
        yield ROOT / name
    for sub in ["core", "engine", "scripts", "docs", "checks", "bench"]:
        for file in (ROOT / sub).rglob("*"):
            if (file.is_file() and not ({".godot", "bin", "obj", "__pycache__", ".vs"} & set(file.parts))
                    and file.suffix.lower() not in {".user", ".log", ".tmp", ".bak"}):
                yield file


def test_files(z, results, logs):
    manifest = json.loads(z.read("Review/manifest.json").decode("utf-8"))
    verify({"Review/"+key for key in manifest} | {"Review/manifest.json"} == set(z.namelist()), "evidence inventory")
    for key, value in manifest.items():
        verify(hashlib.sha256(z.read("Review/"+key)).hexdigest() == value, "tampered evidence: "+key)
    results["manifest"] = len(manifest)
    verify(z.read("Review/SecondDevice.ps1") == (ROOT/"scripts/SecondDevice.ps1").read_bytes(), "device check")
    verify(z.read("Review/复核步骤.txt") == (ROOT/"docs/复核步骤.txt").read_bytes(), "review instructions")
    verify(z.read("Review/return_audit.py") == (ROOT/"bench/return_audit.py").read_bytes(), "return check")
    returned, = (ROOT/"artifacts/evidence/stage5-final-solution-reopen/data/Universes").glob("*.aether")
    verify(z.read("Review/return.aether") == returned.read_bytes(), "returned project")
    for name in ("replay.py", "collision_audit.py", "solution_audit.py", "快速开始.txt", "实验手册.html"):
        verify(z.read("Review/"+name) == (WIN/name).read_bytes(), "wrong review file "+name)
    for name in ("reference.py", "encounter_reference.py", "test_replay.py", "laboratory_reference.py",
                 "classroom_csv.py", "frame_audit.py", "brush_audit.py", "requirements.txt", "scale_frames.py",
                 "scale_audit.py", "horizon_audit.py", "angle_audit.py", "media_audit.py", "transfer_audit.py", "direct_audit.py"):
        verify(z.read("Review/"+name) == (ROOT/"bench"/name).read_bytes(), "different reference "+name)
    verify(z.read("Review/验收报告.html") == (DIST/"Aether-v050-验收报告.html").read_bytes(), "different report")
    for name, original in [
        ("problem", WIN/"Examples/穿过光环 · 空白题目.aether"),
        ("solution", WIN/"Examples/穿过光环 · 两次尝试.aether"),
        ("shared", ROOT/"artifacts/evidence/stage5-final-sharing/accepted.aether"),
        ("question", ROOT/"artifacts/evidence/stage5-final-sharing/question.aether"),
        ("example", WIN/"Examples/相遇与合并 · 双时间线.aether"),
        ("laws", WIN/"Examples/定律对照 · 四组同初态.aether"),
        ("accepted", ROOT/"artifacts/evidence/stage5-final-history/accepted.aether"),
        ("lesson", ROOT/"artifacts/evidence/stage5-final-lawlesson/accepted.aether")]:
        verify(z.read("Review/"+name+".aether") == original.read_bytes(), "wrong project "+name)
    results["replays"] = []
    with tempfile.TemporaryDirectory(dir=ROOT/".cache", prefix="audit-") as folder:
        z.extractall(folder)
        path = Path(folder)/"Review"
        def execute(script, *args, isolated=True, env=None):
            command = [sys.executable] + (["-I"] if isolated else []) + ["-X", "utf8", "-B", script, *map(str, args)]
            output = subprocess.run(command, cwd=path, capture_output=True, encoding="utf-8", env=env)
            if output.returncode:
                raise RuntimeError(f"{script}: {output.stdout[-500:]} {output.stderr[-1500:]}")
            return output.stdout
        def check(path, original):
            data = json.loads(path.read_text(encoding="utf-8-sig"))
            verify(data["passed"] and data == json.loads(original.read_text(encoding="utf-8-sig")), "rerun mismatch: "+str(path))
            return data
        for trial, report in [("double","interval/independent"), ("triple","core/interval-review"),
                              ("demo","labclip/independent"), ("law","core/law-replay"), ("mixed","core/mixed-replay")]:
            proof = logs/(trial+".json")
            execute("replay.py", trial, "--report", proof)
            data = check(proof, path/"results"/(report+".json"))
            results["replays"].append([trial, data["observations"], data["periapses"], data["work_rows"], data["half_step_checks"]])
        negative = logs/"interval-negative.json"
        execute("test_replay.py", "triple", "--mixed", "mixed", "--report", negative, isolated=False)
        data = check(negative, path/"results/core/interval-negative.json")
        verify(len(data["rejected"]) == 25, "negative replay tests")
        results["replays"].append(["test_replay.py", "25 cases rejected"])
        for name in ("example", "accepted"):
            report = logs/(name+".json")
            execute("collision_audit.py", name+".aether", "--negative", "--report", report)
            data = json.loads(report.read_text(encoding="utf-8-sig"))
            verify(data["passed"] and len(data["rejected"]) == 8, "encounter "+name)
            results["replays"].append([name, data["merge"]["time"], data["alternateSurfaceGap"]])
        for sample, blank, origin in (("solution", "problem", "core/solution-review"), ("shared", "question", "sharing/independent")):
            out = logs/(sample+"-audit.json")
            execute("solution_audit.py", sample+".aether", "--question", blank+".aether", "--negative", "--report", out)
            record = check(out, path/"results"/(origin+".json"))
            verify(len(record["negative"]) == 8 and record["blankVerified"] and record["attempts"][-1]["stop"] == 2217,
                   "challenge "+sample)
            results["replays"].append([sample, len(record["attempts"]), record["attempts"][-1]["stop"]])
        out = logs/"returned-challenge-rerun.json"
        execute("return_audit.py", "--report", out)
        proof = check(out, path/"results/delivery/returned-challenge.json")
        verify(proof["timelines"] == 6 and proof["advanced"] == 72 and
               proof["replayed"] == [2217, 2217] and len(proof["rejected"]) == 6, "edited trial and replay")
        results["replays"].append(["return_audit.py", proof["timelines"], proof["maxError"]])
        for n in (1,2,3):
            file = "scale-frames" + (f"-{n}" if n>1 else "") + ".json"
            out = logs/("rerun-"+file)
            execute("scale_frames.py", f"results/stress-{n}", f"results/artperf-{n}", "--report", out)
            record = check(out, path/"results/delivery"/file)
            verify(len(record["systems"]) == 13 and len(record["art"]) == 6, "incomplete rate survey")
            results["replays"].append([file, record["frames"], record["steps"], record["meetsTarget"]])
        transferred = logs/"returned.json"
        execute("transfer_audit.py", "--report", transferred)
        data = check(transferred, path/"results/transfer/result.json")
        verify(data["assembly"] == digest(WIN/"data_Aether_windows_x86_64/Aether.Physics.dll")
               and data["narrow"]["step"] > 2217 and len(data["checks"]) == 4, "return verification")
        results["replays"].append(["transfer_audit.py", data["narrow"]["step"]])
        direct = logs/"direct-check.json"
        execute("direct_audit.py", "--report", direct)
        data = check(direct, path/"direct/result.json")
        verify(data["assembly"] == digest(WIN/"data_Aether_windows_x86_64/Aether.Physics.dll") and
               data["states"] == 452032 and data["maxRelative"] < 5e-13, "direct gravity processor audit")
        results["replays"].append(["direct_audit.py",data["states"],data["maxRelative"]])
        if (path/"change").is_dir():
            verify((path/"direct_change.py").read_bytes() == (ROOT/"bench/direct_change.py").read_bytes(),
                   "comparison script")
            changed = logs/"change-check.json"
            execute("direct_change.py", "--report", changed)
            comparison = check(changed, path/"change/result.json")
            verify(comparison["current"] == data["assembly"] and len(comparison["cases"]) == 6,
                   "solver identity or comparisons")
            results["replays"].append(["direct_change.py",comparison["cases"][-1]["factor"]])
        brush = logs/"brush-check.json"
        execute("brush_audit.py", "--report", brush)
        data = check(brush, path/"results/delivery/brush-check.json")
        verify(data["samples"]==1539 and data["maxAbsolute"] < 1e-12, "hand-drawn trajectories")
        results["replays"].append(["brush_audit.py", data["samples"], data["maxAbsolute"]])
        extracted = json.loads((path/"results/unpacked/result.json").read_text(encoding="utf-8-sig"))
        verify(extracted["binary"] == digest(DIST/"Aether-v050-Windows-x64.zip") and
               extracted["source"] == digest(DIST/"Aether-v050-Windows-x64-source.zip") and
               extracted["passed"] and extracted["rebuilt"], "review references previous ZIPs")
        results["archiveTests"] = sum(x["count"] for x in extracted["ui"].values())
        sample = path/"results/local-retest"
        metrics = json.loads((path/"results/delivery/metrics.json").read_text(encoding="utf-8-sig"))
        verify(sample.is_dir() == ("localRetest" in metrics), "missing local retest files")
        if sample.is_dir():
            record = check_device_files(sample, path/"shared.aether", extracted["binary"], logs/"local-retest-frames.json")
            device = json.loads((sample/"device.json").read_text(encoding="utf-8-sig"))
            verify(record["scenes"] == 19 and device == metrics["localRetest"], "local example mismatch")
            results["localRetest"] = record
            results["replays"].append(["local-retest", record["scenes"], record["frames"], record["steps"]])
        timing = logs/"frame-check.json"
        execute("frame_audit.py", "--report", timing)
        data = check(timing, path/"results/delivery/frame-check.json")
        verify(len(data["accepted"]) == 6 and len(data["rejected"]) == 7, "incomplete frame checks")
        results["replays"].append(["frame_audit.py", "6 sequences, 7 altered records rejected"])
        csv = logs/"ui-csv.json"
        execute("classroom_csv.py", "--report", csv)
        data = check(csv, path/"results/delivery/classroom-csv.json")
        results["replays"].append(["classroom_csv.py",data["normal"]["rows"]+data["small"]["rows"]])
        science = ROOT/".tools/science"
        verify((science/"scipy").is_dir(), "NumPy and SciPy needed for complete release verification")
        env = dict(os.environ, PYTHONPATH=str(science), PYTHONNOUSERSITE="1", OMP_NUM_THREADS="1", OPENBLAS_NUM_THREADS="1")
        for script, args, original in [("scale_audit.py", ["scale"], "scale/validated.json"),
                                        ("horizon_audit.py", ["horizon", "scale", "--report"], "horizon/result.json"),
                                        ("angle_audit.py", ["openings", "horizon", "--report"], "openings/result.json")]:
            out = logs/(script.removesuffix(".py")+".json")
            execute(script, *args, out, isolated=False, env=env)
            check(out, path/original)
            results["replays"].append([script, "positions and velocities match"])
        encoder, = (science/"imageio_ffmpeg/binaries").glob("ffmpeg-win-x86_64*.exe")
        for key, name, resolution, frames in [("orbitloop","环绕壁纸","3840x2160",720), ("artclip","演示","1920x1080",2700)]:
            out = logs/("rerun-"+key+".json")
            extra = ["--loop"] if key=="orbitloop" else []
            execute("media_audit.py", encoder, DIST/("Aether-v050-"+name+".mp4"), resolution, frames, out, *extra,
                    isolated=False, env=env)
            data = json.loads(out.read_text(encoding="utf-8-sig"))
            ref = json.loads((path/"results"/key/"encoded.json").read_text(encoding="utf-8-sig"))
            verify(data["passed"] and {**data, "file":ref["file"]} == ref, "encoded clip "+key)
            results["replays"].append([key, data["frames"], data["unique"]])
        for script, output in [("encounter_reference.py", "encounter-reference.json"), ("reference.py", "convergence.json"),
                               ("laboratory_reference.py", "lab-reference.json")]:
            execute(script, isolated=False, env=env)
            generated = path/"artifacts/evidence"/output
            reference = path/"results/core"/output
            check(generated, reference)
            verify(digest(generated) == digest(reference), "recomputed "+output+" differs")
            results["replays"].append([script, "reference matches"])


def device_audit(label, reports, logs):
    verify(label.startswith("stage5-") and all(c.isalnum() or c in "-_" for c in label), "invalid local device run")
    directory = ROOT/"artifacts/evidence"/label
    binary = reports["Aether-v050-Windows-x64.zip"]
    source = ROOT/"artifacts/evidence/stage5-final-sharing/accepted.aether"
    verify(digest(source) == digest(directory/"from another profile.aether"), "device input changed")
    result = check_device_files(directory, source, binary["sha256"], logs/"device-frames.json")
    result["label"] = label
    binary["localDeviceCheck"] = result
    return result


def check_device_files(directory, source, binary_sha, frame_log):
    read = lambda name: json.loads((directory/name).read_text(encoding="utf-8-sig"))
    device = read("device.json")
    verify(device["passed"] and device["schema"] == "aether-device-v1" and device["binary"] == binary_sha
           and device["project"] == digest(source)
           and device["edited"] == digest(directory/"return.aether"), "different device inputs")
    verify(device["rewind"] == read("restore5/restore.json") and
           read("portability/result.json")["passed"] and read("portability/studio.json")["passed"],
           "missing device results")
    verify(device["benchmark"] == read("scale/review.json")["benchmark"], "device solver results")
    for name in ("restore5", "scale") + (("stress", "artperf") if device["includeFrames"] else ()):
        ui = read(name+"/result.json")
        test = device["tests"][name]
        verify(ui["passed"] and ui["run"] == name and ui["inputIsolated"] and ui["unfocusable"] and
               len(ui["checks"]) == test["checks"] and all(ui[k] == test[k] for k in ("viewport","gpu","renderer")),
               "device isolation or summary "+name)
    sys.path.insert(0, str(ROOT/"bench"))
    from return_audit import audit as returned
    from scale_frames import audit as rates
    proof = returned(source, directory/"return.aether")
    device_sha = digest(directory/"device.json")
    result = dict(summary=device_sha, edited=proof["edited"], maxError=proof["maxError"],
                  solverGap=device["benchmark"]["Gap"], scenes=0)
    if device["includeFrames"]:
        frames = rates(directory/"stress", directory/"artperf")
        for mode, group in (("stress","systems"), ("artperf","art")):
            test = device["tests"][mode]
            raw = read(mode+"/scale.json")
            surface = {k:frames["meta"][k] for k in ("resolution","display","dpi","scale","quality","cores")}
            verify(test["surface"] == surface, "device configuration "+mode)
            for item, actual, row in zip(test["scenes"], frames[group], raw["rows"], strict=True):
                verify(item["scene"] == actual["experiment"] and item["meetsTarget"] == actual["meetsTarget"]
                       and item["peakMiB"] == row["peakMiB"]
                       and all(item[k] == actual[k] for k in ("frames","steps","h","requested"))
                       and all(math.isclose(item[k], actual[k.removesuffix("Ms")], rel_tol=1e-10, abs_tol=1e-11)
                               for k in ("p95Ms","p99Ms","maxMs","actual","seconds","fps")),
                       "device counter mismatch "+item["scene"])
        result.update(scenes=len(frames["systems"])+len(frames["art"]), frames=frames["frames"],
                      steps=frames["steps"], meetsTarget=frames["meetsTarget"], surface=surface)
        frame_log.write_text(json.dumps(frames, indent=2, allow_nan=False), encoding="utf-8")
    return result


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--include-prior", action="store_true", help="also verify archived v010, v020, v030 and v040 digests")
    parser.add_argument("--unpacked", help="match current ZIP digests with a TestUnpacked.ps1 -Rebuild run")
    parser.add_argument("--browser", action="store_true", help="match the offline handbook and report browser checks")
    parser.add_argument("--device", help="SecondDevice.ps1 output folder name under artifacts/evidence")
    parser.add_argument("--label", default="stage5-delivery")
    args = parser.parse_args()
    verify(args.label.startswith("stage5-") and all(c.isalnum() or c in "-_" for c in args.label), "invalid label")
    logs = ROOT/"artifacts/evidence"/args.label
    logs.mkdir(parents=True, exist_ok=True)
    reports = {}
    for version in (["v010", "v020", "v030", "v040", "v050"] if args.include_prior else ["v050"]):
        files = sorted(DIST.glob(f"Aether-{version}*.sha256"))
        verify(files, "no digests for " + version)
        for check in files:
            path = check.with_suffix("")
            actual = digest(path)
            expected, filename = check.read_text(encoding="utf-8-sig").strip().split("  ", 1)
            verify(filename == path.name and actual == expected, str(path))
            report = {"bytes": path.stat().st_size, "sha256": actual}
            if path.suffix == ".zip":
                with ZipFile(path) as z:
                    verify(not z.testzip() and len(set(z.namelist())) == len(z.infolist()), str(path))
                    verify(all(not PurePosixPath(n).is_absolute() and ".." not in PurePosixPath(n).parts
                               and "\\" not in n and ":" not in n for n in z.namelist()), "unexpected entry")
                    report["entries"] = len(z.infolist())
                    if version == "v050" and path.name.endswith("x64.zip"):
                        verify(not any(".pdb" in s.lower() or s.endswith("override.cfg") or "/.cache/" in s for s in z.namelist()),
                               "debug or override in release")
                        report["matched"] = contents(z, (p for p in WIN.rglob("*") if p.is_file()), WIN)
                    if version == "v050" and path.name.endswith("source.zip"):
                        report["matched"] = contents(z, source(), ROOT)
                    if version == "v050" and "壁纸" in path.name:
                        album = DIST/"Aether-v050-壁纸"
                        report["matched"] = contents(z, (p for p in album.rglob("*") if p.is_file()), album)
                        photos = json.loads(z.read("Aether/拍摄参数.json"))
                        hashes = set()
                        for item in photos:
                            for plate in item["files"].values():
                                computed = hashlib.sha256(z.read("Aether/"+plate["path"])).hexdigest()
                                verify(computed == plate["sha256"], plate["path"])
                                hashes.add(computed)
                        verify(len(photos)==6 and len(hashes)==18 and report["matched"]==20, "missing gallery export")
                    if version == "v050" and "macOS" in path.name:
                        for name in ["Portability/continuation.aether", "Portability/reference.json",
                                     "Examples/四宇宙 · 百周期.aether", "Examples/区间复算 · 三段.aether",
                                     "Examples/相遇与合并 · 双时间线.aether", "Examples/定律对照 · 四组同初态.aether",
                                     "Examples/穿过光环 · 空白题目.aether", "Examples/穿过光环 · 两次尝试.aether",
                                     "Examples/自引力星团 · 2048 颗.aether", "Examples/日冕花 · 进动长曝光.aether",
                                     "实验手册.html", "快速开始.txt", "replay.py", "collision_audit.py", "solution_audit.py"]:
                            verify(z.read("Aether/"+name) == (WIN/name).read_bytes(), "platform mismatch " + name)
                        verify(z.read("Aether/Mac.command") == (ROOT/"scripts/Mac.command").read_bytes().replace(b"\r\n", b"\n")
                               and z.read("Aether/macOS.md") == (ROOT/"docs/macOS.md").read_bytes(), "Mac instructions")
                        verify(z.read("Aether/Aether.app/Contents/Resources/data_Aether_macos_arm64/Aether.Physics.dll") ==
                               (WIN/"data_Aether_windows_x86_64/Aether.Physics.dll").read_bytes(), "different physics core")
                        report["sharedDataMatched"] = True
                    if version == "v050" and "复核" in path.name:
                        test_files(z, report, logs)
            print(path.name, report.get("entries", "-"), "PASS")
            reports[path.name] = report
    expected = {"Aether-v050-"+suffix for suffix in ["验收报告.html", "复核数据.zip", "演示.mp4", "Windows-x64.zip",
                                                     "Windows-x64-source.zip", "macOS-arm64-test.zip",
                                                     "环绕壁纸.mp4", "壁纸.zip"]}
    verify(expected == {n for n in reports if n.startswith("Aether-v050-")}, "missing or extra release files")
    if args.unpacked:
        verify(args.unpacked.startswith("stage5-") and all(c.isalnum() or c in "-_" for c in args.unpacked), "invalid run")
        unpacked = ROOT/"artifacts/evidence"/args.unpacked
        proof = json.loads((unpacked/"result.json").read_text(encoding="utf-8-sig"))
        with ZipFile(DIST/"Aether-v050-复核数据.zip") as z:
            verify(json.loads(z.read("Review/results/unpacked/result.json")) == proof, "unpacked proof mismatch")
            for name,item in proof["ui"].items():
                verify(z.read("Review/results/unpacked/"+name+"/result.json") ==
                       (unpacked/name/"result.json").read_bytes(), "captured results differ: "+name)
                if item["fixedCanvas"]:
                    native = unpacked/(name+"-native")/"result.json"
                    verify(z.read("Review/results/unpacked/"+name+"-native/result.json") == native.read_bytes()
                           and z.read("Review/results/unpacked/"+name+"/canvas.cfg") == (unpacked/name/"canvas.cfg").read_bytes(),
                           "missing native view or canvas: "+name)
                    original = json.loads(native.read_text(encoding="utf-8-sig"))
                    verify(original["passed"] and original["unfocusable"] and original["inputIsolated"] and
                           original["viewport"] == item["nativeViewport"] != item["viewport"] and
                           len(original["checks"]) == item["count"], "native view check: "+name)
                    w,h = map(int,item["viewport"].strip("()").split(", "))
                    cfg = (unpacked/name/"canvas.cfg").read_text(encoding="utf-8-sig").splitlines()
                    verify(cfg == ["config_version=5","[display]",f"window/size/viewport_width={w}",
                                   f"window/size/viewport_height={h}",'window/stretch/mode="viewport"',
                                   'window/stretch/aspect="keep"'], "unexpected viewport settings: "+name)
                else:
                    verify(item["nativeViewport"] == item["viewport"], "native view mismatch: "+name)
            saved, = (unpacked/"lawlesson").glob("*/Universes/续存 · 手绘一条力曲线*.aether")
            for file, raw in (("brush.aether",saved), ("brush.csv",unpacked/"lawlesson/brush.csv")):
                verify(z.read("Review/results/brush-720/"+file) == raw.read_bytes(), "different 720p lesson")
        required = {"art":41, "scale":27, "sharing":33, "restore5":8, "solution-reopen":8, "guide":72, "builder": 22, "history": 26, "reopen": 7, "restore3": 7, "laws": 36, "classroom": 266,
                    "lawlesson": 74, "lesson-reopen": 5, "restore4": 5}
        if args.include_prior or "compatibility" in proof["ui"]:
            required["compatibility"] = 24
        verify(proof["passed"] and proof["rebuilt"] and proof["core"] >= 133, "source rebuild failed")
        for step, n in required.items():
            observed = json.loads((unpacked/step/"result.json").read_text(encoding="utf-8-sig"))
            verify(len(observed["checks"]) == proof["ui"][step]["count"] >= n and observed["passed"] and
                   observed["viewport"] == proof["ui"][step]["viewport"] and
                   observed["inputIsolated"] and observed["unfocusable"], "incomplete ZIP test: "+step)
        for key, suffix in [("binary", ".zip"), ("source", "-source.zip")]:
            detail = reports["Aether-v050-Windows-x64"+suffix]
            verify(proof[key] == detail["sha256"], "unpacked result refers to a different "+key+" ZIP")
            detail["unpacked"] = args.unpacked
    device = device_audit(args.device, reports, logs) if args.device else None
    if args.browser:
        page = reports["Aether-v050-验收报告.html"]
        for run, sha in (("manual", digest(WIN/"实验手册.html")), ("report", page["sha256"]),
                         ("gallery", digest(DIST/"Aether-v050-壁纸/打开画廊.html"))):
            proof = json.loads((ROOT/f"artifacts/evidence/stage5-{run}/report-check.json").read_text(encoding="utf-8-sig"))
            verify(proof["passed"] and proof["sha256"] == sha, "browser proof missing or stale")
            for r in proof["records"]:
                verify(not r["errors"] and r["offline"], "offline "+run)
                if run == "manual":
                    verify(r["terms"] == 100 and r["settings"] == 84 and r["questions"] == 14 and
                           r["definitions"] == 42 and r["rows"] == [1026, 273], "handbook coverage")
                elif run == "gallery":
                    verify(r["images"] == 18 and r["originalPng"] and r["keyboard"] and r["fullscreen"], "gallery")
                else:
                    example = reports["Aether-v050-复核数据.zip"].get("localRetest", {})
                    verify(r["sampleScenes"] == example.get("scenes",0), "retest example coverage")
                    verify(r["photos"] == 67 and r["plates"] == 18 and r["systems"] == 13 and r["art"] == 6
                           and r["horizons"] == 4 and r["hit"] == 2217 and r["revised"] == 2233
                           and r["rounds"] == 3 and r["cases"] == 42, "review coverage")
                    if device:
                        verify(r["deviceSha"] == device["summary"] and r["deviceScenes"] == device["scenes"],
                               "browser used another device measurement")
            widths = sorted(r["width"] for r in proof["records"])
            verify(widths == [320, 390, 900, 1440], "incomplete browser coverage")
            page[run+"Widths"] = widths
    (logs/"verified.json").write_text(json.dumps(reports, ensure_ascii=False, indent=2), encoding="utf-8")


if __name__ == "__main__":
    main()
