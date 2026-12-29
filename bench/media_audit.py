"""Decode native media through ffmpeg. Measure only the pixels in the file."""
from pathlib import Path
import argparse
import hashlib
import json
import re
import statistics
import subprocess
import tempfile

import numpy as np


def inspect(encoder, path, size, frames, loop=False):
    width, height = map(int, size.split("x"))
    w = 320
    h = 2 * round(height * w / width / 2)
    diffs, seen, brightness = [], set(), []
    first = prev = None
    count = 0
    with tempfile.TemporaryFile() as log:
        cmd = [str(encoder), "-hide_banner", "-nostdin", "-xerror", "-nostats", "-threads", "3",
               "-i", str(path), "-map", "0:v:0", "-filter_threads", "2",
               "-vf", f"scale={w}:{h}:flags=area,format=rgb24", "-fps_mode", "passthrough",
               "-f", "rawvideo", "-"]
        with subprocess.Popen(cmd, stdout=subprocess.PIPE, stderr=log) as proc:
            while buf := proc.stdout.read(3*w*h):
                if len(buf) != 3*w*h:
                    raise RuntimeError("Decode ended inside a frame")
                seen.add(hashlib.sha256(buf).digest())
                frame = np.frombuffer(buf, dtype=np.uint8).astype(np.int16)
                brightness.append(float(np.mean(frame > 55)))
                if prev is None:
                    first = frame
                else:
                    diffs.append(float(np.mean(np.abs(frame-prev))))
                prev = frame
                count += 1
        log.seek(0)
        info = log.read().decode("utf-8", errors="replace")
    errors = []
    if proc.returncode or count != frames or not re.search(
            rf"Video:.*\b{width}x{height}\b.*\b30 fps\b", info):
        raise RuntimeError(f"Invalid video, {count} frames. {info[-1500:]}")
    wrap = float(np.mean(np.abs(prev-first)))
    mid = statistics.median(diffs)
    if loop and (len(seen) != frames or min(diffs) <= 0 or not .35*mid <= wrap <= 2.5*mid
                 or max(diffs) > 4*mid):
        errors.append("Repeated or discontinuous angular sequence")
    if min(brightness) < .00005:
        errors.append("Image has no highlights")
    with open(path, "rb") as source:
        digest = hashlib.file_digest(source, "sha256").hexdigest()
    return dict(passed=not errors, errors=errors, file=Path(path).name,
                sha256=digest,
                size=size, fps=30, frames=count, unique=len(seen), loop=loop,
                deltaRaster=[w, h], minDelta=min(diffs), medianDelta=mid, maxDelta=max(diffs),
                seam=wrap, seamRatio=wrap/mid if mid else None,
                minLit=min(brightness), maxLit=max(brightness))


if __name__ == "__main__":
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("encoder")
    cli.add_argument("path", type=Path)
    cli.add_argument("size")
    cli.add_argument("frames", type=int)
    cli.add_argument("out", type=Path)
    cli.add_argument("--loop", action="store_true")
    a = cli.parse_args()
    result = inspect(a.encoder, a.path, a.size, a.frames, a.loop)
    a.out.write_text(json.dumps(result, ensure_ascii=False, indent=2)+"\n", encoding="utf-8")
    print(result)
    if not result["passed"]:
        raise SystemExit(1)
