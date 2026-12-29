"""Generate the offline stage 3 report and a reproducible, self-contained evidence pack."""
import argparse
import base64
import html
import json
import math
import string
import sys
import zipfile
from pathlib import Path

# Reuse the stage 2 trace verifier. Importing it never generates a release.
sys.path.insert(0, str(Path(__file__).resolve().parent))
from Review import ROOT, DIST, EVIDENCE, load, digest, seal, require, stats, table_row

APP = "Aether-v030"
CASE = "相遇与合并 · 双时间线.aether"
UI = ("guide", "history", "builder", "guide-small", "history-small", "builder-small",
      "restore3", "reopen", "flow", "compatibility", "interval", "interval-small",
      "physics", "lab", "compare", "screens", "particles", "export", "encounterclip", "labclip")
GALLERY = [
    ("guide/01-start", "初次打开", "右侧可以开始第一课，也可直接进入自由探索。之后按 F1 即可再次打开指南。"),
    ("guide/02-guide", "动手练习", "在当前窗口进入真实模拟。手动放置和改写相遇都有分步提示，结束引导会保留作品。"),
    ("guide/06-suggestion", "建议位置", "按图中建议位置放置行星。虚线显示松开前的预估路径。"),
    ("guide/07-orbit", "第一次绕行", "完成一周自动暂停。按 L 可以在事件记录中找到整圈事件。"),
    ("guide/03-search", "参数手册", "输入 vX，查到速度分量的含义、单位和操作建议。也可按七类主题浏览。"),
    ("guide/10-example", "输入时看示例", "在输入框里按 F1 或点「怎么调」。显示建议时保留输入中的草稿。"),
    ("guide/12-properties", "物理属性", "质量、半径与密度相互关联。改变密度时保持半径，重新计算质量。"),
    ("guide/14-spin", "自转", "示意图解释自转轴和倾角。碰撞时用均匀球的转动惯量计算自转角动量。"),
    ("guide/15-appearance", "外观", "材质和颜色可以独立于天体类型修改。视觉倍率不会改变引力或接触半径。"),
    ("builder/02-triple", "三合星", "两颗伴星分内外两层加入。种子决定初态，成员使用相互引力。"),
    ("builder/05-belt", "小行星带", "可以切换测试粒子和双向引力。预览仅演示初始位置，长期稳定性仍需检验。"),
    ("builder/07-moons", "卫星群", "围绕选中的云冕放置三颗卫星。可以仅缩小显示倍率，让卫星露出来。"),
    ("history/03-after", "合并后", "金色标记表示这对天体接触时的质心。两条虚线保留合并前的采样路径。"),
    ("history/04-event", "事件详情", "接触发生在两个完整步之间。可以重演这个计算步，也可以提前回去调速。"),
    ("history/06-single", "只改 vX", "分支从第 287 步开始。只改赤砂的 vX，其他天体及该行星的其他分量不变。"),
    ("history/07-alternate", "改道后", "仍到达第 1280 步，三个天体都保留下来。"),
    ("history/08-both", "双时间线", "同一工程保存两条时间线。原轨道保留合并记录和自己的观察视角。"),
    ("reopen/04-repeated", "重开并复现", "独立进程读取界面另存的文件，回到第 646 步，重演至相同终点。"),
    ("builder/08-fragments", "六块碎片", "简化的六球模型使用种子确定方向，质量和体积可复核。"),
    ("history-small/04-event", "小窗口", "1000 × 660 窗口下的事件详情。两种回溯操作均可直接点击。"),
    ("compare/01-four", "同步分屏", "保留四组叠轨与同步分屏，改变视角不改变物理维度。"),
    ("interval/03-phase", "三维相图", "三轴是相对 x、y 和 vX，各自归一化。图表可拖动，数据使用原始样本。"),
]


def folder(label):
    prefix = "stage3-final-" if label == "core" else "stage3-qa-"
    if label == "encounterclip" and (EVIDENCE/(prefix+label+"-fixed")).is_dir():
        return EVIDENCE/(prefix+label+"-fixed")
    return EVIDENCE / (prefix + label)


def handbook():
    # Use exactly the wording in the shipped UI. Fail on a new syntax so a
    # category cannot silently drop out of the offline copy.
    lines = (ROOT/"engine/Parameters.cs").read_text(encoding="utf-8").splitlines()
    topics, = [json.loads(line.split("Topics=", 1)[1].rstrip(";")) for line in lines if "Topics=" in line]
    terms = []
    for line in lines:
        if line.strip().startswith("new("):
            fields = json.loads("[" + line.strip().removeprefix("new(").rstrip(",")[:-1] + "]")
            index, keys, name, unit, meaning, tip = fields
            require(all([keys, name, unit, meaning, tip]) and 0 <= index < len(topics), "invalid term")
            terms.append([index, name, unit, meaning, tip])
    require(len(topics) == 7 and len(terms) == 57 and len({term[1] for term in terms}) == 57, "check glossary")
    return json.dumps(dict(topics=topics, terms=terms), ensure_ascii=False, separators=(",", ":")).replace("<", "\\u003c")


def gallery():
    content = []
    for key, title, text in GALLERY:
        image = base64.b64encode(folder(key + ".png").read_bytes()).decode("ascii")
        content.append(dict(name=title, detail=text, data=image))
    return json.dumps(content, ensure_ascii=False, separators=(",", ":"))


def assess_frames(first, folder=folder):
    attempts = [f"perf-{i}" for i in range(1, first+3)]
    frames, old, source = [], [], []
    for i, part in enumerate(attempts, 1):
        record = load(folder(part)/"performance.json")
        trace = load(folder(part)/"frame-times.json")
        require(record["duration"] >= 60 and record["initialTexture"] == "(2560, 1440)" and
                record["worlds"] == 4 and record["bodies"] == 2 and record["quality"] == 1 and
                record["renderer"] == "forward_plus", "unexpected benchmark")
        item = stats(record, trace)
        log = (folder(part)/"godot.log").read_text(encoding="utf-8-sig")
        item["initial"] = next(row for row in log.splitlines() if row.startswith("Initial client "))
        qa = load(folder(part)/"result.json")
        item["unchanged"] = (record["unchanged"] and qa["passed"] and qa["inputIsolated"] and qa["unfocusable"] and
                             item["resolution"] == item["texture"] == item["initialTexture"] and
                             f"display pixels {item['display']} " in item["initial"] and
                             f"scale {item['scale']:g} dpi {item['dpi']}" in item["initial"] and
                             "canvas (2560, 1440)" in log)
        source.append(trace)
        if i < first:
            old.append(item)
        else:
            frames.append(item)
    def stable(series):
        return (all(r["unchanged"] for r in series) and
                len({(r["display"], r["scale"], r["dpi"], r["client"], r["gpu"]) for r in series}) == 1)
    # Select the first three consecutive comparable runs, before evaluating the timing criteria.
    require(not any(stable((old+frames)[j:j+3]) for j in range(len(old))), "earlier comparable series must be reported")
    require(stable(frames), "benchmark dimensions changed")
    require(all(r["meetsTarget"] and r["withinOnePercent"] for r in frames), "benchmark missed target")
    profiles = []
    while True:
        name = f"profile-{len(profiles)+1}" if profiles else "profile"
        require((folder(name)/"profile.json").is_file(), f"need another stable profile run: {name}")
        profile = load(folder(name)/"profile.json")
        raw = load(folder(name)/"frame-times.json")
        qa = load(folder(name)/"result.json")
        require(profile["texture"] == "(2560, 1440)" and len(profile["reports"]) == 3 and
                qa["inputIsolated"] and qa["unfocusable"], "profile incomplete")
        long = [stats(row, raw[row["mode"]]) for row in profile["reports"]]
        profiles.append(name)
        if profile["unchanged"]:
            require(qa["passed"], "profile failed")
            break
        require("profile render target, window and display remained stable" in qa["error"], "profile error")
    require(all(r["passesFrameTarget"] and r["withinOnePercent"] for r in long), "long traces missed target")
    return attempts, frames, source, old, long, profiles, profile["display"]


def slowest_cluster(traces, first):
    """Group slow frames with less than 200 ms between them on the same trace."""
    clusters = []
    for index, trace in enumerate(traces):
        seconds = 0.0
        for frame, ms in enumerate(trace):
            seconds += ms / 1000
            if ms <= 16.7:
                continue
            if not clusters or clusters[-1][0] != index or seconds - clusters[-1][3] >= .2:
                clusters.append([index, frame, seconds, seconds, 1])
            else:
                clusters[-1][3] = seconds
                clusters[-1][4] += 1
    if not clusters:
        return ""
    index, frame, start, end, count = max(clusters, key=lambda item: item[4])
    index += first - 1
    if count < 2:
        return "<p>三轮均未观察到间隔小于 0.2 秒的连续超限记录。</p>"
    return (f'<p class="hint"><button id="cluster" data-index="{index}" data-frame="{frame}">定位慢帧</button>'
            f'　按相邻超限记录间隔小于 0.2 秒分组。三轮验收中超限帧最多的一组在第 {index+1} 轮，第 {start:.2f} 到 {end:.2f} 秒间有 '
            f'<b class="warn">{count} 帧</b>超过 16.7 ms。帧间隔数据无法单独确定原因。</p>')


def build(driver, first, earlier_build=False):
    core = folder("core")/"artifacts/evidence"
    tests = load(core/"tests.json")
    results = {test: load(folder(test)/"result.json") for test in UI}
    require(tests["failed"] == 0 and tests["passed"] >= 80 and all(x["passed"] for x in results.values()), "test failure")
    require(all(x["inputIsolated"] and x["unfocusable"] for x in results.values()), "UI input isolation failure")
    require(all(results[k]["viewport"] == "(1000, 660)" for k in ("guide-small", "history-small", "builder-small", "interval-small")),
            "minimum window check missing")
    require(results["encounterclip"]["viewport"] == "(1920, 1080)" and
            results["labclip"]["viewport"] == "(1600, 900)", "capture resolution changed")
    if folder("encounterclip").name.endswith("-fixed"):
        canvas = load(folder("encounterclip")/"canvas.json")
        require('window/stretch/mode="viewport"' in canvas["settings"] and
                canvas["files"] == {str(f.relative_to(DIST/APP)): digest(f).upper()
                                    for f in (DIST/APP).rglob("*") if f.is_file()},
                "recording and published files differ")
    require(all(results[k]["checks"] for k in ("guide", "builder", "history", "reopen", "restore3")), "missing check results")
    convergence = load(core/"convergence.json")
    intervals = [load(core/"interval-review.json"), load(folder("interval")/"independent.json"),
                 load(folder("labclip")/"independent.json")]
    negative = load(core/"interval-negative.json")
    require(convergence["passed"] and all(x["passed"] for x in intervals) and negative["passed"], "interval verification")
    windows = load(folder("win-release")/"result.json")
    case = load(folder("win-release")/"encounter.json")
    mac = load(EVIDENCE/(APP+"-macOS-arm64-test")/"structure.json")
    require(windows["passed"] and len(windows["observations"]) == 20 and case["passed"], "continuation checks")
    require(len(case["comparisons"]) == 5 and all(row["exactEvents"] and row["exactBodies"] for row in case["comparisons"]), "replay mismatch")
    require(mac["structurePassed"] and windows["digest"].lower() == mac["sampleSha256"] and
            case["digest"].lower() == mac["encounterSha256"] == digest(DIST/APP/"Examples"/CASE), "transfer fixtures differ")
    require(digest(DIST/(APP+"-macOS-arm64-test.zip")) == mac["sha256"], "Mac archive mismatch")
    require(digest(DIST/APP/"Portability/continuation.aether") == mac["sampleSha256"], "Windows sample mismatch")
    require(digest(DIST/APP/"data_Aether_windows_x86_64/Aether.Physics.dll") == mac["sharedCoreSha256"], "physics builds differ")
    published = load(folder("published")/"result.json")
    pdir = folder("published")/"artifacts/evidence"
    require(load(pdir/"tests.json") == tests and published["passed"] and
            published["assembly"] == mac["sharedCoreSha256"], "published physics mismatch")
    require(len(published["matched"]) == 3 and all(digest(DIST/APP/"Examples"/name) == value
            for name, value in published["matched"].items()), "sample regeneration failed")
    sweep = load(pdir/"impact-sweep.json")
    require(sweep["passed"] and sweep["digest"] == published["assembly"] and
            sweep["count"] == sum(r["cases"] for r in sweep["records"]) == 1024 and
            all(max(r["worst"].values()) <= sweep["tolerance"] for r in sweep["records"]), "collision sweep")
    audit = load(core/"collision-review.json")
    user = load(folder("history")/"independent.json")
    exact = load(core/"encounter-reference.json")
    require(audit["passed"] and user["passed"] and exact["passed"] and len(audit["rejected"]) == 8, "encounter verification")
    for key in ("merge", "oldVx", "lines", "alternateSurfaceGap", "forkStep"):
        require(audit[key] == user[key], "user and core examples disagree: "+key)
    for part in ("reopen", "restore3"):
        data = load(folder(part)/"replay.json")
        require(data["Bodies"] == data["reproduced"] and data["hit"]["Time"] == audit["merge"]["time"],
                "replayed states or times differ")
    precision = load(folder("physics")/"precision.json")
    angles = []
    for p, a, b in zip(["2", "2.001", "2.01", "2.1"], precision["actual"], precision["reference"], strict=True):
        expect = math.degrees(convergence["reference"][p]["angle"])
        require(abs(b-expect) < 1e-8 and abs(a-expect) < math.degrees(convergence["threshold"]), "DOP853 disagreement")
        angles.append(f"<tr><th>{p}</th><td>{a:.6f}°</td><td>{expect:.6f}°</td><td>{abs(a-expect):.6f}°</td></tr>")

    attempts, frames, traces, old, long, profiles, profile_display = assess_frames(first)
    extended = (f"在 185,000 步历史后依次切换页面，每次预热 2 秒。"
                f"渲染纹理为 2560 × 1440，桌面像素为 {html.escape(profile_display)}。")
    for n, part in enumerate(profiles[:-1], 1):
        rejected = load(folder(part)/"profile.json")
        peak = max(r["max"] for r in rejected["reports"])
        extended += (f"此前第 {n} 组未通过窗口与显示条件稳定性检查，最长帧为 {peak:.2f} ms。"
                     f"复核包中保留 results/{part}。")
    prior, preface = [], ""
    notes = ""
    if old:
        notes = f"<p class='hint'>第 {first} 至 {first+2} 轮作为连续三轮验收。此前的测量均保留在表中和上方曲线里。"
        for n, row in enumerate(old, 1):
            if not row["unchanged"]:
                notes += (f"第 {n} 轮显示条件出现变化。桌面起止像素分别为 {html.escape(row['initialDisplay'])} 和 "
                          f"{html.escape(row['display'])}，渲染纹理起止尺寸为 {html.escape(row['initialTexture'])} 和 "
                          f"{html.escape(row['texture'])}。最慢帧为 {row['max']:.2f} ms。单凭这些读数无法确定停顿原因。")
        notes += "</p>"
    if earlier_build:
        for n in range(1,4):
            part = EVIDENCE / f"stage3-perf-{n}"
            prior.append(stats(load(part/"performance.json"), load(part/"frame-times.json")))
        pre = [load(EVIDENCE/f"stage3-final-perf-{n}"/"performance.json") for n in range(1,4)]
        preface = (f"<p class='hint'>复核包中另保留两版候选程序的原始数据。首版三轮中最高 P99 为 "
                   f"{max(r['p99'] for r in prior):.2f} ms。"
                   f"第二版有一轮测量中画布尺寸改变，出现 {pre[0]['max']:.2f} ms 的停顿。第三轮在运行中切换到了新手练习，"
                   "结束时场景已改变，该轮推进率无效。上述数据未计入验收。"
                   "最终程序自动验证时隔离系统输入，额外检查画布、显示条件和场景。原始记录见 results/candidate。</p>")
    modes = {"split": "四格分屏", "phase": "三维相图", "separation": "位置差曲线"}
    ui_count = sum(len(x["checks"]) for x in results.values())
    template = string.Template((ROOT/"scripts/Review3.html").read_text(encoding="utf-8"))
    report = template.substitute(
        photos=gallery(), data=json.dumps(audit["tracks"], separators=(",", ":")),
        center=json.dumps(audit["merge"]["center"]), cluster=slowest_cluster(traces[first-1:], first),
        handbook=handbook(), prior=preface, cases=f"{sweep['count']:,}",
        timeDifference=f"{max(r['worst']['time'] for r in sweep['records']):.3e}",
        checks=tests["passed"], interactions=ui_count, reviewed=sum(a["checkedStates"] for a in audit["lines"]),
        impact=f"{audit['merge']['time']:.16g}", reference=f"{exact['reference']:.16g}",
        gap=f"{audit['alternateSurfaceGap']:.6f}", before=f"{audit['oldVx']:.8f}",
        residual=f"{max(row['errors']['position'] for row in audit['lines']):.3e}",
        errors="".join(f"<tr><th>1/{round(1/r['h'])}</th><td>{r['hitError']:.3e}</td>"
                       f"<td>{r['position']:.3e}</td><td>{r['alternatePosition']:.3e}</td></tr>" for r in exact["cases"]),
        frameData=json.dumps(traces, separators=(",", ":")), worst=f"{max(r['p95'] for r in frames):.2f}",
        frameCount=f"{sum(r['frames'] for r in frames):,}", over=sum(r["over"] for r in frames),
        stats="".join(table_row(f"第 {i} 轮"+(" · 验收" if i>=first else " · 条件变化" if not r["unchanged"] else ""), r)
                      for i, r in enumerate(old+frames, 1)),
        earlier=notes, selected=first-1, desktop=html.escape(frames[0]["display"].strip("()").replace(", ", " × ")),
        scale=f"{100*frames[0]['scale']:.0f}%",
        rounds="".join(f'<button type="button" aria-pressed="{str(i==first).lower()}">第 {i} 轮</button>' for i in range(1, first+3)),
        profile_note=extended,
        extras="".join(f"<tr><th>{modes[r['mode']]}</th><td>{r['seconds']:.1f}</td><td>{r['median']:.2f}</td>"
                       f"<td>{r['p95']:.2f}</td><td>{r['p99']:.2f}</td><td>{r['max']:.2f}</td>"
                       f"<td>{r['actual']:.4f}</td></tr>" for r in long),
        hardware=html.escape(frames[0]["gpu"]+" · "+driver), sha=mac["encounterSha256"],
        binaries=mac["arm64BinariesChecked"], resources=mac["resourceHashes"], angles="".join(angles),
        failures=len(audit["rejected"])+len(negative["rejected"]),
        threshold=f"{math.degrees(convergence['threshold']):.5f}", rows=f"{sum(r['observations'] for r in intervals):,}",
        detail="".join(f"<tr><th>{name}</th><td>{s['segments']}</td><td>{s['observations']:,}</td>"
                       f"<td>{s['periapses']}</td><td>{s['half_step_checks']}</td>"
                       f"<td>{max(s['max_absolute_error']['observations.'+c+'_L'] for c in 'xyz'):.3e}</td></tr>"
                       for name, s in zip(["编辑与变步长", "界面导出", "分析演示导出"], intervals, strict=True)))
    document = DIST/(APP+"-验收报告.html")
    document.write_text(report, encoding="utf-8")
    payload = DIST/(APP+"-复核数据.zip")
    out = payload.with_suffix(".partial")
    with zipfile.ZipFile(out, "w", compression=zipfile.ZIP_DEFLATED) as package:
        package.write(document, "Review/验收报告.html")
        for name in ("replay.py", "collision_audit.py", "快速开始.txt"):
            package.write(DIST/APP/name, "Review/"+name)
        for name in ("reference.py", "encounter_reference.py", "test_replay.py", "requirements.txt"):
            package.write(ROOT/"bench"/name, "Review/"+name)
        package.write(ROOT/"docs/macOS.md", "Review/macOS.md")
        package.write(DIST/APP/"Examples"/CASE, "Review/example.aether")
        package.write(folder("history")/"accepted.aether", "Review/accepted.aether")
        package.writestr("Review/复核步骤.txt", "完整解压后在本目录运行 Python 3.12。以下六项只使用标准库。\n"
                         "python -I -B collision_audit.py example.aether --negative\n"
                         "python -I -B collision_audit.py accepted.aether --negative\n"
                         "python -I -B replay.py double\npython -I -B replay.py triple\npython -I -B replay.py demo\n"
                         "python -B test_replay.py triple\n"
                         "最后一项在临时副本中构造九类无效区间导出，检查能否检出错误。\n"
                         "example 是随包工程，accepted 是通过窗口输入另存的工程。double 来自发行版界面，"
                         "triple 来自单组改定律和全组改步长的导出，demo 来自实验分析回归。\n"
                         "另两项需要 requirements.txt 中的 NumPy 与 SciPy，在独立环境运行。读入 artifacts/evidence 下的原始数值，写出同目录参考结果。\n"
                         "python -B encounter_reference.py\npython -B reference.py\n"
                         "各项 JSON 原件见 results。restore3 和 reopen 的 replay.json 中 Bodies 和 reproduced 为第 1280 步的原线与重演结果，"
                         "alternate 记录了改道线独立续算 1 步后的状态。打开验收报告.html 可拖动查看两条轨道和实际帧间隔。Mac 实机验证待办。\n")
        for part in [*UI, "win-release", *attempts, *profiles]:
            for path in sorted(folder(part).glob("*.json")):
                package.write(path, "Review/results/"+part+"/"+path.name)
            if part in attempts or part in profiles:
                package.write(folder(part)/"godot.log", "Review/results/"+part+"/godot.log")
        package.write(folder("published")/"result.json", "Review/results/published/result.json")
        for name in ["impact-sweep.json", "tests.json"]:
            package.write(pdir/name, "Review/results/published/"+name)
        for i in range(1, len(prior)+1):
            for name in ["performance.json", "frame-times.json"]:
                package.write(EVIDENCE/f"stage3-perf-{i}"/name, f"Review/results/candidate/perf-{i}/"+name)
            for name in ["performance.json", "frame-times.json", "result.json", "godot.log"]:
                package.write(EVIDENCE/f"stage3-final-perf-{i}"/name, f"Review/results/candidate/before-isolation-{i}/"+name)
        if earlier_build:
            for capture in ("encounterclip", "encounterclip-hd"):
                part = EVIDENCE/("stage3-qa-"+capture)
                if part != folder("encounterclip") and (part/"result.json").is_file():
                    package.write(part/"result.json", f"Review/results/candidate/resized-{capture}/result.json")
        for path in sorted(core.glob("*.json")):
            package.write(path, "Review/results/core/"+path.name)
        for name in ("numerical.json", "encounter-refine.json"):
            package.write(core/name, "Review/artifacts/evidence/"+name)
        package.write(EVIDENCE/(APP+"-macOS-arm64-test")/"structure.json", "Review/results/macOS/structure.json")
        double, = [path for path in (folder("interval")/"data/Exports").iterdir() if path.is_dir()]
        demo, = [path for path in (folder("labclip")/"data/Exports").iterdir() if path.is_dir()]
        triple = Path((core/"interval-path.txt").read_text(encoding="utf-8").strip()).resolve()
        require(triple.is_relative_to(core.resolve()), "unexpected fixture path")
        for label, source in [("double", double), ("triple", triple), ("demo", demo)]:
            for file in ["observations.csv", "peri.csv", "replay.json"]:
                package.write(source/file, f"Review/{label}/{file}")
    with zipfile.ZipFile(out) as archive:
        require(not archive.testzip() and len(set(archive.namelist())) == len(archive.infolist()), "bad archive")
    out.replace(payload)
    seal(payload)
    seal(document)
    print(document, payload)
    print(f"{tests['passed']} checks, {ui_count} UI assertions, {len(GALLERY)} views, {sum(r['frames'] for r in frames)} frames")


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--driver", required=True)
    parser.add_argument("--first", type=int, default=1)
    parser.add_argument("--include-candidate", action="store_true", help="also preserve the pre-fix benchmark traces")
    args = parser.parse_args()
    require(1 <= args.first <= 50, "invalid run number")
    build(args.driver, args.first, args.include_candidate)
