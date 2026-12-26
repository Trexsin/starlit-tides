#!/usr/bin/env python3
"""Renders the second round of icon concepts to 1024 px PNGs and lays out the comparison sheet.

    python3 render.py          (needs numpy, Pillow and Google Chrome; about 10 s)

The dragon is the game's own model, rebuilt from ../../boat-skins/mythic_dragons/source.
"""
import base64, json, pathlib, shutil, subprocess, sys, tempfile
from concurrent.futures import ThreadPoolExecutor
from PIL import Image, ImageDraw, ImageFont
D = pathlib.Path(__file__).resolve().parent
CHROME = "/Applications/Google Chrome.app/Contents/MacOS/Google Chrome"
NAMES = ["Sapphire Emperor", "Emperor Rising", "Gilded Voyage", "Star Whale", "The Star Wave", "Wings of Light"]
path = lambda i: D / f"{'ABCDEF'[i]}_{NAMES[i].lower().replace(' ', '_')}.png"

with tempfile.TemporaryDirectory() as t:
    t = pathlib.Path(t); src = t / "dragon"
    shutil.copytree(D.parents[1] / "boat-skins/mythic_dragons/source", src); (src / "out").mkdir(exist_ok=True)
    subprocess.run([sys.executable, "body.py", "-f", "emperor"], cwd=src, check=True, capture_output=True, timeout=60)
    b = lambda f: base64.b64encode((src / "out" / f).read_bytes()).decode()
    (t / "data.js").write_text("const DRAGON=" + json.dumps({"mesh": [b("emperor_0.bin"), b("emperor_1.bin")], **{k: b(f"emperor_{k}.png") for k in ("albedo", "metal", "emit")}}))
    for f in ("index.html", "kit.js"): shutil.copy(D / f, t)
    def shot(i):
        log = subprocess.run([CHROME, "--headless=new", f"--user-data-dir={t/f'p{i}'}", "--hide-scrollbars", "--allow-file-access-from-files", "--enable-logging=stderr", "--force-device-scale-factor=1",
                              "--window-size=1024,1024", "--virtual-time-budget=6000", f"--screenshot={path(i)}", f"{(t/'index.html').as_uri()}?i={i}"], check=True, capture_output=True, text=True, timeout=60).stderr
        if "CONSOLE" in log: sys.exit(f"{NAMES[i]}: " + next(l for l in log.splitlines() if "CONSOLE" in l))
        im = Image.open(path(i)).convert("RGB"); assert im.size == (1024, 1024); im.save(path(i))
    with ThreadPoolExecutor(3) as ex: list(ex.map(shot, range(6)))

def icon(i, s):
    m = Image.new("L", (s*4, s*4)); ImageDraw.Draw(m).rounded_rectangle((0, 0, s*4-1, s*4-1), s*.9, fill=255)
    im = Image.open(path(i)).resize((s, s), Image.LANCZOS).convert("RGBA"); im.putalpha(m.resize((s, s), Image.LANCZOS)); return im
font = ImageFont.truetype("/System/Library/Fonts/Avenir Next.ttc", 38)
S = Image.new("RGB", (1860, 1640), "#15142b"); d = ImageDraw.Draw(S)
for i in range(6):
    x, y = 60 + i % 3 * 600, 50 + i // 3 * 800
    S.paste(icon(i, 540), (x, y), icon(i, 540)); d.text((x + 4, y + 556), f"{'ABCDEF'[i]}  {NAMES[i]}", font=font, fill="#ffe2b0")
    X = x + 4
    for s in (120, 80, 58, 40): k = icon(i, s); S.paste(k, (X, y + 744 - s), k); X += s + 28
S.save(D / "0_all_six.png")
