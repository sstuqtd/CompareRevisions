"""Independently verify distributable checksums, archive integrity and Mach-O slices."""
from __future__ import annotations

from pathlib import Path, PurePosixPath
import hashlib
import plistlib
import stat
import struct
import tarfile
import zipfile

DIST = Path(__file__).resolve().parents[1] / "dist"
APP = "CompareRevisions"
ARM64, X64 = 0x0100000C, 0x01000007


def check(value, label):
    if not value:
        raise ValueError(label)
    print("PASS", label)


def cpu_types(head):
    if head[:4] == b"\xcf\xfa\xed\xfe":
        return [struct.unpack_from("<I", head, 4)[0]]
    if head[:4] in [b"\xca\xfe\xba\xbe", b"\xca\xfe\xba\xbf"]:
        step = 20 if head[3] == 0xbe else 32
        count, = struct.unpack_from(">I", head, 4)
        return [struct.unpack_from(">I", head, 8 + i * step)[0] for i in range(count)]
    return []


def validate_zip(name, arch):
    with zipfile.ZipFile(DIST / name) as z:
        check(z.testzip() is None, name + " ZIP CRCs")
        names = z.namelist()
        check(len(set(names)) == len(names) and all(not PurePosixPath(n).is_absolute()
              and ".." not in PurePosixPath(n).parts for n in names), name + " paths")
        root = APP + ".app/Contents/"
        plist = plistlib.loads(z.read(root+"Info.plist"))
        executable = root+"MacOS/"+plist["CFBundleExecutable"]
        check(executable in names and root+"Resources/"+plist["CFBundleIconFile"] in names,
              name + " app metadata and icon")
        check(z.getinfo(executable).external_attr >> 16 & stat.S_IXUSR, name + " launcher permission")
        native_count = 0
        for path in names:
            if not path.startswith(root+"MacOS/"):
                continue
            with z.open(path) as f:
                types = cpu_types(f.read(4096))
            if path == executable or path.endswith(".dylib"):
                if arch not in types:
                    raise ValueError(f"Missing CPU slice {name} {path}")
                native_count += 1
        check(native_count >= 10, f"{name} all {native_count} native files include requested architecture")
        check(all(root+"MacOS/"+n in names for n in [
            "CompareRevisions.dll", "CompareRevisions.Core.dll", "Avalonia.Native.dll",
            "libSkiaSharp.dylib", "libHarfBuzzSharp.dylib", "libAvaloniaNative.dylib",
            "libcoreclr.dylib", "libhostpolicy.dylib", "libhostfxr.dylib"]), name+" dependencies")


def main():
    checks = (DIST / "SHA256SUMS.txt").read_text("ascii").splitlines()
    for line in checks:
        digest, filename = line.split("  ", 1)
        check(Path(filename).name == filename, "checksum path " + filename)
        with (DIST/filename).open("rb") as stream:
            check(hashlib.file_digest(stream,"sha256").hexdigest() == digest,"SHA-256 "+filename)
    with zipfile.ZipFile(DIST/f"{APP}-win-x64.zip") as z:
        check(z.testzip() is None and z.read(APP+".exe") == (DIST/(APP+".exe")).read_bytes(), "Windows ZIP matches EXE")
    with tarfile.open(DIST/f"{APP}-linux-x64.tar.gz") as t:
        executable = t.getmember(f"{APP}/{APP}")
        check(executable.isfile() and executable.mode & stat.S_IXUSR and t.extractfile(executable).read(4) == b"\x7fELF",
              "Linux ELF launcher and permissions")
    validate_zip(f"{APP}-osx-arm64.zip",ARM64)
    validate_zip(f"{APP}-osx-x64.zip",X64)


if __name__ == "__main__":
    main()
