"""Package without changing the signed app. Verify payloads on Windows."""
import argparse
import hashlib
import json
import plistlib
import struct
import zipfile
from pathlib import Path


def check(value, msg):
    if not value:
        raise ValueError(msg)


def assemble(source, data, output):
    with zipfile.ZipFile(source) as raw, zipfile.ZipFile(output, "x", compression=zipfile.ZIP_DEFLATED) as archive:
        for entry in raw.infolist():
            content = raw.read(entry)
            check(entry.filename.startswith("Aether.app/") and ".." not in entry.filename.split("/"), "unexpected app path")
            entry.filename = "Aether/" + entry.filename
            archive.writestr(entry, content)
        for item in sorted(data.rglob("*")):
            if not item.is_file():
                continue
            entry = zipfile.ZipInfo.from_file(item, "Aether/"+item.relative_to(data).as_posix())
            entry.create_system = 3
            entry.compress_type = zipfile.ZIP_DEFLATED
            entry.external_attr = (0o100755 if item.suffix == ".command" else 0o100644) << 16
            content = item.read_bytes()
            if item.suffix == ".command":
                content = content.replace(b"\r\n", b"\n")
            archive.writestr(entry, content)


def verify(path):
    root = "Aether/Aether.app/Contents/"
    runtime = root+"Resources/data_Aether_macos_arm64/"
    with zipfile.ZipFile(path) as z:
        check(not z.testzip(), "zip checksum mismatch")
        check(len(set(z.namelist())) == len(z.infolist()), "duplicate entries")
        info = plistlib.loads(z.read(root+"Info.plist"))
        check(info["CFBundleExecutable"] == "Aether" and info["LSArchitecturePriority"] == ["arm64"], "wrong app target")
        check(info["CFBundleShortVersionString"] == "0.6.0" and str(info["CFBundleVersion"]) == "600",
              "unexpected bundle version")
        resources = plistlib.loads(z.read(root+"_CodeSignature/CodeResources"))["files2"]
        for rel, seal in resources.items():
            check(hashlib.sha256(z.read(root+rel)).digest() == seal["hash2"], "unexpected payload "+rel)
        check({root+k for k in resources} == {f for f in z.namelist() if f.startswith(root+"Resources/") and not f.endswith("/")},
              "resource inventory does not match the export")
        exe = root+"MacOS/Aether"
        for target in [exe, "Aether/Mac.command", runtime+"createdump"]:
            check(z.getinfo(target).external_attr >> 16 & 0o111, "missing executable permissions "+target)
        command = z.read("Aether/Mac.command")
        check(command.startswith(b"#!/bin/bash\n") and b"\r" not in command, "incorrect shell script encoding")
        binaries = [exe, runtime+"createdump"] + [f for f in z.namelist() if f.endswith(".dylib")]
        for item in binaries:
            blob = z.read(item)
            magic, cpu = struct.unpack_from("<II", blob)
            check((magic, cpu) == (0xfeedfacf, 0x100000c), "not ARM64 Mach-O "+item)
            if item == exe:
                count = struct.unpack_from("<I", blob, 16)[0]
                offset, signed = 32, False
                for _ in range(count):
                    cmd, size = struct.unpack_from("<II", blob, offset)
                    if cmd == 0x1d:
                        start, length = struct.unpack_from("<II", blob, offset+8)
                        signed = length > 0 and start+length <= len(blob)
                    offset += size
                check(signed, "missing signature record")
        for file in ["Aether.dll", "Aether.Physics.dll", "GodotSharp.dll", "libcoreclr.dylib", "libhostfxr.dylib",
                     "libclrjit.dylib", "libhostpolicy.dylib", "Aether.runtimeconfig.json"]:
            check(z.getinfo(runtime+file).file_size > 0, "missing "+file)
        # The managed entry assembly targets arm64. The shared physics library
        # uses portable IL and a separate cross-device continuation fixture.
        entrypoint = z.read(runtime+"Aether.dll")
        pe = struct.unpack_from("<I", entrypoint, 0x3C)[0]
        check(entrypoint[pe:pe+4] == b"PE\0\0" and struct.unpack_from("<H", entrypoint, pe+4)[0] == 0xAA64,
              "wrong managed entry assembly architecture")
        check(z.read(root+"Resources/Aether.pck")[:4] == b"GDPC", "missing pack")
        for entry in ["replay.py", "collision_audit.py", "solution_audit.py", "macOS.md", "快速开始.txt", "实验手册.html", "Notices/Godot.txt", "Notices/dotnet-LICENSE.TXT",
                      "Notices/dotnet-THIRD-PARTY-NOTICES.TXT"]:
            check(z.getinfo("Aether/"+entry).file_size > 0, "missing package file "+entry)
        check(not any(s.endswith((".exe", ".pdb")) for s in z.namelist()), "Windows or debug files in Mac package")
        deps = json.loads(z.read(runtime+"Aether.deps.json"))
        check(deps["runtimeTarget"]["name"].endswith("/osx-arm64"), "wrong .NET RID")
        reference = json.loads(z.read("Aether/Portability/reference.json"))
        sample_hash = hashlib.sha256(z.read("Aether/Portability/continuation.aether")).hexdigest()
        check(sample_hash == reference["Sha256"].lower(), "sample mismatch")
        examples = [f for f in z.namelist() if f.startswith("Aether/Examples/") and f.endswith(".aether")]
        check(len(examples) == 10 and all(z.read(f)[:9] == b"AETHER01\n" for f in examples), "invalid examples")
        hashes = {Path(f).name: hashlib.sha256(z.read(f)).hexdigest() for f in examples}
        law = hashlib.sha256(z.read("Aether/Examples/定律对照 · 四组同初态.aether")).hexdigest()
        encounter = hashlib.sha256(z.read("Aether/Examples/相遇与合并 · 双时间线.aether")).hexdigest()
        return {"structurePassed": True, "nativeExecution": "pending Apple Silicon device",
                "version": info["CFBundleShortVersionString"], "minOS": info["LSMinimumSystemVersion"],
                "architecture": "arm64", "managedEntrypoint": "arm64",
                "sharedCoreSha256": hashlib.sha256(z.read(runtime+"Aether.Physics.dll")).hexdigest(),
                "files": len(z.infolist()), "resourceHashes": len(resources), "encounterSha256": encounter, "lawsSha256": law,
                "arm64BinariesChecked": len(binaries), "sampleSha256": sample_hash, "examples": hashes,
                "sha256": hashlib.sha256(path.read_bytes()).hexdigest()}


if __name__ == "__main__":
    p = argparse.ArgumentParser()
    p.add_argument("output", type=Path)
    p.add_argument("--source", type=Path)
    p.add_argument("--data", type=Path)
    p.add_argument("--report", type=Path)
    a = p.parse_args()
    if a.source:
        assemble(a.source, a.data, a.output)
    result = verify(a.output)
    if a.report:
        a.report.write_text(json.dumps(result, indent=2), encoding="utf-8")
    print(json.dumps(result, indent=2))
