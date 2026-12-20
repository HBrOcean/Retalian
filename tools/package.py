#!/usr/bin/env python3
"""Assemble a per-platform release archive from `dotnet publish` output.

usage: package.py <rid> <publish_dir> <out_dir>

Layouts:
  win-*    -> Retalian-<rid>.zip      (Retalian/Retalian.exe + Assets/, bundled 7z.exe + 7z.dll)
  linux-*  -> Retalian-<rid>.tar.gz   (Retalian/Retalian + Assets/, bundled static 7zzs)
  osx-*    -> Retalian-<rid>.zip      (Retalian.app/Contents/{Info.plist,MacOS/...}, bundled 7zz)
"""

import gzip
import shutil
import sys
import tarfile
import zipfile
from pathlib import Path

APP = "Retalian"
# 每个 RID 中随包内置的 7-Zip 引擎文件名（位于 <publish_dir>/Assets/7z/）
ENGINES = {
    "win-x64": "7z.exe",
    "win-arm64": "7z.exe",
    "linux-x64": "7zzs",
    "linux-arm64": "7zzs",
    "osx-x64": "7zz",
    "osx-arm64": "7zz",
}

MOD_EXEC = 0o755
MOD_FILE = 0o644
FIXED_MTIME = 1767225600  # 2026-01-01T00:00:00Z，保证归档可复现
ZIP_DATE = (2026, 1, 1, 0, 0, 0)

MAC_INFO_PLIST = """<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
  <key>CFBundleDevelopmentRegion</key><string>zh_CN</string>
  <key>CFBundleDisplayName</key><string>Retalian</string>
  <key>CFBundleExecutable</key><string>Retalian</string>
  <key>CFBundleIdentifier</key><string>io.github.hbrocean.retalian</string>
  <key>CFBundleInfoDictionaryVersion</key><string>6.0</string>
  <key>CFBundleName</key><string>Retalian</string>
  <key>CFBundlePackageType</key><string>APPL</string>
  <key>CFBundleShortVersionString</key><string>1.0.0</string>
  <key>CFBundleVersion</key><string>1.0.0</string>
  <key>LSMinimumSystemVersion</key><string>11.0</string>
  <key>NSHighResolutionCapable</key><true/>
</dict>
</plist>
"""


def collect(publish: Path, rid: str):
    """Return [(source_path, relative_path, unix_mode)] for the app executable and Assets/."""
    main_name = "Retalian.exe" if rid.startswith("win-") else "Retalian"
    main = publish / main_name
    if not main.is_file():
        sys.exit(f"missing app executable: {main}")
    engine = publish / "Assets" / "7z" / ENGINES[rid]
    if not engine.is_file():
        sys.exit(f"missing bundled 7-Zip engine: {engine}")

    files = [(main, main_name, MOD_EXEC)]
    for p in sorted((publish / "Assets").rglob("*")):
        if p.is_file():
            rel = p.relative_to(publish).as_posix()
            files.append((p, rel, MOD_EXEC if p == engine else MOD_FILE))
    return files


def zip_entry(z: zipfile.ZipFile, arcname: str, src: Path, mode: int, compress: bool):
    info = zipfile.ZipInfo(arcname, date_time=ZIP_DATE)
    info.create_system = 3  # Unix，macOS 归档实用工具据此还原可执行位
    info.external_attr = (0o100000 | mode) << 16
    info.compress_type = zipfile.ZIP_DEFLATED if compress else zipfile.ZIP_STORED
    with open(src, "rb") as f, z.open(info, "w") as dst:
        shutil.copyfileobj(f, dst, 1024 * 1024)


def pack_zip(files, out_file: Path, root: str):
    with zipfile.ZipFile(out_file, "w", zipfile.ZIP_DEFLATED) as z:
        for src, rel, mode in files:
            zip_entry(z, f"{root}/{rel}", src, mode, compress=True)


def pack_linux(files, out_file: Path):
    with open(out_file, "wb") as raw, \
            gzip.GzipFile(filename="", mode="wb", fileobj=raw, mtime=FIXED_MTIME) as gz, \
            tarfile.open(fileobj=gz, mode="w", format=tarfile.PAX_FORMAT) as tar:
        for src, rel, mode in files:
            info = tarfile.TarInfo(f"{APP}/{rel}")
            info.size = src.stat().st_size
            info.mode = mode
            info.mtime = FIXED_MTIME
            info.uid = info.gid = 0
            info.uname = info.gname = ""
            with open(src, "rb") as f:
                tar.addfile(info, f)


def pack_macos(files, out_file: Path):
    with zipfile.ZipFile(out_file, "w", zipfile.ZIP_DEFLATED) as z:
        plist = zipfile.ZipInfo(f"{APP}.app/Contents/Info.plist", date_time=ZIP_DATE)
        plist.create_system = 3
        plist.external_attr = (0o100000 | MOD_FILE) << 16
        plist.compress_type = zipfile.ZIP_DEFLATED
        z.writestr(plist, MAC_INFO_PLIST)
        for src, rel, mode in files:
            zip_entry(z, f"{APP}.app/Contents/MacOS/{rel}", src, mode, compress=True)


def main():
    if len(sys.argv) != 4:
        sys.exit(f"usage: {Path(sys.argv[0]).name} <rid> <publish_dir> <out_dir>")
    rid, publish, out = sys.argv[1], Path(sys.argv[2]), Path(sys.argv[3])
    if rid not in ENGINES:
        sys.exit(f"unknown rid '{rid}', expected one of: {', '.join(ENGINES)}")
    if not publish.is_dir():
        sys.exit(f"publish dir not found: {publish}")

    files = collect(publish, rid)
    out.mkdir(parents=True, exist_ok=True)
    if rid.startswith("linux-"):
        archive = out / f"{APP}-{rid}.tar.gz"
        if archive.exists():
            archive.unlink()
        pack_linux(files, archive)
    elif rid.startswith("osx-"):
        archive = out / f"{APP}-{rid}.zip"
        if archive.exists():
            archive.unlink()
        pack_macos(files, archive)
    else:
        archive = out / f"{APP}-{rid}.zip"
        if archive.exists():
            archive.unlink()
        pack_zip(files, archive, APP)

    size_mb = archive.stat().st_size / 1024 / 1024
    print(f"{archive} ({size_mb:.1f} MB, {len(files)} files)")


if __name__ == "__main__":
    main()
