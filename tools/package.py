#!/usr/bin/env python3
"""Assemble per-platform release archives and native installers from `dotnet publish` output.

usage: package.py <rid> <publish_dir> <out_dir> [--installers]
       package.py --print-version

Portable archives:
  win-*    -> Retalian-<rid>.zip        (Retalian/Retalian.exe + Assets/, bundled 7z.exe + 7z.dll)
  linux-*  -> Retalian-<rid>.tar.gz     (Retalian/Retalian + Assets/, bundled static 7zzs)
  osx-*    -> Retalian-<rid>.zip        (Retalian.app/Contents/{Info.plist,MacOS/Retalian,Resources/Assets/...}, bundled 7zz)

Installers (--installers 仅在宿主系统与目标平台一致时构建，其他平台打印提示后跳过):
  win-*    -> Retalian-<rid>-setup.exe  (Inno Setup，需要 ISCC.exe)
  linux-*  -> Retalian-<rid>.deb / .rpm (需要 dpkg-deb / rpmbuild)
  osx-*    -> Retalian-<rid>.dmg        (需要 hdiutil / iconutil / sips，仅 macOS)
"""

import argparse
import gzip
import hashlib
import os
import re
import shutil
import struct
import subprocess
import sys
import tarfile
import tempfile
import zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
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

# Debian 依赖：.NET 运行时（libc/libstdc++/libicu）与 Avalonia X11 + Skia 字体后端
DEB_DEPENDS = (
    "libc6, libgcc-s1, libstdc++6, libfontconfig1, libfreetype6, libx11-6, "
    "libice6, libsm6, libxext6, libxrandr2, libxi6, libxcursor1, "
    "libicu76 | libicu74 | libicu72 | libicu70 | libicu67"
)

LINUX_DESKTOP_ENTRY = """[Desktop Entry]
Type=Application
Name=Retalian
Comment=Minimal archive extractor
Comment[zh_CN]=极简压缩包解压器
Exec=retalian --open %f
Icon=retalian
Terminal=false
Categories=Utility;Archiving;
MimeType=application/zip;application/x-7z-compressed;application/vnd.rar;application/x-rar-compressed;application/x-tar;application/gzip;application/x-compressed-tar;application/x-bzip2;application/x-xz;application/vnd.ms-cab-compressed;application/x-iso9660-image;
StartupWMClass=Retalian
"""


def read_version() -> str:
    """版本号：环境变量 RETALIAN_VERSION（CI 标签）优先，否则读 csproj 的 <Version>。"""
    env = os.environ.get("RETALIAN_VERSION", "").strip()
    if env:
        return env[1:] if env.startswith("v") else env
    csproj = (ROOT / "Retalian.csproj").read_text(encoding="utf-8")
    m = re.search(r"<Version>([^<]+)</Version>", csproj)
    return m.group(1).strip() if m else "1.0.0"


def run_tool(cmd):
    print("  $", " ".join(str(c) for c in cmd))
    res = subprocess.run([str(c) for c in cmd], capture_output=True, text=True)
    if res.stdout.strip():
        print(res.stdout.rstrip())
    if res.returncode != 0:
        if res.stderr.strip():
            print(res.stderr.rstrip(), file=sys.stderr)
        sys.exit(f"command failed (exit {res.returncode}): {cmd[0]}")
    return res


def write_file(path: Path, data: bytes, mode: int):
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_bytes(data)
    chmod(path, mode)


def chmod(path: Path, mode: int):
    if os.name != "nt":
        os.chmod(path, mode)


def fix_mtimes(root: Path):
    for p in [root, *root.rglob("*")]:
        try:
            os.utime(p, (FIXED_MTIME, FIXED_MTIME), follow_symlinks=False)
        except (NotImplementedError, OSError, ValueError):
            pass


def ico_pngs():
    """从 Assets/retalian.ico 提取内嵌的 PNG 帧，返回 {边长: PNG 字节}。"""
    data = (ROOT / "Assets" / "retalian.ico").read_bytes()
    _, _, count = struct.unpack_from("<HHH", data, 0)
    out = {}
    for i in range(count):
        w, _, _, _, _, _, size, off = struct.unpack_from("<BBBBHHII", data, 6 + i * 16)
        blob = data[off:off + size]
        if blob[:8] == b"\x89PNG\r\n\x1a\n":
            out[w or 256] = blob
    return out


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


def pack_zip_entries(entries, out_file: Path):
    entries = sorted(entries, key=lambda e: e[1])
    with zipfile.ZipFile(out_file, "w", zipfile.ZIP_DEFLATED) as z:
        for src, arcname, mode in entries:
            zip_entry(z, arcname, src, mode, compress=True)


def pack_zip(files, out_file: Path, root: str):
    pack_zip_entries([(src, f"{root}/{rel}", mode) for src, rel, mode in files], out_file)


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


# ---------------------------------------------------------------- macOS .app / DMG

def render_mac_plist(version: str, have_icon: bool) -> str:
    icon_key = f"  <key>CFBundleIconFile</key><string>{APP}</string>\n" if have_icon else ""
    return f"""<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
  <key>CFBundleDevelopmentRegion</key><string>zh_CN</string>
  <key>CFBundleDisplayName</key><string>{APP}</string>
  <key>CFBundleExecutable</key><string>{APP}</string>
{icon_key}  <key>CFBundleIdentifier</key><string>io.github.hbrocean.retalian</string>
  <key>CFBundleDocumentTypes</key>
  <array>
    <dict>
      <key>CFBundleTypeName</key><string>Archive</string>
      <key>CFBundleTypeRole</key><string>Viewer</string>
      <key>LSHandlerRank</key><string>Alternate</string>
      <key>CFBundleTypeExtensions</key>
      <array>
        <string>zip</string>
        <string>7z</string>
        <string>rar</string>
        <string>tar</string>
        <string>gz</string>
        <string>tgz</string>
        <string>bz2</string>
        <string>xz</string>
        <string>cab</string>
        <string>iso</string>
      </array>
    </dict>
  </array>
  <key>CFBundleInfoDictionaryVersion</key><string>6.0</string>
  <key>CFBundleName</key><string>{APP}</string>
  <key>CFBundlePackageType</key><string>APPL</string>
  <key>CFBundleShortVersionString</key><string>{version}</string>
  <key>CFBundleVersion</key><string>{version}</string>
  <key>LSApplicationCategoryType</key><string>public.app-category.utilities</string>
  <key>LSMinimumSystemVersion</key><string>11.0</string>
  <key>NSHighResolutionCapable</key><true/>
</dict>
</plist>
"""


def make_icns(work_dir: Path):
    """用 ICO 里的 PNG 帧（不足的尺寸用 sips 放大）经 iconutil 生成 .icns，仅 macOS 可用。"""
    iconutil = shutil.which("iconutil")
    pngs = ico_pngs()
    if not iconutil or 256 not in pngs:
        return None
    try:
        iconset = work_dir / "Retalian.iconset"
        iconset.mkdir(parents=True, exist_ok=True)
        src256 = work_dir / "_icon256.png"
        src256.write_bytes(pngs[256])
        sips = shutil.which("sips")

        def upscale(size: int):
            if not sips:
                return None
            dst = work_dir / f"_icon{size}.png"
            r = subprocess.run([sips, "-z", str(size), str(size), str(src256), "--out", str(dst)],
                               capture_output=True)
            return dst.read_bytes() if r.returncode == 0 and dst.is_file() else None

        specs = [
            ("icon_16x16.png", 16), ("icon_16x16@2x.png", 32),
            ("icon_32x32.png", 32), ("icon_32x32@2x.png", 64),
            ("icon_128x128.png", 128), ("icon_128x128@2x.png", 256),
            ("icon_256x256.png", 256), ("icon_256x256@2x.png", 512),
            ("icon_512x512.png", 512), ("icon_512x512@2x.png", 1024),
        ]
        for name, size in specs:
            data = pngs.get(size)
            if data is None and size > 256:
                data = upscale(size)
            if data is not None:
                (iconset / name).write_bytes(data)
        out_icns = work_dir / "Retalian.icns"
        r = subprocess.run([iconutil, "-c", "icns", str(iconset), "-o", str(out_icns)], capture_output=True)
        if r.returncode != 0 or not out_icns.is_file():
            print(f"warning: iconutil failed, building app without icon: {r.stderr.decode(errors='replace').strip()}")
            return None
        return out_icns.read_bytes()
    except OSError as e:
        print(f"warning: icns generation failed: {e}")
        return None


def adhoc_sign_app(app_dir: Path, rid: str):
    """macOS（尤其 Apple Silicon）要求代码至少有 ad-hoc 签名，发布后首次运行更顺畅。"""
    codesign = shutil.which("codesign")
    if not codesign:
        return
    engine = app_dir / "Contents" / "Resources" / "Assets" / "7z" / ENGINES[rid]
    main = app_dir / "Contents" / "MacOS" / APP
    for target in (engine, main, app_dir):
        run_tool([codesign, "--force", "--sign", "-", str(target)])


def stage_macos_app(files, stage_root: Path, rid: str, version: str, work_dir: Path):
    """在 stage_root 下生成标准布局的 Retalian.app，返回 (app_dir, [(磁盘路径, 归档路径, 权限)])。

    Contents/MacOS 只放主可执行文件，Assets/ 与图标等资源放 Contents/Resources
    （codesign 要求 MacOS 目录里不能混入非代码文件）。
    """
    app_dir = stage_root / f"{APP}.app"
    contents = app_dir / "Contents"
    macos_dir = contents / "MacOS"
    resources_dir = contents / "Resources"
    entries = []

    icns = make_icns(work_dir) if sys.platform == "darwin" else None
    plist_path = contents / "Info.plist"
    write_file(plist_path, render_mac_plist(version, icns is not None).encode("utf-8"), MOD_FILE)
    entries.append((plist_path, f"{APP}.app/Contents/Info.plist", MOD_FILE))
    if icns is not None:
        icns_path = resources_dir / f"{APP}.icns"
        write_file(icns_path, icns, MOD_FILE)
        entries.append((icns_path, f"{APP}.app/Contents/Resources/{APP}.icns", MOD_FILE))

    for src, rel, mode in files:
        if rel == APP:
            dst = macos_dir / rel
            arcname = f"{APP}.app/Contents/MacOS/{rel}"
        else:
            dst = resources_dir / rel
            arcname = f"{APP}.app/Contents/Resources/{rel}"
        dst.parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(src, dst)
        chmod(dst, mode)
        entries.append((dst, arcname, mode))

    if sys.platform == "darwin":
        adhoc_sign_app(app_dir, rid)
    return app_dir, entries


def build_macos_dmg(src_dir: Path, out_file: Path):
    hdiutil = shutil.which("hdiutil") or sys.exit("hdiutil not found (DMG can only be built on macOS)")
    if out_file.exists():
        out_file.unlink()
    run_tool([hdiutil, "create", "-quiet", "-volname", APP, "-srcfolder", str(src_dir),
              "-ov", "-format", "UDZO", "-fs", "HFS+", str(out_file)])
    if not out_file.is_file():
        sys.exit(f"dmg not produced: {out_file}")
    return out_file


# ---------------------------------------------------------------- Linux .deb / .rpm

def build_linux_installers(rid: str, files, out: Path, version: str):
    dpkg_deb = shutil.which("dpkg-deb") or sys.exit("dpkg-deb not found (deb can only be built on Linux)")
    rpmbuild = shutil.which("rpmbuild") or sys.exit("rpmbuild not found (install the 'rpm' package to build .rpm)")
    deb_arch, rpm_arch = {"linux-x64": ("amd64", "x86_64"), "linux-arm64": ("arm64", "aarch64")}[rid]
    built = []
    with tempfile.TemporaryDirectory() as td:
        root = Path(td) / "root"
        lib_dir = root / "usr" / "lib" / "retalian"
        for src, rel, mode in files:
            dst = lib_dir / rel
            dst.parent.mkdir(parents=True, exist_ok=True)
            shutil.copyfile(src, dst)
            chmod(dst, mode)
        (root / "usr" / "bin").mkdir(parents=True, exist_ok=True)
        os.symlink("../lib/retalian/Retalian", root / "usr" / "bin" / "retalian")
        write_file(root / "usr" / "share" / "applications" / "retalian.desktop",
                   LINUX_DESKTOP_ENTRY.encode("utf-8"), MOD_FILE)
        icons = ico_pngs()
        for size, blob in icons.items():
            write_file(root / "usr" / "share" / "icons" / "hicolor" / f"{size}x{size}" / "apps" / "retalian.png",
                       blob, MOD_FILE)
        fix_mtimes(root)
        built.append(build_deb(root, out / f"{APP}-{rid}.deb", version, deb_arch, dpkg_deb))
        built.append(build_rpm(root, out / f"{APP}-{rid}.rpm", version, rpm_arch, rpmbuild))
    return built


def build_deb(root: Path, out_file: Path, version: str, arch: str, dpkg_deb: str):
    usr = root / "usr"
    md5_lines = []
    total = 0
    for p in sorted(usr.rglob("*")):
        if p.is_symlink() or not p.is_file():
            continue
        total += p.stat().st_size
        md5_lines.append(f"{hashlib.md5(p.read_bytes()).hexdigest()}  {p.relative_to(root).as_posix()}")
    installed_kb = (total + 1023) // 1024
    control = (
        f"Package: retalian\n"
        f"Version: {version}\n"
        f"Architecture: {arch}\n"
        f"Maintainer: HBrOcean <HBrOcean@users.noreply.github.com>\n"
        f"Installed-Size: {installed_kb}\n"
        f"Section: utils\n"
        f"Priority: optional\n"
        f"Depends: {DEB_DEPENDS}\n"
        f"Description: Minimal archive extractor\n"
        f" Retalian is a minimal archive extractor with drag & drop, archive\n"
        f" preview and extraction progress, bundled with the 7-Zip engine.\n"
    )
    debian = root / "DEBIAN"
    debian.mkdir(exist_ok=True)
    write_file(debian / "control", control.encode("utf-8"), MOD_FILE)
    write_file(debian / "md5sums", ("\n".join(md5_lines) + "\n").encode("utf-8"), MOD_FILE)
    if out_file.exists():
        out_file.unlink()
    run_tool([dpkg_deb, "--root-owner-group", "-Zxz", "--build", str(root), str(out_file)])
    if not out_file.is_file():
        sys.exit(f"deb not produced: {out_file}")
    return out_file


def build_rpm(root: Path, out_file: Path, version: str, arch: str, rpmbuild: str):
    if out_file.exists():
        out_file.unlink()
    with tempfile.TemporaryDirectory() as td:
        top = Path(td)
        for d in ("BUILD", "RPMS", "SOURCES", "SPECS", "SRPMS"):
            (top / d).mkdir()
        spec = f"""Name: retalian
Version: {version}
Release: 1
Summary: Minimal archive extractor
License: Unspecified
URL: https://github.com/HBrOcean/Retalian
AutoReqProv: no
Requires: libX11, libICE, libSM, fontconfig, freetype, libicu

%global debug_package %{{nil}}
%global __os_install_post %{{nil}}

%description
Retalian is a minimal archive extractor with drag & drop, archive preview
and extraction progress, bundled with the 7-Zip engine.

%install
mkdir -p %{{buildroot}}
cp -a {root}/usr %{{buildroot}}/

%files
/usr/bin/retalian
/usr/lib/retalian
/usr/share/applications/retalian.desktop
/usr/share/icons/hicolor
"""
        spec_path = top / "SPECS" / "retalian.spec"
        spec_path.write_text(spec, encoding="utf-8")
        # 目标架构通过 --target 传入（不写 BuildArch）：x86_64 宿主也能打 aarch64 包
        run_tool([rpmbuild, "-bb", "--target", arch, "--define", f"_topdir {top}", str(spec_path)])
        rpms = sorted((top / "RPMS").rglob(f"*.{arch}.rpm"))
        if not rpms:
            found = sorted(p.name for p in (top / "RPMS").rglob("*.rpm"))
            sys.exit(f"rpmbuild did not produce a {arch} rpm (found: {found or 'none'})")
        shutil.copyfile(rpms[0], out_file)
    if not out_file.is_file():
        sys.exit(f"rpm not produced: {out_file}")
    return out_file


# ---------------------------------------------------------------- Windows setup.exe (Inno Setup)

def find_iscc():
    cands = []
    if os.environ.get("ISCC"):
        cands.append(os.environ["ISCC"])
    for name in ("ISCC.exe", "iscc.exe"):
        w = shutil.which(name)
        if w:
            cands.append(w)
    for env in ("ProgramFiles(x86)", "ProgramFiles"):
        base = os.environ.get(env)
        if base:
            cands.append(os.path.join(base, "Inno Setup 6", "ISCC.exe"))
    for c in cands:
        if Path(c).is_file():
            return c
    return None


def build_windows_installer(rid: str, publish: Path, out: Path, version: str):
    iscc = find_iscc() or sys.exit("ISCC.exe (Inno Setup 6) not found; install Inno Setup to build the setup exe")
    iss = ROOT / "installer" / "windows" / "Retalian.iss"
    exe = out / f"{APP}-{rid}-setup.exe"
    if exe.exists():
        exe.unlink()
    run_tool([iscc, "/Qp",
              f"/DAppVersion={version}",
              f"/DAppArch={rid.split('-', 1)[1]}",
              f"/DPublishDir={publish.resolve()}",
              f"/DOutputDir={out.resolve()}",
              str(iss)])
    if not exe.is_file():
        sys.exit(f"installer not produced: {exe}")
    return exe


def report(path: Path, count=None):
    size_mb = path.stat().st_size / 1024 / 1024
    extra = f", {count} files" if count is not None else ""
    print(f"{path} ({size_mb:.1f} MB{extra})")


def parse_args():
    ap = argparse.ArgumentParser(prog=Path(sys.argv[0]).name,
                                 description="Build Retalian portable packages and native installers.")
    ap.add_argument("--print-version", action="store_true", help="print resolved app version and exit")
    ap.add_argument("--installers", action="store_true",
                    help="also build a native installer (setup.exe / deb+rpm / dmg) when host OS matches the RID")
    ap.add_argument("rid", nargs="?")
    ap.add_argument("publish_dir", nargs="?")
    ap.add_argument("out_dir", nargs="?")
    args = ap.parse_args()
    if args.print_version:
        print(read_version())
        sys.exit(0)
    if not (args.rid and args.publish_dir and args.out_dir):
        ap.error("the following arguments are required: rid, publish_dir, out_dir")
    return args


def main():
    args = parse_args()
    rid, publish, out = args.rid, Path(args.publish_dir), Path(args.out_dir)
    if rid not in ENGINES:
        sys.exit(f"unknown rid '{rid}', expected one of: {', '.join(ENGINES)}")
    if not publish.is_dir():
        sys.exit(f"publish dir not found: {publish}")
    version = read_version()
    print(f"[{rid}] version {version}")

    files = collect(publish, rid)
    out.mkdir(parents=True, exist_ok=True)

    if rid.startswith("osx-"):
        with tempfile.TemporaryDirectory() as td:
            base = Path(td)
            stage = base / "app"
            stage.mkdir()
            app_dir, entries = stage_macos_app(files, stage, rid, version, base)
            archive = out / f"{APP}-{rid}.zip"
            if archive.exists():
                archive.unlink()
            pack_zip_entries(entries, archive)
            report(archive, len(entries))
            if args.installers:
                if sys.platform != "darwin":
                    print(f"skip installer for {rid}: DMG can only be built on macOS")
                else:
                    os.symlink("/Applications", stage / "Applications")
                    dmg = build_macos_dmg(stage, out / f"{APP}-{rid}.dmg")
                    report(dmg)
    elif rid.startswith("linux-"):
        archive = out / f"{APP}-{rid}.tar.gz"
        if archive.exists():
            archive.unlink()
        pack_linux(files, archive)
        report(archive, len(files))
        if args.installers:
            if not sys.platform.startswith("linux"):
                print(f"skip installer for {rid}: deb/rpm can only be built on Linux")
            else:
                for p in build_linux_installers(rid, files, out, version):
                    report(p)
    else:
        archive = out / f"{APP}-{rid}.zip"
        if archive.exists():
            archive.unlink()
        pack_zip(files, archive, APP)
        report(archive, len(files))
        if args.installers:
            if not sys.platform.startswith("win"):
                print(f"skip installer for {rid}: setup exe can only be built on Windows")
            else:
                report(build_windows_installer(rid, publish, out, version))


if __name__ == "__main__":
    main()
