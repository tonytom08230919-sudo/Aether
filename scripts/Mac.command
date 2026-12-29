#!/bin/bash
# Launch only the bundled app. All experiment data and reports go into this run.
set -euo pipefail
cd "$(dirname "$0")"
base="$PWD"
exe="$base/Aether.app/Contents/MacOS/Aether"
out=$(mktemp -d "$base/Verification-XXXXXXXX")
echo "验收报告将写入 $out"
{ sw_vers; uname -m; sysctl -n machdep.cpu.brand_string || true; sysctl -n hw.memsize || true; } > "$out/system.txt"
codesign --verify --deep --strict --verbose=2 "$base/Aether.app" > "$out/signature.log" 2>&1 || {
    echo "签名检查未通过，请查看 $out/signature.log"
    exit 1
}
"$exe" --headless --audio-driver Dummy --log-file "$out/continuation.log" -- \
    --verify=portability --fixture="$base/Portability" --out="$out" \
    --encounter="$base/Examples/相遇与合并 · 双时间线.aether" \
    --laws="$base/Examples/定律对照 · 四组同初态.aether" --examples5="$base/Examples" --examples6="$base/Examples"
grep -Eq '"passed"[[:space:]]*:[[:space:]]*true' "$out/result.json"
grep -Eq '"platform"[[:space:]]*:[[:space:]]*"[^"]*Arm64' "$out/result.json"
grep -Eq '"passed"[[:space:]]*:[[:space:]]*true' "$out/encounter.json"
grep -Eq '"passed"[[:space:]]*:[[:space:]]*true' "$out/laws.json"
grep -Eq '"passed"[[:space:]]*:[[:space:]]*true' "$out/studio.json"
grep -Eq '"passed"[[:space:]]*:[[:space:]]*true' "$out/playback.json"
echo "续算、定律、双时间线、挑战、星团、长曝光、回放与观测工程通过"
for test in playback restore6 observer workspace guide history restore3 builder interval compare physics flow lab laws classroom lawlesson restore4 scale art sharing restore5; do
    mkdir -p "$out/$test"
    args=("--verify=$test" "--out=$out/$test" "--data=$out/$test/data")
    if [[ "$test" == "restore6" ]]; then args+=("$out/playback/cursor.aether"); fi
    if [[ "$test" == "restore3" ]]; then args+=("$out/history/accepted.aether"); fi
    if [[ "$test" == "restore4" ]]; then args+=("$out/lawlesson/accepted.aether"); fi
    if [[ "$test" == "restore5" ]]; then args+=("$out/sharing/accepted.aether"); fi
    "$exe" --windowed --resolution 1440x900 --audio-driver Dummy --log-file "$out/$test/godot.log" -- \
        "${args[@]}"
    grep -Eq '"passed"[[:space:]]*:[[:space:]]*true' "$out/$test/result.json"
    echo "完成 $test"
done
if [[ "${1:-}" == "--perf" ]]; then
    failed=0
    for n in 1 2 3; do
        dest="$out/perf-$n"
        mkdir -p "$dest"
        "$exe" --windowed --resolution 2560x1440 --borderless --disable-vsync --max-fps 120 \
            --audio-driver Dummy --log-file "$dest/godot.log" -- \
            --verify=perf --duration=60 --data="$dest/data" --out="$dest"
        grep -Eq '"passed"[[:space:]]*:[[:space:]]*true' "$dest/result.json"
        if ! grep -Eq '"meetsTarget"[[:space:]]*:[[:space:]]*true' "$dest/performance.json" ||
           ! grep -Eq '"withinOnePercent"[[:space:]]*:[[:space:]]*true' "$dest/performance.json"; then
            echo "第 $n 轮未达到 Windows 参考指标。请检查帧时间与实际推进率。"
            failed=1
        fi
        echo "帧时间已写入 $dest/performance.json"
    done
    if [[ "$failed" -ne 0 ]]; then echo "保留上述报告，Mac 性能需进一步复核。"; exit 2; fi
fi
echo "自动测试完成，报告目录 $out"
