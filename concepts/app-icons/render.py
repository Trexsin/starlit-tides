#!/usr/bin/env python3
"""Renders the icon concepts (index.html) to 1024 px PNGs and lays out the comparison sheet.  Needs Pillow and Google Chrome."""
import pathlib, subprocess, sys, tempfile
from PIL import Image, ImageDraw, ImageFont
D = pathlib.Path(__file__).resolve().parent
CHROME = "/Applications/Google Chrome.app/Contents/MacOS/Google Chrome"
NAMES = ["Moonrise", "Lantern", "Paper Tide", "Star Sail", "The Deep Below", "Kraken's Ring"]
def path(i): return D / f"{i+1}_{NAMES[i].lower().replace(' ', '_').replace(chr(39), '')}.png"
pick = [int(a) - 1 for a in sys.argv[1:]] or range(6)
for i in pick:
    with tempfile.TemporaryDirectory() as t:
        subprocess.run([CHROME, "--headless=new", f"--user-data-dir={t}", "--hide-scrollbars", "--force-device-scale-factor=1", "--window-size=1024,1024",
                        "--virtual-time-budget=1500", f"--screenshot={path(i)}", f"{(D/'index.html').as_uri()}?i={i+1}"], check=True, capture_output=True, timeout=60)
    im = Image.open(path(i)).convert("RGB"); assert im.size == (1024, 1024), im.size; im.save(path(i))
def icon(i, s):
    m = Image.new("L", (s*4, s*4)); ImageDraw.Draw(m).rounded_rectangle((0, 0, s*4-1, s*4-1), s*4*.225, fill=255)
    im = Image.open(path(i)).resize((s, s), Image.LANCZOS).convert("RGBA"); im.putalpha(m.resize((s, s), Image.LANCZOS)); return im
def font(s):
    for f in ("/System/Library/Fonts/Avenir Next.ttc", "/System/Library/Fonts/Helvetica.ttc"):
        try: return ImageFont.truetype(f, s)
        except OSError: pass
    return ImageFont.load_default(s)
W, H = 1860, 1640
S = Image.new("RGB", (W, H), "#15142b"); d = ImageDraw.Draw(S)
d.rectangle((W//2, 0, W, 0), fill="#15142b")
for i in range(6):
    x, y = 60 + i % 3 * 600, 50 + i // 3 * 800
    big = icon(i, 540); S.paste(big, (x, y), big)
    d.text((x + 4, y + 556), f"{i+1}  {NAMES[i]}", font=font(38), fill="#ffe2b0")
    X = x + 4
    for s in (120, 80, 58, 40):
        k = icon(i, s); S.paste(k, (X, y + 624 + (120 - s)), k); X += s + 28
S.save(D / "0_all_six.png")
