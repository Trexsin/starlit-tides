"""Card pictures and the overview sheet for the ability ideas (concepts only, nothing goes into the game).
    python3 concepts/new-abilities/source/render.py"""
import math, os, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFont
HERE = os.path.dirname(os.path.abspath(__file__)); ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(ROOT, "tools", "card_art")); sys.dont_write_bytecode = True
from generate_card_art import Canvas, col, smooth, _double, W, H
RED = col(1.0, 0.42, 0.3); WARM = col(1.0, 0.82, 0.5)

def dark_lantern(cv, c):
    A = cv.aspect; cv.scene(c, sea_glow=(A * 0.2, c * 0.5), clouds=0.2)
    gx, gy = A * 0.7, 0.72                                    # where they last saw you: an empty glow
    cv.ring(gx, gy + 0.03, 0.15, 0.007, RED, 1.0, squash=0.3); cv.ring(gx, gy + 0.03, 0.08, 0.005, RED, 0.7, squash=0.3)
    cv.glow(gx, gy, 0.12, WARM, 0.35)
    cv.fin(A * 0.9, 0.7, 0.085, flip=True); cv.fin(A * 0.53, 0.64, 0.055)
    x, y = A * 0.25, 0.74                                     # the boat, dark, only its rim lit by the moon
    cv.glow(x, y - 0.06, 0.26, c, 0.55)
    cv.boat(x, y, 0.13, c * 0.4, paper=col(0.05, 0.06, 0.13), lantern=False)
    cv.ring(x, y - 0.06, 0.19, 0.006, c, 0.8, arc=None)

def _bolt(cv, pts, c, k=1.0):
    for (ax, ay), (bx, by) in zip(pts, pts[1:]):
        cv.line(ax, ay, bx, by, 0.03, c, 0.45 * k); cv.line(ax, ay, bx, by, 0.008, col(1, 1, 1), 1.2 * k)

def thunder_jar(cv, c):
    A = cv.aspect; cv.scene(c, sea_glow=(A * 0.36, c * 0.9), clouds=0.6)
    cx, cy, s = A * 0.36, 0.5, 0.42
    y = (cv.y - cy) / s; x = np.abs(cv.x - cx) / s
    half = 0.27 - 0.09 * smooth(-0.26, -0.38, y); inside = smooth(0.01, -0.01, x - half) * (y > -0.44) * (y < 0.46)
    cv.add(inside, c, 0.22)
    cv.add((np.exp(-((x - half) / 0.016) ** 2) * (y > -0.44) * (y < 0.46)) + np.exp(-((y - 0.46) / 0.016) ** 2) * (x < 0.27), c * 0.5 + 0.4, 0.9)
    cv.over(((x < 0.2) & (y > -0.52) & (y < -0.42)).astype(np.float32), col(0.45, 0.33, 0.25))
    for a in (0.3, 1.9, 3.4, 4.9):
        _bolt(cv, [(cx, cy), (cx + 0.045 * math.cos(a + .5), cy + 0.06 * math.sin(a + .5)), (cx + 0.09 * math.cos(a), cy + 0.13 * math.sin(a))], c, 0.7)
    cv.glow(cx, cy, 0.2, c, 0.8)
    _bolt(cv, [(cx, cy - 0.22), (A * 0.5, 0.17), (A * 0.57, 0.27), (A * 0.69, 0.24), (A * 0.74, 0.42), (A * 0.8, 0.44), (A * 0.83, 0.64)], c)
    cv.fin(A * 0.84, 0.72, 0.09, flip=True); cv.glow(A * 0.83, 0.65, 0.1, c, 1.0)
    cv.boat(A * 0.13, 0.78, 0.09, WARM)

def harbour_hook(cv, c):
    A = cv.aspect; cv.scene(c, sea_glow=(A * 0.5, c * 0.6))
    px, py = A * 0.8, 0.38                                    # a rock with the hook in it
    cv.poly([(px - 0.13, 0.78), (px - 0.1, 0.52), (px - 0.03, 0.34), (px + 0.05, 0.3), (px + 0.12, 0.5), (px + 0.17, 0.78)], col(0.03, 0.035, 0.08))
    cv.line(px - 0.1, 0.52, px - 0.03, 0.34, 0.006, c, 0.8); cv.line(px - 0.03, 0.34, px + 0.05, 0.3, 0.006, c, 0.8)
    bx, by = A * 0.36, 0.76
    pts = [(bx + (px - 0.06 - bx) * t, by - 0.12 + (py + 0.04 - by + 0.12) * t + 0.06 * math.sin(math.pi * t)) for t in np.linspace(0, 1, 14)]
    for (ax, ay), (qx, qy) in zip(pts, pts[1:]): cv.line(ax, ay, qx, qy, 0.022, c, 0.4); cv.line(ax, ay, qx, qy, 0.006, c * 0.4 + 0.6, 1.2)
    hx, hy = pts[-1]
    cv.glow(hx, hy, 0.12, c, 1.1); cv.ring(hx + 0.01, hy + 0.025, 0.035, 0.012, c * 0.3 + 0.7, 1.4)
    for i in range(3): cv.line(A * 0.03, 0.75 + i * 0.045, bx - 0.13, 0.78 + i * 0.02, 0.008, c, 0.55, taper="in")
    cv.boat(bx, by, 0.125, WARM, tilt=0.22)

def tide_memory(cv, c):
    A = cv.aspect; cv.scene(c, sea_glow=(A * 0.3, c * 0.9))
    bx, gx = A * 0.74, A * 0.27
    cv.ring(A * 0.5, 0.4, 0.26, 0.007, c, 0.9)                # a clock of light running backwards
    for i in range(12):
        a = i * math.pi / 6; r = 0.22 if i % 3 else 0.2
        cv.line(A * 0.5 + r * math.cos(a), 0.4 + r * math.sin(a), A * 0.5 + 0.245 * math.cos(a), 0.4 + 0.245 * math.sin(a), 0.006, c, 0.8)
    cv.line(A * 0.5, 0.4, A * 0.5, 0.22, 0.01, c + 0.3, 1.0); cv.line(A * 0.5, 0.4, A * 0.5 - 0.11, 0.33, 0.01, c + 0.3, 1.0)
    for i in range(4): cv.glow(bx + (gx - bx) * (i + 1) / 5, 0.72, 0.035, c, 0.5)
    _double(cv, gx, 0.72, 0.11, c, 1.0); cv.ring(gx, 0.76, 0.17, 0.006, c, 0.9, squash=0.28); cv.glow(gx, 0.68, 0.06, WARM, 1.3)
    cv.boat(bx, 0.76, 0.11, col(0.5, 0.35, 0.25), k_lantern=0.25)
    cv.sparkle_field(bx, 0.68, 0.13, 22, RED, 0.8)

def little_mimic(cv, c):
    A = cv.aspect; cv.scene(c, sea_glow=(A * 0.45, c * 0.9))
    ox, oy = A * 0.64, 0.56
    d = np.sqrt((cv.x - ox) ** 2 + ((cv.y - oy + 0.05) / 1.15) ** 2)
    cv.over(smooth(0.125, 0.12, d), c * 0.35); cv.add(smooth(0.125, 0.02, d), c, 0.75)
    cv.ring(ox, oy - 0.05, 0.12, 0.007, c * 0.4 + 0.6, 0.9, squash=1.15)
    for i in range(6):
        s = -1 if i < 3 else 1; j = i % 3; L = 0.09 + 0.055 * j
        P = [(ox + s * (0.03 + L * t), oy + 0.07 + 0.1 * math.sin(t * 2.2) - (0.07 * t * t * (j == 2))) for t in np.linspace(0, 1, 9)]
        for (ax, ay), (qx, qy) in zip(P, P[1:]): cv.line(ax, ay, qx, qy, 0.024, c, 0.16)
    for s in (-1, 1):
        cv.disc(ox + s * 0.045, oy - 0.03, 0.025, col(1, 1, 1), mode="over"); cv.disc(ox + s * 0.04, oy - 0.027, 0.013, col(0.03, 0.03, 0.08), mode="over")
    bx = A * 0.22
    for r, k in ((0.2, 1.0), (0.27, 0.6)): cv.ring(bx, 0.68, r, 0.009, WARM, k, squash=0.6)      # your ability...
    for r, k in ((0.2, 0.8), (0.25, 0.4)): cv.ring(ox, 0.56, r, 0.006, WARM, k, squash=0.75)      # ...and its small copy
    cv.boat(bx, 0.77, 0.11, WARM)

IDEAS = [
 ("dark_lantern", dark_lantern, (0.5, 0.58, 1.0), "Dark Lantern", "HIDE", "Uncommon · active", "Shutter your lantern. Hunters strike where they last saw you. Orbs give no light while it is dark.", "2.5 s to 3.5 s   ·   every 34 s to 26 s"),
 ("thunder_jar", thunder_jar, (0.55, 0.8, 1.0), "Thunder Jar", "COUNTER", "Uncommon · passive", "Near misses fill the jar. When full, a bolt makes the nearest hunter give up, or calms a boss by 3%.", "5 near misses, down to 3"),
 ("harbour_hook", harbour_hook, (0.4, 0.95, 0.85), "Harbour Hook", "SWING", "Uncommon · active", "Hook a rock and pull yourself across the lane, further than a dash. You can still be hit on the way.", "reaches 14 m to 18 m   ·   every 20 s to 14 s"),
 ("little_mimic", little_mimic, (0.95, 0.5, 0.8), "Little Mimic", "COPY", "Rare · passive", "A tame mimic repeats the active ability you just used, at half strength.", "every 45 s to 30 s"),
 ("tide_memory", tide_memory, (0.72, 0.6, 1.0), "Tide Memory", "UNDO", "Legendary · active", "Go back to where you were 3 seconds ago, with the light you had then.", "every 90 s to 65 s"),
]

def main():
    out = os.path.join(HERE, "..")
    F = lambda n, s: ImageFont.truetype("/System/Library/Fonts/Supplemental/" + n, s)
    title, job, body, small = F("Georgia Bold.ttf", 40), F("Arial Bold.ttf", 24), F("Arial.ttf", 26), F("Arial.ttf", 22)
    cw, ch, g = 560, 760, 28
    sheet = Image.new("RGB", (cw * 5 + g * 6, ch + g * 2), (9, 10, 24)); d = ImageDraw.Draw(sheet)
    for i, (cid, fn, rgb, name, j, kind, text, nums) in enumerate(IDEAS):
        cv = Canvas(5000 + i * 17); c = col(*rgb); fn(cv, c); img = cv.finish(c)
        img.save(os.path.join(out, "%d_%s.jpg" % (i + 1, cid)), quality=92)
        x, y = g + i * (cw + g), g; rim = tuple(int(255 * v) for v in rgb)
        d.rounded_rectangle([x, y, x + cw, y + ch], 26, fill=(17, 18, 40), outline=rim, width=4)
        sheet.paste(img.resize((cw - 32, int((cw - 32) * H / W)), Image.LANCZOS), (x + 16, y + 16))
        ty = y + 16 + int((cw - 32) * H / W) + 20; mid = x + cw // 2
        d.text((mid, ty), "%d  %s" % (i + 1, name), font=title, fill=(255, 255, 255), anchor="ma")
        d.text((mid, ty + 56), j, font=job, fill=rim, anchor="ma"); d.text((mid, ty + 88), kind, font=small, fill=(170, 175, 205), anchor="ma")
        line, yy = "", ty + 132
        for w in text.split() + [None]:
            if w is None or d.textlength(line + " " + w, font=body) > cw - 64:
                d.text((mid, yy), line, font=body, fill=(225, 228, 245), anchor="ma"); yy += 35; line = w or ""
            else: line = (line + " " + w).strip()
        d.text((mid, y + ch - 44), nums, font=small, fill=(255, 214, 140), anchor="ma")
    sheet.save(os.path.join(out, "0_all_five.jpg"), quality=92)
main()
