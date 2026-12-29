"""Audit an Aether 0.5 release and build the portable studio / verification package."""
import argparse
import base64
import hashlib
import json
import math
from pathlib import Path
import re
import subprocess
import sys
from zipfile import ZipFile, ZIP_DEFLATED

HERE = Path(__file__).resolve().parent
sys.path[:0] = [str(HERE), str(HERE.parent / "bench")]
from Review import ROOT, DIST, EVIDENCE, require, load, digest, seal
from Review3 import assess_frames
from Study4 import compact
from scale_frames import ART, SYSTEMS, audit as scale_frames
from transfer_audit import audit as transfer_audit
from return_audit import audit as return_audit
from direct_change import audit as compare_direct
from classroom_csv import audit
from frame_audit import audit as frame_audit
from brush_audit import audit as brush_audit, trial_files

APP = "Aether-v050"
WIN = DIST / APP
MAC = EVIDENCE / (APP+"-macOS-arm64-test")
DELIVERY = EVIDENCE / "stage5-delivery"
LAW = "定律对照 · 四组同初态.aether"
ENCOUNTER = "相遇与合并 · 双时间线.aether"
QUESTION = "穿过光环 · 空白题目.aether"
SOLUTION = "穿过光环 · 两次尝试.aether"
SECTIONS = [
    ("快照与开角、轨道对照、本机测速与六万粒子存档", ["scale", "scale-small"]),
    ("创作、取景、长曝光、取消与轨道重开", ["art", "art-small"]),
    ("收藏、出题、对照、达标重放与跨进程续算", ["sharing", "sharing-small", "restore5", "solution-reopen"]),
    ("六幅作品的三种画幅、演示与环绕短片", ["large", "portrait", "panorama", "artclip", "orbitloop"]),
    ("经典实验、两种三体构型与观测对照", ["classroom", "classroom-small"]),
    ("定律编辑、公式反馈与手绘节点", ["laws", "laws-small"]),
    ("定律练习、读数自测与功的收支", ["lawlesson", "lawlesson-small"]),
    ("新进程打开定律样本与阻力课堂记录", ["restore4", "lesson-reopen"]),
    ("首次放置、天体编辑与参数引导", ["guide", "guide-small"]),
    ("合并、改道、时间线重演与另存重开", ["history", "history-small", "restore3", "reopen"]),
    ("多体组合和破碎", ["builder", "builder-small"]),
    ("变量微扰、参考系、分段复算与导出", ["interval", "interval-small"]),
    ("创建与存档、旧版原始工程兼容", ["flow", "compatibility"]),
    ("百周期、分析、分屏、界面与粒子", ["physics", "lab", "compare", "screens", "particles"]),
    ("图片、视频与三段逐帧演示", ["export", "lawclip", "encounterclip", "labclip"]),
]
UI = [mode for _, modes in SECTIONS for mode in modes]
GALLERY = [
    ("第一次使用", "guide/01-start", "从一条轨道出发", "首次启动可选引导，之后随时按 F1 回来。"),
    ("第一次使用", "guide/02-guide", "按问题找入口", "先选想做的事，再看对应操作和参数。"),
    ("第一次使用", "guide/02-workshop0", "制作一张壁纸", "按步骤挑作品、构图和导出。"),
    ("第一次使用", "guide/02-workshop1", "测量近似误差", "从同一时刻出发，分别看力、轨道与步长。"),
    ("第一次使用", "guide/02-workshop2", "试一次挑战", "先读清可改的量、次数和时间窗。"),
    ("第一次使用", "guide/02-workshop3", "交给另一位同学", "选择分享完整尝试，或只寄出空题。"),
    ("迭代与精度", "scale/01-choose", "先选计算方式", "每个大质量天体都互相吸引。测试粒子只接收引力。"),
    ("迭代与精度", "scale/02-monopole", "把远处的一团视作质点", "开角决定哪些细胞可以整体近似。"),
    ("迭代与精度", "scale/03-force", "加入质量分布", "保持位置和软化长度不变，对照逐对求和的结果。"),
    ("迭代与精度", "scale/04-short", "三条短程轨道", "用逐对解分开观察开角和步长各自带来的偏差。"),
    ("迭代与精度", "scale/04b-scan", "六个开角用同一份参考", "先预览建议，应用后才会改变实验。"),
    ("迭代与精度", "scale/04c-speed", "比较两种算法的实际开销", "在同一初态交替测三轮，记录固定步长下的物理推进速度和终点位置差。"),
    ("迭代与精度", "scale/05-belt", "六万颗测试粒子", "两颗引力源都不受粒子反作用。"),
    ("迭代与精度", "scale-small/04b-scan", "小窗口的开角扫描", "1000 × 660 窗口实测。"),
    ("轨道工作室", "art/01-gallery", "选择观赏或重做", "按 F3 打开作品，按 H 隐藏操作界面。"),
    ("轨道工作室", "art/02-studio", "让轨迹显现", "线条的颜色、发光和留存长度分开控制。"),
    ("轨道工作室", "art/03-palette", "读懂色带", "让速度、时间或能量变化沿轨迹显现。"),
    ("轨道工作室", "art/04-lights", "调节照明", "分别控制天体和天幕的亮度。"),
    ("轨道工作室", "art/06-framing", "先取景再长曝光", "曝光在独立副本进行，不移动原相机。"),
    ("轨道工作室", "art-small/06-framing", "竖幅构图", "切换画幅时先看网格内的主体位置。"),
    ("挑战与收藏", "sharing/01-puzzles", "从三道题开始", "初速度、进动、定时到达，每次先试一种改动。"),
    ("挑战与收藏", "sharing/02-region", "小窗口内抵达", "到达指定区域还要满足命中时间。"),
    ("挑战与收藏", "sharing/03-arrival", "首次达标", "记录真正进入目标球的那一步。"),
    ("挑战与收藏", "sharing/04-compare", "比较同一道题的尝试", "每条时间线有独立的结论。"),
    ("挑战与收藏", "sharing/04b-paths", "拖动共同时间", "在同一时刻观察位移差，并切换投影面。"),
    ("挑战与收藏", "sharing/05-moves", "查看操作记录", "沿原有分支重演，保留第一条失败记录。"),
    ("挑战与收藏", "sharing/06-shelf", "收藏和复制版本", "从作品卡片找到原件，复制后再动手。"),
    ("挑战与收藏", "sharing/07-create", "自制题目", "设定目标、时间窗、允许的操作和次数。"),
    ("挑战与收藏", "solution-reopen/01-reopened", "从另一个进程重开", "独立目录读入完整工程，回溯后再次命中。"),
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
    return EVIDENCE / ("stage5-final-" + label)


def gather():
    core = folder("core")/"artifacts/evidence"
    tests, ref = load(core/"tests.json"), load(core/"lab-reference.json")
    require(tests["failed"] == 0 and tests["passed"] >= 133 and ref["passed"] and
            (len(ref["runs"]), ref["readings"], ref["checks"]) == (84, 129276, 1242), "missing core checks")
    results = {test: load(folder(test)/"result.json") for test in UI}
    counts = {}
    for name, run in results.items():
        original = {"lesson-reopen": "restore4", "reopen": "restore3", "solution-reopen": "restore5",
                    "large": "plates", "portrait": "plates", "panorama": "plates"}.get(name, name.removesuffix("-small"))
        require(run["run"] == original and run["passed"] and run["checks"] and run["inputIsolated"] and
                run["unfocusable"] and run["renderer"] == "forward_plus", "incomplete UI test: " + name)
        counts[name] = len(run["checks"])
        if name.endswith("-small") or name == "screens":
            require(run["viewport"] == "(1000, 660)", "incomplete small test: " + name)
        if original in ("classroom", "lawlesson"):
            classes = 11 if original == "classroom" else 3
            for prefix in ("answer without advancing ", "feedback before retry ", "full teaching CSV " if classes == 11 else "law CSV "):
                require(sum(check.startswith(prefix) for check in run["checks"]) == classes, "missing "+prefix+name)
    require(len(counts) == len(UI) == 42 and results["labclip"]["viewport"] == "(1600, 900)", "incomplete coverage")
    published_hashes = {str(file.relative_to(WIN)): digest(file).upper() for file in WIN.rglob("*") if file.is_file()}
    for mode in ["lawclip", "encounterclip", "artclip"]:
        canvas = load(folder(mode)/"canvas.json")
        require(results[mode]["viewport"] == "(1920, 1080)" and 'window/stretch/mode="viewport"' in canvas["settings"]
                and canvas["files"] == published_hashes, "filming different build: "+mode)
    require(digest(folder("artclip")/"final.mp4") == digest(DIST/(APP+"-演示.mp4")), "wrong film")
    chapters = load(folder("lawclip")/"chapters.json")
    require(set(c["part"] for c in chapters) == set(range(1, 7)) and all(c["frame"] / 30 == c["seconds"] for c in chapters)
            and any("F1" in c["label"] for c in chapters), "chapters incomplete")
    for file, size, frames in [(APP+"-演示.mp4", "1920x1080", 2700), (APP+"-环绕壁纸.mp4", "3840x2160", 720),
                               ("photo.png", "3840x2160", 1), ("film.avi", "1080x1920", 60)]:
        log = (DELIVERY/(file+".log")).read_text(encoding="utf-8-sig")
        require(re.search(r"Video:.*?\b"+size+r"\b", log) and re.search(r"frame=\s*"+str(frames)+r"\b", log), "media: "+file)
    manual = load(core/"handbook.json")
    require(manual["sha256"] == digest(WIN/"实验手册.html") and manual["definitions"] == 42 and
            manual["terms"] == 100, "shipped classroom text differs")
    offline = load(EVIDENCE/"stage5-manual/report-check.json")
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
    require(mac["structurePassed"] and mac["version"] == "0.5.0" and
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
    require(len(published["matched"]) == 8 and all(digest(WIN/"Examples"/name) == value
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



def picture(path):
    return "data:image/webp;base64,"+base64.b64encode(path.read_bytes()).decode("ascii")


def screenshots():
    # Store the lossless originals with the raw runs. Only the HTML copy is re-encoded.
    cached = ROOT/".cache/stage5-review"
    cached.mkdir(parents=True, exist_ok=True)
    encoder, = (ROOT/".tools/science/imageio_ffmpeg/binaries").glob("ffmpeg-win-x86_64*.exe")
    shots = []
    for group, key, title, desc in GALLERY:
        raw = folder(key+".png")
        with raw.open("rb") as f:
            require(f.read(8) == b"\x89PNG\r\n\x1a\n", key)
        signature = digest(raw)
        output = cached/(signature+"-q92.webp")
        if not output.exists():
            partial = output.with_suffix(".tmp.webp")
            subprocess.run([encoder, "-loglevel", "error", "-nostdin", "-threads", "2", "-xerror", "-i", raw,
                            "-frames:v", "1", "-c:v", "libwebp", "-quality", "92", "-compression_level", "4",
                            "-y", partial], check=True)
            partial.replace(output)
        shots.append(dict(group=group, file=key, title=title, detail=desc, sha256=signature, data=picture(output)))
    return shots


def returned_challenge():
    edited, = (folder("solution-reopen")/"data/Universes").glob("*.aether")
    return edited


def studio(core, library):
    catalog = load(folder("wallpaper")/"artwork.json")
    gallery = load(EVIDENCE/"stage5-gallery/report-check.json")
    require(catalog["passed"] and catalog["photos"] == 18 and
            digest(DIST/(APP+"-壁纸.zip")) == catalog["sha256"] and
            gallery["passed"] and digest(DIST/(APP+"-壁纸/打开画廊.html")) == gallery["sha256"] == catalog["page"],
            "offline gallery mismatch")
    for card in catalog["images"]:
        for img in card["files"].values():
            pre = folder("wallpaper")/img["preview"]
            require(digest(pre) == img["previewSha256"] and
                    digest(DIST/(APP+"-壁纸")/img["path"]) == img["sha256"], "plate preview does not match")
            img["data"] = picture(pre)

    clips = {}
    chapters = load(folder("artclip")/"chapters.json")
    require(set(c["part"] for c in chapters) == set(range(1,9)) and
            all(c["frame"]/30 == c["seconds"] for c in chapters) and len(chapters) == 20, "film index")
    for label, name, frames in [("orbitloop", "环绕壁纸", 720), ("artclip", "演示", 2700)]:
        src = load(folder(label)/"source.json")
        enc = load(folder(label)/"encoded.json")
        require(src["passed"] and enc["passed"] and src["frames"] == enc["frames"] == frames and
                enc["sha256"] == digest(folder(label)/"final.mp4") == digest(DIST/(APP+"-"+name+".mp4")), label)
        require(src["loop"] == enc["loop"] == (label == "orbitloop"), label+" loop")
        clips[label] = dict(source=src, encoded=enc)
    clips["flat"] = load(folder("art")/"flat.json")
    clips["turn"] = load(folder("orbitloop")/"turn.json")
    clips["crops"] = [load(folder(s)/"crop.json") for s in ("art", "art-small")]
    require(clips["flat"]["passed"] and all(crop["mad"] == 0 for crop in clips["crops"])
            and clips["turn"]["frames"] == 720, "camera verification")

    challenge = load(core/"solution-review.json")
    shared = load(folder("sharing")/"independent.json")
    for item, count, project in [(challenge, 2, WIN/"Examples"/SOLUTION), (shared, 3, folder("sharing")/"accepted.aether")]:
        attempts = item["attempts"]
        require(item["passed"] and item["blankVerified"] and len(item["negative"]) == 8 and item["sha256"] == digest(project)
                and len(attempts) == count and [a["won"] for a in attempts] == [False]+[True]*(count-1)
                and attempts[1]["stop"] == 2217 and attempts[-1]["track"] == attempts[1]["track"], "challenge replay")
    require(all(load(folder(mode)/"restore.json")["step"] == 2217 for mode in ("restore5", "solution-reopen")),
            "first hit after fresh restart")
    samples = load(core/"studio.json")
    require(samples["passed"] and len(samples["rows"]) == 4 and all(s["ok"] and s["after"]-s["before"] == 16 and
            digest(WIN/"Examples"/s["file"]) == s["digest"].lower() for s in samples["rows"]), "studio examples")

    scale = load(folder("published")/"scale/validated.json")
    direct = load(folder("direct")/"result.json")
    change = None
    if folder("change").is_dir():
        change = compare_direct(folder("change"), folder("direct"))
        require(change == load(folder("change")/"result.json") and change["current"] == library and
                change["harness"] == digest(folder("direct")/"runner/Aether.Checks.dll"), "direct comparison")
    require(direct["passed"] and direct["assembly"] == library and len(direct["profiles"]) == 5 and
            len(direct["cases"]) == 6 and direct["states"] == 452032 and direct["maxRelative"] < 5e-13,
            "direct solver processor and energy checks")
    horizon = load(folder("horizon")/"result.json")
    angles = load(folder("openings")/"result.json")
    transfer = transfer_audit(folder("transfer"))
    restored = return_audit(folder("sharing")/"accepted.aether", returned_challenge())
    (DELIVERY/"returned-challenge.json").write_text(compact(restored), encoding="utf-8")
    require(transfer == load(folder("transfer")/"result.json") and transfer["assembly"] == library,
            "transfer replay used a different release")
    original_inputs = {"bloom":WIN/"Examples/日冕花 · 进动长曝光.aether",
                       "cluster":WIN/"Examples/自引力星团 · 2048 颗.aether",
                       "shared":folder("sharing")/"accepted.aether",
                       "belt":folder("published")/"scale/belt.aether"}
    for row in load(folder("transfer")/"send.json")["rows"]:
        require(row["input"] == digest(original_inputs[row["id"]]), "different sender input")
    require(angles["passed"] and angles["assembly"] == library and len(angles["groups"]) == 4 and
            all(len(g["angles"]) == 6 and len(g["direct"]["seconds"]) == 3 for g in angles["groups"]), "opening survey")
    review = load(folder("scale")/"review.json")
    for case in [review,load(folder("scale-small")/"review.json")]:
        experiment = case["benchmark"]
        require(experiment["Theta"] == case["theta"] and experiment["Quadrupole"] == case["quadrupole"] and
                experiment["Start"] == case["time"] and experiment["Targets"] == case["count"] == 2048 and
                experiment["End"]-experiment["Start"] == (experiment["Steps"]+experiment["Warmup"])*case["h"] and
                experiment["Gap"]["PositionRms"] > 0, "in-app solver benchmark")
        for method in ("Direct","Tree"):
            clock = experiment[method]
            require(clock["RehearsalMs"] > 0 and len(clock["Milliseconds"]) == 3 and min(clock["Milliseconds"]) > 0 and
                    math.isclose(clock["Spread"],max(clock["Milliseconds"])/min(clock["Milliseconds"])-1,abs_tol=1e-14) and
                    sorted(clock["Milliseconds"])[1] == clock["Median"] and
                    math.isclose(clock["SimulatedPerSecond"],case["h"]*1000/clock["Median"],rel_tol=1e-13),
                    "in-app speed conversion")
    require(scale["passed"] and horizon["passed"] and horizon["assembly"] == library and
            len(scale["groups"]) == 8 and scale["belt"]["count"] == 60000 and
            len(horizon["rows"]) == 4 and len(review["scan"]) == 6, "independent scale tests")
    original = next(g for g in scale["groups"] if g["n"] == 2048 and g["dim"] == 3)
    require(math.isclose(original["force"]["RelativeRms"], review["snapshot"]["RelativeRms"], rel_tol=1e-12), "UI versus release force")
    return dict(art=catalog["images"], clips=clips, chapters=chapters, challenge=challenge, samples=samples,
                shared={**shared,"attempts":[{k:v for k,v in t.items() if k!="track"} for t in shared["attempts"]]},
                scale=scale, direct=direct, change=change, horizon=horizon, angles=angles, scan=review,
                transfer=transfer, restored=restored)


def frame_traces():
    traces = []
    for n in (1,2,3):
        trace = {}
        for label in ("stress", "artperf"):
            path = folder(f"{label}-{n}")
            intervals = load(path/"timings.json")
            for key, ms in intervals.items():
                require(key not in trace, "duplicate trace "+key)
                trace[key] = [ms, load(path/(key+"-steps.json"))]
        traces.append(trace)
    return traces


def end_states(groups):
    """Embed the exact final f64 positions and velocities, in body ID order."""
    def chunk(path, size, expected):
        require(path.stat().st_size == size*expected, "wrong trajectory shape "+path.name)
        with path.open("rb") as stream:
            stream.seek(-size, 2)
            return stream.read(size)

    data = []
    for group in groups:
        n, dim = group["n"], group["dim"]
        require(n in (2048,6000) and dim in (2,3), "endpoint system")
        label = f"{dim}d-{n}"
        block = 6*8*n
        # Horizon contains default tree, pair, half step at each epoch.
        raw = chunk(folder("horizon")/f"track-{label}.bin", block*3, 7)
        phases = [raw[block:block*2], raw[block*2:]]
        require(chunk(folder("openings")/f"angle-{label}-0.bin", block, 7) == phases[0], "pair endpoint order")
        for a in group["angles"]:
            require(a["points"][-1]["time"] == 2, "not an endpoint")
            tag = round(a["theta"]*100)
            state = chunk(folder("openings")/f"angle-{label}-{tag}.bin", block, 7)
            if tag == 55:
                require(state == raw[:block], "endpoint order")
            phases.append(state)
        data.append([base64.b64encode(b).decode("ascii") for b in phases])
    return data


def build_html(payload):
    template = (HERE/"Review5.html").read_text(encoding="utf-8")
    script = (HERE/"Review5.js").read_text(encoding="utf-8")
    require(template.count("/*DATA*/") == template.count("/*SCRIPT*/") == 1, "report template")
    return template.replace("/*SCRIPT*/", script).replace("/*DATA*/", compact(payload))


def make_report(first, driver, unpacked, local_retest=None):
    core, tests, counts, ui_tables = gather()
    mac = portability(core, tests)
    checks, paths = numerical(core)
    require(re.fullmatch(r"stage5-[A-Za-z0-9_-]+", unpacked), "invalid extraction label")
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
    shots = screenshots()
    stage = studio(core, mac["sharedCoreSha256"])
    rates = []
    for n in range(1, 4):
        rate = scale_frames(folder(f"stress-{n}"), folder(f"artperf-{n}"))
        rates.append(rate)
        file = "scale-frames" + (f"-{n}" if n>1 else "") + ".json"
        (DELIVERY/file).write_text(compact(rate), encoding="utf-8")
    require(all(rate["meta"] == rates[0]["meta"] for rate in rates), "scale runs under different conditions")
    sections = [dict(name=label, runs=modes, count=sum(counts[m] for m in modes)) for label, modes in SECTIONS]
    result = dict(**stage, raw=frame_traces(), timings=rates, legacy=timing, tests=tests["passed"], ui=counts, assertions=sum(counts.values()), tables=ui_tables, groups=sections,
                  photos=shots, checks=checks, brushes=brushes, archives=proof, mac=mac, first=first, traces=records, profiles=profiles, display=display,
                  driver=driver, platform=load(folder("win-release")/"result.json")["platform"])
    document = DIST/(APP+"-验收报告.html")
    result["endpoints"] = end_states(stage["angles"]["groups"])
    sample = None
    if local_retest:
        from VerifyDelivery import device_audit
        verified = device_audit(local_retest, {APP+"-Windows-x64.zip": {"sha256":proof["binary"]}}, DELIVERY)
        sample = EVIDENCE/local_retest
        retest = load(sample/"device.json")
        require(verified["scenes"] == 19 and retest["tests"]["scale"]["gpu"] == rates[0]["meta"]["gpu"],
                "expected a complete same-host retest")
        result["localRetest"] = retest
    document.write_text(build_html(result), encoding="utf-8")
    metrics = {k:v for k,v in result.items() if k not in ("photos","art","raw","endpoints")}
    metrics["traces"] = [{k:v for k,v in r.items() if k!="values"} for r in records]
    metrics["gallery"] = [s["file"] for s in shots]
    (DELIVERY/"metrics.json").write_text(json.dumps(metrics, ensure_ascii=False, allow_nan=False, indent=2), encoding="utf-8")
    seal(document)
    package(core, attempts+profiles+[f"{p}-{i}" for i in (1,2,3) for p in ("stress","artperf")], paths, document, brush_runs, extracted, sample)
    print(f"{len(UI)} UI runs, {result['assertions']} assertions, {len(shots)} screenshots, {sum(f['frames'] for f in frames)} frames")


def package(core, performance, paths, document, brush_runs, extracted, sample=None):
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
        put(HERE/"SecondDevice.ps1", "SecondDevice.ps1")
        put(ROOT/"bench/return_audit.py", "return_audit.py")
        if sample:
            # Only the input-independent records needed to reproduce the example.
            # Exclude the private extracted app, save directory and host logs.
            files = ["device.json", "return.aether", "portability/result.json", "portability/studio.json",
                     "restore5/result.json", "restore5/restore.json", "scale/result.json", "scale/review.json"]
            for mode, cases in (("stress",SYSTEMS), ("artperf",ART)):
                files += [mode+"/"+name+".json" for name in ("scale","timings","result")]
                files += [mode+"/"+name+"-steps.json" for name in cases]
            for name in files:
                put(sample/name, "results/local-retest/"+name)
        if folder("change").is_dir():
            put(ROOT/"bench/direct_change.py", "direct_change.py")
            for file in sorted(folder("change").glob("*.json")):
                put(file, "change/"+file.name)
        put(returned_challenge(), "return.aether")
        put(DELIVERY/"returned-challenge.json", "results/delivery/returned-challenge.json")
        for name in ("replay.py","collision_audit.py","solution_audit.py","快速开始.txt","实验手册.html"):
            put(WIN/name, name)
        for name in ("reference.py","laboratory_reference.py","frame_audit.py","brush_audit.py","classroom_csv.py","encounter_reference.py","test_replay.py","requirements.txt",
                     "scale_audit.py","scale_frames.py","horizon_audit.py","angle_audit.py","media_audit.py","transfer_audit.py","direct_audit.py"):
            put(ROOT/"bench"/name, name)
        put(ROOT/"docs/macOS.md", "macOS.md")
        put(ROOT/"docs/复核步骤.txt", "复核步骤.txt")
        put(WIN/"Examples"/ENCOUNTER, "example.aether")
        put(folder("history")/"accepted.aether", "accepted.aether")
        put(WIN/"Examples"/LAW, "laws.aether")
        put(folder("lawlesson")/"accepted.aether", "lesson.aether")
        put(core/"mixed.aether", "mixed.aether")
        put(WIN/"Examples"/QUESTION, "problem.aether")
        put(WIN/"Examples"/SOLUTION, "solution.aether")
        for name in ("accepted", "question"):
            put(folder("sharing")/(name+".aether"), ("shared" if name=="accepted" else name)+".aether")
        for origin, target in ((folder("published")/"scale", "scale"), (folder("horizon"), "horizon"),
                               (folder("openings"), "openings"), (folder("direct"), "direct")):
            for file in sorted(origin.iterdir()):
                if file.is_file() and file.suffix in (".json", ".bin", ".aether"):
                    put(file, target+"/"+file.name)
        put(folder("wallpaper")/"artwork.json","results/wallpaper/artwork.json")
        for filename in ("send.json", "receive.json", "return.json", "result.json",
                         "narrow-question.aether", "narrow-solution.aether"):
            put(folder("transfer")/filename, "results/transfer/"+filename)
        put(EVIDENCE/"stage5-gallery/report-check.json", "results/wallpaper/report-check.json")
        for part in [*UI, "win-release", *performance]:
            for file in sorted(folder(part).iterdir()):
                if file.suffix in (".json",".csv") or (part in performance and file.name=="godot.log"):
                    put(file, "results/"+part+"/"+file.name)
        for label, directory in brush_runs.items():
            for name, origin in trial_files(directory).items():
                if name=="brush.aether" or label=="brush-720":
                    put(origin, "results/"+label+"/"+name)
        put(extracted/"result.json","results/unpacked/result.json")
        for name, item in load(extracted/"result.json")["ui"].items():
            require(re.fullmatch(r"[a-z0-9-]+", name), "invalid unpacked test name")
            put(extracted/name/"result.json","results/unpacked/"+name+"/result.json")
            if item["fixedCanvas"]:
                put(extracted/name/"canvas.cfg","results/unpacked/"+name+"/canvas.cfg")
                put(extracted/(name+"-native")/"result.json","results/unpacked/"+name+"-native/result.json")
        put(folder("published")/"result.json", "results/published/result.json")
        for name in ("impact-sweep.json", "tests.json"):
            put(folder("published")/"artifacts/evidence"/name, "results/published/"+name)
        for name in ("classroom-csv.json", "frame-check.json", "brush-check.json", "metrics.json", "scale-frames.json", "scale-frames-2.json",
                     "scale-frames-3.json", APP+"-环绕壁纸.mp4.log", APP+"-演示.mp4.log", "photo.png.log", "film.avi.log"):
            put(DELIVERY/name, "results/delivery/"+name)
        put(EVIDENCE/"stage5-manual/report-check.json", "results/manual/report-check.json")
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
    parser.add_argument("--unpacked", default="stage5-unpacked", help="TestUnpacked evidence label")
    parser.add_argument("--local-retest", help="Optional same-machine SecondDevice.ps1 -IncludeFrames run label")
    args = parser.parse_args()
    require(args.first >= 1, "first performance run must be positive")
    make_report(args.first, args.driver, args.unpacked, args.local_retest)
