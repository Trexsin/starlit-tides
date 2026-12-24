#!/usr/bin/env python3
"""Paints the app icon ("Glowing Tide") for every platform.

The design lives in concepts/app-icons/round5/index.html. This draws it in headless Chrome, with a
thicker wire and fewer folds at small sizes, and writes Assets/_StarlitTides/AppIcon:

    ios_<size>.png        full squares without transparency: iOS cuts the corners itself
    desktop_<size>.png    the rounded tile with a margin, for macOS and Windows
    android_back/front    the two layers of Android's adaptive icon, android_legacy its plain tile

and, for the leaderboard site and the README: leaderboard-api/public/favicon.png, apple-touch-icon.png, docs/images/icon.png.

    python3 tools/app_icon/bake.py       (needs Pillow and Google Chrome)

Then in Unity: Starlit Tides > Set App Icon (Scripts/Editor/AppIcon.cs) puts them in the player settings.
"""
import pathlib, subprocess, tempfile
from concurrent.futures import ThreadPoolExecutor
from PIL import Image, ImageDraw

ROOT = pathlib.Path(__file__).resolve().parents[2]
PAGE = ROOT / "concepts/app-icons/round5/index.html"
OUT = ROOT / "StarlitTides/Assets/_StarlitTides/AppIcon"
SITE = ROOT / "leaderboard-api/public"
CHROME = "/Applications/Google Chrome.app/Contents/MacOS/Google Chrome"
DRAWINGS = {"large": "", "medium": "&w=28&star=96", "small": "&w=38&star=124&simple=1", "tiny": "&w=54&star=150&simple=1",
            "back": "&part=back", "front": "&part=front&w=26&star=92"}


def draw(name, tmp):
    png = tmp / f"{name}.png"
    log = subprocess.run([CHROME, "--headless=new", f"--user-data-dir={tmp / name}", "--hide-scrollbars", "--enable-logging=stderr", "--force-device-scale-factor=1",
                          "--default-background-color=00000000", "--window-size=1024,1024", "--virtual-time-budget=2000", f"--screenshot={png}",
                          f"{PAGE.as_uri()}?i=2{DRAWINGS[name]}"], check=True, capture_output=True, text=True, timeout=60).stderr
    if "CONSOLE" in log: raise SystemExit(f"{name}: " + next(l for l in log.splitlines() if "CONSOLE" in l))
    im = Image.open(png).convert("RGBA")
    assert im.size == (1024, 1024)
    return im


def tile(im, size):
    """Apple's Mac shape: an 824 px rounded square on a 1024 px canvas. Small sizes fill more of it, to stay readable."""
    body = 824 if size >= 128 else 944
    mask = Image.new("L", (4096, 4096)); m = (1024 - body) * 2
    ImageDraw.Draw(mask).rounded_rectangle((m, m, 4095 - m, 4095 - m), body * 4 * .225, fill=255)
    canvas = Image.new("RGBA", (1024, 1024)); canvas.paste(im.resize((body, body), Image.LANCZOS), (m // 4, m // 4))
    canvas.putalpha(mask.resize((1024, 1024), Image.LANCZOS))
    return canvas.resize((size, size), Image.LANCZOS)


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory() as t, ThreadPoolExecutor(3) as ex:
        art = dict(zip(DRAWINGS, ex.map(lambda n: draw(n, pathlib.Path(t)), DRAWINGS)))
    pick = lambda s: art["large" if s >= 100 else "medium" if s > 64 else "small" if s > 32 else "tiny"]
    for s in (1024, 180, 167, 152, 120, 87, 80, 76, 60, 58, 40, 29, 20): pick(s).convert("RGB").resize((s, s), Image.LANCZOS).save(OUT / f"ios_{s}.png")
    for s in (1024, 512, 256, 128, 48, 32, 16): tile(pick(s), s).save(OUT / f"desktop_{s}.png")
    for s in (432, 216):
        art["back"].convert("RGB").resize((s, s), Image.LANCZOS).save(OUT / f"android_back_{s}.png")
        art["front"].resize((s, s), Image.LANCZOS).save(OUT / f"android_front_{s}.png")
    tile(art["medium"], 192).save(OUT / "android_legacy.png")
    trim = lambda im, s: im.crop(im.getbbox()).resize((s, s), Image.LANCZOS)         # a web page needs no margin
    trim(tile(art["small"], 1024), 96).save(SITE / "favicon.png")
    art["large"].convert("RGB").resize((180, 180), Image.LANCZOS).save(SITE / "apple-touch-icon.png")
    trim(tile(art["large"], 1024), 256).save(ROOT / "docs/images/icon.png")


if __name__ == "__main__":
    main()
