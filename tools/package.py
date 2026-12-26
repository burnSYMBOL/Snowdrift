"""Wraps published programs into what people download. Called by build.sh.
   package.py windows <runtime> <name> | mac <runtime> <name> | linux <runtime> <debian architecture>"""
import gzip, io, os, plistlib, re, shutil, subprocess, sys, tarfile, tempfile, zipfile

kind, rid, name = sys.argv[1:]
version = re.search(r"<Version>(.+?)</Version>", open("src/Snowdrift/Snowdrift.csproj").read()).group(1)
src, icon = f"dist/{rid}", "docs/icon.png"

DESKTOP = """[Desktop Entry]
Type=Application
Name=Snowdrift
Comment=Snow, lights and little visitors for your screen
Exec=/opt/snowdrift/Snowdrift
Icon=snowdrift
Terminal=false
Categories=Utility;Amusement;
Keywords=snow;winter;christmas;lights;
StartupWMClass=Snowdrift
"""

def windows():
    shutil.copy(f"{src}/Snowdrift.exe", f"dist/Snowdrift-Windows-Setup-{name}.exe")
    with zipfile.ZipFile(f"dist/Snowdrift-Windows-Portable-{name}.zip", "w", zipfile.ZIP_DEFLATED) as z:
        z.write(f"{src}/Snowdrift.exe", "Snowdrift Portable/Snowdrift.exe")
        z.writestr("Snowdrift Portable/portable.txt", "Snowdrift keeps its settings in this folder (SnowdriftData) while this file is here.\r\n")

def mac():
    run = lambda *a: subprocess.run(a, check=True, stdout=subprocess.DEVNULL)
    with tempfile.TemporaryDirectory() as tmp:
        app, inside = f"{tmp}/disk/Snowdrift.app", f"{tmp}/disk/Snowdrift.app/Contents"
        os.makedirs(f"{inside}/MacOS"); os.makedirs(f"{inside}/Resources")
        for f in os.listdir(src):
            if f == "Snowdrift" or f.endswith(".dylib"): shutil.copy(f"{src}/{f}", f"{inside}/MacOS/{f}")
        os.makedirs(f"{tmp}/i.iconset")
        for s in (16, 32, 128, 256, 512):
            for k in (1, 2): run("sips", "-z", str(s*k), str(s*k), icon, "--out", f"{tmp}/i.iconset/icon_{s}x{s}{'@2x' if k == 2 else ''}.png")
        run("iconutil", "-c", "icns", f"{tmp}/i.iconset", "-o", f"{inside}/Resources/Snowdrift.icns")
        plistlib.dump({
            "CFBundleName": "Snowdrift", "CFBundleDisplayName": "Snowdrift", "CFBundleIdentifier": "app.snowdrift.Snowdrift", "CFBundleExecutable": "Snowdrift",
            "CFBundleIconFile": "Snowdrift", "CFBundlePackageType": "APPL", "CFBundleShortVersionString": version, "CFBundleVersion": version,
            "LSMinimumSystemVersion": "12.0", "LSUIElement": True, "NSHighResolutionCapable": True, "NSSupportsAutomaticGraphicsSwitching": True,
            "LSApplicationCategoryType": "public.app-category.utilities",
        }, open(f"{inside}/Info.plist", "wb"))
        for f in os.listdir(f"{inside}/MacOS"):
            if f.endswith(".dylib"): run("codesign", "--force", "--sign", "-", f"{inside}/MacOS/{f}")
        run("codesign", "--force", "--sign", "-", app)
        run("codesign", "--verify", "--deep", "--strict", app)
        os.symlink("/Applications", f"{tmp}/disk/Applications")
        run("hdiutil", "create", "-volname", "Snowdrift", "-srcfolder", f"{tmp}/disk", "-ov", "-format", "ULFO", f"dist/Snowdrift-Mac-{name}.dmg")

def linux():
    def tar(items):
        out = io.BytesIO()
        with gzip.GzipFile(fileobj=out, mode="wb", mtime=0) as z, tarfile.open(fileobj=z, mode="w", format=tarfile.GNU_FORMAT) as t:
            made = set()
            for path, data, mode in items:
                parts = path.split("/")[:-1]
                for i in range(1, len(parts) + 1):
                    d = "/".join(parts[:i])
                    if d in (".", "") or d in made: continue
                    made.add(d); e = tarfile.TarInfo(d + "/"); e.type, e.mode = tarfile.DIRTYPE, 0o755; t.addfile(e)
                if isinstance(data, str) and data.startswith("->"):
                    e = tarfile.TarInfo(path); e.type, e.linkname = tarfile.SYMTYPE, data[2:]; t.addfile(e); continue
                data = data.encode() if isinstance(data, str) else data
                e = tarfile.TarInfo(path); e.size, e.mode = len(data), mode; t.addfile(e, io.BytesIO(data))
        return out.getvalue()
    files = [(f, open(f"{src}/{f}", "rb").read(), 0o755) for f in sorted(os.listdir(src)) if f == "Snowdrift" or f.endswith(".so")]
    picture, license = open(icon, "rb").read(), open("LICENSE").read()
    open(f"dist/Snowdrift-Ubuntu-Portable-{name}.tar.gz", "wb").write(tar(
        [(f"Snowdrift/{f}", d, m) for f, d, m in files] + [("Snowdrift/LICENSE", license, 0o644),
         ("Snowdrift/portable.txt", "Snowdrift keeps its settings in this folder (SnowdriftData) while this file is here.\n", 0o644)]))
    size = sum(len(d) for _, d, _ in files) // 1024
    control = f"""Package: snowdrift
Version: {version}
Architecture: {name}
Maintainer: Snowdrift contributors <noreply@example.com>
Installed-Size: {size}
Depends: libc6, libstdc++6, libgcc-s1, libx11-6, libxext6, libxfixes3, libxrandr2, libxi6, libxcursor1, libice6, libsm6, libgl1, libglx-mesa0, libfontconfig1, libssl3t64 | libssl3, ca-certificates
Section: utils
Priority: optional
Description: Snow, lights and little visitors for your screen
 Realistic snow, autumn leaves, fireflies or rain over your whole desktop,
 Christmas lights on your windows, and a snowman, a reindeer and Santa.
"""
    data = tar([(f"./opt/snowdrift/{f}", d, m) for f, d, m in files] + [
        ("./usr/bin/snowdrift", "->/opt/snowdrift/Snowdrift", 0), ("./usr/share/applications/snowdrift.desktop", DESKTOP, 0o644),
        ("./usr/share/icons/hicolor/512x512/apps/snowdrift.png", picture, 0o644), ("./usr/share/doc/snowdrift/copyright", license, 0o644)])
    with open(f"dist/Snowdrift-Ubuntu-{name}.deb", "wb") as deb:
        deb.write(b"!<arch>\n")
        for part, body in (("debian-binary", b"2.0\n"), ("control.tar.gz", tar([("./control", control, 0o644)])), ("data.tar.gz", data)):
            deb.write(f"{part:<16}{0:<12}{0:<6}{0:<6}{'100644':<8}{len(body):<10}`\n".encode()); deb.write(body)
            if len(body) % 2: deb.write(b"\n")

{"windows": windows, "mac": mac, "linux": linux}[kind]()
