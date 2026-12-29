"""Build a self-contained Chinese assessment and archive raw test data."""
import argparse
import base64
import hashlib
import html
import json
import math
import string
import zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
DIST = ROOT / "dist"
EVIDENCE = ROOT / "artifacts/evidence"
UI = ["flow", "compatibility", "interval", "interval-small", "physics", "lab", "compare", "screens", "export"]
SHOTS = [
    ("compare/01-four", "同步分屏", "点击画面切换主宇宙。四组时钟同步，可共用主组或各用自己的参考系。"),
    ("interval/03-phase", "三维相图", "三轴是相对位置 x、y 与速度分量 vₓ。各轴独立缩放，旋转只改变视角。"),
    ("interval/05-divergence", "微扰曲线", "保持定律，沿次星的速度 Z 分量增加 0、δ、2δ、3δ。位置差取相对位置矢量之差的长度。"),
    ("interval/07-observatory", "共转读数", "距离与径向速度在各参考系中一致。旋转坐标的速度还需扣除坐标轴的转动。"),
    ("interval/02-replayed", "区间复算", "按改变步长的时刻分段。每段独立用 h 和 h/2 计算，列出终点最大位置差与速度差。"),
    ("physics/02-precision", "百周期复核", "比较各组第 100 次近心点，初始近心点按第 0 次计。"),
    ("screens/01-full", "空间视角", "同一场景由空间镜头观察。"),
    ("screens/02-top", "正交俯视", "只切换镜头。场景仍使用三维积分，保留高度和垂直速度。"),
]


def require(condition, message):
    if not condition:
        raise ValueError(message)


def load(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def digest(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def seal(path):
    path.with_name(path.name+".sha256").write_text(digest(path)+"  "+path.name+"\n", encoding="utf-8")


def stats(row, intervals):
    ordered = sorted(intervals)
    require(row["frames"] == len(ordered) and ordered[0] > 0, "invalid frame count")
    for name, q in [("median", .5), ("p95", .95), ("p99", .99), ("max", 1)]:
        require(row[name] == ordered[math.ceil(q*len(ordered))-1], f"{name} does not match raw trace")
    duration = row.get("duration", row.get("elapsed"))
    require(abs(sum(intervals)/1000-duration) < .002, "sampling duration mismatch")
    require(row["h"] == 1/1024 and row["requested"] == 1.5, "reference settings changed")
    require(abs(row["steps"]*row["h"]/duration-row["actual"]) < 1e-8, "simulation rate mismatch")
    require(row["withinOnePercent"] == (abs(row["actual"]/row["requested"]-1) <= .01), "rate assessment")
    require(row.get("meetsTarget", row.get("passesFrameTarget")) == (row["p95"] <= 16.7), "frame assessment")
    row["over"] = sum(t > 16.7 for t in intervals)
    row["seconds"] = duration
    return row


def table_row(label, row):
    return (f"<tr><th>{label}</th><td>{row['frames']:,}</td><td>{row['median']:.2f}</td>"
            f"<td class=\"{'pass' if row['p95'] <= 16.7 else 'warn'}\">{row['p95']:.2f}</td>"
            f"<td>{row['p99']:.2f}</td><td>{row['max']:.2f}</td><td>{row['over']}</td>"
            f"<td>{row['actual']:.4f}</td><td>{row['peakMiB']:.1f}</td></tr>")


def gallery(prefix):
    buttons, sections = [], []
    for i, (path, name, caption) in enumerate(SHOTS):
        data = base64.b64encode((EVIDENCE/(prefix+"-"+path+".png")).read_bytes()).decode()
        buttons.append(f'<button type="button" aria-pressed="{str(i == 0).lower()}" aria-controls="shot-{i}">{name}</button>')
        sections.append(f'<figure id="shot-{i}"{"" if i == 0 else " hidden"}>'
                        f'<img alt="{name}" src="data:image/png;base64,{data}"><figcaption>{caption}</figcaption></figure>')
    return "".join(buttons), "".join(sections)

def build(name, prefix, driver, first):
    def folder(part):
        return EVIDENCE/(prefix+"-"+part)
    core = folder("core")/"artifacts/evidence"
    results = {test: load(folder(test)/"result.json") for test in UI}
    tests = load(core/"tests.json")
    convergence = load(core/"convergence.json")
    independent = [load(core/"interval-review.json"), load(folder("interval")/"independent.json"),
                   load(folder("labclip")/"independent.json")]
    rejected = load(core/"interval-negative.json")
    windows = load(folder("win-release")/"result.json")
    mac = load(EVIDENCE/(name+"-macOS-arm64-test")/"structure.json")
    precision = load(folder("physics")/"precision.json")
    require(tests["failed"] == 0 and all(x["passed"] for x in results.values()), "test failures")
    require(convergence["passed"] and all(x["passed"] for x in independent) and rejected["passed"], "science checks")
    require(windows["passed"] and len(windows["observations"]) == 20, "continuation checks")
    require(mac["structurePassed"] and windows["digest"].lower() == mac["sampleSha256"], "different transfer fixtures")
    require(digest(DIST/(name+"-macOS-arm64-test.zip")) == mac["sha256"], "Mac archive mismatch")
    require(digest(DIST/name/"Portability/continuation.aether") == mac["sampleSha256"], "Windows sample mismatch")
    require(digest(DIST/name/"data_Aether_windows_x86_64/Aether.Physics.dll") == mac["sharedCoreSha256"],
            "managed physics library differs between builds")
    angles = []
    for p, a, b in zip(["2", "2.001", "2.01", "2.1"], precision["actual"], precision["reference"], strict=True):
        expect = math.degrees(convergence["reference"][p]["angle"])
        require(abs(b-expect) < 1e-8 and abs(a-expect) < math.degrees(convergence["threshold"]), "DOP853 disagreement")
        angles.append(f"<tr><th>{p}</th><td>{a:.6f}°</td><td>{expect:.6f}°</td><td>{abs(a-expect):.6f}°</td></tr>")
    perf, traces, prior = [], [], []
    attempts = [f"perf-{i}" for i in range(1, first+3)]
    for i in range(1, first+3):
        base = folder(f"perf-{i}")
        run = load(base/"performance.json")
        trace = load(base/"frame-times.json")
        require(run["duration"] >= 60 and run["texture"] == "(2560, 1440)" and run["worlds"] == 4 and
                run["bodies"] == 2 and run["quality"] == 1 and run["renderer"] == "forward_plus", "unexpected benchmark")
        item = stats(run, trace)
        if i < first:
            prior.append(item)
        else:
            perf.append(item)
            traces.append(trace)
    profile = load(folder("profile")/"profile.json")
    long_traces = load(folder("profile")/"frame-times.json")
    modes = {"split": "四格分屏", "phase": "三维相图", "separation": "位置差曲线"}
    require(profile["texture"] == "(2560, 1440)" and len(profile["reports"]) == 3, "profile incomplete")
    long = [stats(row, long_traces[row["mode"]]) for row in profile["reports"]]
    require(all(r["meetsTarget"] and r["withinOnePercent"] for r in perf), "benchmark outside target")
    require(all(r["passesFrameTarget"] and r["withinOnePercent"] for r in long), "chart outside target")
    n_ui = sum(len(data["checks"]) for data in results.values())
    header, photos = gallery(prefix)
    template = string.Template((ROOT/"scripts/Review.html").read_text(encoding="utf-8"))
    report = template.substitute(
        checks=tests["passed"], interactions=n_ui, rows=f"{sum(r['observations'] for r in independent):,}",
        worst=f"{max(r['p95'] for r in perf):.2f}", frameData=json.dumps(traces, separators=(",", ":")),
        photos=photos, header=header, angles="".join(angles),
        stats="".join(table_row(f"第 {i} 轮", row) for i, row in enumerate(perf, first)),
        prior="".join(table_row(f"第 {i} 轮", row) for i, row in enumerate(prior, 1)),
        prior_hidden="" if prior else "hidden",
        rounds="".join(f'<button type="button" aria-pressed="{str(i==first).lower()}">第 {i} 轮</button>' for i in range(first, first+3)),
        extras="".join(f"<tr><th>{modes[r['mode']]}</th><td>{r['seconds']:.1f}</td><td>{r['median']:.2f}</td>"
                       f"<td class=pass>{r['p95']:.2f}</td><td>{r['p99']:.2f}</td><td>{r['max']:.2f}</td>"
                       f"<td>{r['actual']:.4f}</td></tr>" for r in long),
        hardware=html.escape(perf[0]["gpu"]+" · "+driver), sha=mac["sampleSha256"],
        binaries=mac["arm64BinariesChecked"], resources=mac["resourceHashes"],
        monitor=html.escape("，".join(dict.fromkeys(f"{p['display']} · {p['dpi']} dpi" for p in perf))),
        failures=len(rejected["rejected"]), threshold=f"{math.degrees(convergence['threshold']):.5f}",
        detail="".join(f"<tr><th>{label}</th><td>{s['segments']}</td><td>{s['observations']:,}</td>"
                       f"<td>{s['periapses']}</td><td>{s['half_step_checks']}</td>"
                       f"<td>{max(s['max_absolute_error']['observations.'+c+'_L'] for c in 'xyz'):.3e}</td></tr>"
                       for label, s in zip(["编辑与变步长", "界面导出", "演示导出"], independent, strict=True)))

    document = DIST/(name+"-验收报告.html")
    document.write_text(report, encoding="utf-8")
    payload = DIST/(name+"-复核数据.zip")
    out = payload.with_suffix(".partial")
    with zipfile.ZipFile(out, "w", compression=zipfile.ZIP_DEFLATED) as package:
        package.write(document, "Review/验收报告.html")
        package.write(DIST/name/"replay.py", "Review/replay.py")
        package.write(ROOT/"docs/macOS.md", "Review/macOS.md")
        package.write(ROOT/"docs/快速开始.txt", "Review/快速开始.txt")
        package.writestr("Review/复核步骤.txt", "完整解压后在本目录运行 Python 3.10 或更高版本。\n"
                         "python -I -B replay.py double\npython -I -B replay.py triple\npython -I -B replay.py demo\n"
                         "double 来自发行版界面，triple 来自单组改定律和全组改步长的导出，demo 来自演示视频中的实验。\n"
                         "统计与截图请打开验收报告.html。各目录保留原始 JSON。Mac 仅静态检查。\n")
        for part in UI+["win-release", *attempts, "profile", "labclip"]:
            for path in sorted(folder(part).glob("*.json")):
                package.write(path, "Review/results/"+part+"/"+path.name)
        for item in ["tests.json", "convergence.json", "interval-review.json", "interval-negative.json"]:
            package.write(core/item, "Review/results/core/"+item)
        package.write(EVIDENCE/(name+"-macOS-arm64-test")/"structure.json", "Review/results/macOS/structure.json")
        double, = [part for part in (folder("interval")/"data/Exports").iterdir() if part.is_dir()]
        demo, = [part for part in (folder("labclip")/"data/Exports").iterdir() if part.is_dir()]
        triple = Path((core/"interval-path.txt").read_text(encoding="utf-8").strip()).resolve()
        require(triple.is_relative_to(core.resolve()), "unexpected fixture path")
        for label, source in [("double", double), ("triple", triple), ("demo", demo)]:
            for file in ["observations.csv", "peri.csv", "replay.json"]:
                package.write(source/file, f"Review/{label}/{file}")
    with zipfile.ZipFile(out) as archive:
        require(archive.testzip() is None, "broken raw evidence")
    out.replace(payload)
    seal(payload)
    seal(document)
    print(document, payload)
    print(f"{tests['passed']} core checks, {n_ui} UI checks, {sum(r['frames'] for r in perf)} frames.")


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--name", default="Aether-v020")
    parser.add_argument("--prefix", default="stage2")
    parser.add_argument("--driver", required=True)
    parser.add_argument("--first", type=int, default=1, help="first of three consecutive comparable runs")
    args = parser.parse_args()
    for label in (args.name, args.prefix):
        require(label and all(c.isalnum() or c in "-_" for c in label), "use a simple label")
    require(1 <= args.first <= 50, "invalid first run")
    build(args.name, args.prefix, args.driver, args.first)
