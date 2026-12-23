"""Paints the harbour's icons: one token per upgrade, wing, vow and log goal.

Style: a printed token, like a stamp on a sea chart. A flat dark disc in the
wing's colour, a thin metal rim with a fine inner line, and the subject as one
solid silhouette in warm paper colour. Details are cut into the silhouette as
dark lines, one darker paper tone gives facets, and a single small accent (a
flame, a pearl, a star) is the only thing that glows. Capstones and wing
emblems get a ring of dots inside the rim. Everything is procedural (numpy).

    python3 tools/harbour_icons/generate_harbour_icons.py          # all icons
    python3 tools/harbour_icons/generate_harbour_icons.py --sheet  # + contact sheet

Writes StarlitTides/Assets/_StarlitTides/Resources/HarbourIcons/<name>.png
(RGBA, 256 px), which HarbourView loads at runtime. The rim's outer edge is
86% of the picture (HarbourView sizes the icon by that). Also writes
pearl.png, a shaded pearl without a rim.
"""

import argparse
import math
import os
import uuid
import zlib

import numpy as np
from PIL import Image

SIZE = 256
SS = 3                      # supersampling
N = SIZE * SS
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OUT = os.path.join(ROOT, "StarlitTides", "Assets", "_StarlitTides", "Resources", "HarbourIcons")
META_TEMPLATE = os.path.join(ROOT, "StarlitTides", "Assets", "_StarlitTides", "Resources", "Wordmarks", "lantern_bay.png.meta")

COIN = 0.43                 # outer edge of the rim (fraction of the image)
RIM = 0.408                 # inner edge of the rim band
LINE = 0.388                # fine inner line
SYM = 0.30                  # symbol space -1..1 maps onto this radius


def col(r, g, b):
    return np.array([r, g, b], dtype=np.float32)


def hexc(h):
    h = h.lstrip("#")
    return col(int(h[0:2], 16) / 255, int(h[2:4], 16) / 255, int(h[4:6], 16) / 255)


def smooth(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0, 1)
    return t * t * (3 - 2 * t)


def box_blur(a, r):
    if r < 1:
        return a
    r = int(r)
    out = a
    for _ in range(3):
        for axis in (0, 1):
            pad = [(0, 0)] * out.ndim
            pad[axis] = (r + 1, r)
            p = np.pad(out, pad, mode="constant")
            c = np.cumsum(p, axis=axis, dtype=np.float64)
            hi = np.take(c, np.arange(2 * r + 1, c.shape[axis]), axis=axis)
            lo = np.take(c, np.arange(0, c.shape[axis] - 2 * r - 1), axis=axis)
            out = ((hi - lo) / (2 * r + 1)).astype(np.float32)
    return out


# Pixel grid in image units: x right, y UP, centre 0, image spans -0.5..0.5.
_px = (np.arange(N, dtype=np.float32) + 0.5) / N - 0.5
GX, GY = np.meshgrid(_px, -_px)
R = np.sqrt(GX * GX + GY * GY)
AA = 1.5 / N


def cover(d):
    """Signed distance in image units (negative inside) to coverage."""
    return np.clip(0.5 - d / AA, 0, 1)


# --------------------------------------------------------------------------- shapes (symbol space)
# Every shape is a signed distance field in symbol units, negative inside.

X = GX / SYM
Y = GY / SYM
AAS = AA / SYM


def cov(d):
    return np.clip(0.5 - d / AAS, 0, 1)


def seg(a, b, w):
    ax, ay = a; bx, by = b
    px, py = X - ax, Y - ay
    vx, vy = bx - ax, by - ay
    h = np.clip((px * vx + py * vy) / (vx * vx + vy * vy + 1e-9), 0, 1)
    return np.sqrt((px - vx * h) ** 2 + (py - vy * h) ** 2) - w / 2


def path(pts, w, closed=False):
    n = len(pts)
    return np.minimum.reduce([seg(pts[i], pts[(i + 1) % n], w) for i in range(n if closed else n - 1)])


def circ(c, r):
    return np.sqrt((X - c[0]) ** 2 + (Y - c[1]) ** 2) - r


def ring(c, r, w):
    return np.abs(circ(c, r)) - w / 2


def ellipse(c, rx, ry):
    return (np.sqrt(((X - c[0]) / rx) ** 2 + ((Y - c[1]) / ry) ** 2) - 1) * min(rx, ry)


def poly(pts):
    pts = np.asarray(pts, np.float32)
    d = np.full(X.shape, 1e9, np.float32)
    inside = np.zeros(X.shape, bool)
    n = len(pts)
    for i in range(n):
        ax, ay = pts[i]; bx, by = pts[(i + 1) % n]
        d = np.minimum(d, seg((ax, ay), (bx, by), 0))
        cond = ((ay > Y) != (by > Y)) & (X < (bx - ax) * (Y - ay) / (by - ay + 1e-9) + ax)
        inside ^= cond
    return np.where(inside, -d, d)


def rect(x0, y0, x1, y1, r=0.0):
    cx, cy = (x0 + x1) / 2, (y0 + y1) / 2
    hx, hy = abs(x1 - x0) / 2 - r, abs(y1 - y0) / 2 - r
    qx, qy = np.abs(X - cx) - hx, np.abs(Y - cy) - hy
    return np.sqrt(np.maximum(qx, 0) ** 2 + np.maximum(qy, 0) ** 2) + np.minimum(np.maximum(qx, qy), 0) - r


def union(*ds):
    return np.minimum.reduce(ds)


def inter(*ds):
    return np.maximum.reduce(ds)


def sub(a, b):
    return np.maximum(a, -b)


def above(y):
    return y - Y


def below(y):
    return Y - y


def arc_pts(c, r, a0, a1, steps=48):
    return [(c[0] + r * math.cos(a0 + (a1 - a0) * t / steps), c[1] + r * math.sin(a0 + (a1 - a0) * t / steps)) for t in range(steps + 1)]


def bez(p0, p1, p2, steps=24):
    out = []
    for i in range(steps + 1):
        t = i / steps
        u = 1 - t
        out.append((u * u * p0[0] + 2 * u * t * p1[0] + t * t * p2[0], u * u * p0[1] + 2 * u * t * p1[1] + t * t * p2[1]))
    return out


def star_pts(c, r, points=5, inner=0.45, rot=math.pi / 2):
    pts = []
    for i in range(points * 2):
        a = rot + i * math.pi / points
        rr = r if i % 2 == 0 else r * inner
        pts.append((c[0] + rr * math.cos(a), c[1] + rr * math.sin(a)))
    return pts


def star(c, r, points=5, inner=0.45, rot=math.pi / 2):
    return poly(star_pts(c, r, points, inner, rot))


def flame_pts(c, h, wdt, lean=0.16):
    """A candle flame standing on c: round belly, a tip that curls to one side."""
    cx, cy = c
    right, left = [], []
    for i in range(41):
        v = i / 40.0
        if v < 0.32:
            hw = math.sin(math.pi * 0.5 * v / 0.32) ** 0.6
        else:
            hw = ((1 - v) / 0.68) ** 1.25
        hw *= wdt
        off = lean * h * (v ** 2.2) * math.sin(v * math.pi * 1.1)
        y = cy + v * h
        right.append((cx + off + hw, y))
        left.append((cx + off - hw, y))
    return right + left[::-1]


def flame(c, h, wdt, lean=0.16):
    return poly(flame_pts(c, h, wdt, lean))


def wave_pts(y, amp=0.05, x0=-0.75, x1=0.75, waves=3.0, phase=0.0):
    return [(x0 + (x1 - x0) * t / 60, y + amp * math.sin(t / 60 * waves * 2 * math.pi + phase)) for t in range(61)]


def wave(y, amp=0.05, x0=-0.75, x1=0.75, w=0.07, waves=3.0, phase=0.0):
    return path(wave_pts(y, amp, x0, x1, waves, phase), w)


def waterline(s, y, x=0.82):
    """Whatever stands in the sea ends at y; two wave strokes below it."""
    s.cut(Y - (y - 0.02))
    s.add(wave(y - 0.04, 0.04, -x, x, 0.07, 3.0))
    s.add(wave(y - 0.22, 0.035, -x * 0.62, x * 0.62, 0.065, 2.0, 1.2))


def paper_boat(c, s):
    cx, cy = c
    hull = poly([(cx - 0.64 * s, cy), (cx + 0.64 * s, cy), (cx + 0.42 * s, cy - 0.28 * s), (cx - 0.42 * s, cy - 0.28 * s)])
    sail = poly([(cx - 0.36 * s, cy + 0.04 * s), (cx + 0.02 * s, cy + 0.66 * s), (cx + 0.36 * s, cy + 0.04 * s)])
    return union(hull, sail), seg((cx - 0.4 * s, cy + 0.02 * s), (cx + 0.4 * s, cy + 0.02 * s), 0.045 * s)


def shield_pts(top=0.78, half=0.6, shoulder=0.56, tip=-0.8):
    pts = [(0, top), (half, shoulder)]
    pts += bez((half, shoulder), (half * 1.02, -0.2), (0, tip), 20)[1:]
    left = [(-x, y) for x, y in reversed(pts[1:-1])]
    return pts + left


def heart_pts(scale, cy):
    pts = []
    for i in range(96):
        t = i / 96 * 2 * math.pi
        x = 16 * math.sin(t) ** 3
        y = 13 * math.cos(t) - 5 * math.cos(2 * t) - 2 * math.cos(3 * t) - math.cos(4 * t)
        pts.append((x / 17 * scale, y / 17 * scale + cy))
    return pts


ANG = np.arctan2(Y, X)


def facet(points, rot=math.pi / 2):
    """Half of every arm of a star (the clockwise half), for a two-tone facet."""
    step = 2 * math.pi / points
    m = np.mod(ANG - rot + step, step)
    return np.where(m > step / 2, -1.0, 1.0).astype(np.float32)


# --------------------------------------------------------------------------- the canvas

class Sym:
    """Paper silhouette plus a darker paper tone, cut lines and accents."""

    def __init__(self):
        self.paper = np.zeros((N, N), np.float32)
        self.shade = np.zeros((N, N), np.float32)
        self.accents = []           # (coverage, colour key)

    def add(self, d, k=1.0):
        np.maximum(self.paper, cov(d) * k, out=self.paper)
        self.shade *= 1 - cov(d)

    def tone(self, d):
        """Darker paper on top of what is there."""
        np.maximum(self.shade, cov(d), out=self.shade)

    def cut(self, d):
        m = 1 - cov(d)
        self.paper *= m
        self.shade *= m
        self.accents = [(a * m, c) for a, c in self.accents]

    def acc(self, d, colour="accent", k=1.0):
        self.accents.append((cov(d) * k, colour))

    def jewel(self, d, colour="accent", halo=0.06):
        """An accent that sits in its own dark gap."""
        self.cut(d - halo)
        self.acc(d, colour)


# --------------------------------------------------------------------------- the subjects

def deep_lantern(s):
    s.add(ring((0, 0.8), 0.08, 0.06))
    s.add(seg((0, 0.62), (0, 0.72), 0.06))
    s.add(poly([(-0.24, 0.56), (0.24, 0.56), (0.17, 0.68), (-0.17, 0.68)]))
    s.add(poly([(-0.24, -0.56), (0.24, -0.56), (0.17, -0.68), (-0.17, -0.68)]))
    s.add(seg((0, -0.68), (0, -0.88), 0.06))
    body = inter(ellipse((0, 0), 0.52, 0.66), np.abs(Y) - 0.53)
    s.add(body)
    for f in (-0.58, 0.58):
        rib = [(f * 0.52 * math.sqrt(max(0, 1 - (y / 0.66) ** 2)), y) for y in np.linspace(-0.53, 0.53, 30)]
        s.cut(path(rib, 0.045))
    s.cut(seg((-0.6, 0.5), (0.6, 0.5), 0.04))
    s.cut(seg((-0.6, -0.5), (0.6, -0.5), 0.04))
    s.jewel(flame((0, -0.3), 0.62, 0.17), halo=0.07)


def slow_wick(s):
    s.add(rect(-0.21, -0.68, 0.21, 0.08, 0.03))
    s.cut(path([(-0.21, -0.04), (-0.12, -0.1), (-0.04, -0.04), (0.06, -0.2), (0.13, -0.06), (0.21, -0.1)], 0.045))
    s.add(union(ellipse((0, -0.72), 0.44, 0.09), rect(-0.44, -0.8, 0.44, -0.72)))
    s.cut(seg((-0.5, -0.69), (0.5, -0.69), 0.035))
    s.add(seg((0, 0.08), (0, 0.18), 0.05))
    s.jewel(flame((0, 0.16), 0.6, 0.18), halo=0.05)


def ember_catch(s):
    bowl = inter(circ((0, -0.06), 0.62), below(-0.06))
    s.add(bowl)
    s.add(rect(-0.74, -0.08, 0.74, 0.02, 0.02))
    s.add(poly([(-0.16, -0.64), (0.16, -0.64), (0.26, -0.8), (-0.26, -0.8)]))
    s.cut(inter(ring((0, -0.06), 0.44, 0.045), below(-0.12)))
    s.cut(seg((-0.8, -0.1), (0.8, -0.1), 0.035))
    s.jewel(circ((0, 0.32), 0.17))
    s.acc(circ((0.18, 0.6), 0.065))
    s.acc(circ((0.3, 0.8), 0.04))


def tempered_glass(s):
    sh = poly(shield_pts())
    s.add(sh)
    s.cut(np.abs(sh + 0.11) - 0.022)
    s.tone(inter(sh + 0.13, X))
    s.jewel(star((0, 0.02), 0.2, 4, 0.36, math.pi / 2), halo=0.05)


def lighthouse_keeper(s):
    lamp = (0, 0.42)
    fade = np.clip(1 - np.abs(X) / 0.95, 0, 1) * 0.55
    s.acc(poly([lamp, (-0.95, 0.62), (-0.95, 0.24)]), k=fade)
    s.acc(poly([lamp, (0.95, 0.62), (0.95, 0.24)]), k=fade)
    tower = poly([(-0.27, -0.6), (0.27, -0.6), (0.17, 0.26), (-0.17, 0.26)])
    s.add(tower)
    for y in (-0.3, 0.02):
        s.tone(inter(tower + 0.0, np.abs(Y - y) - 0.07))
    s.add(rect(-0.26, 0.24, 0.26, 0.31, 0.015))
    s.add(rect(-0.15, 0.31, 0.15, 0.53))
    s.add(poly([(-0.2, 0.52), (0.2, 0.52), (0, 0.7)]))
    s.add(seg((0, 0.68), (0, 0.8), 0.05))
    s.jewel(rect(-0.085, 0.35, 0.085, 0.49, 0.02), halo=0.035)
    s.cut(rect(-0.07, -0.58, 0.07, -0.4, 0.03))
    waterline(s, -0.58)


def keen_eye(s):
    almond = inter(circ((0, -0.56), 0.96), circ((0, 0.56), 0.96))
    s.add(almond)
    s.cut(circ((0, 0), 0.34))
    s.add(circ((0, 0), 0.27))
    s.jewel(star((0, 0), 0.19, 4, 0.3, math.pi / 2), halo=0.045)
    for a in (0.32, 0.5, 0.68):
        ang = math.pi * a
        c = (0, -0.56)
        s.add(seg((c[0] + 1.06 * math.cos(ang), c[1] + 1.06 * math.sin(ang)), (c[0] + 1.24 * math.cos(ang), c[1] + 1.24 * math.sin(ang)), 0.07))


def _sailboat(s, dx=0.0, dy=0.0, speed=True):
    s.add(poly([(-0.6 + dx, -0.32 + dy), (0.72 + dx, -0.32 + dy), (0.5 + dx, -0.56 + dy), (-0.44 + dx, -0.56 + dy)]))
    s.add(seg((0.08 + dx, -0.32 + dy), (0.08 + dx, 0.8 + dy), 0.06))
    main = [(0.15 + dx, 0.76 + dy)] + bez((0.15 + dx, 0.76 + dy), (0.5 + dx, 0.3 + dy), (0.68 + dx, -0.24 + dy), 16)[1:] + [(0.15 + dx, -0.24 + dy)]
    s.add(poly(main))
    jib = [(0.01 + dx, 0.6 + dy)] + bez((0.01 + dx, 0.6 + dy), (-0.28 + dx, 0.2 + dy), (-0.44 + dx, -0.24 + dy), 16)[1:] + [(0.01 + dx, -0.24 + dy)]
    s.add(poly(jib))
    s.tone(poly(jib))
    if speed:
        for (x0, x1, y) in ((-0.92, -0.6, 0.34), (-0.98, -0.58, 0.1), (-0.88, -0.62, -0.14)):
            s.add(seg((x0, y), (x1, y), 0.07))


def swift_tack(s):
    _sailboat(s, 0.1, 0.02)
    s.add(wave(-0.72, 0.04, -0.62, 0.8, 0.065, 2.5))


def ghost_hull(s):
    main, crease = paper_boat((0.2, -0.12), 0.95)
    for dx, k in ((-0.42, 0.3), (-0.12, 0.55)):
        echo, _ = paper_boat((dx, -0.12), 0.95)
        s.add(np.abs(echo) - 0.025, k)
    s.cut(main - 0.08)
    s.add(main)
    s.cut(crease)
    s.add(wave(-0.58, 0.04, -0.85, 0.85, 0.06, 3))


def quick_hands(s):
    s.add(ring((0, 0), 0.5, 0.11))
    for i in range(8):
        a = i * math.pi / 4 + math.pi / 8
        s.add(seg((0.12 * math.cos(a), 0.12 * math.sin(a)), (0.74 * math.cos(a), 0.74 * math.sin(a)), 0.075))
        s.add(circ((0.8 * math.cos(a), 0.8 * math.sin(a)), 0.085))
    s.cut(ring((0, 0), 0.5, 0.025))
    s.add(circ((0, 0), 0.17))
    s.jewel(circ((0, 0), 0.075), halo=0.035)


def weather_eye(s):
    cloud = union(circ((-0.36, 0.14), 0.25), circ((0.02, 0.32), 0.34), circ((0.38, 0.12), 0.24),
                  rect(-0.6, -0.12, 0.62, 0.2, 0.12))
    cloud = inter(cloud, -(Y + 0.12))
    s.add(cloud)
    s.cut(path(arc_pts((0.02, 0.32), 0.22, math.pi * 0.62, math.pi * 0.95, 12), 0.04))
    bolt = poly([(0.08, -0.04), (-0.18, -0.44), (0.0, -0.44), (-0.12, -0.86), (0.24, -0.34), (0.06, -0.34), (0.2, -0.04)])
    s.jewel(bolt, halo=0.05)
    s.add(circ((-0.48, -0.42), 0.05))
    s.add(circ((0.5, -0.5), 0.05))


def _card(cx, cy, ang, w=0.58, h=0.86, r=0.07):
    ca, sa = math.cos(-ang), math.sin(-ang)
    lx = (X - cx) * ca - (Y - cy) * sa
    ly = (X - cx) * sa + (Y - cy) * ca
    qx, qy = np.abs(lx) - (w / 2 - r), np.abs(ly) - (h / 2 - r)
    return np.sqrt(np.maximum(qx, 0) ** 2 + np.maximum(qy, 0) ** 2) + np.minimum(np.maximum(qx, qy), 0) - r


def head_start(s):
    left, right, front = _card(-0.28, -0.06, 0.36), _card(0.28, -0.06, -0.36), _card(0, 0.02, 0)
    s.add(left)
    s.tone(left)
    s.add(right)
    s.tone(right)
    s.cut(front - 0.07)
    s.add(front)
    s.cut(np.abs(front + 0.08) - 0.02)
    s.jewel(star((0, 0.02), 0.22, 5, 0.46), halo=0.05)


def pearl_diver(s):
    hinge = (0, -0.74)
    fan = inter(circ(hinge, 1.2), poly([hinge, (1.4 * math.cos(math.radians(38)) * 1.2, -0.74 + 1.4 * math.sin(math.radians(38)) * 1.2),
                                         (0, 0.9), (-1.4 * math.cos(math.radians(38)) * 1.2, -0.74 + 1.4 * math.sin(math.radians(38)) * 1.2)]))
    bumps = union(*[circ((hinge[0] + 1.3 * math.cos(math.radians(a)), hinge[1] + 1.15 * math.sin(math.radians(a))), 0.09) for a in np.linspace(42, 138, 9)])
    fan = union(fan, inter(bumps, circ(hinge, 1.26)))
    s.add(fan)
    for a in np.linspace(48, 132, 8):
        r = math.radians(a)
        s.cut(seg((hinge[0] + 0.3 * math.cos(r), hinge[1] + 0.3 * math.sin(r)), (hinge[0] + 1.1 * math.cos(r), hinge[1] + 1.1 * math.sin(r)), 0.035))
    ang = np.degrees(np.arctan2(Y - hinge[1], X - hinge[0]))
    stripes = np.where(np.mod(np.floor((ang - 48) / 12), 2) == 0, -1.0, 1.0).astype(np.float32)
    s.tone(inter(fan, stripes))
    s.add(poly([(-0.3, -0.84), (0.3, -0.84), (0.16, -0.66), (-0.16, -0.66)]))
    s.jewel(circ((0, -0.36), 0.24), "pearl", halo=0.06)


def lodestone(s):
    band = inter(ring((0, -0.1), 0.4, 0.26), Y + 0.1)
    s.add(band)
    for x in (-0.4, 0.4):
        s.add(rect(x - 0.13, -0.11, x + 0.13, 0.36))
        s.tone(rect(x - 0.13, 0.18, x + 0.13, 0.36))
        s.cut(seg((x - 0.2, 0.17), (x + 0.2, 0.17), 0.035))
    s.acc(circ((0, 0.6), 0.1))
    s.acc(circ((-0.3, 0.78), 0.065))
    s.acc(circ((0.3, 0.8), 0.065))


def keepsake(s):
    h = poly(heart_pts(0.62, -0.14))
    s.add(h)
    s.cut(np.abs(h + 0.1) - 0.022)
    s.jewel(circ((0, -0.08), 0.13), halo=0.05)
    s.add(ring((0, 0.62), 0.09, 0.06))
    for sign in (-1, 1):
        chain = bez((sign * 0.1, 0.66), (sign * 0.36, 0.86), (sign * 0.7, 0.7), 8)
        for (x, y) in chain[1:]:
            s.add(circ((x, y), 0.035))


def wayfinder(s):
    s.add(ring((0, 0), 0.6, 0.05))
    diag = star((0, 0), 0.56, 4, 0.24, math.pi / 4)
    s.add(diag)
    s.tone(diag)
    main = star((0, 0), 0.9, 4, 0.18, math.pi / 2)
    s.cut(main - 0.06)
    s.add(main)
    s.tone(inter(main, facet(4)))
    s.jewel(circ((0, 0), 0.07), halo=0.035)


def lucky_star(s):
    c = (0.24, 0.24)
    st = star(c, 0.42, 5, 0.46, math.pi / 2 + 0.2)
    for (dx, dy, wd) in ((-0.12, 0.1, 0.12), (0.0, 0.0, 0.16), (0.1, -0.12, 0.12)):
        a = (c[0] - 0.3 + dx, c[1] - 0.3 + dy)
        b = (c[0] - 0.95 + dx, c[1] - 0.95 + dy)
        nx, ny = 0.7071, -0.7071
        s.add(poly([(a[0] + nx * wd / 2, a[1] + ny * wd / 2), (b[0], b[1]), (a[0] - nx * wd / 2, a[1] - ny * wd / 2)]))
    s.cut(st - 0.07)
    s.add(st)
    s.tone(inter(st, facet(5, math.pi / 2 + 0.2)))
    s.acc(star((-0.56, 0.56), 0.12, 4, 0.25))


def fortunes_favour(s):
    s.add(sub(circ((-0.12, 0.0), 0.68), circ((0.18, 0.15), 0.56)))
    for (x, y, r) in ((0.32, 0.5, 0.15), (0.56, 0.08, 0.12), (0.3, -0.3, 0.14)):
        s.acc(star((x, y), r, 5, 0.46))


def wing_lantern(s):
    outer = flame((0, -0.76), 1.55, 0.48)
    s.add(outer)
    s.jewel(flame((0, -0.64), 0.92, 0.24), halo=0.08)


def wing_sails(s):
    _sailboat(s, -0.04, 0.06, speed=False)
    s.add(wave(-0.72, 0.045, -0.78, 0.78, 0.065, 2.5))


def wing_fortune(s):
    s.add(sub(circ((-0.1, 0.0), 0.7), circ((0.2, 0.18), 0.58)))
    s.acc(star((0.38, 0.08), 0.24, 5, 0.46))


def vow_hungry_sea(s):
    for x, h in ((-0.44, 0.44), (0.04, 0.66), (0.48, 0.38)):
        base = -0.2
        front = bez((x - 0.24, base), (x - 0.08, base + h * 0.4), (x + 0.08, base + h), 14)
        back = bez((x + 0.08, base + h), (x + 0.04, base + h * 0.3), (x + 0.2, base), 14)
        s.add(poly(front + back[1:]))
    waterline(s, -0.16)
    s.add(wave(-0.62, 0.03, -0.3, 0.3, 0.06, 1.5, 2.4))


def vow_thin_wick(s):
    s.add(rect(-0.1, -0.7, 0.1, 0.02, 0.02))
    s.add(union(ellipse((0, -0.72), 0.34, 0.07), rect(-0.34, -0.78, 0.34, -0.72)))
    s.add(seg((0, 0.02), (0, 0.12), 0.045))
    s.jewel(flame((0, 0.1), 0.26, 0.08), halo=0.04)
    curl = bez((0.02, 0.44), (0.3, 0.56), (0.08, 0.7), 12) + bez((0.08, 0.7), (-0.14, 0.84), (0.1, 0.94), 12)[1:]
    s.add(path(curl, 0.045), 0.6)


def vow_short_warning(s):
    right = [(0.0, 0.56)] + bez((0.0, 0.56), (0.3, 0.58), (0.3, 0.1), 12)[1:] + bez((0.3, 0.1), (0.32, -0.32), (0.56, -0.42), 12)[1:] + [(0.56, -0.5)]
    bell = right + [(-x, y) for x, y in reversed(right)]
    b = poly(bell)
    s.add(b)
    s.cut(inter(b + 0.0, np.abs(Y + 0.2) - 0.022))
    s.cut(inter(b + 0.0, np.abs(Y - 0.3) - 0.018))
    s.add(ring((0, 0.66), 0.09, 0.065))
    s.jewel(circ((0, -0.64), 0.09), halo=0.045)
    for sign in (-1, 1):
        for r in (0.74, 0.88):
            a0 = math.pi * (0.0 if sign > 0 else 1.0)
            pts = arc_pts((0, 0.04), r, a0 - 0.32, a0 + 0.32, 12)
            s.add(path(pts, 0.06), 0.9 if r < 0.8 else 0.55)


def daily(s):
    c = (0, -0.22)
    s.add(inter(circ(c, 0.34), -(Y + 0.22)))
    for i in range(7):
        a = math.pi * (i + 1) / 8
        s.add(seg((c[0] + 0.47 * math.cos(a), c[1] + 0.47 * math.sin(a)), (c[0] + 0.66 * math.cos(a), c[1] + 0.66 * math.sin(a)), 0.07))
    s.add(seg((-0.82, -0.3), (0.82, -0.3), 0.07))
    s.add(wave(-0.48, 0.035, -0.6, 0.6, 0.065, 2.5))
    s.add(wave(-0.66, 0.03, -0.34, 0.34, 0.065, 1.5))
    s.acc(star((0.56, 0.58), 0.12, 4, 0.25))


# Captain's log goals, by the stat they count.
def log_runs(s):
    boat, crease = paper_boat((0, -0.14), 1.15)
    s.add(boat)
    s.cut(crease)
    s.add(wave(-0.62, 0.04, -0.82, 0.82, 0.065, 3))
    s.acc(star((0.56, 0.58), 0.12, 4, 0.25))


def log_zone(s):
    s.add(seg((-0.36, -0.6), (-0.36, 0.76), 0.07))
    s.add(circ((-0.36, 0.78), 0.06))
    s.add(poly([(-0.32, 0.72), (0.56, 0.6), (0.28, 0.46), (0.56, 0.32), (-0.32, 0.22)]))
    waterline(s, -0.56)
    s.acc(star((0.5, -0.06), 0.13, 4, 0.25))


def log_bosses(s):
    left = bez((0, 0.06), (-0.4, 0.08), (-0.74, 0.56), 16) + bez((-0.74, 0.56), (-0.36, 0.46), (0, 0.34), 16)[1:]
    right = [(-x, y) for x, y in reversed(left)]
    s.add(poly(left + right))
    s.add(poly([(-0.13, -0.6), (0.13, -0.6), (0.07, 0.12), (-0.07, 0.12)]))
    waterline(s, -0.5)
    s.acc(circ((-0.56, 0.02), 0.045))
    s.acc(circ((0.6, -0.08), 0.04))
    s.acc(circ((0.5, 0.12), 0.03))


def log_activities(s):
    body = poly([(-0.32, -0.42), (0.32, -0.42), (0.2, 0.24), (-0.2, 0.24)])
    s.add(body)
    s.tone(inter(body, np.abs(Y + 0.1) - 0.1))
    s.add(seg((-0.12, 0.24), (-0.06, 0.5), 0.05))
    s.add(seg((0.12, 0.24), (0.06, 0.5), 0.05))
    s.add(rect(-0.12, 0.5, 0.12, 0.56, 0.02))
    s.jewel(circ((0, 0.38), 0.07), halo=0.03)
    waterline(s, -0.44)


def log_combo(s):
    for i, k in enumerate((0.55, 0.78, 1.0)):
        s.add(wave(-0.42 + i * 0.32, 0.1, -0.72, 0.72, 0.1, 2.0), k)
    s.acc(star((0.56, 0.6), 0.14, 4, 0.25))


def log_underpar(s):
    c = (0, -0.1)
    s.add(ring(c, 0.56, 0.11))
    s.add(rect(-0.08, 0.46, 0.08, 0.6, 0.02))
    s.add(ring((0, 0.7), 0.08, 0.06))
    for i in range(12):
        a = i * math.pi / 6
        s.add(circ((c[0] + 0.4 * math.cos(a), c[1] + 0.4 * math.sin(a)), 0.03 if i % 3 else 0.045))
    s.add(seg(c, (0, 0.18), 0.07))
    s.add(seg(c, (0.2, -0.22), 0.07))
    s.jewel(circ(c, 0.06), halo=0.03)


def log_setpieces(s):
    tip, eye = (-0.66, -0.66), (0.6, 0.6)
    dx, dy = 0.7071, 0.7071
    nx, ny = -dy, dx
    wd = 0.075
    needle = poly([tip, (eye[0] - dx * 0.25 + nx * wd, eye[1] - dy * 0.25 + ny * wd), (eye[0] + nx * wd, eye[1] + ny * wd),
                   (eye[0] + dx * 0.05, eye[1] + dy * 0.05), (eye[0] - nx * wd, eye[1] - ny * wd), (eye[0] - dx * 0.25 - nx * wd, eye[1] - dy * 0.25 - ny * wd)])
    s.add(needle)
    s.cut(seg((eye[0] - dx * 0.2, eye[1] - dy * 0.2), (eye[0] - dx * 0.04, eye[1] - dy * 0.04), 0.035))
    thread = bez((0.5, 0.5), (0.9, 0.0), (0.3, -0.3), 16) + bez((0.3, -0.3), (-0.2, -0.6), (-0.1, -0.1), 16)[1:] + bez((-0.1, -0.1), (0.0, 0.3), (-0.6, 0.4), 16)[1:]
    s.cut(path(thread, 0.12))
    s.acc(path(thread, 0.05))


def log_vowzone(s):
    seal = union(circ((0, 0), 0.6), *[circ((0.6 * math.cos(i * math.pi / 8), 0.6 * math.sin(i * math.pi / 8)), 0.12) for i in range(16)])
    s.add(seal)
    s.cut(ring((0, 0), 0.46, 0.035))
    s.jewel(flame((0, -0.32), 0.64, 0.2, 0.22), halo=0.05)


def log_flawless(s):
    sh = poly(shield_pts())
    s.add(sh)
    s.tone(inter(sh, X))
    s.cut(np.abs(sh + 0.11) - 0.022)
    s.jewel(star((0, 0.04), 0.28, 5, 0.46), halo=0.06)


def log_finalboss(s):
    top = bez((-0.54, 0.0), (-0.05, 0.46), (0.6, 0.22), 20)
    head = arc_pts((0.6, 0.0), 0.22, math.pi * 0.5, -math.pi * 0.5, 14)
    belly = bez((0.6, -0.22), (0.0, -0.44), (-0.54, -0.1), 20)
    body = poly(top + head[1:] + belly[1:])
    tail = poly([(-0.5, 0.0)] + bez((-0.5, 0.0), (-0.66, 0.08), (-0.86, 0.34), 8)[1:] + [(-0.94, 0.28)] +
                bez((-0.94, 0.28), (-0.78, 0.04), (-0.72, -0.05), 8)[1:] + bez((-0.72, -0.05), (-0.78, -0.14), (-0.94, -0.38), 8)[1:] +
                [(-0.86, -0.44)] + bez((-0.86, -0.44), (-0.66, -0.18), (-0.5, -0.1), 8)[1:])
    fin = poly([(0.16, -0.26), (-0.04, -0.56), (0.32, -0.3)])
    s.add(union(body, tail, fin))
    for (x, y, r) in ((-0.14, 0.04, 0.08), (0.14, 0.12, 0.06), (0.3, -0.06, 0.07), (-0.32, -0.04, 0.05)):
        s.cut(star((x, y), r, 4, 0.3))
    s.cut(circ((0.6, 0.04), 0.035))
    s.cut(path(bez((0.82, -0.08), (0.66, -0.14), (0.48, -0.1), 8), 0.03))
    s.acc(star((0.18, 0.62), 0.17, 5, 0.46))


def log_pact3boss(s):
    for x, h in ((-0.44, 0.7), (0.0, 0.98), (0.44, 0.7)):
        s.add(flame((x, -0.5), h, 0.17))
        s.jewel(flame((x, -0.44), h * 0.45, 0.07), halo=0.035)
    s.add(rect(-0.7, -0.66, 0.7, -0.54, 0.04))


def log_default(s):
    st = star((0, 0), 0.66, 5, 0.46)
    s.add(st)
    s.tone(inter(st, facet(5)))


# --------------------------------------------------------------------------- palettes

def pal(bg, paper, accent, metal):
    return dict(bg=hexc(bg), paper=hexc(paper), accent=hexc(accent), metal=hexc(metal), pearl=hexc("f4eefc"))


LANTERN = pal("1c130b", "f4dfb2", "ffad42", "c9a063")
SAILS = pal("0a1820", "d8edf4", "6fd3ff", "8eb4c6")
FORTUNE = pal("1b0f1d", "f2dcea", "f08fd2", "c29bb5")
VOW = pal("1f0e0b", "f2cebd", "ff7a55", "c08a74")
LOG = pal("0e1426", "efe0bf", "ffc860", "b9a27a")

ICONS = [
    ("deep_lantern", deep_lantern, LANTERN, False), ("slow_wick", slow_wick, LANTERN, False),
    ("ember_catch", ember_catch, LANTERN, False), ("tempered_glass", tempered_glass, LANTERN, False),
    ("lighthouse_keeper", lighthouse_keeper, LANTERN, True),
    ("keen_eye", keen_eye, SAILS, False), ("swift_tack", swift_tack, SAILS, False),
    ("ghost_hull", ghost_hull, SAILS, False), ("quick_hands", quick_hands, SAILS, False),
    ("weather_eye", weather_eye, SAILS, False), ("head_start", head_start, SAILS, True),
    ("pearl_diver", pearl_diver, FORTUNE, False), ("lodestone", lodestone, FORTUNE, False),
    ("keepsake", keepsake, FORTUNE, False), ("wayfinder", wayfinder, FORTUNE, False),
    ("lucky_star", lucky_star, FORTUNE, False), ("fortunes_favour", fortunes_favour, FORTUNE, True),
    ("wing_lantern", wing_lantern, LANTERN, True), ("wing_sails", wing_sails, SAILS, True),
    ("wing_fortune", wing_fortune, FORTUNE, True),
    ("vow_hungry_sea", vow_hungry_sea, VOW, False), ("vow_thin_wick", vow_thin_wick, VOW, False),
    ("vow_short_warning", vow_short_warning, VOW, False), ("daily", daily, LOG, False),
    ("log_runs", log_runs, LOG, False), ("log_zone", log_zone, LOG, False), ("log_bosses", log_bosses, LOG, False),
    ("log_activities", log_activities, LOG, False), ("log_combo", log_combo, LOG, False),
    ("log_underpar", log_underpar, LOG, False), ("log_setpieces", log_setpieces, LOG, False),
    ("log_vowzone", log_vowzone, LOG, False), ("log_flawless", log_flawless, LOG, False),
    ("log_finalboss", log_finalboss, LOG, True), ("log_pact3boss", log_pact3boss, LOG, True),
    ("log_daily", daily, LOG, False), ("log_default", log_default, LOG, False),
    ("harbour", lighthouse_keeper, LOG, True),
]


def value_noise(rng, cells):
    g = rng.random((cells + 1, cells + 1)).astype(np.float32)
    xs = np.linspace(0, cells, N, endpoint=False, dtype=np.float32)
    i = xs.astype(int); f = xs - i
    f = f * f * (3 - 2 * f)
    a = g[i][:, i]; b = g[i][:, i + 1]; c = g[i + 1][:, i]; d = g[i + 1][:, i + 1]
    fx = f[None, :]; fy = f[:, None]
    return (a * (1 - fx) + b * fx) * (1 - fy) + (c * (1 - fx) + d * fx) * fy


def paint(name, draw, p, ornate):
    rng = np.random.default_rng(zlib.crc32(name.encode()))
    bg, paper_c, metal = p["bg"], p["paper"], p["metal"]
    rgb = np.zeros((N, N, 3), np.float32)
    a = np.zeros((N, N), np.float32)

    def over(c, m):
        nonlocal rgb, a
        m = np.clip(m, 0, 1)
        if np.ndim(c) == 1:
            c = c[None, None, :]
        rgb = rgb * (1 - m[..., None]) + c * m[..., None]
        a = a + m * (1 - a)

    # Flat disc: a touch lighter towards the top, faint paper grain.
    disc = cover(R - COIN)
    t = np.clip(R / COIN, 0, 1)
    lift = 1.0 + 0.22 * np.clip(GY / COIN, -1, 1) * 0.5 - 0.18 * t * t
    grain = (value_noise(rng, 48) - 0.5) * 0.05 + (value_noise(rng, 9) - 0.5) * 0.05
    base = bg[None, None, :] * (lift + grain)[..., None]

    s = Sym()
    draw(s)
    inside = cover(R - LINE + 0.016)
    paper = s.paper * inside
    shade = s.shade * paper
    acc_total = np.zeros((N, N), np.float32)
    for m, _ in s.accents:
        np.maximum(acc_total, m * inside, out=acc_total)

    # A soft, short shadow under the silhouette (lit from the top left).
    body = np.maximum(paper, acc_total)
    sh = box_blur(body, N * 0.006)
    sh = np.roll(np.roll(sh, int(N * 0.008), axis=0), int(N * 0.005), axis=1)
    base = base * (1 - 0.45 * sh[..., None])
    # The accent's light falls on the disc around it.
    glow = box_blur(acc_total, N * 0.03)
    base = base + p["accent"][None, None, :] * (np.clip(glow, 0, 1) * 0.32)[..., None]
    over(base, disc)

    # Paper: printed flat, very slightly lighter at the top.
    grad = (0.9 + 0.1 * np.clip((GY / SYM + 1) / 2, 0, 1))[..., None]
    paper_rgb = paper_c[None, None, :] * grad
    shade_rgb = (paper_c * 0.56 + bg * 0.44)[None, None, :] * grad
    over(paper_rgb, paper)
    over(shade_rgb, shade)
    for m, key in s.accents:
        c = p[key]
        core = c * 0.78 + col(1, 1, 1) * 0.22
        over(core, m * inside)

    # Rim: a flat metal band and a fine line inside it.
    band = cover(np.abs(R - (RIM + COIN) / 2) - (COIN - RIM) / 2)
    light = (1.0 + 0.16 * np.clip(GY / COIN, -1, 1) - 0.08 * np.clip(GX / COIN, -1, 1))[..., None]
    over(metal[None, None, :] * light, band)
    over(metal[None, None, :] * light * 0.9, cover(np.abs(R - LINE) - 0.0028) * 0.85)
    if ornate:
        mid = (LINE + RIM) / 2
        count = 36
        k = np.round(ANG / (2 * math.pi / count))
        ca = k * (2 * math.pi / count)
        dx, dy = GX - mid * np.cos(ca), GY - mid * np.sin(ca)
        over(metal[None, None, :] * light, cover(np.sqrt(dx * dx + dy * dy) - 0.0042))

    return finish(rgb, a)


def finish(rgb, a):
    rgb = np.clip(rgb, 0, 1)
    img = np.dstack([rgb * a[..., None], a])   # premultiplied
    im = Image.fromarray((img * 255 + 0.5).astype(np.uint8))
    im = im.resize((SIZE, SIZE), Image.LANCZOS)
    arr = np.asarray(im).astype(np.float32) / 255
    alpha = arr[..., 3:4]
    straight = np.where(alpha > 1e-4, arr[..., :3] / np.maximum(alpha, 1e-4), 0)
    out = np.dstack([np.clip(straight, 0, 1), alpha])
    return Image.fromarray((out * 255 + 0.5).astype(np.uint8))


def paint_pearl():
    r = 0.4
    m = cover(R - r)
    z = np.sqrt(np.clip(1 - (R / r) ** 2, 0, 1))
    nx, ny = GX / r, GY / r
    lx, ly, lz = -0.45, 0.55, 0.7
    ln = math.sqrt(lx * lx + ly * ly + lz * lz); lx, ly, lz = lx / ln, ly / ln, lz / ln
    diff = np.clip(nx * lx + ny * ly + z * lz, 0, 1)
    spec = np.clip(nx * lx + ny * ly + z * lz, 0, 1) ** 60
    rim = (1 - z) ** 2.2
    ang = np.arctan2(GY, GX)
    irid = np.stack([0.5 + 0.5 * np.sin(ang * 2 + 0.0), 0.5 + 0.5 * np.sin(ang * 2 + 2.1), 0.5 + 0.5 * np.sin(ang * 2 + 4.2)], -1)
    base = col(0.86, 0.82, 0.95) * (0.42 + 0.62 * diff)[..., None]
    base = base + irid * (rim * 0.35)[..., None] + col(0.6, 0.55, 0.85) * (rim * 0.25)[..., None]
    base = base + col(1, 1, 1) * (spec * 1.2)[..., None]
    glow = np.exp(-((R - r) / 0.05) ** 2) * (R > r) * 0.35
    a = np.clip(m + glow * (1 - m), 0, 1)
    rgb = np.where(a[..., None] > 0, (base * m[..., None] + col(0.92, 0.88, 1.0) * (glow * (1 - m))[..., None]) / np.maximum(a, 1e-4)[..., None], 0)
    return finish(rgb, a)


def write_meta(path):
    meta = path + ".meta"
    if os.path.exists(meta):
        return
    with open(META_TEMPLATE) as f:
        text = f.read()
    lines = text.splitlines()
    for i, line in enumerate(lines):
        if line.startswith("guid:"):
            lines[i] = "guid: " + uuid.uuid4().hex
    with open(meta, "w") as f:
        f.write("\n".join(lines) + "\n")


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--sheet", action="store_true")
    ap.add_argument("--only", default="")
    ap.add_argument("--out", default=OUT)
    args = ap.parse_args()
    os.makedirs(args.out, exist_ok=True)
    images = []
    for name, draw, p, ornate in ICONS:
        if args.only and name not in args.only.split(","):
            continue
        im = paint(name, draw, p, ornate)
        path_ = os.path.join(args.out, name + ".png")
        im.save(path_)
        if args.out == OUT:
            write_meta(path_)
        images.append((name, im))
        print("painted", name)
    if not args.only or "pearl" in args.only:
        im = paint_pearl()
        path_ = os.path.join(args.out, "pearl.png")
        im.save(path_)
        if args.out == OUT:
            write_meta(path_)
        images.append(("pearl", im))
    if args.sheet and images:
        cols = 8
        rows = (len(images) + cols - 1) // cols
        sheet = Image.new("RGBA", (cols * SIZE, rows * SIZE), (8, 12, 30, 255))
        for i, (_, im) in enumerate(images):
            sheet.alpha_composite(im, ((i % cols) * SIZE, (i // cols) * SIZE))
        sheet.convert("RGB").save(os.path.join(os.path.dirname(__file__), "sheet.jpg"), quality=90)
        small = sheet.resize((sheet.width * 96 // SIZE, sheet.height * 96 // SIZE), Image.LANCZOS)
        small.convert("RGB").save(os.path.join(os.path.dirname(__file__), "sheet_small.jpg"), quality=92)


if __name__ == "__main__":
    main()
