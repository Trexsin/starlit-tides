"""Paints the zone wordmarks for Starlit Tides' zone title.

Every zone's name is set in Cinzel (the game's own title lettering) as soft
glowing light, and the zone's motif is built into the letters themselves:

    Lantern Bay      the A is a lit paper lantern: hanging ring, flame in its window, tassel
    Glow Reef        a glowing anemone blooms in the O, coral grows out of the F
    Sunset Channel   the sun sets inside the cup of the U
    Orca Strait      an orca leaps out of the O and dives onto the A, a crescent moon in the O
    Storm Reach      a storm cloud over the O, its lightning splits the word in two
    Aurora Deep      an aurora ribbon weaves through the letters, a star shines in the O
    Kraken Hollow    the kraken's head rises behind the word, gold bar-pupil eyes glaring over it, two
                     arms curling up either side; the K's leg becomes a third arm that sweeps under the
                     word and curls up past the N; ringed suckers, bubbles, HOLLOW's Os as suckers

Everything is drawn in code (Pillow + numpy) at 2x and scaled down.

    python3 tools/wordmarks/generate_wordmarks.py --sheet tools/wordmarks/preview.jpg

Writes StarlitTides/Assets/_StarlitTides/Resources/Wordmarks/<zone id>.png
(transparent, 1600x520, lettering ending at 82% of the height), which ZoneTitleCard
loads at runtime.
"""

import argparse
import math
import re
import os

import numpy as np
from PIL import Image, ImageDraw, ImageFont

W, H = 1600, 520
S = 2                      # supersampling
CW, CH = W * S, H * S
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OUT = os.path.join(ROOT, "StarlitTides", "Assets", "_StarlitTides", "Resources", "Wordmarks")
SYS = "/System/Library/Fonts/Supplemental/"
BOTTOM = 0.82              # where the lowest letters end, as a share of the height (ZoneTitleCard.LetterBottom)
CINZEL = os.path.join(ROOT, "StarlitTides", "Assets", "_StarlitTides", "UI", "Fonts", "Cinzel.ttf")


# --------------------------------------------------------------------------- colour + maths

def hexc(h):
    h = h.lstrip("#")
    return np.array([int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)], dtype=np.float32)


def smooth(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0, 1)
    return t * t * (3 - 2 * t)


def ramp(t, stops):
    """t: array 0..1; stops: [(pos, '#hex'), ...] -> HxWx3."""
    t = np.clip(t, 0, 1)
    out = np.zeros(t.shape + (3,), np.float32)
    pos = [p for p, _ in stops]
    cols = [hexc(c) for _, c in stops]
    for c in range(3):
        out[..., c] = np.interp(t, pos, [col[c] for col in cols])
    return out


YY, XX = np.mgrid[0:CH, 0:CW].astype(np.float32)
YN = YY / S          # coordinates in final pixels
XN = XX / S


def box_blur(a, r):
    if r < 1:
        return a
    r = int(r)
    k = 2 * r + 1
    p = np.pad(a, ((0, 0), (r + 1, r)), mode="edge")
    c = np.cumsum(p, axis=1)
    a = (c[:, k:] - c[:, :-k]) / k
    p = np.pad(a, ((r + 1, r), (0, 0)), mode="edge")
    c = np.cumsum(p, axis=0)
    return (c[k:, :] - c[:-k, :]) / k


def blur(a, radius):
    """Near-gaussian blur, radius in final pixels."""
    r = max(1, int(radius * S / 1.7))
    for _ in range(3):
        a = box_blur(a, r)
    return a


def shift(a, dx, dy):
    """Moves a by (dx, dy) final pixels, zero fill."""
    dx, dy = int(round(dx * S)), int(round(dy * S))
    out = np.zeros_like(a)
    h, w = a.shape[:2]
    ys, yd = (slice(0, h - dy), slice(dy, h)) if dy >= 0 else (slice(-dy, h), slice(0, h + dy))
    xs, xd = (slice(0, w - dx), slice(dx, w)) if dx >= 0 else (slice(-dx, w), slice(0, w + dx))
    out[yd, xd] = a[ys, xs]
    return out


def vnoise(cell, seed, octaves=4):
    """fbm value noise over the canvas, cell in final pixels, 0..1."""
    rng = np.random.default_rng(seed)
    total = np.zeros((CH, CW), np.float32)
    amp, norm = 1.0, 0.0
    c = cell * S
    for _ in range(octaves):
        gw, gh = int(CW / c) + 3, int(CH / c) + 3
        small = Image.fromarray(rng.random((gh, gw)).astype(np.float32), "F")
        big = np.asarray(small.resize((int(gw * c), int(gh * c)), Image.BICUBIC))[:CH, :CW]
        total += big * amp
        norm += amp
        amp *= 0.5
        c = max(2.0, c / 2)
    return np.clip(total / norm, 0, 1)


# --------------------------------------------------------------------------- canvas

class Canvas:
    def __init__(self):
        self.rgb = np.zeros((CH, CW, 3), np.float32)    # premultiplied
        self.a = np.zeros((CH, CW), np.float32)

    def over(self, color, alpha):
        alpha = np.clip(alpha, 0, 1)
        color = np.broadcast_to(color, (CH, CW, 3)) if np.ndim(color) == 1 else color
        self.rgb = color * alpha[..., None] + self.rgb * (1 - alpha[..., None])
        self.a = alpha + self.a * (1 - alpha)

    def add(self, color, alpha):
        """Additive light (keeps alpha so glows show on the transparent background)."""
        alpha = np.clip(alpha, 0, 1)
        color = np.broadcast_to(color, (CH, CW, 3)) if np.ndim(color) == 1 else color
        self.rgb = np.clip(self.rgb + color * alpha[..., None], 0, 1)
        self.a = np.clip(self.a + alpha * (1 - self.a) * 0.9, 0, 1)

    def save(self, path):
        # Every wordmark's lettering ends at the same height (BOTTOM of the canvas), so the
        # game can tuck that edge behind the mountain tops without knowing which zone it is.
        solid = np.where(self.a.max(axis=1) > 0.5)[0]
        faint = np.where(self.a.max(axis=1) > 0.02)[0]
        if len(solid):
            dy = int(BOTTOM * CH) - solid[-1]
            dy = max(dy, -faint[0]) if len(faint) else dy
            self.rgb = np.roll(self.rgb, dy, axis=0)
            self.a = np.roll(self.a, dy, axis=0)
            if dy > 0:
                self.rgb[:dy] = 0
                self.a[:dy] = 0
            elif dy < 0:
                self.rgb[dy:] = 0
                self.a[dy:] = 0
        # Downsample premultiplied in float (8-bit premultiplied bands soft glows), then dither.
        chans = [self.rgb[..., c] for c in range(3)] + [self.a]
        small = [np.asarray(Image.fromarray(np.ascontiguousarray(c, np.float32), "F").resize((W, H), Image.LANCZOS)) for c in chans]
        sa = np.clip(small[3], 0, 1)
        rgb = np.dstack([np.clip(c / np.clip(sa, 1e-4, 1), 0, 1) for c in small[:3]])
        out = np.dstack([rgb, sa])
        dither = np.random.default_rng(0).random(out.shape).astype(np.float32) - 0.5
        Image.fromarray(np.clip(out * 255 + dither, 0, 255).astype(np.uint8), "RGBA").save(path)


# --------------------------------------------------------------------------- lettering

def font(path, size, index=0, variation=None):
    f = ImageFont.truetype(path, int(size * S), index=index)
    if variation:
        f.set_variation_by_name(variation)
    return f


def cinzel(size, weight="Black"):
    return font(CINZEL, size, variation=weight)


def title(text, size, cx, cy, tracking=6, stroke=0, initials=1.25):
    """The house lettering: Cinzel Black, like the game's own title, with tall initials."""
    return Word(text, cinzel(size), cx, cy, tracking=tracking, stroke=stroke, big=cinzel(size * initials))


class Word:
    """A line of text as a mask, with each letter's box and font (final pixels)."""

    def __init__(self, text, f, cx, cy, tracking=0.0, stroke=0.0, big=None):
        """big: a larger cut of the font for the first and last letter of each word (title-style initials)."""
        self.text = text
        ends = set()
        for wd in re.finditer(r"\S+", text):
            ends.update((wd.start(), wd.end() - 1))
        self.fonts = [big if big is not None and i in ends else f for i in range(len(text))]
        adv = [ff.getlength(ch) for ff, ch in zip(self.fonts, text)]
        total = sum(adv) + tracking * S * (len(text) - 1)
        cap = -f.getbbox("H", anchor="ls")[1]
        self.base_px = cy * S + cap / 2
        self.base = self.base_px / S
        img = Image.new("L", (CW, CH), 0)
        d = ImageDraw.Draw(img)
        x = cx * S - total / 2
        self.boxes, self.xs = [], []
        for ch, a, ff in zip(text, adv, self.fonts):
            d.text((x, self.base_px), ch, font=ff, fill=255, anchor="ls")
            self.boxes.append((ch, x / S, (x + a) / S))
            self.xs.append(x)
            x += a + tracking * S
        self.mask = np.asarray(img).astype(np.float32) / 255
        self.cap = -(big or f).getbbox("H", anchor="ls")[1] / S
        self.top = self.base - self.cap
        self.left = (cx * S - total / 2) / S
        self.right = (cx * S + total / 2) / S

    def glyph_image(self, i):
        img = Image.new("L", (CW, CH), 0)
        ImageDraw.Draw(img).text((self.xs[i], self.base_px), self.text[i], font=self.fonts[i], fill=255, anchor="ls")
        return img

    def glyph(self, i):
        return np.asarray(self.glyph_image(i)).astype(np.float32) / 255

    def counter(self, i, close_top=False):
        """The enclosed space inside letter i (its 'window'); close_top also counts an open cup (U)."""
        img = self.glyph_image(i).point(lambda v: 255 if v > 110 else 0)
        x0, y0, x1, y1 = img.getbbox()
        pad = 4
        crop = img.crop((x0 - pad, y0 - pad, x1 + pad, y1 + pad))
        if close_top:
            ImageDraw.Draw(crop).rectangle([0, 0, crop.width, pad + 3 * S], fill=255)
        ImageDraw.floodfill(crop, (0, crop.height - 1), 128)   # from a bottom corner: always outside
        hole = (np.asarray(crop) == 0).astype(np.float32)
        if close_top:
            hole[: pad + 3 * S + 1] = 0
        out = np.zeros((CH, CW), np.float32)
        out[y0 - pad:y1 + pad, x0 - pad:x1 + pad] = hole
        return out

    def apex(self, i):
        """Top point of letter i (final pixels)."""
        g = self.glyph(i)
        rows = np.where(g.max(axis=1) > 0.5)[0]
        top = rows[0]
        cols = np.where(g[top:top + 3 * S].max(axis=0) > 0.5)[0]
        return cols.mean() / S, top / S


def bbox_of(mask):
    ys, xs = np.where(mask > 0.5)
    return xs.min() / S, ys.min() / S, xs.max() / S, ys.max() / S


def luminous(cv, mask, face, glow, glow_a=0.5, glow_r=16, shade=0.55):
    """Letters as soft light: a dark halo for the bright sky, a glow in the zone's colour, a lit face."""
    cv.over(hexc("#03050E"), blur(mask, 10) * shade)
    cv.add(hexc(glow), blur(mask, glow_r) * glow_a)
    cv.over(face, mask)
    cv.over(np.ones(3, np.float32), np.clip(mask - shift(mask, 0, 2.5), 0, 1) * 0.4)


def vgrad(y0, y1, top, bottom):
    return ramp((YN - y0) / (y1 - y0), [(0, top), (1, bottom)])


def second_word(cv, text, cy, top, bottom, glow, size=58, tracking=46):
    w = Word(text, cinzel(size, "Bold"), 800, cy, tracking=tracking)
    luminous(cv, w.mask, vgrad(w.top, w.base, top, bottom), glow, glow_a=0.35, glow_r=10, shade=0.5)
    return w


def shape_mask(draw_fn):
    img = Image.new("L", (CW, CH), 0)
    draw_fn(ImageDraw.Draw(img), S)
    return np.asarray(img).astype(np.float32) / 255


def poly(points):
    return shape_mask(lambda d, s: d.polygon([(x * s, y * s) for x, y in points], fill=255))


def star4(x, y, size):
    ax, ay = np.abs(XN - x), np.abs(YN - y)
    d = np.sqrt(ax ** 2 + ay ** 2) + 1e-3
    star = np.exp(-ax / (size * 0.08)) * np.exp(-ay / size) + np.exp(-ay / (size * 0.08)) * np.exp(-ax / size)
    return np.clip(star + np.exp(-d / (size * 0.22)) * 0.9, 0, 1)


def stars(cv, rng, n, area, color="#E4ECFF"):
    x0, y0, x1, y1 = area
    for _ in range(n):
        cv.add(hexc(color), star4(rng.uniform(x0, x1), rng.uniform(y0, y1), rng.uniform(3, 7)) * rng.uniform(0.35, 0.75))


def branch(d, s, x, y, ang, length, width, depth, rng):
    """Branching coral with a round polyp on every tip."""
    if depth == 0 or length < 5:
        r = width * 1.5
        d.ellipse([(x - r) * s, (y - r) * s, (x + r) * s, (y + r) * s], fill=255)
        return
    x2, y2 = x + math.cos(ang) * length, y - math.sin(ang) * length
    d.line([(x * s, y * s), (x2 * s, y2 * s)], fill=255, width=int(width * 2 * s))
    d.ellipse([(x2 - width) * s, (y2 - width) * s, (x2 + width) * s, (y2 + width) * s], fill=255)
    for k in (-1, 1):
        branch(d, s, x2, y2, ang + k * rng.uniform(0.35, 0.6), length * rng.uniform(0.62, 0.78), width * 0.78, depth - 1, rng)


# --------------------------------------------------------------------------- zones

def lantern_bay():
    cv = Canvas()
    word = title("LANTERN", 150, 800, 262, tracking=8)
    a = 1
    win = word.counter(a)
    wx0, wy0, wx1, wy1 = bbox_of(win)
    ax, ay = word.apex(a)

    # The lantern's warm light spilling out around the A.
    cv.add(hexc("#FFA040"), np.exp(-(((XN - ax) / 150) ** 2 + ((YN - (wy0 + wy1) / 2) / 120) ** 2)) * 0.45)
    luminous(cv, word.mask, vgrad(word.top, word.base, "#FFF4DC", "#FFB45A"), "#FFA040", glow_a=0.5)

    # Its window glows like lit paper, with a flame inside.
    cx, cy = (wx0 + wx1) / 2, wy0 + (wy1 - wy0) * 0.62
    paper = ramp(np.clip(1 - np.sqrt(((XN - cx) / ((wx1 - wx0) * 0.6)) ** 2 + ((YN - cy) / ((wy1 - wy0) * 0.7)) ** 2), 0, 1),
                 [(0, "#E2541E"), (0.5, "#FF9A3C"), (1, "#FFE6A0")])
    cv.over(paper, win * 0.95)
    fh = (wy1 - wy0) * 0.42
    flame = poly([(cx, cy - fh * 0.75)] + [(cx + math.sin(t) * fh * 0.22, cy + (1 - math.cos(t)) * 0.18 * fh - fh * 0.05)
                                           for t in np.linspace(0.3, 2 * math.pi - 0.3, 24)])
    cv.add(hexc("#FFF2B0"), blur(flame, 5) * 0.8)
    cv.over(vgrad(cy - fh, cy + fh * 0.3, "#FFFFFF", "#FFC860"), flame * win)

    # Hanging ring on the apex, tassel under the crossbar.
    ring = shape_mask(lambda d, s: (d.ellipse([(ax - 13) * s, (ay - 30) * s, (ax + 13) * s, (ay - 4) * s], outline=255, width=int(4 * s)),
                                    d.line([(ax * s, (ay - 4) * s), (ax * s, (ay + 6) * s)], fill=255, width=int(3.5 * s))))
    luminous(cv, ring, hexc("#FFE2A8"), "#FFA040", glow_a=0.4, glow_r=8, shade=0.4)
    g = word.glyph(a)
    col = int(ax * S)
    below = np.where(g[int(wy1 * S):, col] < 0.5)[0]
    tb = wy1 + (below[0] / S if len(below) else 20)
    tassel = shape_mask(lambda d, s: (d.line([(ax * s, tb * s), (ax * s, (tb + 18) * s)], fill=255, width=int(3 * s)),
                                      d.polygon([((ax - 3) * s, (tb + 16) * s), ((ax + 3) * s, (tb + 16) * s),
                                                 ((ax + 8) * s, (tb + 38) * s), ((ax - 8) * s, (tb + 38) * s)], fill=255)))
    luminous(cv, tassel, vgrad(tb, tb + 38, "#FFC060", "#E2541E"), "#FF8A3C", glow_a=0.45, glow_r=8, shade=0.4)

    second_word(cv, "BAY", 380, "#FFF0CC", "#F0A24A", "#FFA040", size=60, tracking=50)
    rng = np.random.default_rng(4)
    for _ in range(10):   # embers drifting up
        cv.add(hexc("#FFC070"), star4(rng.uniform(450, 1150), rng.uniform(60, 170), rng.uniform(2, 4)) * rng.uniform(0.4, 0.8))
    return cv


def glow_reef():
    cv = Canvas()
    word = title("GLOW REEF", 132, 800, 268, tracking=8)
    rng = np.random.default_rng(5)

    # Coral growing out of the F's top arm, drawn first so it comes out from behind the letter.
    f = len(word.text) - 1
    _, fx1 = word.boxes[f][1], word.boxes[f][2]
    gx0, gy0, gx1, gy1 = bbox_of(word.glyph(f))
    sx, sy = gx1 - 10, gy0 + 10
    coral = shape_mask(lambda d, s: (branch(d, s, sx, sy, math.radians(58), 46, 8, 4, rng),
                                     branch(d, s, sx - 18, sy + 2, math.radians(98), 34, 6, 3, rng)))
    cv.add(hexc("#FF5C9A"), blur(coral, 12) * 0.5)
    cv.over(vgrad(sy - 130, sy, "#FFC2D8", "#FF5C8A"), coral)

    luminous(cv, word.mask, vgrad(word.top, word.base, "#E2FFF9", "#36D8CC"), "#2EF2D8", glow_a=0.5)

    # An anemone blooming in the O.
    o = 2
    win = word.counter(o)
    x0, y0, x1, y1 = bbox_of(win)
    cx, cy = (x0 + x1) / 2, (y0 + y1) / 2
    r = min(x1 - x0, y1 - y0) * 0.5

    def petals(d, s):
        for k in range(12):
            ang = k / 12 * math.tau + 0.2
            ex, ey = cx + math.cos(ang) * r * 0.62, cy + math.sin(ang) * r * 0.62
            px, py = -math.sin(ang), math.cos(ang)
            pts = [(cx + math.cos(ang) * r * 0.15, cy + math.sin(ang) * r * 0.15),
                   (ex + px * r * 0.17, ey + py * r * 0.17),
                   (cx + math.cos(ang) * r * 0.98, cy + math.sin(ang) * r * 0.98),
                   (ex - px * r * 0.17, ey - py * r * 0.17)]
            d.polygon([(x * s, y * s) for x, y in pts], fill=255)
    pet = shape_mask(petals) * win
    dist = np.sqrt((XN - cx) ** 2 + (YN - cy) ** 2) / r
    cv.add(hexc("#7CFFEA"), win * np.exp(-dist * 2) * 0.6)
    cv.over(ramp(dist, [(0, "#FFFFFF"), (0.45, "#8CFFF0"), (0.85, "#FF8AC0"), (1, "#FF5C9A")]), pet)
    cv.add(hexc("#FFFFFF"), star4(cx, cy, r * 0.35) * win * 0.8)

    # Bubbles rising off the coral.
    for k in range(6):
        bx, by, br = sx + rng.uniform(-30, 70), sy - 70 - k * 22 - rng.uniform(0, 10), rng.uniform(3, 7)
        ringm = shape_mask(lambda d, s: d.ellipse([(bx - br) * s, (by - br) * s, (bx + br) * s, (by + br) * s], outline=255, width=max(2, int(1.6 * s))))
        cv.add(hexc("#BFFFF6"), ringm * 0.8 + blur(ringm, 3) * 0.4)
    return cv


def sunset_channel():
    cv = Canvas()
    word = title("SUNSET", 150, 800, 238, tracking=10)
    u = 1
    cup = word.counter(u, close_top=True)
    x0, y0, x1, y1 = bbox_of(cup)
    cx = (x0 + x1) / 2
    r = (x1 - x0) * 0.6
    sy = y1 - r * 0.45
    room = (1 - smooth(0.2, 0.6, word.mask)) * (YN < y1) * (np.abs(XN - cx) < r + 2)   # the cup and the sky above it

    cv.add(hexc("#FF8A5A"), np.exp(-(((XN - cx) / 130) ** 2 + ((YN - sy) / 110) ** 2)) * 0.5)
    luminous(cv, word.mask, vgrad(word.top, word.base, "#FFF6E6", "#FF8F6E"), "#FF7A6A", glow_a=0.45)

    # The sun sinking into the cup of the U.
    d = np.sqrt((XN - cx) ** 2 + (YN - sy) ** 2)
    disk = smooth(r + 1, r - 1, d)
    gap = np.clip((YN - (sy - r * 0.1)) / r, 0, 1) * 7
    stripes = np.where(YN > sy - r * 0.1, (np.mod(YN - sy, 13) > gap).astype(np.float32), 1.0)
    cv.add(hexc("#FFB060"), room * np.exp(-d / (r * 0.9)) * 0.5)
    cv.over(vgrad(sy - r, sy + r * 0.6, "#FFF2A8", "#FF5E6C"), disk * stripes * room)

    second_word(cv, "CHANNEL", 372, "#FFF0F2", "#FF9AB4", "#FF6F9A", size=58, tracking=40)
    return cv


def quad(p0, c, p2, n=20):
    return [((1 - t) ** 2 * p0[0] + 2 * (1 - t) * t * c[0] + t * t * p2[0],
             (1 - t) ** 2 * p0[1] + 2 * (1 - t) * t * c[1] + t * t * p2[1]) for t in np.linspace(0, 1, n)]


def orca_strait():
    cv = Canvas()
    word = title("ORCA", 160, 800, 300, tracking=18)
    rng = np.random.default_rng(3)
    stars(cv, rng, 12, (420, 30, 1180, 120))

    # An orca leaps from the O to the A, arcing over R and C. It is cut from the
    # same light as the letters; its white patches are left open (negative space).
    ox0, oy0, ox1, oy1 = bbox_of(word.glyph(0))
    ax, ay = word.apex(3)
    p0 = np.array([(ox0 + ox1) / 2 + 10, oy0 + 16])      # tail rises out of the top of the O
    p1 = np.array([ax - 4, ay + 6])                       # head dives onto the tip of the A
    chord = p1 - p0
    L = np.linalg.norm(chord)
    h = 118                                               # height of the leap above the chord
    R = (L * L / 4 + h * h) / (2 * h)
    mid = (p0 + p1) / 2
    perp = np.array([chord[1], -chord[0]]) / L            # points up
    centre = mid - perp * (R - h)
    a0 = math.atan2(-(p0[1] - centre[1]), p0[0] - centre[0])
    a1 = math.atan2(-(p1[1] - centre[1]), p1[0] - centre[0])
    n = 180
    ts = np.linspace(0, 1, n)
    ang = a0 + (a1 - a0) * ts
    px, py = centre[0] + R * np.cos(ang), centre[1] - R * np.sin(ang)
    tx, ty = np.gradient(px), np.gradient(py)
    tl = np.sqrt(tx ** 2 + ty ** 2)
    tx, ty = tx / tl, ty / tl
    nx, ny = ty, -tx                                      # outward = the orca's back
    if ny[n // 2] > 0:
        nx, ny = -nx, -ny
    peak = 0.66
    prof = np.where(ts < peak, 3 + 31 * np.sin(np.clip(ts / peak, 0, 1) * math.pi / 2) ** 1.5,
                    3 + 31 * np.clip(1 - ((ts - peak) / (1 - peak)) ** 2.4, 0, 1) ** 0.45)

    def at(t):
        i = int(np.clip(t, 0, 1) * (n - 1))
        return px[i], py[i], tx[i], ty[i], nx[i], ny[i], prof[i]

    def along(t, back, fwd):
        x, y, ttx, tty, nnx, nny, _ = at(t)
        return (x + nnx * back + ttx * fwd, y + nny * back + tty * fwd)

    def draw_body(d, s):
        pts = list(zip(px + nx * prof, py + ny * prof)) + list(zip(px - nx * prof * 0.9, py - ny * prof * 0.9))[::-1]
        d.polygon([(x * s, y * s) for x, y in pts], fill=255)
        # the tall dorsal fin: straight-ish leading edge, tip swept back, concave trailing edge
        p = at(0.5)[6]
        tip = along(0.47, p + 64, -12)
        fin = quad(along(0.58, p * 0.6, 0), along(0.56, p + 44, 0), tip, 14) + \
            quad(tip, along(0.47, p + 20, -2), along(0.42, p * 0.6, 0), 14)
        d.polygon([(x * s, y * s) for x, y in fin], fill=255)
        for k in (-1, 1):   # tail flukes
            fl = quad(along(0.0, 0, 0), along(0.0, k * 18, -10), along(0.0, k * 30, -2), 10) + \
                quad(along(0.0, k * 30, -2), along(0.0, k * 12, 2), along(0.03, 0, 0), 10)
            d.polygon([(x * s, y * s) for x, y in fl], fill=255)

    def draw_patches(d, s):
        out, inner = [], []
        for t in np.linspace(0.5, 0.97, 40):      # white belly and chin, sweeping up the flank at the back
            x, y, ttx, tty, nnx, nny, p = at(t)
            w = 0.18 + 0.5 * math.sin((t - 0.5) / 0.47 * math.pi) ** 0.6 + 0.45 * max(0.0, 1 - (t - 0.5) / 0.07)
            out.append((x - nnx * p * 1.2, y - nny * p * 1.2))
            inner.append((x - nnx * p * (0.9 - w), y - nny * p * (0.9 - w)))
        d.polygon([(x * s, y * s) for x, y in out + inner[::-1]], fill=255)
        x, y, ttx, tty, nnx, nny, p = at(0.86)
        ex, ey = x + nnx * p * 0.28, y + nny * p * 0.28
        eye = [(ex + ttx * 13 * math.cos(u) + nnx * 5.5 * math.sin(u), ey + tty * 13 * math.cos(u) + nny * 5.5 * math.sin(u))
               for u in np.linspace(0, math.tau, 28)]
        d.polygon([(x * s, y * s) for x, y in eye], fill=255)

    def draw_saddle(d, s):
        pts = [along(t, at(t)[6] * 0.55, 0) for t in np.linspace(0.3, 0.42, 10)] + \
              [along(t, at(t)[6] * 0.05, 0) for t in np.linspace(0.42, 0.3, 10)]
        d.polygon([(x * s, y * s) for x, y in pts], fill=255)

    orca = shape_mask(draw_body)
    patches = np.clip(shape_mask(draw_patches) * orca, 0, 1)
    saddle = blur(shape_mask(draw_saddle), 2.5) * orca

    luminous(cv, word.mask, vgrad(word.top, word.base, "#FFFFFF", "#96B6F0"), "#6FA4FF", glow_a=0.5)
    # The orca in its own colours, lit by the moon: dark body, glowing rim, white markings as light.
    cv.over(hexc("#03050E"), blur(orca, 10) * 0.55)
    cv.add(hexc("#6FA4FF"), blur(orca, 16) * 0.55)
    cv.over(vgrad(word.top - 150, word.top + 20, "#22346A", "#0C1532"), orca)
    cv.over(hexc("#7C92C8"), saddle * 0.55)
    cv.over(hexc("#C4DAFF"), np.clip(orca - shift(orca, 0, 3), 0, 1) * 0.9)     # moonlit back
    cv.add(hexc("#BFD6FF"), blur(patches, 4) * 0.3)
    cv.over(vgrad(word.top - 120, word.top + 20, "#FFFFFF", "#D6E4FF"), patches)

    # A crescent moon in the O.
    win = word.counter(0)
    x0, y0, x1, y1 = bbox_of(win)
    cx, cy = (x0 + x1) / 2, (y0 + y1) / 2 + 6
    mr = min(x1 - x0, y1 - y0) * 0.34
    moon = smooth(mr + 1, mr - 1, np.sqrt((XN - cx) ** 2 + (YN - cy) ** 2)) * \
        (1 - smooth(mr * 0.85 + 1, mr * 0.85 - 1, np.sqrt((XN - cx - mr * 0.45) ** 2 + (YN - cy + mr * 0.25) ** 2)))
    cv.add(hexc("#9EC4FF"), win * np.exp(-np.sqrt((XN - cx) ** 2 + (YN - cy) ** 2) / (mr * 1.4)) * 0.4)
    cv.over(hexc("#F2F6FF"), moon * win)

    # Spray where it leaves the O and where it dives.
    for (sx0, sy0) in (tuple(p0), tuple(p1)):
        for _ in range(9):
            a = rng.uniform(math.pi * 0.2, math.pi * 0.8)
            r = rng.uniform(14, 34)
            cv.add(hexc("#DDEBFF"), star4(sx0 + math.cos(a) * r, sy0 - 4 - math.sin(a) * r * 0.7, rng.uniform(1.5, 3)) * 0.8)

    second_word(cv, "STRAIT", 410, "#FFFFFF", "#9FB8E6", "#6FA4FF", size=56, tracking=50)
    return cv


def storm_reach():
    cv = Canvas()
    word = title("STORM", 156, 800, 262, tracking=12)
    rng = np.random.default_rng(13)

    # A storm cloud over the O, and a bolt from it that splits the word: the letters
    # part either side of a crack of light.
    o = 2
    ox0, oy0, ox1, oy1 = bbox_of(word.glyph(o))
    cx = (ox0 + ox1) / 2
    cloud_y = word.top - 62
    bumps = [(-58, 8, 26), (-22, -10, 34), (22, -4, 30), (56, 10, 22)]
    cloud = shape_mask(lambda d, s: ([d.ellipse([(cx + bx - r) * s, (cloud_y + by - r) * s, (cx + bx + r) * s, (cloud_y + by + r) * s], fill=255)
                                      for bx, by, r in bumps],
                                     d.rounded_rectangle([(cx - 82) * s, (cloud_y + 4) * s, (cx + 78) * s, (cloud_y + 32) * s], radius=int(14 * s), fill=255)))

    ys = [cloud_y + 26, word.top - 8, word.top + 34, word.top + 64, word.top + 104, word.base - 4, word.base + 46]
    xs = [cx + 6, cx - 10, cx + 16, cx - 14, cx + 12, cx - 8, cx + 4]
    bx = lambda y: np.interp(y, ys, xs)
    left = (XN < bx(YN)).astype(np.float32)
    split = shift(word.mask * left, -4, 0) + shift(word.mask * (1 - left), 4, 0)
    path = list(zip(xs, ys))
    gap = shape_mask(lambda d, s: d.line([(x * s, y * s) for x, y in path], fill=255, width=int(9 * s), joint="curve"))
    letters = np.clip(split - gap, 0, 1)

    luminous(cv, np.maximum(letters, cloud * 0.92), vgrad(cloud_y - 40, word.base, "#F4F0FF", "#9C86FF"), "#8E6CFF", glow_a=0.5)

    core = shape_mask(lambda d, s: d.line([(x * s, y * s) for x, y in path], fill=255, width=int(3.2 * s), joint="curve"))
    br_pts = [path[3], (path[3][0] + 22, path[3][1] + 18), (path[3][0] + 18, path[3][1] + 34), (path[3][0] + 36, path[3][1] + 50)]
    core = np.maximum(core, shape_mask(lambda d, s: d.line([(x * s, y * s) for x, y in br_pts], fill=255, width=int(2 * s), joint="curve")))
    cv.add(hexc("#9C7CFF"), blur(core, 14) * 0.9)
    cv.add(hexc("#D8CCFF"), blur(core, 4) * 0.7)
    cv.over(hexc("#FFFFFF"), core)

    # A little rain under the cloud.
    for _ in range(9):
        rx, ry = cx + rng.uniform(-80, 76), cloud_y + rng.uniform(38, 50)
        if abs(rx - bx(ry)) < 16:
            continue
        drop = shape_mask(lambda d, s: d.line([(rx * s, ry * s), ((rx - 4) * s, (ry + 14) * s)], fill=255, width=int(2.2 * s)))
        cv.add(hexc("#C8BCFF"), drop * 0.55)

    second_word(cv, "REACH", 396, "#FFFFFF", "#AE9EF2", "#8E6CFF", size=60, tracking=50)
    return cv


def aurora_deep():
    cv = Canvas()
    word = title("AURORA", 140, 800, 262, tracking=10)
    rng = np.random.default_rng(17)
    stars(cv, rng, 22, (330, 30, 1270, 470))

    # An aurora ribbon weaving through the letters: behind, then over every other letter.
    x0, x1 = word.left - 70, word.right + 70
    xs = np.linspace(x0, x1, 200)
    u = (xs - x0) / (x1 - x0)
    yc = word.top + word.cap * 0.55 + word.cap * 0.34 * np.sin(u * math.tau * 1.25 + 0.5)
    th = 4 + 15 * np.sin(u * math.pi) ** 0.8
    ribbon = poly(list(zip(xs, yc - th)) + list(zip(xs[::-1], (yc + th)[::-1])))
    hue = ramp(np.clip((XN - x0) / (x1 - x0), 0, 1), [(0, "#5CFFA8"), (0.35, "#46E8DA"), (0.65, "#9C86FF"), (1, "#FF8AD4")])
    sheen = 0.75 + 0.25 * np.sin(XN / 18)
    rib_col = hue * sheen[..., None] + 0.15
    cv.add(hue, blur(ribbon, 14) * 0.6)
    cv.over(np.clip(rib_col, 0, 1), ribbon * 0.92)

    face = ramp(np.clip((XN - word.left) / (word.right - word.left), 0, 1),
                [(0, "#D6FFEC"), (0.5, "#DCEFFF"), (1, "#F2DCFF")])
    face = face * (1.0 - 0.18 * np.clip((YN - word.top) / word.cap, 0, 1))[..., None]
    luminous(cv, word.mask, face, "#7CFFC8", glow_a=0.45)

    over = np.zeros((CH, CW), np.float32)
    for i in (0, 2, 4):
        _, bx0, bx1 = word.boxes[i]
        over = np.maximum(over, ((XN >= bx0 - 4) & (XN <= bx1 + 4)).astype(np.float32))
    cv.over(np.clip(rib_col, 0, 1), ribbon * over * word.mask)

    # A star in the O.
    win = word.counter(3)
    bx0, by0, bx1, by1 = bbox_of(win)
    cv.add(hexc("#FFFFFF"), star4((bx0 + bx1) / 2, (by0 + by1) / 2, (by1 - by0) * 0.42) * win)

    second_word(cv, "DEEP", 396, "#E6FFF4", "#C6B4FF", "#9C8CFF", size=60, tracking=66)
    return cv


def catmull(points, n=24):
    """A smooth curve through the points (Catmull-Rom), as a list of (x, y)."""
    pts = [points[0]] + list(points) + [points[-1]]
    out = []
    for i in range(1, len(pts) - 2):
        p0, p1, p2, p3 = (np.array(pts[j], np.float64) for j in (i - 1, i, i + 1, i + 2))
        for k in range(n):
            t = k / n
            out.append(tuple(0.5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (-p0 + 3 * p1 - 3 * p2 + p3) * t ** 3)))
    out.append(tuple(points[-1]))
    return out


def spiral_tail(path, r0, turns=1.4, shrink=0.8, steps=70):
    """Rolls the end of a path into a spiral that keeps its direction of travel."""
    (px, py), (ex, ey) = path[-2], path[-1]
    tx, ty = ex - px, ey - py
    tl = math.hypot(tx, ty) + 1e-6
    tx, ty = tx / tl, ty / tl
    best = None
    for sgn in (1, -1):
        cx, cy = ex - ty * sgn * r0, ey + tx * sgn * r0
        a0 = math.atan2(ey - cy, ex - cx)
        for dirn in (1, -1):
            a = a0 + dirn * 0.05
            step = (cx + math.cos(a) * r0 - ex, cy + math.sin(a) * r0 - ey)
            score = step[0] * tx + step[1] * ty
            if best is None or score > best[0]:
                best = (score, cx, cy, a0, dirn)
    _, cx, cy, a0, dirn = best
    out = list(path)
    for k in range(1, steps):
        t = k / (steps - 1)
        a = a0 + dirn * t * math.tau * turns
        r = r0 * (1 - shrink * t)
        out.append((cx + math.cos(a) * r, cy + math.sin(a) * r))
    return out


def tentacle(path, w0, w1, power=0.6):
    """A tapering arm along a path: its mask, a 0..1 map of how far along it each pixel is, and its frame."""
    pts = np.array(path, np.float64)
    seg = np.r_[0, np.cumsum(np.hypot(*np.diff(pts, axis=0).T))]
    u = seg / seg[-1]
    width = w1 + (w0 - w1) * (1 - u) ** power
    tang = np.gradient(pts, axis=0)
    tang /= np.linalg.norm(tang, axis=1, keepdims=True) + 1e-6
    nrm = np.stack([-tang[:, 1], tang[:, 0]], axis=1)
    a, b = pts + nrm * width[:, None], pts - nrm * width[:, None]
    img = Image.new("L", (CW, CH), 0)
    um = Image.new("L", (CW, CH), 0)
    d, du = ImageDraw.Draw(img), ImageDraw.Draw(um)
    for i in range(len(pts) - 1):      # quad by quad, so a spiral that crosses itself stays solid
        q = [tuple(a[i] * S), tuple(a[i + 1] * S), tuple(b[i + 1] * S), tuple(b[i] * S)]
        v = int(1 + 254 * u[i])
        d.polygon(q, fill=255)
        du.polygon(q, fill=v)
        x, y, r = pts[i][0] * S, pts[i][1] * S, width[i] * S
        d.ellipse([x - r, y - r, x + r, y + r], fill=255)
        du.ellipse([x - r, y - r, x + r, y + r], fill=v)
    return dict(mask=np.asarray(img).astype(np.float32) / 255, umap=np.asarray(um).astype(np.float32) / 255,
                pts=pts, nrm=nrm, width=width, u=u)


def paint_tentacle(cv, t, stops, glow, side, sucker_range=(0.1, 0.9), suckers=18, sucker_r=5.0, shade=0.55):
    """A kraken arm in flat light: body coloured along its length, a pale underside band, ringed suckers."""
    m = t["mask"]
    cv.over(hexc("#03050E"), blur(m, 10) * shade)
    cv.add(hexc(glow), blur(m, 16) * 0.55)
    cv.over(ramp(t["umap"], stops), m)
    pts, nrm, width, u = t["pts"], t["nrm"], t["width"], t["u"]
    belly = poly([tuple(p) for p in pts + nrm * side * width[:, None] * 0.12] +
                 [tuple(p) for p in (pts + nrm * side * width[:, None] * 1.02)[::-1]])
    cv.over(hexc("#FFD6F4"), belly * m * 0.32)
    cv.over(np.ones(3, np.float32), np.clip(m - shift(m, 0, 2.5), 0, 1) * 0.45)    # lit top edge
    for uu in np.linspace(sucker_range[0], sucker_range[1], suckers):
        i = int(np.searchsorted(u, uu))
        r = sucker_r * (1 - uu) ** 0.6 + 1.4
        sx, sy = pts[i] + nrm[i] * side * width[i] * 0.55
        disc = smooth(r + 0.6, r - 0.6, np.hypot(XN - sx, YN - sy))
        hole = smooth(r * 0.5 + 0.5, r * 0.5 - 0.5, np.hypot(XN - sx, YN - sy))
        cv.add(hexc("#4CD8FF"), blur(disc, 5) * 0.7)
        cv.over(hexc("#F4FBFF"), disc * 0.95)
        cv.over(hexc("#8A2CB8"), hole * 0.85)


def kraken_hollow():
    cv = Canvas()
    word = title("KRAKEN", 140, 800, 262, tracking=12)
    rng = np.random.default_rng(19)
    mcx = 800.0

    # --- behind the word: the kraken itself. Its head rises over the letters, two gold eyes
    # glaring across the top of KRAKEN, and two arms curl up either side of it.
    top, base = word.top, word.base
    ry, rx = 118.0, 150.0
    cyh = top - 44                      # the bulb's widest line
    eye_y = top - 22
    dn = np.sqrt(((XN - mcx) / rx) ** 2 + ((YN - cyh) / ry) ** 2)
    # under the bulb the head narrows to a waist at the eyes, then flares out into the arms
    t_low = np.clip((YN - cyh) / (base - cyh), 0, 1)
    half = rx * (1 - 0.16 * np.sin(np.clip(t_low / 0.5, 0, 1) * math.pi / 2) + 0.36 * np.clip((t_low - 0.5) / 0.5, 0, 1) ** 1.6)
    head = smooth(1.01, 0.99, dn) * (YN < cyh) + \
        (YN >= cyh) * smooth(1.0, -1.0, np.abs(XN - mcx) - half) * smooth(base, base - 12, YN)
    for sgn in (-1, 1):                 # eye bulges on the sides of the head
        head = np.maximum(head, smooth(33, 31, np.hypot(XN - (mcx + sgn * 104), YN - eye_y)))

    arm_l = tentacle(spiral_tail(catmull([(mcx - 120, base - 10), (mcx - 205, top + 14), (mcx - 255, top - 62),
                                          (mcx - 330, top - 92), (mcx - 392, top - 64)], 18), 22, 1.25), 24, 2.4)
    arm_r = tentacle(spiral_tail(catmull([(mcx + 120, base - 10), (mcx + 205, top + 14), (mcx + 255, top - 62),
                                          (mcx + 330, top - 92), (mcx + 392, top - 64)], 18), 22, 1.25), 24, 2.4)
    arm_stops = [(0, "#4A1C8C"), (0.55, "#B43CE8"), (1, "#FF9CF0")]
    for arm in (arm_l, arm_r):
        paint_tentacle(cv, arm, arm_stops, "#C24CFF", side=-1 if arm is arm_r else 1, suckers=13, sucker_r=4.6)
    # (the curl rolls toward the head, so the suckers face in on both arms)

    cv.add(hexc("#B040FF"), blur(head, 34) * 0.5)
    cv.over(hexc("#03050E"), blur(head, 10) * 0.5)
    cv.over(vgrad(cyh - ry, base, "#5A2496", "#14082E"), head)
    spots = np.zeros((CH, CW), np.float32)
    for _ in range(40):
        sx, sy = mcx + rng.uniform(-rx, rx), cyh - ry + rng.uniform(4, ry * 1.25)
        if ((sx - mcx) / rx) ** 2 + ((sy - cyh) / ry) ** 2 > 0.72:
            continue
        r = rng.uniform(1.8, 5.0)
        spots = np.maximum(spots, smooth(r + 0.6, r - 0.6, np.hypot(XN - sx, YN - sy)) * rng.uniform(0.5, 1.0))
    cv.add(hexc("#46D6FF"), blur(spots, 5) * head * 0.8)
    cv.over(hexc("#B8F2FF"), spots * head * 0.8)
    cv.over(hexc("#FF9CF4"), np.clip(head - shift(head, 0, 4), 0, 1) * 0.9)          # rim light over the dome
    cv.add(hexc("#FF7CEC"), np.clip(head - blur(head, 6), 0, 1) * (YN < cyh) * 1.2)

    for sgn in (-1, 1):   # the eyes: almond, tilted into a glare, bar pupils, under a heavy brow
        ex, ey, erx, ery, ang = mcx + sgn * 102, eye_y, 27.0, 14.0, -sgn * 0.32
        lx = (XN - ex) * math.cos(ang) + (YN - ey) * math.sin(ang)
        ly = -(XN - ex) * math.sin(ang) + (YN - ey) * math.cos(ang)
        lens = np.clip(1 - (lx / erx) ** 2, 0, 1)
        eye = smooth(0.8, -0.8, np.abs(ly) - ery * lens) * (np.abs(lx) < erx)
        socket = smooth(0.8, -0.8, np.abs(ly) - ery * 1.5 * np.clip(1 - (lx / (erx * 1.25)) ** 2, 0, 1)) * (np.abs(lx) < erx * 1.25)
        cv.over(hexc("#0A0418"), blur(socket, 3) * 0.9)
        cv.add(hexc("#FFA020"), blur(eye, 16) * 0.9)
        dd = np.sqrt((lx / erx) ** 2 + (ly / ery) ** 2)
        cv.over(ramp(dd, [(0, "#FFF4B8"), (0.55, "#FFC246"), (1, "#E0700E")]), eye)
        pupil = smooth(0.8, -0.8, np.maximum(np.abs(lx) - erx * 0.52, np.abs(ly) - ery * 0.16)) * eye
        cv.over(hexc("#14040E"), pupil)
        cv.add(hexc("#FFFFFF"), star4(ex - sgn * 9, ey - 5, 5) * eye * 0.7)
        brow = smooth(0.8, -0.8, np.abs(ly + ery * 1.25 + (lx / erx) ** 2 * 6) - 3.2 * np.clip(1 - (lx / (erx * 1.2)) ** 2, 0, 1)) * (np.abs(lx) < erx * 1.2)
        cv.add(hexc("#FF7CEC"), blur(brow, 4) * 0.6)
        cv.over(hexc("#FFB4F6"), brow * 0.9)

    # --- the word, lit hot pink to violet, with an outer halo of deep-sea cyan.
    kx0, ky0, kx1, ky1 = bbox_of(word.glyph(0))
    nx0, ny0, nx1, ny1 = bbox_of(word.glyph(5))
    stem = (kx1 - kx0) * 0.3
    mid = (ky0 + ky1) * 0.5 + 4
    leg = ((XN > kx0 + stem * 1.05) & (YN > mid)).astype(np.float32) * word.glyph(0)
    letters = np.clip(word.mask - leg, 0, 1)
    face = ramp((YN - top) / (base - top), [(0, "#FFF0FC"), (0.4, "#FF8CF4"), (1, "#8C5CFF")])

    # --- the K's leg grows back as a great arm: down to the baseline, under RAKEN, up past the N into a curl.
    under = ky1 + 30
    path = catmull([(kx0 + stem + 6, mid + 2), (kx0 + stem * 2.1, ky1 - 14), (kx1 + 30, under - 2),
                    ((kx1 + nx0) * 0.5, under + 6), (nx1 - 4, under - 4), (nx1 + 40, ky1 - 22), (nx1 + 58, mid - 22)], 20)
    big = tentacle(spiral_tail(path, 32, 1.45), 19, 2.4)
    paint_tentacle(cv, big, [(0, "#8C5CFF"), (0.5, "#C04CFF"), (1, "#FF9CF0")], "#C24CFF", side=1,
                   sucker_range=(0.08, 0.86), suckers=24, sucker_r=5.6, shade=0.35)
    cv.add(hexc("#38C8FF"), blur(letters, 34) * 0.22)
    luminous(cv, letters, face, "#E048FF", glow_a=0.6, glow_r=14)

    # Bubbles and bioluminescent motes drifting up around the head.
    for _ in range(16):
        bx, by, r = mcx + rng.uniform(-300, 300), rng.uniform(top - 150, top - 20), rng.uniform(2.5, 6.5)
        if ((bx - mcx) / (rx + 20)) ** 2 + ((by - cyh) / (ry + 20)) ** 2 < 1:
            continue
        dd = np.hypot(XN - bx, YN - by)
        ring = smooth(r + 0.8, r, dd) * smooth(r - 1.6, r - 0.8, dd)
        cv.add(hexc("#BFEFFF"), ring * 0.75 + star4(bx - r * 0.35, by - r * 0.35, r * 0.5) * 0.4)
    stars(cv, rng, 10, (420, top - 140, 1180, base + 60), color="#F0D8FF")

    hollow = second_word(cv, "HOLLOW", 412, "#F2EAFF", "#A8B4FF", "#5CB8FF", size=58, tracking=52)
    for i in (1, 4):      # HOLLOW's Os are suckers
        win = hollow.counter(i)
        bx0, by0, bx1, by1 = bbox_of(win)
        cx_, cy_ = (bx0 + bx1) / 2, (by0 + by1) / 2
        r = min(bx1 - bx0, by1 - by0) * 0.32
        dot = smooth(r + 0.6, r - 0.6, np.hypot(XN - cx_, YN - cy_))
        cv.add(hexc("#4CD8FF"), blur(dot, 6) * 0.8)
        cv.over(hexc("#E8FAFF"), dot * win)
    return cv


ZONES = [
    ("lantern_bay", lantern_bay),
    ("glow_reef", glow_reef),
    ("sunset_channel", sunset_channel),
    ("orca_strait", orca_strait),
    ("storm_reach", storm_reach),
    ("aurora_deep", aurora_deep),
    ("kraken_hollow", kraken_hollow),
]


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--sheet", help="also write a contact sheet (on a night background) to this path")
    ap.add_argument("--only", help="one zone id")
    args = ap.parse_args()
    os.makedirs(OUT, exist_ok=True)
    done = []
    for zid, fn in ZONES:
        if args.only and args.only != zid:
            continue
        path = os.path.join(OUT, zid + ".png")
        fn().save(path)
        done.append(path)
        print("wrote", path)
    if args.sheet:
        sheet = Image.new("RGBA", (W, H * len(done)), (12, 16, 38, 255))
        yy = np.linspace(0, 1, H)[:, None]
        g = np.zeros((H, W, 4), np.uint8)
        g[..., 0] = (24 + 40 * yy).astype(np.uint8)
        g[..., 1] = (22 + 20 * yy).astype(np.uint8)
        g[..., 2] = (52 + 30 * yy).astype(np.uint8)
        g[..., 3] = 255
        for i, p in enumerate(done):
            bg = Image.fromarray(g, "RGBA")
            bg.alpha_composite(Image.open(p))
            sheet.paste(bg, (0, i * H))
        sheet.convert("RGB").save(args.sheet, quality=92)
        print("wrote", args.sheet)


if __name__ == "__main__":
    main()
