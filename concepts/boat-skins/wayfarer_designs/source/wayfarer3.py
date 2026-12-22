# Paints the Wayfarer v3 textures: washi paper (outside, inside variants, sail), lantern paper.
# Writes <out>/wayfarer3_<name>_{albedo,normal,metal[,emit]}.png
import sys, os, numpy as np
from PIL import Image, ImageDraw, ImageFilter

OUT = sys.argv[1]
N = 1024
rng = np.random.default_rng(7)
os.makedirs(OUT, exist_ok=True)

def blur(a, r):
    im = Image.fromarray(np.clip(a * 255, 0, 255).astype(np.uint8))
    return np.asarray(im.filter(ImageFilter.GaussianBlur(r))).astype(np.float32) / 255

def noise(scale, seed):
    r = np.random.default_rng(seed)
    small = r.random((max(2, N // scale), max(2, N // scale))).astype(np.float32)
    im = Image.fromarray((small * 255).astype(np.uint8)).resize((N, N), Image.BICUBIC)
    return np.asarray(im).astype(np.float32) / 255

def fibres(count, seed, length=(20, 90), width=1):
    r = np.random.default_rng(seed)
    im = Image.new("L", (N, N), 0)
    d = ImageDraw.Draw(im)
    for _ in range(count):
        x, y = r.random() * N, r.random() * N
        a = r.random() * np.pi
        L = r.uniform(*length)
        pts = []
        for k in range(6):
            t = k / 5
            pts.append((x + np.cos(a) * L * t + np.sin(t * 7 + x) * 2.5, y + np.sin(a) * L * t + np.cos(t * 5 + y) * 2.5))
        d.line(pts, fill=int(r.uniform(90, 255)), width=width)
    return np.asarray(im.filter(ImageFilter.GaussianBlur(0.6))).astype(np.float32) / 255

def washi_height(seed):
    h = 0.5 * noise(4, seed) + 0.3 * noise(16, seed + 1) + 0.2 * noise(64, seed + 2)
    f = fibres(2600, seed + 3)
    return h * 0.55 + f * 0.45, f

def normal_from(h, strength):
    gx = np.roll(h, -1, 1) - np.roll(h, 1, 1)
    gy = np.roll(h, -1, 0) - np.roll(h, 1, 0)
    n = np.stack([-gx * strength, gy * strength, np.ones_like(h)], -1)
    n /= np.linalg.norm(n, axis=-1, keepdims=True)
    return (n * 0.5 + 0.5)

def save(name, a, mode="RGB"):
    a = np.clip(a, 0, 1)
    Image.fromarray((a * 255 + 0.5).astype(np.uint8), mode).save(os.path.join(OUT, "wayfarer3_" + name + ".png"))

def srgb(c): return np.array(c, np.float32) / 255

def flecks(count, seed, size=(3, 11)):
    """kinpaku: scattered gold-leaf flakes, irregular polygons"""
    r = np.random.default_rng(seed)
    im = Image.new("L", (N, N), 0)
    d = ImageDraw.Draw(im)
    for _ in range(count):
        x, y = r.random() * N, r.random() * N
        s = r.uniform(*size)
        k = r.integers(4, 7)
        ang = np.sort(r.random(k)) * 2 * np.pi
        pts = [(x + np.cos(a) * s * r.uniform(0.5, 1.2), y + np.sin(a) * s * r.uniform(0.5, 1.2)) for a in ang]
        d.polygon(pts, fill=255)
    return np.asarray(im.filter(ImageFilter.GaussianBlur(0.5))).astype(np.float32) / 255

def seigaiha_band(v0, v1, colour):
    """a faint printed wave band (rows of concentric arcs) between v0..v1 (0 = bottom of texture)"""
    im = Image.new("L", (N, N), 0)
    d = ImageDraw.Draw(im)
    R = 26
    y0, y1 = int((1 - v1) * N), int((1 - v0) * N)
    row = 0
    for yc in range(y1, y0 - R, -R // 2):
        off = (row % 2) * R
        for xc in range(-R * 2 + off, N + R * 2, R * 2):
            for k, rr in enumerate([R, R * 0.74, R * 0.48, R * 0.22]):
                d.ellipse([xc - rr, yc - rr, xc + rr, yc + rr], outline=255, width=3)
                if k == 0:
                    d.pieslice([xc - rr + 3, yc - rr + 3, xc + rr - 3, yc + rr - 3], 180, 360, fill=0)
                    d.ellipse([xc - rr * 0.74 - 1, yc - rr * 0.74 - 1, xc + rr * 0.74 + 1, yc + rr * 0.74 + 1], fill=0)
            for rr in [R * 0.74, R * 0.48, R * 0.22]:
                d.arc([xc - rr, yc - rr, xc + rr, yc + rr], 180, 360, fill=255, width=3)
        row += 1
    m = np.asarray(im).astype(np.float32) / 255
    vv = np.linspace(1, 0, N)[:, None]
    fade = np.clip((vv - v0) / 0.03, 0, 1) * np.clip((v1 - vv) / 0.05, 0, 1)
    m = m * fade
    m = m * (0.55 + 0.45 * noise(8, 99))         # printed, not perfect
    return blur(m, 0.7)

# ---------------------------------------------------------------- outside: ivory washi + faint wave band
h, f = washi_height(11)
ivory = srgb((240, 234, 206))
alb = np.ones((N, N, 3), np.float32) * ivory
alb *= (0.97 + 0.035 * (h[..., None] - 0.5) * 2)
alb += f[..., None] * 0.012
band = seigaiha_band(0.30, 0.47, None)
ink = srgb((52, 74, 128))
alb = alb * (1 - band[..., None] * 0.55) + ink * band[..., None] * 0.55
# a soft darker wash low on the hull, where it meets the water
vv = np.linspace(1, 0, N)[:, None, None]
alb *= 1 - 0.10 * np.clip((0.2 - vv) / 0.2, 0, 1)
save("out_albedo", alb)
save("out_normal", normal_from(blur(h, 1.2), 1.0))
met = np.zeros((N, N, 4), np.float32); met[..., 3] = 0.16 + 0.06 * h + band * 0.1
save("out_metal", met, "RGBA")

# ---------------------------------------------------------------- plain washi (sail)
h2, f2 = washi_height(21)
alb = np.ones((N, N, 3), np.float32) * srgb((246, 240, 214))
alb *= (0.97 + 0.035 * (h2[..., None] - 0.5) * 2)
alb += f2[..., None] * 0.014
save("sail_albedo", alb)
save("sail_normal", normal_from(blur(h2, 1.2), 1.0))
met = np.zeros((N, N, 4), np.float32); met[..., 3] = 0.16 + 0.06 * h2
save("sail_metal", met, "RGBA")

# ---------------------------------------------------------------- inside variants, with gold-leaf flecks
def inside(name, base, fleck_count, seed, mottle=0.06):
    h3, f3 = washi_height(seed)
    fl = flecks(fleck_count, seed + 5)
    fl_small = flecks(fleck_count * 3, seed + 6, (1.2, 3.5))
    g = np.clip(fl + fl_small * 0.9, 0, 1)
    a = np.ones((N, N, 3), np.float32) * srgb(base)
    a *= (0.96 + mottle * 0.6 * (noise(3, seed + 9)[..., None] - 0.5) * 2) * (0.985 + 0.025 * (h3[..., None] - 0.5) * 2)
    a += f3[..., None] * 0.012
    gold = srgb((236, 190, 104)) * (0.85 + 0.3 * noise(128, seed + 2)[..., None])
    a = a * (1 - g[..., None]) + gold * g[..., None]
    save(name + "_albedo", a)
    save(name + "_normal", normal_from(blur(h3, 1.2) - fl * 0.25, 1.0))
    m = np.zeros((N, N, 4), np.float32)
    m[..., 0] = g; m[..., 1] = g; m[..., 2] = g
    m[..., 3] = (0.18 + 0.05 * h3) * (1 - g) + 0.72 * g
    save(name + "_metal", m, "RGBA")

inside("in_ivory", (236, 226, 192), 70, 31)
inside("in_vermilion", (176, 46, 34), 140, 41, 0.09)
inside("in_indigo", (34, 48, 92), 160, 51, 0.08)

# ---------------------------------------------------------------- lantern paper: washi with rib rings
h4, f4 = washi_height(61)
ribs = np.zeros((N, N), np.float32)
for k in range(1, 14):
    y = int(k / 14 * N)
    ribs[max(0, y - 4):y + 4, :] = 1
ribs = blur(ribs, 2.0)
vv = np.linspace(1, 0, N)[:, None]
red = np.clip((0.1 - np.minimum(vv, 1 - vv)) / 0.02, 0, 1)     # vermilion bands at top and bottom
a = np.ones((N, N, 3), np.float32) * srgb((250, 238, 210))
a *= (0.95 + 0.06 * (h4[..., None] - 0.5) * 2)
a = a * (1 - red[..., None]) + srgb((190, 50, 36)) * red[..., None]
a *= 1 - ribs[..., None] * 0.35
save("lantern_albedo", a)
save("lantern_normal", normal_from(blur(h4, 0.8) + ribs * 0.6, 2.5))
e = np.ones((N, N, 3), np.float32) * (0.75 + 0.25 * h4[..., None]) * (1 - ribs[..., None] * 0.75)
e = e * (1 - red[..., None] * 0.55) + red[..., None] * srgb((255, 90, 50)) * 0.45
save("lantern_emit", e)
met = np.zeros((N, N, 4), np.float32); met[..., 3] = 0.2
save("lantern_metal", met, "RGBA")
print("ok")

# ---------------------------------------------------------------- ivory lantern: soft gold bands instead of vermilion
a = np.ones((N, N, 3), np.float32) * srgb((250, 240, 214))
a *= (0.95 + 0.06 * (h4[..., None] - 0.5) * 2)
a = a * (1 - red[..., None]) + srgb((214, 172, 98)) * red[..., None]
a *= 1 - ribs[..., None] * 0.3
save("lantern_ivory_albedo", a)
save("lantern_ivory_normal", normal_from(blur(h4, 0.8) + ribs * 0.6, 2.5))
e = np.ones((N, N, 3), np.float32) * (0.75 + 0.25 * h4[..., None]) * (1 - ribs[..., None] * 0.7)
e = e * (1 - red[..., None] * 0.4)
save("lantern_ivory_emit", e)
save("lantern_ivory_metal", met, "RGBA")
print("ivory lantern ok")
