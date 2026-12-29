"""Audit an Aether 0.4 release and build the portable classroom / verification package."""
import argparse
import base64
import hashlib
import json
import math
from pathlib import Path
import re
import sys
from zipfile import ZipFile, ZIP_DEFLATED

HERE = Path(__file__).resolve().parent
sys.path[:0] = [str(HERE), str(HERE.parent / "bench")]
from Review import ROOT, DIST, EVIDENCE, require, load, digest, seal
from Review3 import assess_frames
from Study4 import compact, prepare, render
from classroom_csv import audit
from frame_audit import audit as frame_audit
from brush_audit import audit as brush_audit, trial_files

APP = "Aether-v040"
WIN = DIST / APP
MAC = EVIDENCE / (APP+"-macOS-arm64-test")
DELIVERY = EVIDENCE / "stage4-delivery"
LAW = "定律对照 · 四组同初态.aether"
ENCOUNTER = "相遇与合并 · 双时间线.aether"
SECTIONS = [
    ("经典实验、两种三体构型与观测对照", ["classroom", "classroom-small"]),
    ("定律编辑、公式反馈与手绘节点", ["laws", "laws-small"]),
    ("定律练习、读数自测与功的收支", ["lawlesson", "lawlesson-small"]),
    ("新进程打开定律样本与阻力课堂记录", ["restore4", "lesson-reopen"]),
    ("首次放置、天体编辑与参数引导", ["guide", "guide-small"]),
    ("合并、改道、时间线重演与另存重开", ["history", "history-small", "restore3", "reopen"]),
    ("多体组合和破碎", ["builder", "builder-small"]),
    ("变量微扰、参考系、分段复算与导出", ["interval", "interval-small"]),
    ("创建与存档、前三版原始工程兼容", ["flow", "compatibility"]),
    ("百周期、分析、分屏、界面与粒子", ["physics", "lab", "compare", "screens", "particles"]),
    ("图片、视频与三段逐帧演示", ["export", "lawclip", "encounterclip", "labclip"]),
]
UI = [mode for _, modes in SECTIONS for mode in modes]
GALLERY = [
    ("经典实验", "classroom/view-eight", "三体八字形", "三颗等质量天体沿同一条曲线先后经过交点。用第一颗星的回位差检查一个周期的末态。"),
    ("经典实验", "classroom/book-ellipse", "从开普勒椭圆开始", "按 F2 先读实验原理和操作方法。拖动预览能找到最近点，选另一档偏心率再观察。"),
    ("经典实验", "classroom/reading-ellipse", "先看懂三个读数", "实验手册和观测曲线中都可以按 F1。试着判断偏心率变化对周期的影响，选完可以重新回答。"),
    ("经典实验", "classroom/view-ellipse", "跟随一圈", "右侧显示本次参数和实时采样。到达预定步数时自动停下，按空格可以提前暂停。"),
    ("经典实验", "classroom/values-ellipse", "在同一时刻换图", "拖动图上的亮线，再切换到相对速率或面积速度。只移动读数光标，时间线保持不变。"),
    ("经典实验", "classroom/book-launch", "初速度与逃逸", "从圆速度逐渐增加，比较比能符号与偏心率。有限的一段轨迹本身不足以判断是否逃逸。"),
    ("经典实验", "classroom/view-binary", "双星的质心", "用两颗星的绕转半径和各自质量检验质心关系。"),
    ("经典实验", "classroom/book-triangle", "等边三体", "同一主题也能选择等边构型。给第一颗星一个小偏移，比较三边极差。"),
    ("经典实验", "classroom/view-lagrange", "共转系的五个平衡点", "五颗无反作用的小天体标记五个拉格朗日点。观察 L1 与 L4 在相同扰动下的偏离。"),
    ("经典实验", "classroom/view-slingshot", "行星近旁的飞掠", "视野放在运动的巨行星和探测器附近。分别看相对母星和行星的速率。"),
    ("经典实验", "classroom/overlay", "从两侧飞过", "只换探测器的出发位置。飞掠结束时，两次实验中探测器相对母星的比能变化符号相反。"),
    ("经典实验", "classroom/values-resonance", "如何辨认共振", "相近的周期比还不够。延长观测并比较展开的共振角是否反复折返。"),
    ("经典实验", "classroom/values-precession", "区分进动与相位差", "角差按共同近心序号计算。位置差按同一时刻计算。"),
    ("经典实验", "classroom/view-solar", "太阳系的尺度", "地球的模型年约为 365 天。按 Home 回到全景，观察外行星移动了多少。"),
    ("经典实验", "classroom/values-chaos", "微扰与误差", "初态相差很小的三体可能在近遇时分离。先对照减半步长的结果，再讨论敏感性。"),
    ("定律入门", "lawlesson/book-formula", "重建牛顿力", "让 B 组的 p 为 0，输入 (r0/r)^2。A 组保持标准牛顿力。"),
    ("定律入门", "lawlesson/values-formula", "浮点误差", "查看两种写法在同一时刻的位置差。纵轴量级很小时，明显的曲线起伏也可能来自浮点误差。"),
    ("定律入门", "lawlesson/setup-brush", "手绘中点", "用笔画或数字输入改变乘子，在 1 L 处核对第 64 号节点。"),
    ("定律入门", "lawlesson/view-brush", "同初态分离", "手绘乘子会随真实间距改变。两颗天体从相同的位置出发，逐渐偏离牛顿组。"),
    ("定律入门", "lawlesson/damping-help", "在输入时按 F1", "查看线性阻力的含义和尝试方法，保留已输入的数值。"),
    ("定律入门", "lawlesson/reading-damping", "机械能去了哪里", "阻力带走能量。用机械能变化、耗散和外力功一起检查数值误差。"),
    ("定律入门", "lawlesson/damping-budget", "功与守恒", "按 I 打开观测台。外加速度做功 W 和阻力耗散 D 分开显示。"),
    ("定律编辑器", "laws/law-0", "引力与距离", "基础幂律、软化、作用上限和近距离反转各有独立参数。"),
    ("定律编辑器", "laws/near", "近斥远吸", "保持 G 为正，把反转半径设为 1 L，再将核对距离设为 0.99 L。"),
    ("定律编辑器", "laws/glossary-mass", "参数索引", "输入 m1 检索质量参数。变量顺序由天体编号决定。"),
    ("定律编辑器", "laws/formula", "含速率和时间的公式", "输入相对速率、时间与质量的乘子，用试算检查当前天体对。"),
    ("定律编辑器", "laws/domain-error", "奇点提示", "分母为零时在草稿中显示原因。原来运行的定律保持有效。"),
    ("定律编辑器", "laws/drawn", "手绘与精确输入", "连续笔画跨过的节点用直线补齐。可撤销、重做，再精确改动一个节点。"),
    ("定律编辑器", "laws/probe", "核对节点中间的力", "第 64、65 号节点的值为 0.5 和 1。两点正中间的乘子应为 0.75。"),
    ("定律编辑器", "laws/pairs", "配对与单体", "替换单独一对天体的方向，或给某颗天体施加独立的加速度。"),
    ("定律编辑器", "laws/budget-na", "未知势能", "任意公式没有自动推导的势能。不可用的能量读数留空并说明原因。"),
    ("定律编辑器", "laws/budget-active", "外场和阻力并存", "只在有明确内部势能的直接积分段核对 ΔE − W + D。"),
    ("回归", "classroom-small/reading-resonance", "小窗口读数说明", "在 1000 × 660 窗口查看共振角、瞬时周期比和偏心率的定义。"),
    ("回归", "guide/06-suggestion", "第一次放置", "新手引导的建议位置和预测路径仍可用。"),
    ("回归", "history/08-both", "两条时间线", "保留原始合并轨道和调整速度后的分支。"),
    ("回归", "compare/01-four", "四组同步分屏", "切换主组或隐藏轨迹，四组仍按相同步号推进。"),
    ("回归", "interval/03-phase", "三维相图", "相对位置 x、y 与速度分量 vₓ 构成三轴，旋转视角不改变样本。"),
    ("回归", "physics/02-precision", "百周期基准", "检查同序号进动角和三档步长的结果。独立参考解另由 Python 复算。"),
]


def folder(label):
    return EVIDENCE / ("stage4-verified-" + label)


def gather():
    core = folder("core")/"artifacts/evidence"
    tests, ref = load(core/"tests.json"), load(core/"lab-reference.json")
    require(tests["failed"] == 0 and tests["passed"] >= 109 and ref["passed"] and
            (len(ref["runs"]), ref["readings"], ref["checks"]) == (84, 129276, 1242), "missing core checks")
    results = {test: load(folder(test)/"result.json") for test in UI}
    counts = {}
    for name, run in results.items():
        original = {"lesson-reopen": "restore4", "reopen": "restore3"}.get(name, name.removesuffix("-small"))
        require(run["run"] == original and run["passed"] and run["checks"] and run["inputIsolated"] and
                run["unfocusable"] and run["renderer"] == "forward_plus", "incomplete UI test: " + name)
        counts[name] = len(run["checks"])
        if name.endswith("-small") or name == "screens":
            require(run["viewport"] == "(1000, 660)", "incomplete small test: " + name)
        if original in ("classroom", "lawlesson"):
            classes = 11 if original == "classroom" else 3
            for prefix in ("answer without advancing ", "feedback before retry ", "full teaching CSV " if classes == 11 else "law CSV "):
                require(sum(check.startswith(prefix) for check in run["checks"]) == classes, "missing "+prefix+name)
    require(len(counts) == len(UI) == 29 and results["labclip"]["viewport"] == "(1600, 900)", "incomplete coverage")
    published_hashes = {str(file.relative_to(WIN)): digest(file).upper() for file in WIN.rglob("*") if file.is_file()}
    for mode in ["lawclip", "encounterclip"]:
        canvas = load(folder(mode)/"canvas.json")
        require(results[mode]["viewport"] == "(1920, 1080)" and 'window/stretch/mode="viewport"' in canvas["settings"]
                and canvas["files"] == published_hashes, "filming different build: "+mode)
    require(digest(folder("lawclip")/"final.mp4") == digest(DIST/(APP+"-演示.mp4")), "wrong film")
    chapters = load(folder("lawclip")/"chapters.json")
    require(set(c["part"] for c in chapters) == set(range(1, 7)) and all(c["frame"] / 30 == c["seconds"] for c in chapters)
            and any("F1" in c["label"] for c in chapters), "chapters incomplete")
    for file, size, frames in [(APP+"-演示.mp4", "1920x1080", 1920), ("photo.png", "3840x2160", 1), ("film.avi", "1080x1920", 60)]:
        log = (DELIVERY/(file+".log")).read_text(encoding="utf-8-sig")
        require(re.search(r"Video:.*?\b"+size+r"\b", log) and re.search(r"frame=\s*"+str(frames)+r"\b", log), "media: "+file)
    manual = load(core/"handbook.json")
    require(manual["sha256"] == digest(WIN/"实验手册.html") and manual["definitions"] == 42 and
            manual["terms"] == 75, "shipped classroom text differs")
    offline = load(EVIDENCE/"stage4-manual/report-check.json")
    require(offline["passed"] and offline["sha256"] == manual["sha256"], "manual needs browser checks")
    csv_report = audit(core/"lab-catalog.json", folder)
    (DELIVERY/"classroom-csv.json").write_text(compact(csv_report), encoding="utf-8")
    curves = [csv_report[s]["curve"] for s in ("normal", "small")]
    ui_tables = {key:max(r[key] for r in curves) for key in ("maxK", "maxRelativeForce")}
    ui_tables["rows"] = sum(csv_report[s]["rows"] for s in ("normal", "small"))
    ui_tables["readings"] = ui_tables["rows"] * 3
    ui_tables["maxDifference"] = max(max(row["maxAbsolute"]) for s in ("normal", "small") for row in csv_report[s]["checks"])
    return core, tests, counts, ui_tables


def portability(core, tests):
    portability = folder("win-release")
    sample, dual, law = (load(portability/f) for f in ["result.json", "encounter.json", "laws.json"])
    mac = load(MAC/"structure.json")
    require(all(a["passed"] for a in [sample, dual, law]) and len(sample["observations"]) == 20 and
            len(dual["comparisons"]) == 5 and len(law["comparisons"]) == 8, "continuation")
    require(all(r["exactBodies"] and r["exactEvents"] for r in dual["comparisons"]), "dual timeline mismatch")
    require(mac["structurePassed"] and mac["version"] == "0.4.0" and
            sample["digest"].lower() == mac["sampleSha256"] == digest(WIN/"Portability/continuation.aether") and
            dual["digest"].lower() == mac["encounterSha256"] == digest(WIN/"Examples"/ENCOUNTER) and
            law["digest"].lower() == mac["lawsSha256"] == digest(WIN/"Examples"/LAW) and
            mac["sha256"] == digest(DIST/(APP+"-macOS-arm64-test.zip")), "packaging or shared examples")
    mac["timer"] = "HotReloadAssemblyWatcher.RestartTimer" in (MAC/"export.log").read_text(encoding="utf-8-sig")
    published = load(folder("published")/"result.json")
    pdir = folder("published")/"artifacts/evidence"
    require(load(pdir/"tests.json") == tests and published["passed"] and published["checks"] == tests["passed"] and
            published["assembly"] == mac["sharedCoreSha256"] == digest(WIN/"data_Aether_windows_x86_64/Aether.Physics.dll"),
            "published library")
    require(len(published["matched"]) == 4 and all(digest(WIN/"Examples"/name) == value
            for name, value in published["matched"].items()), "sample regeneration")
    for file in ("force-review.json", "lab-catalog.json", "velocity-study.json", "numerical.json"):
        primary, exported = core/file, pdir/file
        if file != "numerical.json" or exported.is_file():
            require(digest(primary) == digest(exported), "release and reference raw data differ: "+file)
    sweep = load(pdir/"impact-sweep.json")
    require(sweep["passed"] and sweep["digest"] == published["assembly"] and
            sweep["count"] == sum(r["cases"] for r in sweep["records"]) == 1024 and
            all(max(r["worst"].values()) <= sweep["tolerance"] for r in sweep["records"]), "collision sweep")
    return mac


def numerical(core):
    data = load(core/"collision-review.json")
    user = load(folder("history")/"independent.json")
    require(data["passed"] and user["passed"] and load(core/"encounter-reference.json")["passed"] and
            len(data["rejected"]) == len(user["rejected"]) == 8, "encounter")
    for key in ("merge", "oldVx", "lines", "alternateSurfaceGap", "forkStep"):
        require(data[key] == user[key], "UI differs from raw example: "+key)
    for part in ("reopen", "restore3"):
        line = load(folder(part)/"replay.json")
        require(line["Bodies"] == line["reproduced"] and line["hit"]["Time"] == data["merge"]["time"], part)
    precision = load(folder("physics")/"precision.json")
    convergence = load(core/"convergence.json")
    tolerance = math.degrees(convergence["threshold"])
    angles = []
    for p, a, b in zip(["2", "2.001", "2.01", "2.1"], precision["actual"], precision["reference"], strict=True):
        expected = math.degrees(convergence["reference"][p]["angle"])
        require(convergence["passed"] and abs(b-expected)<1e-8 and abs(a-expected)<tolerance, "precession")
        angles.append([p, a, expected, abs(a-expected)])
    negative = load(core/"interval-negative.json")
    require(negative["passed"] and len(negative["rejected"]) == 25, "invalid intervals")
    series = []
    paths = {}
    for label, name, result in [
        ("law", "四组定律同初态", core/"law-replay.json"),
        ("mixed", "速率、外场与阻力", core/"mixed-replay.json"),
        ("triple", "编辑与变步长", core/"interval-review.json"),
        ("double", "界面区间导出", folder("interval")/"independent.json"),
        ("demo", "分析演示导出", folder("labclip")/"independent.json")]:
        summary = load(result)
        require(summary["passed"], label)
        if label == "triple":
            src = Path((core/"interval-path.txt").read_text(encoding="utf-8-sig").strip()).resolve()
            require(src.is_relative_to(core.resolve()), "unexpected fixture path")
        elif label in ("law", "mixed"):
            src = core/(label+"-interval")
        else:
            src, = [p for p in (result.parent/"data/Exports").iterdir() if p.is_dir()]
        paths[label] = src
        row = {k:summary[k] for k in ("segments","observations","periapses","half_step_checks","work_rows")}
        row.update(name=name, label=label)
        row["worstPosition"] = max(summary["max_absolute_error"]["observations."+c+"_L"] for c in "xyz")
        series.append(row)
    return dict(angles=angles, tolerance=tolerance, intervals=series, mergeTime=data["merge"]["time"],
                negative=len(negative["rejected"]), badContacts=len(data["rejected"])), paths


def make_report(first, driver, unpacked):
    core, tests, counts, ui_tables = gather()
    mac = portability(core, tests)
    checks, paths = numerical(core)
    require(re.fullmatch(r"stage4-[A-Za-z0-9_-]+", unpacked), "invalid extraction label")
    extracted = EVIDENCE/unpacked
    proof = load(extracted/"result.json")
    require(proof["passed"] and proof["rebuilt"] and proof["core"] == tests["passed"] and
            proof["binary"] == digest(DIST/(APP+"-Windows-x64.zip")) and
            proof["source"] == digest(DIST/(APP+"-Windows-x64-source.zip")), "test the current archives first")
    brush_runs = {label:folder(label) for label in ("lawlesson", "lawlesson-small")}
    brush_runs["brush-720"] = extracted/"lawlesson"
    brushes = brush_audit(brush_runs)
    (DELIVERY/"brush-check.json").write_text(compact(brushes), encoding="utf-8")
    attempts, frames, traces, earlier, long, profiles, display = assess_frames(first, folder)
    timing = frame_audit(folder, first, profiles)
    (DELIVERY/"frame-check.json").write_text(compact(timing), encoding="utf-8")
    labels = {"split":"同步分屏", "phase":"旋转三维相图", "separation":"位置差曲线"}
    extra = load(folder(profiles[-1])/"frame-times.json")
    records = []
    for n, (item, trace) in enumerate(zip(earlier+frames, traces, strict=True), 1):
        records.append(dict(label=f"第 {n} 轮",kind="main" if n>=first else "earlier", info=item, values=trace))
    for item in long:
        records.append(dict(label=labels[item["mode"]],kind="history",info=item,values=extra[item["mode"]]))
    shots = []
    for group, key, title, description in GALLERY:
        raw = folder(key+".png").read_bytes()
        require(raw.startswith(b"\x89PNG\r\n\x1a\n"), "screenshot "+key)
        shots.append(dict(group=group, title=title, detail=description, file=key, data=base64.b64encode(raw).decode("ascii")))
    sections = [dict(name=label, runs=modes, count=sum(counts[m] for m in modes)) for label, modes in SECTIONS]
    result = dict(tests=tests["passed"], ui=counts, assertions=sum(counts.values()), tables=ui_tables, groups=sections,
                  photos=shots, checks=checks, brushes=brushes, archives=proof, mac=mac, first=first, traces=records, profiles=profiles, display=display,
                  driver=driver, platform=load(folder("win-release")/"result.json")["platform"])
    document = DIST/(APP+"-验收报告.html")
    render(prepare(core), document, result)
    metrics = {k:v for k,v in result.items() if k!="photos"}
    metrics["traces"] = [{k:v for k,v in r.items() if k!="values"} for r in records]
    metrics["gallery"] = [s["file"] for s in shots]
    (DELIVERY/"metrics.json").write_text(json.dumps(metrics, ensure_ascii=False, allow_nan=False, indent=2), encoding="utf-8")
    seal(document)
    package(core, attempts+profiles, paths, document, brush_runs, extracted)
    print(f"{len(UI)} UI runs, {result['assertions']} assertions, {len(shots)} screenshots, {sum(f['frames'] for f in frames)} frames")


def package(core, performance, paths, document, brush_runs, extracted):
    payload = DIST/(APP+"-复核数据.zip")
    draft = payload.with_suffix(".partial")
    manifest = {}
    with ZipFile(draft, "w", compression=ZIP_DEFLATED, compresslevel=6) as archive:
        def put(origin, dest):
            require(dest not in manifest and not dest.startswith("/") and ".." not in Path(dest).parts, dest)
            raw = origin.read_bytes()
            archive.writestr("Review/"+dest, raw)
            manifest[dest] = hashlib.sha256(raw).hexdigest()
        put(document, "验收报告.html")
        for name in ("replay.py","collision_audit.py","快速开始.txt","实验手册.html"):
            put(WIN/name, name)
        for name in ("reference.py","laboratory_reference.py","frame_audit.py","brush_audit.py","classroom_csv.py","encounter_reference.py","test_replay.py","requirements.txt"):
            put(ROOT/"bench"/name, name)
        put(ROOT/"docs/macOS.md", "macOS.md")
        put(ROOT/"docs/复核步骤.txt", "复核步骤.txt")
        put(WIN/"Examples"/ENCOUNTER, "example.aether")
        put(folder("history")/"accepted.aether", "accepted.aether")
        put(WIN/"Examples"/LAW, "laws.aether")
        put(folder("lawlesson")/"accepted.aether", "lesson.aether")
        put(core/"mixed.aether", "mixed.aether")
        for part in [*UI, "win-release", *performance]:
            for file in sorted(folder(part).iterdir()):
                if file.suffix in (".json",".csv") or (part in performance and file.name=="godot.log"):
                    put(file, "results/"+part+"/"+file.name)
        for label, directory in brush_runs.items():
            for name, origin in trial_files(directory).items():
                if name=="brush.aether" or label=="brush-720":
                    put(origin, "results/"+label+"/"+name)
        put(extracted/"result.json","results/unpacked/result.json")
        for name in load(extracted/"result.json")["ui"]:
            require(re.fullmatch(r"[a-z0-9-]+", name), "invalid unpacked test name")
            put(extracted/name/"result.json","results/unpacked/"+name+"/result.json")
        put(folder("published")/"result.json", "results/published/result.json")
        for name in ("impact-sweep.json", "tests.json"):
            put(folder("published")/"artifacts/evidence"/name, "results/published/"+name)
        for name in ("classroom-csv.json", "frame-check.json", "brush-check.json", "metrics.json", APP+"-演示.mp4.log", "photo.png.log", "film.avi.log"):
            put(DELIVERY/name, "results/delivery/"+name)
        put(EVIDENCE/"stage4-manual/report-check.json", "results/manual/report-check.json")
        inputs = {"numerical.json","encounter-refine.json","lab-catalog.json","force-review.json","velocity-study.json"}
        for file in sorted(core.glob("*.json")):
            put(file, ("artifacts/evidence/" if file.name in inputs else "results/core/")+file.name)
        put(MAC/"structure.json", "results/macOS/structure.json")
        put(HERE/"Mac.command", "results/macOS/Mac.command")
        # Only the export status and possible editor exit diagnostic are needed.
        lines = (MAC/"export.log").read_text(encoding="utf-8-sig").splitlines()
        fragment = "\n".join(s for s in lines[lines.index("[ DONE ] export"):]
                             if "ERROR:" in s or "HotReloadAssemblyWatcher.RestartTimer" in s or s=="[ DONE ] export")
        (DELIVERY/"mac-export.txt").write_text(fragment+"\n", encoding="utf-8")
        put(DELIVERY/"mac-export.txt", "results/macOS/export.txt")
        for label, src in paths.items():
            for file in ("observations.csv","peri.csv","work.csv","replay.json"):
                put(src/file, label+"/"+file)
        archive.writestr("Review/manifest.json", compact(manifest))
    with ZipFile(draft) as z:
        require(len(set(z.namelist())) == len(z.infolist()) == len(manifest)+1 and not z.testzip(), "verification package")
    draft.replace(payload)
    seal(payload)
    print(document, payload)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--first", type=int, default=1)
    parser.add_argument("--driver", required=True, help="display driver used for the measured runs")
    parser.add_argument("--unpacked", default="stage4-unpacked", help="TestUnpacked evidence label")
    args = parser.parse_args()
    require(args.first >= 1, "first performance run must be positive")
    make_report(args.first, args.driver, args.unpacked)
