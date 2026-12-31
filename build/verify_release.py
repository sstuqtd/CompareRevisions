"""Independently verify distributable checksums, archive integrity and Mach-O slices."""
from __future__ import annotations

from pathlib import Path, PurePosixPath
import hashlib
import plistlib
import re
import stat
import struct
import tarfile
import xml.etree.ElementTree as ET
import zipfile

ROOT = Path(__file__).resolve().parents[1]
DIST = ROOT / "dist"
APP = "CompareRevisions"
VERSION = ET.parse(ROOT / "Directory.Build.props").findtext("./PropertyGroup/Version")
ARM64, X64 = 0x0100000C, 0x01000007


def check(value, label):
    if not value:
        raise ValueError(label)
    print("PASS", label)


def validate_docs(read, label):
    languages = {p.stem for p in (ROOT / "src/CompareRevisions.Core/Locales").glob("*.json")}
    guides = [f"docs/i18n/{code}.md" for code in sorted(languages - {"zh-CN", "en-US"})]
    screenshots = set()
    for name in ["README.md", "README.en.md", *guides]:
        text = read(name).decode("utf-8")
        for asset in ["CompareRevisions-win-x64.zip", "CompareRevisions-linux-x64.tar.gz",
                      "CompareRevisions-osx-arm64.zip", "CompareRevisions-osx-x64.zip", "SHA256SUMS.txt"]:
            if f"/releases/download/v{VERSION}/{asset})" not in text:
                raise ValueError(f"{label}: missing {asset} link in {name}")
        if name.startswith("README") and not all(f"]({p})" in text for p in guides):
            raise ValueError(f"{label}: incomplete language menu in {name}")
        sample = "docs/examples/da-DK.json" if name.startswith("README") else "../examples/da-DK.json"
        if f"]({sample})" not in text or f"/releases/tag/v{VERSION})" not in text:
            raise ValueError(f"{label}: missing language example or release notes in {name}")
        suffix = {"README.md": "zh", "README.en.md": "en"}.get(name, Path(name).stem)
        base = "docs/screenshots" if name.startswith("README") else "../screenshots"
        images = re.findall(r"!\[[^\]]*\]\(([^)]+)\)", text)
        expected = [f"{base}/{view}-{suffix}.png" for view in ("compare", "languages")]
        if sorted(images) != expected:
            raise ValueError(f"{label}: wrong screenshot language in {name}")
        for image in images:
            path = "docs/screenshots/" + PurePosixPath(image).name
            data = read(path)
            digest = hashlib.sha256(data).digest()
            if data != (ROOT / path).read_bytes() or digest in screenshots or not data.startswith(b"\x89PNG\r\n\x1a\n"):
                raise ValueError(f"{label}: missing, duplicate or stale screenshot {path}")
            screenshots.add(digest)
    for name in ["LICENSE", "DEVELOPMENT.md", "docs/examples/da-DK.json"]:
        if read(name) != (ROOT / name).read_bytes():
            raise ValueError(f"{label}: unexpected contents of {name}")
    print(f"PASS {label} documentation and v{VERSION} links for {len(languages)} locales")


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
        check(plist["CFBundleShortVersionString"] == plist["CFBundleVersion"] == VERSION, name + " version")
        validate_docs(z.read, name)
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
        validate_docs(z.read, "Windows")
        check(z.testzip() is None and z.read(APP+".exe") == (DIST/(APP+".exe")).read_bytes(), "Windows ZIP matches EXE")
    with tarfile.open(DIST/f"{APP}-linux-x64.tar.gz") as t:
        executable = t.getmember(f"{APP}/{APP}")
        check(executable.isfile() and executable.mode & stat.S_IXUSR and t.extractfile(executable).read(4) == b"\x7fELF",
              "Linux ELF launcher and permissions")
        # Read in archive order to avoid decompressing the executable once per locale.
        docs = {m.name.removeprefix(APP + "/"): t.extractfile(m).read()
                for m in t if m.isfile() and m.name != executable.name}
        validate_docs(docs.__getitem__, "Linux")
    validate_zip(f"{APP}-osx-arm64.zip",ARM64)
    validate_zip(f"{APP}-osx-x64.zip",X64)


if __name__ == "__main__":
    main()
