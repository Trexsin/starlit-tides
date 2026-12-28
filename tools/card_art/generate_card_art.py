"""Paints the illustrations for Starlit Tides' level-up cards.

Every card gets a small night-sea vignette in its own colour: a sky with
stars and a soft nebula, a horizon with sea stacks, a sea that reflects the
light, and the card's subject drawn in glowing light on top. Everything is
procedural (numpy only), so the set can be repainted at any size.

    python3 tools/card_art/generate_card_art.py            # all cards
    python3 tools/card_art/generate_card_art.py --sheet    # also a contact sheet

Writes StarlitTides/Assets/_StarlitTides/Resources/CardArt/<card id>.jpg,
which UiKit.CardArt loads at runtime.
"""

import argparse
import math
import os
import sys

import numpy as np
from PIL import Image

W, H = 640, 448
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OUT = os.path.join(ROOT, "StarlitTides", "Assets", "_StarlitTides", "Resources", "CardArt")
HORIZON = 0.56


# --------------------------------------------------------------------------- helpers

def col(r, g, b):
    return np.array([r, g, b], dtype=np.float32)


def hexc(h):
    h = h.lstrip("#")
    return col(int(h[0:2], 16) / 255, int(h[2:4], 16) / 255, int(h[4:6], 16) / 255)


def smooth(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0, 1)
    return t * t * (3 - 2 * t)


def box_blur(a, r):
    """Box blur along both axes (r in pixels); three passes approximate a gaussian."""
    if r < 1:
        return a
    r = int(r)
    out = a
    for _ in range(3):
        for axis in (0, 1):
            pad = [(0, 0)] * out.ndim
            pad[axis] = (r + 1, r)
            p = np.pad(out, pad, mode="edge")
            c = np.cumsum(p, axis=axis, dtype=np.float64)
            hi = np.take(c, np.arange(2 * r + 1, c.shape[axis]), axis=axis)
            lo = np.take(c, np.arange(0, c.shape[axis] - 2 * r - 1), axis=axis)
            out = ((hi - lo) / (2 * r + 1)).astype(np.float32)
    return out


def value_noise(rng, cells_x, cells_y, w=W, h=H):
    small = rng.random((cells_y, cells_x)).astype(np.float32)
    img = Image.fromarray((small * 255).astype(np.uint8), "L").resize((w, h), Image.BICUBIC)
    return np.asarray(img, dtype=np.float32) / 255.0


def fbm(rng, base, octaves=5, w=W, h=H, stretch=1.0):
    total = np.zeros((h, w), np.float32)
    amp, norm = 1.0, 0.0
    for o in range(octaves):
        cx = max(2, int(base * (2 ** o) * stretch))
        cy = max(2, int(base * (2 ** o) * h / w))
        total += value_noise(rng, cx, cy, w, h) * amp
        norm += amp
        amp *= 0.5
    return total / norm


class Canvas:
    def __init__(self, seed):
        self.rng = np.random.default_rng(seed)
        self.img = np.zeros((H, W, 3), np.float32)
        ys, xs = np.mgrid[0:H, 0:W].astype(np.float32)
        # Normalised coordinates: y 0 (top) .. 1 (bottom), x scaled the same so circles stay round.
        self.x = (xs + 0.5) / H
        self.y = (ys + 0.5) / H
        self.aspect = W / H

    # -- primitives (all add light, except where noted)
    def add(self, mask, c, k=1.0):
        self.img += mask[..., None] * c * k

    def over(self, mask, c):
        m = np.clip(mask, 0, 1)[..., None]
        self.img = self.img * (1 - m) + c * m

    def dist(self, cx, cy):
        return np.sqrt((self.x - cx) ** 2 + (self.y - cy) ** 2)

    def glow(self, cx, cy, r, c, k=1.0, squash=1.0):
        d = np.sqrt((self.x - cx) ** 2 + ((self.y - cy) / squash) ** 2)
        self.add(np.exp(-(d / r) ** 2), c, k)

    def halo(self, cx, cy, r, c, k=1.0):
        d = self.dist(cx, cy)
        self.add(1.0 / (1.0 + (d / r) ** 2), c, k)

    def disc(self, cx, cy, r, c, soft=0.004, mode="add", k=1.0):
        m = smooth(r + soft, r - soft, self.dist(cx, cy))
        if mode == "add":
            self.add(m, c, k)
        else:
            self.over(m, c)
        return m

    def ring(self, cx, cy, r, w, c, k=1.0, squash=1.0, arc=None):
        d = np.sqrt((self.x - cx) ** 2 + ((self.y - cy) / squash) ** 2)
        m = np.exp(-((d - r) / w) ** 2)
        if arc is not None:
            ang = np.arctan2((self.y - cy) / squash, self.x - cx)
            m *= arc(ang)
        self.add(m, c, k)

    def seg_dist(self, ax, ay, bx, by):
        px, py = self.x - ax, self.y - ay
        dx, dy = bx - ax, by - ay
        L = dx * dx + dy * dy + 1e-9
        t = np.clip((px * dx + py * dy) / L, 0, 1)
        return np.sqrt((px - t * dx) ** 2 + (py - t * dy) ** 2), t

    def line(self, ax, ay, bx, by, w, c, k=1.0, taper=None):
        d, t = self.seg_dist(ax, ay, bx, by)
        m = np.exp(-(d / w) ** 2)
        if taper == "in":
            m *= t ** 1.5
        elif taper == "out":
            m *= (1 - t) ** 1.5
        elif taper == "both":
            m *= np.sin(np.clip(t, 0, 1) * math.pi)
        self.add(m, c, k)

    def poly(self, pts, c, soft=0.003, mode="over", k=1.0):
        """Fills a polygon (soft edge)."""
        inside = np.zeros_like(self.x, dtype=bool)
        dmin = np.full_like(self.x, 10.0)
        n = len(pts)
        for i in range(n):
            ax, ay = pts[i]
            bx, by = pts[(i + 1) % n]
            cond = ((ay > self.y) != (by > self.y)) & (self.x < (bx - ax) * (self.y - ay) / (by - ay + 1e-9) + ax)
            inside ^= cond
            d, _ = self.seg_dist(ax, ay, bx, by)
            dmin = np.minimum(dmin, d)
        sd = np.where(inside, -dmin, dmin)
        m = smooth(soft, -soft, sd)
        if mode == "over":
            self.over(m, c)
        else:
            self.add(m, c, k)
        return m

    def flare(self, cx, cy, size, c, k=1.0, rays=4, angle=0.0, thin=0.012):
        """A star flare: a hot core with long thin rays."""
        self.glow(cx, cy, size * 0.12, c, k * 2.2)
        self.halo(cx, cy, size * 0.08, c, k * 0.5)
        for i in range(rays):
            a = angle + i * math.pi / rays
            dx, dy = math.cos(a) * size, math.sin(a) * size
            length = 1.0 if i % 2 == 0 else 0.55
            self.line(cx - dx * length, cy - dy * length, cx + dx * length, cy + dy * length, thin * (1 if i % 2 == 0 else 0.7),
                      c, k * (0.9 if i % 2 == 0 else 0.5), taper="both")

    def star_shape(self, cx, cy, r, c, points=5, inner=0.45, rot=-math.pi / 2, mode="add", k=1.0):
        pts = []
        for i in range(points * 2):
            rr = r if i % 2 == 0 else r * inner
            a = rot + i * math.pi / points
            pts.append((cx + math.cos(a) * rr, cy + math.sin(a) * rr))
        return self.poly(pts, c, soft=0.0035, mode=mode, k=k)

    def stars(self, count, top=0.0, bottom=HORIZON, bright=1.0, tint=col(0.85, 0.9, 1.0)):
        layer = np.zeros((H, W), np.float32)
        for _ in range(count):
            x = int(self.rng.random() * W)
            yy = top + (bottom - top) * self.rng.random() ** 1.6
            y = int(yy * H)
            if 0 <= y < H:
                layer[y, x] += self.rng.random() ** 3 * 3.0 + 0.2
        sharp = layer
        soft = box_blur(layer, 1)
        self.add(np.clip(sharp, 0, 3) * 0.6 + soft * 1.6, tint, bright)

    # -- the shared scene
    def scene(self, hue, horizon_col=None, moon=None, sky_top=hexc("040616"), sea_glow=None, stacks=True, clouds=0.35, specks=1.0):
        rng = self.rng
        hz = HORIZON
        horizon_col = horizon_col if horizon_col is not None else (hue * 0.4 + hexc("c8457e") * 0.6) * 1.15
        mid = hexc("1a1446") * 0.7 + hue * 0.08
        # Sky: navy at the top, indigo in the middle, a warm coloured twilight at the horizon.
        t = np.clip(self.y / hz, 0, 1)[..., None]
        sky = sky_top * (1 - t) ** 2 + mid * 2 * t * (1 - t) + horizon_col * t ** 2.2
        self.img = np.where((self.y < hz)[..., None], sky, self.img)
        # Nebula: soft coloured cloud with darker lanes through it.
        n = fbm(rng, 3, 6)
        n2 = fbm(rng, 4, 5, stretch=0.45)
        band = smooth(0.35, 0.75, n) * smooth(0.3, 0.75, n2)
        self.add(band * (self.y < hz) * smooth(0.02, 0.4, self.y), hue * 0.55 + hexc("7a3fb0") * 0.45, clouds)
        lanes = smooth(0.5, 0.8, fbm(rng, 4, 5, stretch=0.5))
        self.img *= 1 - (lanes * 0.4 * (self.y < hz))[..., None]
        self.stars(int(420 * specks + 160), 0, hz - 0.02, 1.0)
        # Horizon glow (a wide soft band just above the sea)
        self.add(np.exp(-((self.y - hz) / 0.07) ** 2) * (self.y < hz), horizon_col, 0.35)
        if moon is not None:
            mx, my, mr, mc = moon
            self.halo(mx, my, mr * 1.2, mc, 0.3)
            self.glow(mx, my, mr * 3.0, mc, 0.22)
            d = self.dist(mx, my)
            body = smooth(mr + 0.003, mr - 0.003, d)
            shade = 0.75 + 0.25 * np.clip(1 - ((self.x - mx + mr * 0.3) ** 2 + (self.y - my + mr * 0.3) ** 2) / (mr * mr * 2.5), 0, 1)
            crater = smooth(0.52, 0.72, fbm(rng, 7, 4))
            surface = (shade * (1 - 0.18 * crater))[..., None] * (mc * 2.6 + 0.5)
            self.img = self.img * (1 - body[..., None]) + surface * body[..., None]
        if stacks:
            self.sea_stacks(hue, horizon_col)
        self.sea(hue, horizon_col, sea_glow, specks)

    def sea_stacks(self, hue, horizon_col):
        rng = self.rng
        sil = hexc("080714") + hue * 0.015
        hz = HORIZON
        # A low far ridge first
        ridge_y = hz - 0.008 - 0.02 * fbm(rng, 5, 3, stretch=2.0) ** 2
        self.over(smooth(ridge_y + 0.0015, ridge_y - 0.0015, self.y) * (self.y < hz + 0.002) * 0.8, sil * 1.6 + horizon_col * 0.05)
        sides = [-1, 1] if rng.random() < 0.7 else [rng.choice([-1, 1])]
        for side in sides:
            for k in range(rng.integers(1, 3)):
                cx = self.aspect * (0.5 + side * (0.3 + rng.random() * 0.17 + k * 0.08))
                w = 0.022 + rng.random() * 0.03
                h = 0.07 + rng.random() * 0.12
                lean = (rng.random() - 0.5) * 0.03
                pts = [(cx - w * 1.6, hz + 0.003)]
                steps = 7
                for i in range(1, steps):
                    f = i / steps
                    yy = hz - h * f
                    half = w * (1.25 - 0.85 * f) + (rng.random() - 0.5) * 0.008
                    pts.append((cx - half + lean * f, yy))
                pts.append((cx + lean - w * 0.15, hz - h - 0.01))
                pts.append((cx + lean + w * 0.2, hz - h * 0.97))
                for i in range(steps - 1, 0, -1):
                    f = i / steps
                    yy = hz - h * f
                    half = w * (1.2 - 0.8 * f) + (rng.random() - 0.5) * 0.008
                    pts.append((cx + half + lean * f, yy))
                pts.append((cx + w * 1.6, hz + 0.003))
                m = self.poly(pts, sil, soft=0.0018)
                # rim light from the horizon glow on the inner edge
                rim = m * np.exp(-((self.x - (cx - side * w * 0.9)) / (w * 0.35)) ** 2) * smooth(hz - h, hz, self.y)
                self.add(rim, horizon_col, 0.12)

    def sea(self, hue, horizon_col, sea_glow, specks):
        rng = self.rng
        hz = HORIZON
        below = (self.y >= hz)
        depth = np.clip((self.y - hz) / (1 - hz), 0, 1)[..., None]
        deep = hexc("020611") + hue * 0.012
        top = horizon_col * 0.22 + hexc("0b1a33") * 0.6
        base = top * (1 - depth) ** 1.5 + deep * (1 - (1 - depth) ** 1.5)
        self.img = np.where(below[..., None], base, self.img)
        # Glints on the swell: thin, sideways-stretched highlights, finer near the horizon.
        persp = np.clip(self.y - hz, 0.001, 1)
        waves = np.sin((1.0 / persp) * 3.0 + fbm(rng, 6, 4, stretch=0.25) * 9.0)
        glint = smooth(0.82, 1.0, waves) * smooth(0.4, 0.75, fbm(rng, 10, 4, stretch=0.3))
        self.add(glint * below * (1 - depth[..., 0] * 0.6), horizon_col * 0.6 + hue * 0.25, 0.32)
        # A thin bright line of sky light right at the horizon, then the reflected glow
        self.add(np.exp(-((self.y - hz) / 0.004) ** 2), horizon_col, 0.35)
        refl = np.exp(-((self.x - self.aspect * 0.5) / 0.8) ** 2) * np.exp(-((self.y - hz) / 0.05)) * below
        self.add(refl, horizon_col, 0.22)
        if sea_glow is not None:
            gx, gc = sea_glow
            self.reflection(gx, gc, 0.8)
        # Bioluminescent specks, smaller and denser near the horizon, gathered in drifts
        drift = smooth(0.45, 0.75, fbm(rng, 4, 4, stretch=0.5))
        layer = np.zeros((H, W), np.float32)
        for _ in range(int(220 * specks)):
            yy = hz + (1 - hz) * rng.random() ** 1.5
            x = int(rng.random() * W)
            y = int(yy * H)
            if y < H:
                layer[y, x] += (0.4 + rng.random() ** 2 * 2.5) * (0.3 + yy)
        spread = box_blur(layer, 1) * 2.2 + box_blur(layer, 3) * 2.2
        self.add(spread * below * (0.35 + drift), hue * 0.6 + col(0.3, 0.85, 0.9) * 0.4, 0.6)

    def reflection(self, cx, c, k=1.0, width=0.06):
        """A broken column of light on the water under a bright light."""
        hz = HORIZON
        below = (self.y >= hz).astype(np.float32)
        persp = np.clip(self.y - hz, 0.001, 1)
        breakup = 0.5 + 0.5 * np.sin((1.0 / persp) * 2.2 + fbm(self.rng, 6, 3, stretch=0.2) * 8.0)
        streak = smooth(0.3, 0.9, breakup)
        spread = width * (1 + (self.y - hz) * 3)
        m = np.exp(-((self.x - cx) / spread) ** 2) * below * (0.25 + streak) * np.exp(-(self.y - hz) * 2.0)
        self.add(m, c, k)

    def boat(self, cx, cy, s, glow_col, paper=hexc("f3ead8"), lantern=True, k_lantern=1.0, tilt=0.0):
        """A small paper boat seen from the side, its lantern lit."""
        ct, st = math.cos(tilt), math.sin(tilt)

        def P(px, py):
            return (cx + (px * ct - py * st) * s, cy + (px * st + py * ct) * s)

        light = glow_col / max(1e-3, float(glow_col.max()))
        # glow behind first so the paper reads against it
        if lantern:
            lx, ly = P(0.05, -0.3)
            self.glow(lx, ly, s * 1.1, glow_col, 0.45 * k_lantern)
        hull_top = paper * 0.5 + light * 0.25
        self.poly([P(-1.05, -0.08), P(1.05, -0.08), P(0.66, 0.3), P(-0.66, 0.3)], paper * 0.28 + light * 0.08, soft=0.0022)
        self.poly([P(-1.05, -0.08), P(1.05, -0.08), P(0.9, 0.03), P(-0.9, 0.03)], hull_top, soft=0.0022)
        self.poly([P(-0.02, -0.08), P(-0.02, -1.0), P(-0.68, -0.08)], paper * 0.85 + light * 0.25, soft=0.0022)
        self.poly([P(0.04, -0.08), P(0.04, -0.86), P(0.6, -0.08)], paper * 0.45 + light * 0.2, soft=0.0022)
        a, b = P(-0.02, -1.0), P(-0.02, -0.08)
        self.line(a[0], a[1], b[0], b[1], 0.0012, paper * 0.1, 0.5)
        if lantern:
            lx, ly = P(0.3, -0.25)
            self.glow(lx, ly, s * 0.12, col(1, 1, 1), 1.4 * k_lantern)
            self.glow(lx, ly, s * 0.3, glow_col, 0.9 * k_lantern)
        # Its reflection and the water it lights
        self.glow(cx, cy + s * 0.42, s * 1.3, glow_col, 0.16 * k_lantern, squash=0.18)
        self.reflection(cx, glow_col, 0.28 * k_lantern, width=0.012 + s * 0.25)

    def fin(self, cx, cy, s, c=hexc("05060e"), flip=False):
        f = -1 if flip else 1
        pts = [(cx - 0.6 * s * f, cy), (cx + 0.1 * s * f, cy - 1.1 * s), (cx + 0.35 * s * f, cy - 1.05 * s),
               (cx + 0.25 * s * f, cy - 0.6 * s), (cx + 0.7 * s * f, cy)]
        self.poly(pts, c, soft=0.002)
        self.ring(cx, cy + 0.004, s * 0.9, 0.004, col(0.6, 0.9, 1.0), 0.25, squash=0.18)

    def sparkle_field(self, cx, cy, r, count, c, k=1.0, size=0.004):
        for _ in range(count):
            a = self.rng.random() * math.tau
            d = r * math.sqrt(self.rng.random())
            px, py = cx + math.cos(a) * d, cy + math.sin(a) * d
            self.glow(px, py, size * (0.5 + self.rng.random()), c, k * (0.5 + self.rng.random()))

    # -- finishing
    def finish(self, tint, vignette=0.55, grain=0.018):
        img = self.img
        # Bloom: blur what is bright and add it back at a few sizes
        bright = np.maximum(img - 0.7, 0)
        bloom = box_blur(bright, 4) * 0.6 + box_blur(bright, 14) * 0.5 + box_blur(bright, 40) * 0.4
        img = img + bloom
        # Grade: lift the shadows slightly toward the card's colour
        img = img + tint * 0.025
        # Vignette
        d = np.sqrt(((self.x - self.aspect * 0.5) / self.aspect) ** 2 + (self.y - 0.5) ** 2)
        img *= (1 - vignette * smooth(0.25, 0.85, d))[..., None]
        # Filmic soft clip; very bright light desaturates toward white
        lum = img.mean(axis=2, keepdims=True)
        img = img + np.maximum(lum - 1.0, 0) * 0.35
        img = 1 - np.exp(-img * 1.15)
        img = np.clip(img, 0, 1) ** (1 / 1.08)
        img += (self.rng.random((H, W, 1)).astype(np.float32) - 0.5) * grain
        return Image.fromarray((np.clip(img, 0, 1) * 255).astype(np.uint8), "RGB")


# --------------------------------------------------------------------------- motifs
# Each paints one card. 'c' is the card colour; A is the canvas width in y units.

def lantern_flare(cv, c):
    A = cv.aspect
    cv.scene(c, sea_glow=(A * 0.5, c))
    cv.ring(A * 0.5, 0.62, 0.28, 0.012, c, 1.2, squash=0.32)
    cv.ring(A * 0.5, 0.62, 0.19, 0.008, c * 1.2, 0.8, squash=0.32)
    cv.glow(A * 0.5, 0.5, 0.26, c, 0.9)
    cv.ring(A * 0.5, 0.5, 0.2, 0.02, c, 0.7)
    cv.boat(A * 0.5, 0.6, 0.109, c * 1.4, k_lantern=1.8)
    cv.flare(A * 0.5, 0.54, 0.32, c * 1.2, 1.2, rays=4, angle=0.0)


def wisp_orbit(cv, c):
    A = cv.aspect
    cv.scene(c, sea_glow=(A * 0.5, c))
    cx, cy = A * 0.5, 0.6
    cv.ring(cx, cy - 0.03, 0.24, 0.004, c, 0.5, squash=0.36)
    for i in range(3):
        a = i * math.tau / 3 + 0.5
        px, py = cx + math.cos(a) * 0.24, cy - 0.03 + math.sin(a) * 0.24 * 0.36
        # trailing arc
        for j in range(14):
            b = a - j * 0.06
            qx, qy = cx + math.cos(b) * 0.24, cy - 0.03 + math.sin(b) * 0.24 * 0.36
            cv.glow(qx, qy, 0.014 * (1 - j / 16), c, 0.7 * (1 - j / 14))
        cv.glow(px, py, 0.05, c, 1.0)
        cv.glow(px, py, 0.016, col(1, 1, 1), 1.5)
    cv.boat(cx, cy, 0.109, c * 0.9 + col(0.4, 0.3, 0.1), k_lantern=1.0)


def moonbeam(cv, c):
    A = cv.aspect
    cv.scene(c, moon=(A * 0.5, 0.13, 0.065, c * 1.1 + 0.15))
    cx = A * 0.52
    beam = np.exp(-((cv.x - cx) / (0.07 + 0.05 * cv.y)) ** 4) * smooth(0.08, 0.66, cv.y) * (cv.y < 0.7)
    cv.add(beam, c, 0.75)
    cv.ring(cx, 0.69, 0.11, 0.01, c * 1.3, 1.2, squash=0.25)
    cv.glow(cx, 0.69, 0.13, c, 0.9, squash=0.3)
    for i in range(24):
        y = 0.18 + cv.rng.random() * 0.5
        cv.glow(cx + (cv.rng.random() - 0.5) * 0.12, y, 0.004, col(1, 1, 1), 0.8)
    cv.boat(A * 0.27, 0.76, 0.087, col(1.0, 0.8, 0.5), k_lantern=0.7)


def starcall(cv, c):
    A = cv.aspect
    cv.scene(c, sea_glow=(A * 0.62, c))
    sx, sy, ex, ey = A * 0.2, 0.04, A * 0.66, 0.6
    cv.line(sx, sy, ex, ey, 0.016, c, 1.0, taper="in")
    cv.line(sx, sy, ex, ey, 0.005, col(1, 1, 1), 0.9, taper="in")
    cv.line(ex, 0.12, ex, ey, 0.006, c, 0.5, taper="in")
    cv.flare(ex, ey, 0.2, c * 1.2, 1.1, rays=4, angle=0.0)
    cv.star_shape(ex, ey, 0.05, c * 1.3 + 0.2)
    cv.ring(ex, ey + 0.05, 0.12, 0.008, c, 0.8, squash=0.28)
    cv.sparkle_field(ex, ey - 0.02, 0.12, 26, c, 0.9)
    cv.boat(A * 0.27, 0.74, 0.09, col(1.0, 0.85, 0.55))


def glow_trail(cv, c):
    A = cv.aspect
    cv.scene(c)
    pts = []
    for i in range(60):
        t = i / 59
        px = A * (0.2 + 0.55 * t)
        py = 0.86 - 0.24 * t + 0.05 * math.sin(t * 7)
        pts.append((px, py))
    for i, (px, py) in enumerate(pts[:-6]):
        f = i / len(pts)
        cv.glow(px, py, 0.02 + 0.03 * (1 - f), c, 0.55 * (0.4 + f))
        if i % 3 == 0:
            cv.glow(px + (cv.rng.random() - 0.5) * 0.06, py + (cv.rng.random() - 0.5) * 0.03, 0.006, col(1, 1, 1), 0.9)
    bx, by = pts[-1]
    cv.boat(bx, by - 0.01, 0.094, c * 0.8 + col(0.4, 0.3, 0.1))


def bubble_shield(cv, c):
    A = cv.aspect
    cv.scene(c, sea_glow=(A * 0.5, c))
    cx, cy, r = A * 0.5, 0.56, 0.2
    cv.glow(cx, cy, r * 1.1, c, 0.18)
    d = cv.dist(cx, cy)
    shell = np.exp(-((d - r) / 0.03) ** 2) * 0.9 + smooth(r * 0.5, r, d) * (d < r) * 0.35
    ang = np.arctan2(cv.y - cy, cv.x - cx)
    irid = np.stack([0.5 + 0.5 * np.sin(ang * 2 + 0.0), 0.5 + 0.5 * np.sin(ang * 2 + 2.1), 0.5 + 0.5 * np.sin(ang * 2 + 4.2)], axis=-1)
    cv.img += shell[..., None] * (c * 0.7 + irid * 0.5) * 0.9
    cv.glow(cx - r * 0.45, cy - r * 0.5, 0.03, col(1, 1, 1), 0.9, squash=0.6)
    cv.ring(cx, cy + r * 0.8, r * 0.9, 0.008, c, 0.6, squash=0.22)
    cv.boat(cx, cy + 0.06, 0.102, col(1.0, 0.85, 0.6))


def swift_sail(cv, c):
    A = cv.aspect
    cv.scene(c)
    for i in range(16):
        y = 0.25 + cv.rng.random() * 0.55
        x0 = cv.rng.random() * A * 0.5
        cv.line(x0, y, x0 + 0.25 + cv.rng.random() * 0.3, y, 0.003, c, 0.6 + cv.rng.random() * 0.6, taper="both")
    cv.boat(A * 0.62, 0.62, 0.131, c * 0.6 + col(0.5, 0.4, 0.2), tilt=-0.08)
    cv.line(A * 0.2, 0.69, A * 0.55, 0.67, 0.01, c, 0.8, taper="in")
    cv.line(A * 0.25, 0.72, A * 0.56, 0.7, 0.006, c, 0.6, taper="in")


def deep_lantern(cv, c):
    A = cv.aspect
    cv.scene(c, sea_glow=(A * 0.5, c), clouds=0.25)
    cx, cy = A * 0.5, 0.42
    cv.glow(cx, cy, 0.3, c, 0.8)
    cv.halo(cx, cy, 0.06, c, 0.7)
    frame = hexc("1a1208")
    # cap, body glass, base
    cv.poly([(cx - 0.05, cy - 0.12), (cx + 0.05, cy - 0.12), (cx + 0.075, cy - 0.09), (cx - 0.075, cy - 0.09)], frame, soft=0.002)
    cv.ring(cx, cy - 0.15, 0.025, 0.004, c * 0.5, 0.8)
    body = cv.poly([(cx - 0.065, cy - 0.09), (cx + 0.065, cy - 0.09), (cx + 0.055, cy + 0.08), (cx - 0.055, cy + 0.08)], c * 1.1, soft=0.002, mode="add", k=0.9)
    cv.poly([(cx - 0.075, cy + 0.08), (cx + 0.075, cy + 0.08), (cx + 0.06, cy + 0.105), (cx - 0.06, cy + 0.105)], frame, soft=0.002)
    for fx in (-0.065, 0.0, 0.065):
        cv.line(cx + fx * 0.95, cy - 0.09, cx + fx * 0.85, cy + 0.08, 0.004, frame * 0 + col(0.02, 0.015, 0.01), 1.0)
    cv.img *= 1 - (np.exp(-((cv.x - cx) / 0.003) ** 2) * ((cv.y > cy - 0.09) & (cv.y < cy + 0.08)) * 0.8)[..., None]
    cv.glow(cx, cy, 0.035, col(1, 1, 0.9), 2.0, squash=1.5)
    cv.line(cx, 0.0, cx, cy - 0.17, 0.002, c * 0.4, 0.8)
    cv.reflection(cx, c, 0.7)


def steady_hands(cv, c):
    A = cv.aspect
    cv.scene(c)
    n = 7
    prev = None
    for i in range(n):
        t = i / (n - 1)
        px = A * (0.18 + 0.64 * t)
        py = 0.5 - 0.16 * math.sin(t * math.pi)
        if prev:
            cv.line(prev[0], prev[1], px, py, 0.004, c, 0.9)
        cv.glow(px, py, 0.04, c, 0.8)
        cv.glow(px, py, 0.012, col(1, 1, 1), 1.4)
        prev = (px, py)
    cv.ring(A * 0.5, 0.42, 0.11, 0.006, c, 0.8)
    cv.ring(A * 0.5, 0.42, 0.13, 0.002, c, 0.5, arc=lambda a: (np.sin(a * 12) > 0).astype(np.float32))
    cv.boat(A * 0.5, 0.72, 0.087, c)


def moon_magnet(cv, c):
    A = cv.aspect
    cv.scene(c, moon=(A * 0.5, 0.3, 0.09, c + 0.2), clouds=0.25)
    cv.disc(A * 0.5 + 0.045, 0.28, 0.085, hexc("070a1c"), soft=0.004, mode="over")
    for i in range(22):
        a = i * 0.55
        r = 0.12 + i * 0.012
        px, py = A * 0.5 + math.cos(a) * r, 0.3 + math.sin(a) * r * 0.75
        cv.glow(px, py, 0.012 + 0.0006 * i, col(0.5, 1.0, 0.9) * 0.6 + c * 0.4, 0.9)
    cv.boat(A * 0.5, 0.74, 0.08, col(1, 0.8, 0.5))


def starfall(cv, c):
    A = cv.aspect
    cv.scene(c, sea_glow=(A * 0.5, c))
    for (sx, sy, s) in [(0.3, 0.2, 0.05), (0.6, 0.33, 0.07), (0.9, 0.16, 0.04), (1.15, 0.38, 0.055), (0.45, 0.45, 0.035)]:
        cv.line(sx - 0.18, sy - 0.18, sx, sy, 0.01, c, 0.6, taper="in")
        cv.glow(sx, sy, s * 1.4, c, 0.6)
        cv.star_shape(sx, sy, s, c * 1.5, mode="add", k=1.0)
        cv.glow(sx, sy, s * 0.3, col(1, 1, 1), 1.2)


def close_call(cv, c):
    A = cv.aspect
    cv.scene(c)
    cv.boat(A * 0.42, 0.66, 0.102, c * 0.6 + col(0.5, 0.4, 0.2))
    cv.fin(A * 0.6, 0.7, 0.08)
    cv.ring(A * 0.48, 0.64, 0.17, 0.008, c, 1.0, squash=0.45, arc=lambda a: smooth(-2.6, -0.4, a) * smooth(0.6, -0.2, a))
    cv.sparkle_field(A * 0.52, 0.58, 0.08, 18, c, 1.0)
    cv.flare(A * 0.53, 0.6, 0.09, c * 1.2, 1.0, rays=4, angle=0.78)


def thick_paper(cv, c):
    A = cv.aspect
    cv.scene(c, clouds=0.25)
    paper = hexc("f6e7c8")
    cv.boat(A * 0.5, 0.6, 0.18, c * 0.8 + col(0.4, 0.3, 0.1), paper=paper)
    for i in range(3):
        cv.ring(A * 0.5, 0.67, 0.25 + i * 0.05, 0.004, c, 0.5 - i * 0.12, squash=0.25)
    cv.ring(A * 0.5, 0.52, 0.27, 0.01, c, 0.5, arc=lambda a: (a < 0).astype(np.float32))


def _orb(cv, x, y, r):
    c, white = col(0.45, 0.95, 1.0), col(1, 1, 1)
    cv.glow(x, y, r * 1.7, c, 0.55)
    cv.flare(x, y, r * 2.6, c, 0.7, rays=2, thin=0.004)
    cv.glow(x, y, r * 0.5, white, 1.6)


def last_ember(cv, c):
    """A lantern burnt down to its last ember; the orbs run to it."""
    A = cv.aspect; cv.scene(c, sky_top=hexc("02030a"), horizon_col=hexc("3a1c30"), clouds=0.15, specks=0.7)
    cx, cy, s = A * 0.5, 0.42, 1.75
    P = lambda x, y: (cx + x * s, cy + y * s)
    fr = hexc("1b1420"); edge = col(.75, .5, .35)
    cv.line(cx, 0, *P(0, -.15), 0.0025, edge, 0.35)
    body = cv.poly([P(-.068, -.09), P(.068, -.09), P(.058, .08), P(-.058, .08)], hexc("0b0912"), soft=0.002)
    cv.add(body * np.exp(-((cv.y - P(0, .08)[1]) / 0.12) ** 2), c * col(1, .75, .6), 0.75)
    for q in ([P(-.05, -.122), P(.05, -.122), P(.08, -.088), P(-.08, -.088)], [P(-.076, .08), P(.076, .08), P(.062, .108), P(-.062, .108)]):
        cv.poly(q, fr, soft=0.002); cv.line(*q[0], *q[1], 0.002, edge, 0.5); cv.line(*q[3], *q[2], 0.002, edge, 0.3)
    for x in (-.066, 0, .066): cv.line(*P(x, -.09), *P(x * .87, .08), 0.0028, edge, 0.45)
    ex, ey = P(0, .058)
    cv.glow(ex, ey, .085, c, .9); cv.glow(ex, ey, .034, col(1, .5, .2), 1.8, squash=.7); cv.glow(ex, ey, .013, col(1, .9, .7), 2.2)
    for i, (x, y) in enumerate([(.13, .33), (.2, .62), (.83, .26), (.88, .58)]):
        x *= A; pts = []
        for t in np.linspace(0, 1, 26):
            pts.append((x + (ex - x) * t, y + (ey - y) * t - math.sin(t * math.pi) * (.09 if y > .4 else -.05)))
        for j, (a, b) in enumerate(zip(pts, pts[1:])): cv.line(*a, *b, .0045, col(0.45, 0.95, 1.0) * (1 - j / 25) + c * (j / 25), .3 + .5 * j / 25)
        _orb(cv, x, y, .034)
    cv.sparkle_field(ex, ey - .1, .13, 26, c, .8); cv.reflection(cx, c, .4)


def tidewalker(cv, c):
    A = cv.aspect
    cv.scene(c)
    s = 0.1
    cv.line(A * 0.1, 0.62, A * 0.7, 0.62, 0.014, c, 0.7, taper="in")
    for i in range(4):
        x = A * (0.2 + i * 0.17)
        k = 0.2 + 0.22 * i
        if i < 3:
            cv.glow(x, 0.58, s * 0.9, c, 0.35 * k)
            cv.poly([(x - s, 0.6), (x + s, 0.6), (x + 0.66 * s, 0.63), (x - 0.66 * s, 0.63)], c, mode="add", k=0.5 * k)
            cv.poly([(x, 0.6), (x, 0.6 - s), (x - 0.68 * s, 0.6)], c, mode="add", k=0.6 * k)
            cv.poly([(x + 0.04 * s, 0.6), (x + 0.04 * s, 0.6 - 0.86 * s), (x + 0.6 * s, 0.6)], c, mode="add", k=0.4 * k)
        else:
            cv.boat(x, 0.6, s, c * 0.7 + col(0.4, 0.3, 0.2))


def plankton_sense(cv, c):
    A = cv.aspect
    cv.scene(c, specks=2.5)
    cx, cy = A * 0.5, 0.66
    for i in range(160):
        a = i * 0.39
        r = 0.02 + i * 0.0018
        px, py = cx + math.cos(a) * r * 1.6, cy + math.sin(a) * r * 0.5
        cv.glow(px, py, 0.006 + 0.00003 * i, c, 0.9)
    cv.glow(cx, cy, 0.06, c, 0.9, squash=0.4)
    cv.glow(cx, cy, 0.02, col(1, 1, 1), 1.2)


def supernova(cv, c):
    A = cv.aspect
    cv.scene(c, sea_glow=(A * 0.5, c), clouds=0.5)
    cx, cy = A * 0.5, 0.48
    cv.glow(cx, cy, 0.45, c, 0.9)
    for i, r in enumerate((0.12, 0.2, 0.3, 0.42)):
        cv.ring(cx, cy, r, 0.012 - i * 0.002, c * 1.2, 1.1 - i * 0.2)
    cv.flare(cx, cy, 0.5, c * 1.3, 1.6, rays=8, angle=0.2, thin=0.01)
    cv.glow(cx, cy, 0.06, col(1, 1, 1), 2.5)
    cv.sparkle_field(cx, cy, 0.35, 60, c, 1.0)


def constellation(cv, c):
    A = cv.aspect
    cv.scene(c, specks=0.8)
    cx, cy = A * 0.5, 0.42
    pts = [(cx + math.cos(i * math.tau / 6 + 0.3) * 0.26, cy + math.sin(i * math.tau / 6 + 0.3) * 0.2) for i in range(6)]
    for i in range(6):
        a, b = pts[i], pts[(i + 1) % 6]
        cv.line(a[0], a[1], b[0], b[1], 0.004, c, 1.0)
        cv.line(a[0], a[1], b[0], b[1], 0.012, c, 0.25)
    for p in pts:
        cv.flare(p[0], p[1], 0.07, c * 1.3, 1.1, rays=4)
        cv.glow(p[0], p[1], 0.008, col(1, 1, 1), 2.0)
    cv.boat(cx, 0.68, 0.087, c * 0.6 + col(0.4, 0.3, 0.2))


def meteor_shower(cv, c):
    A = cv.aspect
    cv.scene(c, sea_glow=(A * 0.5, c))
    for i in range(6):
        ex = A * (0.15 + cv.rng.random() * 0.8)
        ey = 0.1 + cv.rng.random() * 0.25
        L = 0.08 + cv.rng.random() * 0.12
        cv.line(ex - L, ey - L * 1.1, ex, ey, 0.004, c, 0.6, taper="in")
    for x, y in [(0.24, 0.58), (0.77, 0.56)]:
        ex = A * x
        cv.line(ex - 0.3, y - 0.42, ex, y, 0.013, c, 1.0, taper="in")
        cv.line(ex - 0.3, y - 0.42, ex, y, 0.004, col(1, 1, 1), 0.9, taper="in")
        cv.flare(ex, y, 0.17, c * 1.2, 1.1, rays=4)
        cv.star_shape(ex, y, 0.045, c * 1.3 + 0.2)
        cv.ring(ex, y + 0.05, 0.1, 0.007, c, 0.8, squash=0.28)
        cv.sparkle_field(ex, y, 0.1, 18, c, 0.8)
    cv.boat(A * 0.5, 0.76, 0.09, col(1.0, 0.85, 0.55))


def nautilus_shell(cv, c):
    A = cv.aspect
    cv.scene(c, clouds=0.3)
    cx, cy = A * 0.5, 0.45
    a_coef, b_coef = 0.012, 0.19
    prev = None
    for i in range(240):
        th = i * 0.06
        r = a_coef * math.exp(b_coef * th)
        if r > 0.24:
            break
        px, py = cx + math.cos(th) * r, cy + math.sin(th) * r
        if prev:
            cv.line(prev[0], prev[1], px, py, 0.004 + r * 0.03, c, 0.8)
        prev = (px, py)
    cv.glow(cx, cy, 0.25, c, 0.4)
    cv.glow(cx - 0.02, cy - 0.02, 0.04, col(1, 1, 1), 0.8)
    cv.ring(cx, cy, 0.27, 0.01, c * 0.8 + col(0.3, 0.6, 0.9) * 0.3, 0.5)


def full_moon(cv, c):
    A = cv.aspect
    cv.scene(c, moon=(A * 0.5, 0.2, 0.11, c + 0.2), clouds=0.2)
    for side in (-1, 1):
        x0 = A * 0.5 + side * 0.08
        x1 = A * 0.5 - side * 0.3
        cv.line(x0, 0.25, x1, 0.75, 0.05, c, 0.4, taper="both")
        cv.line(x0, 0.25, x1, 0.75, 0.012, c, 0.6, taper="both")
        cv.ring(x1, 0.75, 0.08, 0.008, c, 0.9, squash=0.25)
    cv.boat(A * 0.5, 0.82, 0.072, col(1, 0.8, 0.5))


def comet_tail(cv, c):
    A = cv.aspect
    cv.scene(c)
    hx, hy = A * 0.72, 0.62
    for i in range(40):
        t = i / 39
        px = hx - t * A * 0.6
        py = hy - t * 0.3 + 0.04 * math.sin(t * 5)
        cv.glow(px, py, 0.02 + 0.06 * t, c, 0.35 * (1 - t))
    cv.boat(hx, hy, 0.102, c * 0.7 + col(0.4, 0.3, 0.2))
    cv.sparkle_field(hx - 0.25, hy - 0.1, 0.18, 40, c, 0.9)


def moonlit_gamble(cv, c):
    """An eclipsed moon deals two bright cards; a third goes dark."""
    A = cv.aspect; m = (A * .5, .21)
    cv.scene(c, horizon_col=hexc("6a1430"), sky_top=hexc("0a0410"), moon=(*m, .12, col(1, .75, .75)), stacks=False)
    cv.disc(*m, .118, hexc("0b0208"), soft=.003, mode="over"); cv.ring(*m, .12, .008, c * 1.4, 1.5); cv.ring(*m, .135, .03, c, .6)
    cv.flare(m[0] + .085, m[1] - .085, .13, col(1, .7, .78), 1.2, rays=4, angle=.4)
    def card(x, y, s, rot, lit):
        ca, sa = math.cos(rot), math.sin(rot); P = lambda u, v: (x + (u * ca - v * sa) * s, y + (u * sa + v * ca) * s)
        q = [P(-.66, -1), P(.66, -1), P(.66, 1), P(-.66, 1)]
        if lit: cv.glow(x, y, s * 1.7, c, .5)
        cv.poly(q, hexc("2a0d2c") if lit else hexc("0b0713"), soft=.002)
        gold = col(1, .78, .5) if lit else col(.4, .3, .42)
        for i in range(4): cv.line(*q[i], *q[(i + 1) % 4], .0045 if lit else .003, gold, 1.1 if lit else .6)
        if lit: cv.star_shape(*P(0, 0), s * .42, gold * 1.2, points=4, inner=.3, rot=rot - math.pi / 2); cv.glow(*P(0, 0), s * .4, c, .8)
        else: cv.ring(*P(0, 0), s * .26, .003, gold, .6)
    card(A * .81, .77, .125, .75, False)
    card(A * .36, .63, .165, -.2, True); card(A * .57, .6, .165, .14, True)
    cv.sparkle_field(A * .46, .6, .26, 46, c, .9); cv.reflection(A * .47, c, .5)


def reckless_current(cv, c):
    A = cv.aspect
    cv.scene(c, horizon_col=hexc("7a2a14"), sky_top=hexc("0c0508"))
    for i in range(10):
        y = 0.62 + i * 0.035
        ph = cv.rng.random() * 6
        prev = None
        for j in range(40):
            t = j / 39
            px = t * A
            py = y + 0.015 * math.sin(t * 12 + ph)
            if prev:
                cv.line(prev[0], prev[1], px, py, 0.003, c, 0.7 * (0.3 + t))
            prev = (px, py)
    cv.boat(A * 0.55, 0.64, 0.102, c * 0.8 + col(0.3, 0.2, 0.1), tilt=-0.2)


def plankton_feast(cv, c):
    A = cv.aspect
    cv.scene(c, sea_glow=(A * 0.5, c), specks=2.0)
    for i in range(26):
        a = cv.rng.random() * math.tau
        r = 0.18 * math.sqrt(cv.rng.random())
        px, py = A * 0.5 + math.cos(a) * r * 1.5, 0.52 + math.sin(a) * r
        s = 0.012 + cv.rng.random() * 0.02
        cv.glow(px, py, s * 2, c, 0.6)
        cv.glow(px, py, s * 0.5, col(1, 1, 1), 1.2)


def route_calm_waters(cv, c):
    A = cv.aspect
    cv.scene(c, moon=(A * 0.5, 0.2, 0.06, col(1, 0.97, 0.9)), sea_glow=(A * 0.5, col(0.8, 0.85, 1.0)), clouds=0.15, specks=0.5)
    cv.boat(A * 0.36, 0.72, 0.072, col(1, 0.8, 0.5))


def route_plankton_drift(cv, c):
    A = cv.aspect
    cv.scene(c, specks=4.0)
    for i in range(70):
        px = cv.rng.random() * A
        py = 0.6 + cv.rng.random() * 0.4
        cv.glow(px, py, 0.008, c, 0.8)
    cv.boat(A * 0.5, 0.7, 0.072, c)


def route_moon_current(cv, c):
    A = cv.aspect
    cv.scene(c, moon=(A * 0.72, 0.18, 0.07, col(0.9, 0.95, 1.0)))
    prev = None
    for j in range(60):
        t = j / 59
        px = A * (0.1 + 0.8 * t)
        py = 0.95 - 0.36 * t + 0.03 * math.sin(t * 9)
        if prev:
            cv.line(prev[0], prev[1], px, py, 0.012 * (1 - t) + 0.002, c, 0.9)
        prev = (px, py)
    cv.boat(A * 0.35, 0.82, 0.072, col(1, 0.8, 0.5))


def route_storm_lane(cv, c):
    A = cv.aspect
    cv.scene(c, horizon_col=hexc("3a1a3e"), sky_top=hexc("06040c"), clouds=0.6)
    pts = [(A * 0.55, 0.0), (A * 0.5, 0.18), (A * 0.57, 0.22), (A * 0.47, 0.42), (A * 0.53, 0.45), (A * 0.44, 0.58)]
    for i in range(len(pts) - 1):
        a, b = pts[i], pts[i + 1]
        cv.line(a[0], a[1], b[0], b[1], 0.012, c, 1.0)
        cv.line(a[0], a[1], b[0], b[1], 0.003, col(1, 1, 1), 1.4)
    cv.glow(A * 0.5, 0.25, 0.4, c, 0.3)
    cv.fin(A * 0.3, 0.72, 0.05)
    cv.fin(A * 0.72, 0.68, 0.04, flip=True)


def route_dark_water(cv, c):
    A = cv.aspect
    cv.scene(c, horizon_col=hexc("2a1240"), sky_top=hexc("030208"), specks=0.4, clouds=0.2)
    for (x, y) in [(0.38, 0.72), (0.74, 0.8)]:
        for dx in (-0.025, 0.025):
            cv.glow(A * x + dx, y, 0.012, c * 1.3, 1.2, squash=0.5)
            cv.glow(A * x + dx, y, 0.03, c, 0.4)
    cv.boat(A * 0.55, 0.62, 0.072, col(1, 0.75, 0.45), k_lantern=0.6)


def route_hunting_grounds(cv, c):
    A = cv.aspect
    cv.scene(c, horizon_col=hexc("5a1a20"), sky_top=hexc("070308"))
    for (x, y, s, f) in [(0.25, 0.7, 0.06, False), (0.55, 0.64, 0.045, True), (0.8, 0.76, 0.07, True), (0.4, 0.86, 0.08, False)]:
        cv.fin(A * x, y, s, flip=f)
        cv.ring(A * x, y + 0.005, s * 1.5, 0.006, c, 0.7, squash=0.2)



def _whale(cv, cx, cy, s, c, k=1.0, up=0.35):
    """A whale of light arcing out of the water (body, flukes, a pale belly line)."""
    pts = []
    for i in range(40):
        t = i / 39
        a = -0.6 + t * 1.2
        px = cx + (t - 0.5) * 2.2 * s
        py = cy - math.sin(t * math.pi) * up * s * 2 + 0.0
        pts.append((px, py))
    for i, (px, py) in enumerate(pts):
        t = i / 39
        r = s * (0.04 + 0.2 * math.sin(min(1.0, t * 1.12) * math.pi) ** 0.7)
        cv.disc(px, py, r, hexc("0a1430"), soft=0.006, mode="over")
    for i, (px, py) in enumerate(pts):
        t = i / 39
        r = s * (0.04 + 0.2 * math.sin(min(1.0, t * 1.12) * math.pi) ** 0.7)
        cv.ring(px, py, r, 0.004, c, 0.12 * k)
        if i % 4 == 0:
            cv.glow(px, py - r * 0.6, 0.006, col(1, 1, 1), 0.6 * k)
    cv.glow(cx, cy - up * s, s * 0.9, c, 0.12 * k)
    tx, ty = pts[0]
    cv.poly([(tx, ty), (tx - 0.35 * s, ty - 0.22 * s), (tx - 0.12 * s, ty), (tx - 0.35 * s, ty + 0.18 * s)], c * 1.1, mode="add", k=0.9 * k)
    hx, hy = pts[30]
    cv.glow(hx, hy - 0.03 * s, 0.02, col(1, 1, 1), 1.2 * k)


def firefly_lure(cv, c):
    A = cv.aspect
    cv.scene(c, sea_glow=(A * 0.45, c * 0.6))
    cv.boat(A * 0.36, 0.66, 0.1, col(1.0, 0.85, 0.5))
    ox, oy = A * 0.74, 0.6
    cv.glow(ox, oy, 0.05, col(0.5, 1.0, 1.0), 1.0)
    cv.ring(ox, oy, 0.035, 0.004, col(0.6, 1.0, 1.0), 0.9)
    for i in range(30):
        t = i / 29
        px = A * 0.4 + (ox - A * 0.4) * t
        py = 0.5 - math.sin(t * math.pi) * 0.16 + (oy - 0.5) * t
        cv.glow(px, py, 0.008 + 0.01 * t, c, 0.5 * t)
    for i in range(9):
        a = cv.rng.random() * math.tau
        r = 0.05 + cv.rng.random() * 0.12
        cv.glow(A * 0.38 + math.cos(a) * r, 0.5 + math.sin(a) * r * 0.5, 0.012, c, 1.0)
        cv.glow(A * 0.38 + math.cos(a) * r, 0.5 + math.sin(a) * r * 0.5, 0.004, col(1, 1, 1), 1.2)


def _double(cv, cx, cy, s, c, k=1.0):
    """A folded paper boat of light: no mast, just the fold and a candle."""
    P = lambda dx, dy: (cx + dx * s, cy + dy * s)
    cv.poly([P(-1.2, -0.45), P(0.0, -0.12), P(1.2, -0.45), P(0.62, 0.3), P(-0.62, 0.3)], c, mode="add", k=0.75 * k)
    cv.poly([P(-0.5, -0.24), P(0.0, -1.0), P(0.5, -0.24), P(0.0, -0.12)], c * 1.1, mode="add", k=0.9 * k)
    cv.line(cx, cy - s * 0.98, cx, cy - s * 0.12, 0.002, col(1, 1, 1), 0.7 * k)
    cv.glow(cx, cy - s * 0.3, s * 1.6, c, 0.35 * k)
    cv.glow(cx, cy - s * 0.4, s * 0.25, col(1.0, 0.75, 0.4), 1.0 * k)


def paper_double(cv, c):
    A = cv.aspect
    cv.scene(c, sea_glow=(A * 0.62, c * 0.6))
    dx, dy = A * 0.62, 0.7
    for i in range(16):
        t = i / 15
        cv.glow(A * 0.3 + (dx - A * 0.3) * t, 0.77 - 0.05 * t, 0.012, c, 0.12 + 0.25 * t)
    _double(cv, dx, dy, 0.095, c)
    cv.ring(dx, dy + 0.03, 0.15, 0.005, c, 0.6, squash=0.28)
    cv.fin(A * 0.87, 0.69, 0.075, flip=True)
    cv.boat(A * 0.22, 0.79, 0.09, col(1.0, 0.8, 0.5))


def siren_song(cv, c):
    A = cv.aspect
    cv.scene(c, sea_glow=(A * 0.5, c))
    cx, cy = A * 0.5, 0.62
    for i in range(4):
        cv.ring(cx, cy, 0.1 + i * 0.09, 0.006, c, 0.9 - i * 0.18, squash=0.3)
    for i in range(7):
        a = cv.rng.random() * math.tau
        r = 0.1 + cv.rng.random() * 0.25
        nx, ny = cx + math.cos(a) * r, 0.32 + cv.rng.random() * 0.2
        cv.disc(nx, ny, 0.012, c, mode="add", k=1.0)
        cv.line(nx + 0.011, ny, nx + 0.011, ny - 0.05, 0.0035, c, 1.0)
    cv.boat(cx, cy, 0.1, col(1.0, 0.85, 0.6))
    cv.fin(A * 0.18, 0.7, 0.045)
    cv.fin(A * 0.84, 0.68, 0.045, flip=True)


def _lotus(cv, cx, cy, s, c, k=1.0, front=True):
    """An open lotus lying on the water, seen low: the far petals, or the near ones (front)."""
    for layer, (reach, lift, wide, tone) in enumerate(((1.0, 0.16, 0.2, c), (0.62, 0.34, 0.16, c * 0.6 + 0.4))):
        n = 12 if layer == 0 else 9
        order = sorted(range(n), key=lambda i: math.sin((i + 0.5 * layer) / n * math.tau))
        for i in order:
            a = (i + 0.5 * layer) / n * math.tau
            if (math.sin(a) >= 0) != front or (front and layer == 1 and math.sin(a) > 0.5):
                continue   # (the nearest inner petals would hide the boat)
            dx, dy = math.cos(a), math.sin(a) * 0.34
            left, right = [], []
            for q in range(13):
                t = q / 12
                r = 0.2 + 0.8 * t
                w = wide * math.sin(math.pi * t ** 0.7)
                px, py = cx + dx * r * reach * s, cy + dy * r * reach * s - lift * t * t * s
                sx, sy = -math.sin(a) * w * s, math.cos(a) * 0.34 * w * s
                left.append((px - sx, py - sy))
                right.append((px + sx, py + sy))
            cv.poly(left + right[::-1], tone, soft=0.004, mode="add", k=(0.3, 0.14)[layer] * k)
            rim = np.zeros_like(cv.x)   # one outline per petal, brighter toward the tip
            for side in (left, right):
                for q in range(12):
                    d, _ = cv.seg_dist(*side[q], *side[q + 1])
                    rim = np.maximum(rim, np.exp(-(d / 0.0025) ** 2) * (0.25 + 0.75 * q / 11))
            cv.add(rim, tone, (0.6, 0.35)[layer] * k)
            tip = left[-1]
            cv.glow(tip[0], tip[1], 0.012 * s / 0.3, tone, 0.35 * k)


def lotus_bloom(cv, c):
    A = cv.aspect
    cv.scene(c, sea_glow=(A * 0.68, c * 0.8))
    cx, cy = A * 0.68, 0.69
    _lotus(cv, cx, cy, 0.24, c, front=False)
    cv.glow(cx, cy - 0.05, 0.07, col(1.0, 0.9, 0.75), 1.0)
    _lotus(cv, cx, cy, 0.24, c, front=True)
    cv.sparkle_field(cx, cy - 0.16, 0.2, 18, c * 0.7 + 0.3, 0.8)
    cv.boat(A * 0.24, 0.75, 0.095, col(1.0, 0.85, 0.6))


def _burst(cv, cx, cy, s, c, inner, count, rng_k=1.0):
    """A rock flying apart: dark faceted chunks thrown out of a warm light."""
    cv.glow(cx, cy, s * 0.95, inner, 0.75)
    for i in range(count):
        a = -math.pi * (0.04 + 0.92 * (i + cv.rng.random() * 0.6) / count)
        cv.line(cx, cy, cx + math.cos(a) * s * 1.25, cy + math.sin(a) * s * 1.05, 0.006, inner, 0.45, taper="out")
    for i in range(count):
        a = -math.pi * (0.02 + 0.96 * (i + 0.5) / count) + (cv.rng.random() - 0.5) * 0.2
        d = s * (0.45 + 0.85 * cv.rng.random()) * rng_k
        px, py, r = cx + math.cos(a) * d, cy + math.sin(a) * d * 0.9, s * (0.09 + 0.13 * cv.rng.random())
        turn, n = cv.rng.random() * math.tau, 6
        pts = [(px + math.cos(turn + j / n * math.tau) * r * (0.75 + 0.45 * cv.rng.random()),
                py + math.sin(turn + j / n * math.tau) * r * (0.75 + 0.45 * cv.rng.random())) for j in range(n)]
        cv.poly(pts, c * 0.13 + 0.015, soft=0.002)
        cv.poly([(px, py), pts[0], pts[1], pts[2]], c * 0.32, soft=0.002)   # a lit facet
        near = sorted(range(n), key=lambda j: (pts[j][0] - cx) ** 2 + (pts[j][1] - cy) ** 2)[:2]
        cv.line(*pts[near[0]], *pts[near[1]], 0.003, inner, 0.9)            # rimmed by the light inside
    cv.glow(cx, cy, s * 0.2, col(1, 1, 1), 0.9)


def breakwater(cv, c):
    A = cv.aspect
    warm = col(1.0, 0.72, 0.36)
    cv.scene(c, sea_glow=(A * 0.62, c * 0.8))
    cx, cy = A * 0.64, 0.6
    _burst(cv, cx, cy, 0.27, c, warm, 9)
    for ox, oy in ((-0.17, 0.12), (0.03, 0.18), (0.22, 0.11)):   # the orbs it leaves
        cv.glow(cx + ox, cy + oy, 0.05, warm, 0.8)
        cv.glow(cx + ox, cy + oy, 0.016, col(1, 1, 1), 1.4)
    cv.boat(A * 0.27, 0.74, 0.11, col(1.0, 0.85, 0.6))


def icebreaker(cv, c):
    A = cv.aspect
    cv.scene(c, sea_glow=(A * 0.5, c))
    cx, cy = A * 0.58, 0.56
    _burst(cv, cx, cy, 0.32, c * 1.3, c * 0.8, 16)
    cv.line(A * 0.04, 0.92, A * 0.36, 0.77, 0.02, c, 0.6, taper="in")   # the dash that did it
    cv.boat(A * 0.42, 0.74, 0.13, col(1.0, 0.85, 0.6), tilt=-0.12)
    cv.fin(A * 0.88, 0.72, 0.05, flip=True)


def whale_leap(cv, c):
    A = cv.aspect
    cv.scene(c, sea_glow=(A * 0.5, c * 0.8))
    _whale(cv, A * 0.5, 0.5, 0.21, c, 1.0, up=0.24)
    cv.boat(A * 0.54, 0.335, 0.085, col(1.0, 0.85, 0.6))
    cv.ring(A * 0.34, 0.74, 0.14, 0.007, c, 0.8, squash=0.25)
    cv.sparkle_field(A * 0.34, 0.68, 0.12, 24, c, 0.8)
    cv.fin(A * 0.7, 0.74, 0.045)
    cv.fin(A * 0.85, 0.7, 0.04, flip=True)


def night_eyes(cv, c):
    A = cv.aspect
    cv.scene(c)
    cx, cy = A * 0.5, 0.36
    d = cv.dist(cx, cy)
    eye = np.exp(-((cv.y - cy) / (0.09 * np.clip(1 - ((cv.x - cx) / 0.3) ** 2, 0, 1) + 1e-4)) ** 2) * (np.abs(cv.x - cx) < 0.3)
    cv.add(eye, c, 0.45)
    cv.disc(cx, cy, 0.07, c, mode="add", k=0.9)
    cv.disc(cx, cy, 0.03, col(0.02, 0.02, 0.05), mode="over")
    cv.glow(cx - 0.02, cy - 0.02, 0.012, col(1, 1, 1), 1.2)
    cv.fin(A * 0.3, 0.68, 0.06)
    cv.ring(A * 0.3, 0.7, 0.08, 0.005, c, 0.8, squash=0.3)
    cv.boat(A * 0.66, 0.7, 0.085, col(1.0, 0.85, 0.6))


def lucky_current(cv, c):
    A = cv.aspect
    cv.scene(c)
    for j in range(3):
        pts = []
        for i in range(50):
            t = i / 49
            pts.append((A * (0.05 + 0.9 * t), 0.66 + j * 0.06 - 0.05 * math.sin(t * 6 + j)))
        for (ax, ay), (bx, by) in zip(pts[:-1], pts[1:]):
            cv.line(ax, ay, bx, by, 0.004, c, 0.6 - j * 0.15)
    for i, (x, y) in enumerate([(0.3, 0.3), (0.5, 0.22), (0.7, 0.32)]):
        cv.star_shape(A * x, y, 0.035 + 0.01 * (i == 1), c * 1.1, points=4 + (i == 1), k=1.0)
        cv.glow(A * x, y, 0.06, c, 0.5)
    cv.boat(A * 0.5, 0.66, 0.09, col(1.0, 0.85, 0.6))


def echo_lantern(cv, c):
    A = cv.aspect
    cv.scene(c, sea_glow=(A * 0.5, c))
    for i, k in enumerate([0.35, 0.6, 1.0]):
        cv.ring(A * 0.5, 0.5, 0.08 + i * 0.08, 0.008, c, k)
    cv.glow(A * 0.5, 0.5, 0.12, c, 0.9)
    cv.flare(A * 0.5, 0.5, 0.2, c, 1.0, rays=4, angle=0.4)
    cv.boat(A * 0.5, 0.62, 0.1, c * 1.2, k_lantern=1.6)


def second_wind(cv, c):
    A = cv.aspect
    cv.scene(c, sea_glow=(A * 0.5, c))
    cv.glow(A * 0.5, 0.5, 0.18, c, 0.7)
    for i in range(10):
        a = -math.pi / 2 + (i - 4.5) * 0.18
        cv.line(A * 0.5, 0.5, A * 0.5 + math.cos(a) * 0.4, 0.5 + math.sin(a) * 0.4, 0.006, c, 0.6, taper="out")
    cv.flare(A * 0.5, 0.52, 0.3, c * 1.2, 1.4, rays=6)
    cv.boat(A * 0.5, 0.63, 0.105, c * 1.3, k_lantern=2.0)


def heart_of_the_sea(cv, c):
    A = cv.aspect
    cv.scene(c, sea_glow=(A * 0.5, c))
    cx, cy = A * 0.5, 0.42
    cv.glow(cx, cy, 0.2, c, 0.8)
    cv.poly([(cx, cy - 0.12), (cx + 0.09, cy), (cx, cy + 0.14), (cx - 0.09, cy)], c * 1.2, mode="add", k=1.0)
    cv.poly([(cx, cy - 0.12), (cx + 0.09, cy), (cx, cy)], col(1, 1, 1), mode="add", k=0.35)
    for i in range(5):
        a = i * math.tau / 5 - math.pi / 2
        cv.glow(cx + math.cos(a) * 0.2, cy + math.sin(a) * 0.12, 0.02, c, 1.0)
    cv.ring(cx, cy, 0.2, 0.004, c, 0.7, squash=0.6)
    cv.boat(A * 0.5, 0.74, 0.08, col(1.0, 0.85, 0.6))


def blood_moon(cv, c):
    A = cv.aspect
    cv.scene(c, moon=(A * 0.5, 0.22, 0.09, c * 1.1 + 0.05), sea_glow=(A * 0.5, c))
    cv.reflection(A * 0.5, c, 1.0, width=0.08)
    cv.boat(A * 0.36, 0.7, 0.09, col(1.0, 0.7, 0.5))
    cv.fin(A * 0.7, 0.68, 0.05, flip=True)


def firefly_crown(cv, c):
    A = cv.aspect
    cv.scene(c, sea_glow=(A * 0.5, c))
    cx, cy = A * 0.5, 0.44
    for i in range(14):
        a = i * math.tau / 14
        px, py = cx + math.cos(a) * 0.17, cy + math.sin(a) * 0.06
        cv.glow(px, py, 0.02, c, 1.0)
        cv.glow(px, py, 0.006, col(1, 1, 1), 1.2)
    cv.ring(cx, cy, 0.17, 0.004, c, 0.6, squash=0.35)
    for i in range(6):
        ox = A * (0.2 + i * 0.12)
        cv.line(ox, 0.66, cx, cy + 0.04, 0.003, c, 0.35, taper="out")
        cv.glow(ox, 0.66, 0.02, col(0.6, 1.0, 1.0), 0.8)
    cv.boat(cx, 0.62, 0.1, c * 1.1)


def paper_fleet(cv, c):
    A = cv.aspect
    cv.scene(c, sea_glow=(A * 0.5, c * 0.6))
    for x, y, s in [(0.2, 0.67, 0.07), (0.8, 0.66, 0.07), (0.68, 0.82, 0.085)]:
        _double(cv, A * x, y, s, c)
        cv.ring(A * x, y + 0.02, s * 1.6, 0.004, c, 0.6, squash=0.28)
    cv.fin(A * 0.07, 0.64, 0.05)
    cv.fin(A * 0.93, 0.62, 0.05, flip=True)
    cv.boat(A * 0.42, 0.77, 0.09, col(1.0, 0.8, 0.5))


def leviathan_lullaby(cv, c):
    A = cv.aspect
    cv.scene(c, moon=(A * 0.18, 0.16, 0.05, c * 0.8 + 0.2), sea_glow=(A * 0.5, c))
    cx, cy = A * 0.5, 0.62
    for i in range(6):
        cv.ring(cx, cy, 0.08 + i * 0.075, 0.005, c, 0.9 - i * 0.12, squash=0.28)
    for (x, y) in [(0.62, 0.3), (0.7, 0.24), (0.8, 0.18)]:
        cv.line(A * x - 0.02, y - 0.02, A * x + 0.02, y - 0.02, 0.004, c, 1.0)
        cv.line(A * x + 0.02, y - 0.02, A * x - 0.02, y + 0.02, 0.004, c, 1.0)
        cv.line(A * x - 0.02, y + 0.02, A * x + 0.02, y + 0.02, 0.004, c, 1.0)
    _whale(cv, A * 0.3, 0.68, 0.1, c * 0.7, 0.6, up=0.05)
    cv.boat(cx, cy, 0.1, col(1.0, 0.85, 0.6))


def maelstrom(cv, c):
    A = cv.aspect
    cv.scene(c)
    cx, cy = A * 0.6, 0.69
    for arm in range(3):
        for i in range(120):
            t = i / 119
            a = t * math.tau * 1.1 + arm * math.tau / 3
            r = 0.18 + t * 0.32
            cv.glow(cx + math.cos(a) * r, cy + math.sin(a) * r * 0.3, 0.009 + 0.012 * t, c, 0.42 * (1 - t * 0.5))
    rose = col(1.0, 0.6, 0.82)
    _lotus(cv, cx, cy, 0.23, rose, front=False)
    cv.glow(cx, cy - 0.05, 0.07, col(1.0, 0.9, 0.75), 1.0)
    _lotus(cv, cx, cy, 0.23, rose, front=True)
    cv.boat(A * 0.17, 0.77, 0.085, col(1.0, 0.85, 0.6), k_lantern=0.8)


def sky_whale(cv, c):
    A = cv.aspect
    cv.scene(c, moon=(A * 0.78, 0.15, 0.05, c * 0.8 + 0.2), sea_glow=(A * 0.5, c * 0.6))
    _whale(cv, A * 0.5, 0.4, 0.23, c, 1.0, up=0.22)
    cv.boat(A * 0.54, 0.215, 0.085, col(1.0, 0.85, 0.6))
    orb = col(0.5, 1.0, 1.0)
    for i in range(5):
        x, y = A * (0.24 + i * 0.13), 0.66 + 0.02 * (i % 2)
        cv.line(x, y, A * 0.52, 0.42, 0.004, orb, 0.5, taper="out")
        cv.glow(x, y, 0.035, orb, 1.0)
        cv.glow(x, y, 0.011, col(1, 1, 1), 1.0)


def _mirror(cv, cx, cy, r, c, rim, face):
    """A round mirror standing on its edge, a little narrower than it is tall."""
    squash = 1.18
    d = np.sqrt((cv.x - cx) ** 2 + ((cv.y - cy) / squash) ** 2)
    inside = smooth(r, r - 0.01, d)
    cv.add(inside * (0.3 + 0.7 * smooth(cy + r, cy - r, cv.y)), face, 0.5)
    cv.add(inside * np.exp(-((cv.x - cx + (cv.y - cy) * 0.6 + r * 0.25) / (r * 0.14)) ** 2), col(1, 1, 1), 0.35)
    cv.ring(cx, cy, r, 0.012, rim, 1.3, squash=squash)
    cv.ring(cx, cy, r, 0.045, c, 0.4, squash=squash)


def moon_mirror(cv, c):
    A = cv.aspect
    cv.scene(c, sea_glow=(A * 0.4, c * 0.8))
    mx, my = A * 0.45, 0.5
    red = col(1.0, 0.42, 0.3)
    cv.line(A * 0.97, 0.3, mx + 0.13, my, 0.016, red, 0.8, taper="in")          # the attack comes in
    cv.line(mx + 0.13, my, A * 0.97, 0.66, 0.02, c + 0.25, 1.1, taper="out")   # and goes back as light
    _mirror(cv, mx, my, 0.17, c, c * 0.8 + 0.3, c * 0.8)
    cv.glow(mx + 0.13, my, 0.07, c, 1.0)
    cv.glow(mx + 0.13, my, 0.02, col(1, 1, 1), 1.6)
    cv.sparkle_field(mx + 0.18, my, 0.12, 26, c, 0.9)
    cv.boat(A * 0.2, 0.75, 0.11, col(1.0, 0.85, 0.6))
    cv.fin(A * 0.86, 0.75, 0.05, flip=True)


def eclipse(cv, c):
    A = cv.aspect
    cv.scene(c, sea_glow=(A * 0.5, c))
    cx, cy, r = A * 0.5, 0.36, 0.17
    d = cv.dist(cx, cy)
    ang = np.arctan2(cv.y - cy, cv.x - cx)
    rays = 0.6 + 0.4 * np.sin(ang * 9 + 0.7) * np.sin(ang * 5 + 2.0)
    cv.add(np.exp(-np.clip(d - r, 0, None) / 0.07) * (d > r * 0.98) * rays, c, 1.1)
    cv.disc(cx, cy, r, col(0.02, 0.025, 0.06), mode="over")
    cv.ring(cx, cy, r, 0.008, c * 0.6 + 0.5, 1.4)
    cv.glow(cx + r * 0.72, cy - r * 0.7, 0.05, c, 1.1)
    cv.glow(cx + r * 0.72, cy - r * 0.7, 0.018, col(1, 1, 1), 1.8)
    for x0 in (0.04, 0.96):   # attacks turned away on both sides
        cv.line(A * x0, 0.6, A * (0.5 + (x0 - 0.5) * 0.36), 0.68, 0.012, col(1.0, 0.42, 0.3), 0.7, taper="out")
    cv.boat(cx, 0.76, 0.12, col(1.0, 0.85, 0.6))


def _bottle(cv, cx, cy, s, c, fill, glass):
    """An upright glass bottle, s tall, filled with light to 'fill'."""
    y = (cv.y - cy) / s   # -0.5 (mouth) .. 0.5 (foot)
    x = np.abs(cv.x - cx) / s
    half = 0.075 + 0.15 * smooth(-0.24, -0.04, y)
    body = smooth(0.01, -0.01, x - half) * (y > -0.46) * (y < 0.5 - 0.25 * np.clip(x - 0.15, 0, 1) ** 2 * 8)
    edge = np.exp(-((x - half) / 0.018) ** 2) * (y > -0.46) * (y < 0.49)
    foot = np.exp(-((y - 0.49) / 0.016) ** 2) * (x < 0.22)
    top = 0.5 - fill * 0.62
    wave = top + 0.012 * np.sin((cv.x - cx) / s * 26)
    cv.add(body * smooth(wave - 0.01, wave + 0.02, y) * (0.55 + 0.45 * smooth(0.5, top, y)), c, 0.95)
    cv.add(body, glass, 0.12)
    cv.add(edge + foot, glass * 0.6 + 0.3, 0.75)
    cv.over(((x < 0.06) & (y > -0.58) & (y < -0.42)).astype(np.float32), col(0.62, 0.42, 0.25))   # the cork
    cv.add(np.exp(-((cv.x - cx + s * 0.13) / (s * 0.018)) ** 2) * (y > 0.02) * (y < 0.4), col(1, 1, 1), 0.5)
    cv.glow(cx, cy + s * 0.2, s * 0.5, c, 0.4)


def bottled_light(cv, c):
    A = cv.aspect
    cv.scene(c, sea_glow=(A * 0.56, c * 0.9))
    cx, cy = A * 0.58, 0.52
    _bottle(cv, cx, cy, 0.46, c, 0.6, col(0.5, 0.85, 1.0))
    for i in range(9):   # the light the lantern spills runs to the bottle
        t = i / 8
        x, y = A * 0.25 + (cx - A * 0.25) * t, 0.56 - 0.34 * math.sin(math.pi * (0.12 + 0.76 * t))
        cv.glow(x, y, 0.02 + 0.01 * (i % 2), c, 0.7)
        cv.glow(x, y, 0.007, col(1, 1, 1), 0.9)
    cv.ring(cx, cy + 0.23, 0.17, 0.007, c, 0.7, squash=0.22)
    cv.boat(A * 0.23, 0.74, 0.11, col(1.0, 0.85, 0.6))


def bottled_dawn(cv, c):
    A = cv.aspect
    cv.scene(c, sea_glow=(A * 0.5, c * 1.2))
    cx, cy = A * 0.5, 0.48
    d = cv.dist(cx, cy + 0.1)
    ang = np.arctan2(cv.y - cy - 0.1, cv.x - cx)
    cv.add(np.exp(-(d / 0.42) ** 2) * (0.5 + 0.5 * np.sin(ang * 14)) ** 2, c, 0.55)
    _bottle(cv, cx, cy, 0.58, c, 0.92, col(1.0, 0.8, 0.85))
    cv.glow(cx, cy + 0.12, 0.07, col(1.0, 0.9, 0.7), 1.2)   # a small sun inside
    cv.ring(cx, cy + 0.29, 0.21, 0.008, c, 0.8, squash=0.2)
    cv.boat(A * 0.17, 0.78, 0.095, col(1.0, 0.85, 0.6))
    cv.sparkle_field(cx, cy, 0.3, 30, c, 0.8)


RED, WARM = col(1.0, 0.42, 0.3), col(1.0, 0.82, 0.5)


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


def _mimic(cv, ox, oy, s, c):
    """A small round octopus, about 0.4 * s across its arms."""
    d = np.sqrt((cv.x - ox) ** 2 + ((cv.y - oy + 0.05 * s) / 1.15) ** 2)
    cv.over(smooth(0.125 * s, 0.12 * s, d), c * 0.35)
    cv.add(smooth(0.125 * s, 0.02 * s, d), c, 0.75)
    cv.ring(ox, oy - 0.05 * s, 0.12 * s, 0.007, c * 0.4 + 0.6, 0.9, squash=1.15)
    for i in range(6):
        side, j = (-1 if i < 3 else 1), i % 3
        reach = (0.1 + 0.06 * j) * s
        pts = [(ox + side * (0.03 * s + reach * t), oy + s * (0.07 + 0.11 * math.sin(t * 2.2) * (1.15 - 0.3 * j) - 0.05 * t * t * j)) for t in np.linspace(0, 1, 9)]
        for n, ((ax, ay), (qx, qy)) in enumerate(zip(pts, pts[1:])):
            cv.line(ax, ay, qx, qy, 0.026 * s * (1.1 - n * 0.09), c, 0.3)
    for side in (-1, 1):
        cv.disc(ox + side * 0.045 * s, oy - 0.03 * s, 0.026 * s, col(1, 1, 1), mode="over")
        cv.disc(ox + side * 0.04 * s, oy - 0.027 * s, 0.014 * s, col(0.03, 0.03, 0.08), mode="over")


def little_mimic(cv, c):
    A = cv.aspect
    cv.scene(c, sea_glow=(A * 0.45, c * 0.9))
    ox, bx = A * 0.64, A * 0.22
    _mimic(cv, ox, 0.56, 1.0, c)
    for r, k in ((0.2, 1.0), (0.27, 0.6)):   # your ability...
        cv.ring(bx, 0.68, r, 0.009, WARM, k, squash=0.6)
    for r, k in ((0.2, 0.8), (0.25, 0.4)):   # ...and its small copy
        cv.ring(ox, 0.56, r, 0.006, WARM, k, squash=0.75)
    cv.boat(bx, 0.77, 0.11, WARM)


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


def midnight_sail(cv, c):
    A = cv.aspect
    cv.scene(c, sea_glow=(A * 0.5, c * 0.4), clouds=0.15, specks=1.6)
    x, y = A * 0.5, 0.72
    cv.glow(x, y - 0.1, 0.42, c, 0.5)
    cv.boat(x, y, 0.17, c * 0.4, paper=col(0.04, 0.05, 0.12), lantern=False)
    cv.ring(x, y - 0.32, 0.13, 0.008, c * 0.5 + 0.4, 1.0, arc=None)            # a new moon over it
    cv.disc(x, y - 0.32, 0.125, col(0.02, 0.02, 0.06), mode="over")
    for i in range(7):                                                          # orbs still come to it
        a = math.pi * (0.95 + 1.1 * i / 6)
        ox, oy = x + 0.36 * math.cos(a), y + 0.02 + 0.2 * math.sin(a)
        cv.glow(ox, oy, 0.035, WARM, 0.8)
        cv.glow(ox, oy, 0.01, col(1, 1, 1), 1.2)
    for gx in (0.1, 0.9):                                                       # and the strikes fall wide
        cv.ring(A * gx, 0.78, 0.12, 0.007, RED, 0.9, squash=0.3)
        cv.fin(A * gx, 0.72, 0.07, flip=gx > 0.5)


def perfect_mimic(cv, c):
    A = cv.aspect
    cv.scene(c, sea_glow=(A * 0.5, c * 1.2))
    cv.glow(A * 0.5, 0.5, 0.45, c, 0.4)
    _mimic(cv, A * 0.5, 0.5, 1.45, c)
    for r, k in ((0.3, 1.0), (0.38, 0.6), (0.46, 0.3)):
        cv.ring(A * 0.5, 0.5, r, 0.009, WARM, k, squash=0.7)
    for i, tint in enumerate((col(1.0, 0.75, 0.35), col(0.55, 0.9, 0.95), col(0.72, 0.85, 1.0), col(0.72, 0.6, 1.0))):   # the abilities it knows
        a = math.pi * (1.14 + 0.24 * i)
        ox, oy = A * 0.5 + 0.44 * math.cos(a), 0.5 + 0.32 * math.sin(a)
        cv.glow(ox, oy, 0.06, tint, 1.0)
        cv.star_shape(ox, oy, 0.035, tint * 0.5 + 0.5, k=1.0)
    cv.boat(A * 0.14, 0.8, 0.09, WARM)


def turning_tide(cv, c):
    A = cv.aspect
    cv.scene(c, sea_glow=(A * 0.5, c * 1.1))
    cx, cy = A * 0.5, 0.42
    pts = [(cx + (0.07 + 0.26 * t) * math.cos(-t * 5.2 * math.pi), cy + (0.07 + 0.26 * t) * math.sin(-t * 5.2 * math.pi) * 0.92) for t in np.linspace(0, 1, 90)]
    for n, ((ax, ay), (qx, qy)) in enumerate(zip(pts, pts[1:])):   # the tide winds back on itself
        cv.line(ax, ay, qx, qy, 0.012 + 0.012 * n / 90, c, 0.35)
    cv.glow(cx, cy, 0.09, c, 1.1)
    cv.glow(cx, cy, 0.025, col(1, 1, 1), 1.5)
    for i in range(5):   # where it has been
        _double(cv, A * (0.14 + 0.13 * i), 0.8 - 0.012 * i, 0.05 + 0.007 * i, c, 0.25 + 0.13 * i)
    cv.boat(A * 0.85, 0.77, 0.1, WARM)


MOTIFS = {
    "lantern_flare": (lantern_flare, (1.0, 0.75, 0.35)),
    "wisp_orbit": (wisp_orbit, (0.5, 0.95, 1.0)),
    "moonbeam": (moonbeam, (0.75, 0.85, 1.0)),
    "starcall": (starcall, (0.45, 0.7, 1.0)),
    "glow_trail": (glow_trail, (0.45, 1.0, 0.8)),
    "bubble_shield": (bubble_shield, (0.45, 0.75, 1.0)),
    "swift_sail": (swift_sail, (0.45, 0.85, 1.0)),
    "deep_lantern": (deep_lantern, (1.0, 0.82, 0.45)),
    "steady_hands": (steady_hands, (1.0, 0.7, 0.35)),
    "moon_magnet": (moon_magnet, (0.75, 0.8, 1.0)),
    "starfall": (starfall, (1.0, 0.9, 0.4)),
    "close_call": (close_call, (0.6, 1.0, 0.75)),
    "thick_paper": (thick_paper, (0.9, 0.75, 0.6)),
    "last_ember": (last_ember, (1.0, 0.55, 0.3)),
    "tidewalker": (tidewalker, (0.7, 0.6, 1.0)),
    "plankton_sense": (plankton_sense, (0.5, 1.0, 0.6)),
    "supernova": (supernova, (1.0, 0.9, 0.6)),
    "constellation": (constellation, (0.7, 0.95, 1.0)),
    "meteor_shower": (meteor_shower, (0.5, 0.75, 1.0)),
    "nautilus_shell": (nautilus_shell, (1.0, 0.8, 0.85)),
    "full_moon": (full_moon, (0.85, 0.9, 1.0)),
    "comet_tail": (comet_tail, (0.55, 1.0, 0.85)),
    "moonlit_gamble": (moonlit_gamble, (1.0, 0.45, 0.6)),
    "reckless_current": (reckless_current, (1.0, 0.5, 0.35)),
    "plankton_feast": (plankton_feast, (0.4, 1.0, 0.9)),
    "route_calm_waters": (route_calm_waters, (0.55, 0.9, 1.0)),
    "route_plankton_drift": (route_plankton_drift, (0.45, 1.0, 0.75)),
    "route_moon_current": (route_moon_current, (0.75, 0.85, 1.0)),
    "route_storm_lane": (route_storm_lane, (0.85, 0.7, 1.0)),
    "route_dark_water": (route_dark_water, (0.75, 0.45, 1.0)),
    "route_hunting_grounds": (route_hunting_grounds, (1.0, 0.45, 0.4)),
    "firefly_lure": (firefly_lure, (0.85, 1.0, 0.45)),
    "paper_double": (paper_double, (1.0, 0.95, 0.85)),
    "siren_song": (siren_song, (0.8, 0.65, 1.0)),
    "lotus_bloom": (lotus_bloom, (1.0, 0.6, 0.82)),
    "whale_leap": (whale_leap, (0.55, 0.8, 1.0)),
    "night_eyes": (night_eyes, (0.7, 0.85, 1.0)),
    "lucky_current": (lucky_current, (0.45, 1.0, 0.75)),
    "echo_lantern": (echo_lantern, (1.0, 0.8, 0.55)),
    "second_wind": (second_wind, (1.0, 0.85, 0.6)),
    "heart_of_the_sea": (heart_of_the_sea, (0.55, 1.0, 0.95)),
    "blood_moon": (blood_moon, (1.0, 0.35, 0.35)),
    "firefly_crown": (firefly_crown, (0.9, 1.0, 0.5)),
    "paper_fleet": (paper_fleet, (1.0, 0.9, 0.8)),
    "leviathan_lullaby": (leviathan_lullaby, (0.85, 0.7, 1.0)),
    "maelstrom": (maelstrom, (0.4, 0.9, 1.0)),
    "sky_whale": (sky_whale, (0.65, 0.85, 1.0)),
    "breakwater": (breakwater, (0.55, 0.9, 0.95)),
    "icebreaker": (icebreaker, (0.75, 0.95, 1.0)),
    "moon_mirror": (moon_mirror, (0.72, 0.85, 1.0)),
    "eclipse": (eclipse, (1.0, 0.85, 0.65)),
    "bottled_light": (bottled_light, (1.0, 0.8, 0.4)),
    "bottled_dawn": (bottled_dawn, (1.0, 0.72, 0.5)),
    "dark_lantern": (dark_lantern, (0.5, 0.58, 1.0)),
    "little_mimic": (little_mimic, (0.95, 0.5, 0.8)),
    "tide_memory": (tide_memory, (0.72, 0.6, 1.0)),
    "midnight_sail": (midnight_sail, (0.55, 0.5, 1.0)),
    "perfect_mimic": (perfect_mimic, (1.0, 0.6, 0.9)),
    "turning_tide": (turning_tide, (0.8, 0.65, 1.0)),
}


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--sheet", help="also write a contact sheet to this path")
    ap.add_argument("--only", nargs="*", help="card ids to paint")
    args = ap.parse_args()
    os.makedirs(OUT, exist_ok=True)
    painted = []
    for i, (cid, (fn, rgb)) in enumerate(MOTIFS.items()):
        if args.only and cid not in args.only:
            continue
        cv = Canvas(1000 + i * 17)
        c = col(*rgb)
        fn(cv, c)
        img = cv.finish(c)
        img.save(os.path.join(OUT, cid + ".jpg"), quality=90, optimize=True)
        painted.append((cid, img))
        print("painted", cid, file=sys.stderr)
    if args.sheet and painted:
        cols = 6
        tw, th = W // 2, H // 2
        rows = (len(painted) + cols - 1) // cols
        sheet = Image.new("RGB", (cols * tw, rows * th))
        for i, (_, img) in enumerate(painted):
            sheet.paste(img.resize((tw, th), Image.LANCZOS), ((i % cols) * tw, (i // cols) * th))
        sheet.save(args.sheet)


if __name__ == "__main__":
    main()
