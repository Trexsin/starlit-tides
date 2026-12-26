#!/usr/bin/env python3
"""Renders the fourth round of icon concepts (the paper boat as a jewel, path traced) and the comparison sheet. Needs Pillow and Google Chrome."""
import pathlib, subprocess, sys, tempfile
from concurrent.futures import ThreadPoolExecutor
from PIL import Image, ImageDraw, ImageFont
D = pathlib.Path(__file__).resolve().parent
CHROME = "/Applications/Google Chrome.app/Contents/MacOS/Google Chrome"
NAMES = ["Solid Gold", "Sapphire and Gold", "Crystal", "Black Onyx", "Pearl and Rose Gold", "Gold Line"]
path = lambda i: D / f"{i+1}_{NAMES[i].lower().replace(' ', '_')}.png"
def shot(i):
    with tempfile.TemporaryDirectory() as t:
        log = subprocess.run([CHROME, "--headless=new", f"--user-data-dir={t}", "--hide-scrollbars", "--enable-logging=stderr", "--force-device-scale-factor=1", "--window-size=1024,1024",
                              "--virtual-time-budget=2000", f"--screenshot={path(i)}", f"{(D/'index.html').as_uri()}?i={i}"], check=True, capture_output=True, text=True, timeout=60).stderr
    if "CONSOLE" in log: sys.exit(f"{NAMES[i]}: " + next(l for l in log.splitlines() if "CONSOLE" in l))
    im = Image.open(path(i)).convert("RGB"); assert im.size == (1024, 1024); im.save(path(i))
with ThreadPoolExecutor(3) as ex: list(ex.map(shot, range(6)))
def icon(i, s):
    m = Image.new("L", (s*4, s*4)); ImageDraw.Draw(m).rounded_rectangle((0, 0, s*4-1, s*4-1), s*.9, fill=255)
    im = Image.open(path(i)).resize((s, s), Image.LANCZOS).convert("RGBA"); im.putalpha(m.resize((s, s), Image.LANCZOS)); return im
font = ImageFont.truetype("/System/Library/Fonts/Avenir Next.ttc", 38)
S = Image.new("RGB", (1860, 1640), "#e9e7ef"); d = ImageDraw.Draw(S)
for i in range(6):
    x, y = 60 + i % 3 * 600, 50 + i // 3 * 800
    S.paste(icon(i, 540), (x, y), icon(i, 540)); d.text((x + 4, y + 556), f"{i+1}  {NAMES[i]}", font=font, fill="#2a2350")
    X = x + 4
    for s in (120, 80, 58, 40): k = icon(i, s); S.paste(k, (X, y + 744 - s), k); X += s + 28
S.save(D / "0_all_six.png")
