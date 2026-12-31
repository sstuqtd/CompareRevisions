"""Build the offline .NET desktop releases, preserving Unix execute bits even on Windows."""
from __future__ import annotations

import argparse
import hashlib
import io
import json
import os
import pathlib
import plistlib
import shutil
import stat
import struct
import subprocess
import tarfile
import time
import xml.etree.ElementTree as ET
import zipfile

ROOT = pathlib.Path(__file__).resolve().parents[1]
PROJECT = ROOT / "src" / "CompareRevisions"
DIST = ROOT / "dist"
PUBLISH = ROOT / "artifacts" / "publish"
TARGETS = ("win-x64", "linux-x64", "osx-arm64", "osx-x64")
APP = "CompareRevisions"
VERSION = ET.parse(ROOT / "Directory.Build.props").findtext("./PropertyGroup/Version")
ICON = PROJECT / "Assets" / "app.icns"


def dotnet() -> str:
    local = ROOT / ".tools" / "dotnet" / ("dotnet.exe" if os.name == "nt" else "dotnet")
    return str(local) if local.exists() else "dotnet"


def publish(rid: str) -> None:
    path = PUBLISH / rid
    flags = ["-p:DebugType=None", "-p:DebugSymbols=false"]
    if not rid.startswith("osx-"):
        flags += ["-p:PublishSingleFile=true", "-p:IncludeNativeLibrariesForSelfExtract=true",
                  "-p:EnableCompressionInSingleFile=true"]
    subprocess.run([dotnet(), "publish", str(PROJECT), "-c", "Release", "-r", rid,
                    "--self-contained", "true", "-o", str(path), *flags], check=True, cwd=ROOT)


def notices(rid: str) -> bytes:
    info = json.loads((PROJECT / "obj" / "project.assets.json").read_text("utf-8-sig"))
    roots = list(map(pathlib.Path, info["packageFolders"]))
    lines = [f"{APP} {VERSION} - Third-party software notices\n",
             "This build uses the following NuGet packages. Some are build-time or platform-specific.",
             "Inter typeface: The Inter Project Authors (SIL Open Font License 1.1).",
             "Subversion is invoked separately and is not included in this distribution.\n"]
    texts: dict[str, list[str]] = {}

    def add_text(file: pathlib.Path, name: str) -> None:
        text = file.read_text("utf-8-sig", errors="replace").strip()
        if text:
            texts.setdefault(text, []).append(name)

    def include(folder: pathlib.Path, name: str) -> None:
        for file in sorted(folder.iterdir()):
            if file.is_file() and file.stem.lower() in {"license", "third-party-notices", "notice"}:
                add_text(file, name + " " + file.name)

    for dep, package in sorted(info["libraries"].items()):
        if package["type"] != "package":
            continue
        pkg = next((root / package["path"] for root in roots if (root / package["path"]).is_dir()), None)
        if not pkg:
            raise FileNotFoundError(package["path"])
        meta = ET.parse(next(pkg.glob("*.nuspec"))).find("{*}metadata")
        assert meta is not None
        license_type = meta.findtext("{*}license", "see package")
        author = meta.findtext("{*}copyright") or meta.findtext("{*}authors", "")
        lines.append(f"{dep}    {license_type}    {author}")
        include(pkg, dep)
    for file in sorted((ROOT / "build" / "licenses").glob("*.txt")):
        add_text(file, file.stem)
    runtime_version = None
    if (PUBLISH / rid / (APP + ".runtimeconfig.json")).exists():
        cfg = json.loads((PUBLISH / rid / (APP + ".runtimeconfig.json")).read_text("utf-8-sig"))
        runtime_version = next((f["version"] for f in cfg["runtimeOptions"]["includedFrameworks"]
                                if f["name"] == "Microsoft.NETCore.App"), None)
    if not runtime_version:
        runtime_version = (subprocess.check_output([dotnet(), "--list-runtimes"], encoding="utf-8", errors="replace")
                           .split("Microsoft.NETCore.App ")[-1].split(" ")[0])
    runtime = next((p / ("microsoft.netcore.app.runtime." + rid) / runtime_version for p in roots
                    if (p / ("microsoft.netcore.app.runtime." + rid) / runtime_version).is_dir()), None)
    if runtime is None:
        candidates = [f for root in roots for f in (root / ("microsoft.netcore.app.runtime." + rid)).glob("10.0.*") if f.is_dir()]
        if candidates:
            runtime = max(candidates, key=lambda p: int(p.name.split(".")[2]))
    if runtime is not None:
        include(runtime, f".NET runtime {rid} {runtime.name}")
    for text, sources in texts.items():
        lines.extend(["\n" + "-" * 72, "\n".join(sources), "", text])
    return ("\n".join(lines) + "\n").encode("utf-8")


def file_hash(path: pathlib.Path) -> str:
    with path.open("rb") as f:
        return hashlib.file_digest(f, "sha256").hexdigest()


def zip_add(z: zipfile.ZipFile, name: str, content: bytes, executable: bool = False) -> None:
    entry = zipfile.ZipInfo(name, time.localtime()[:6])
    entry.create_system = 3
    entry.external_attr = (stat.S_IFREG | (0o755 if executable else 0o644)) << 16
    z.writestr(entry, content, compress_type=zipfile.ZIP_DEFLATED, compresslevel=6)


def tar_add(t: tarfile.TarFile, name: str, content: bytes, executable: bool = False) -> None:
    entry = tarfile.TarInfo(f"{APP}/{name}")
    entry.mode = 0o755 if executable else 0o644
    entry.mtime = int(time.time())
    entry.size = len(content)
    t.addfile(entry, io.BytesIO(content))


def release_docs() -> dict[str, bytes]:
    """Keep the packaged README, quick starts and screenshots usable offline."""
    files = {name: (ROOT / name).read_bytes() for name in
             ("README.md", "README.en.md", "DEVELOPMENT.md", "LICENSE", "docs/examples/da-DK.json")}
    for locale in sorted((ROOT / "src/CompareRevisions.Core/Locales").glob("*.json")):
        suffix = {"zh-CN": "zh", "en-US": "en"}.get(locale.stem, locale.stem)
        for view in ("compare", "languages"):
            name = f"docs/screenshots/{view}-{suffix}.png"
            files[name] = (ROOT / name).read_bytes()
    for guide in sorted((ROOT / "docs/i18n").glob("*.md")):
        # The repository's JSON source files are not part of the installed app.
        text = guide.read_text("utf-8").replace(
            "](../../src/", f"](https://github.com/sstuqtd/CompareRevisions/blob/v{VERSION}/src/")
        files[guide.relative_to(ROOT).as_posix()] = text.encode("utf-8")
    return files


def package(rid: str) -> pathlib.Path:
    directory = PUBLISH / rid
    docs = release_docs()
    notes = notices(rid)
    if rid == "win-x64":
        exe = directory / f"{APP}.exe"
        target = DIST / exe.name
        if not target.exists() or file_hash(target) != file_hash(exe):
            shutil.copyfile(exe, target)
        output = DIST / f"{APP}-{rid}.zip"
        with zipfile.ZipFile(output, "w") as z:
            zip_add(z, exe.name, exe.read_bytes(), True)
            for name, data in docs.items():
                zip_add(z, name, data)
            zip_add(z, "THIRD-PARTY-NOTICES.txt", notes)
        (DIST / "THIRD-PARTY-NOTICES.txt").write_bytes(notes)
    elif rid == "linux-x64":
        output = DIST / f"{APP}-{rid}.tar.gz"
        with tarfile.open(output, "w:gz", compresslevel=6) as t:
            tar_add(t, APP, (directory / APP).read_bytes(), True)
            tar_add(t, "app.png", (PROJECT / "Assets" / "app.png").read_bytes())
            for name, data in docs.items():
                tar_add(t, name, data)
            tar_add(t, "THIRD-PARTY-NOTICES.txt", notes)
    else:
        # .NET emits a native Mach-O launcher for each CPU, with its runtime next to it.
        output = DIST / f"{APP}-{rid}.zip"
        root = f"{APP}.app/Contents/"
        plist = {
            "CFBundleIdentifier": "local.comparerevisions.desktop",
            "CFBundleName": APP, "CFBundleDisplayName": APP,
            "CFBundlePackageType": "APPL", "CFBundleExecutable": APP,
            "CFBundleIconFile": "app.icns", "CFBundleShortVersionString": VERSION,
            "CFBundleVersion": VERSION, "CFBundleInfoDictionaryVersion": "6.0",
            "CFBundleDevelopmentRegion": "zh_CN", "NSHighResolutionCapable": True,
            "NSPrincipalClass": "NSApplication", "LSMinimumSystemVersion": "14.0"
        }
        with zipfile.ZipFile(output, "w") as z:
            zip_add(z, root + "Info.plist", plistlib.dumps(plist))
            zip_add(z, root + "Resources/app.icns", ICON.read_bytes())
            for file in sorted(directory.rglob("*")):
                if file.is_file() and file.suffix not in {".pdb", ".xml"}:
                    name = root + "MacOS/" + file.relative_to(directory).as_posix()
                    zip_add(z, name, file.read_bytes(), file.name == APP or file.suffix == ".dylib")
            for name, data in docs.items():
                zip_add(z, name, data)
            zip_add(z, "THIRD-PARTY-NOTICES.txt", notes)
    return output


def verify(path: pathlib.Path, rid: str) -> None:
    if rid == "linux-x64":
        with tarfile.open(path, "r:gz") as t:
            native = t.getmember(f"{APP}/{APP}")
            assert native.mode & 0o111
            binary = t.extractfile(native).read()
            assert binary[:4] == b"\x7fELF" and struct.unpack_from("<H", binary, 18)[0] == 0x3E
            assert binary == (PUBLISH / rid / APP).read_bytes()
        return
    with zipfile.ZipFile(path) as z:
        assert z.testzip() is None
        if rid == "win-x64":
            native = z.read(f"{APP}.exe")
            assert native == (DIST / f"{APP}.exe").read_bytes() and native[:2] == b"MZ"
            assert struct.unpack_from("<H", native, struct.unpack_from("<I", native, 60)[0] + 4)[0] == 0x8664
        else:
            root = f"{APP}.app/Contents/"
            plist = plistlib.loads(z.read(root + "Info.plist"))
            assert plist["CFBundleExecutable"] == APP and plist["CFBundlePackageType"] == "APPL"
            assert z.read(root + "Resources/app.icns")[:4] == b"icns"
            prefix = root + "MacOS/"
            assert (z.getinfo(prefix + APP).external_attr >> 16) & 0o111
            for name in [APP, "libhostfxr.dylib", "libcoreclr.dylib"]:
                binary = z.read(prefix + name)
                assert binary[:4] == b"\xcf\xfa\xed\xfe"
                assert struct.unpack_from("<I", binary, 4)[0] == (0x0100000C if rid == "osx-arm64" else 0x01000007)
            for name in ["libAvaloniaNative.dylib", "libSkiaSharp.dylib", "libHarfBuzzSharp.dylib",
                         "CompareRevisions.dll", "CompareRevisions.Core.dll", "Avalonia.Controls.DataGrid.dll",
                         "CompareRevisions.runtimeconfig.json", "CompareRevisions.deps.json"]:
                assert z.getinfo(prefix + name).file_size > 0, name


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--rid", choices=TARGETS, action="append")
    parser.add_argument("--pack-only", action="store_true")
    args = parser.parse_args()
    DIST.mkdir(exist_ok=True)
    outputs: list[pathlib.Path] = []
    for rid in args.rid or TARGETS:
        if not args.pack_only:
            publish(rid)
        path = package(rid)
        verify(path, rid)
        print(f"PASS {path.name} {path.stat().st_size:,} bytes", flush=True)
        outputs.append(path)
        if rid == "win-x64":
            outputs.append(DIST / f"{APP}.exe")
    for name, data in release_docs().items():
        target = DIST / name
        target.parent.mkdir(parents=True, exist_ok=True)
        target.write_bytes(data)
    checksums = "".join(f"{file_hash(path)}  {path.name}\n" for path in sorted(outputs))
    (DIST / "SHA256SUMS.txt").write_text(checksums, encoding="ascii", newline="\n")


if __name__ == "__main__":
    main()
