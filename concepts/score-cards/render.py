#!/usr/bin/env python3
"""Paints the art for the six cards that could replace Bright Wake and Moonlit Gamble, and renders them as cards
(index.html).  Concepts only: writes nothing into the game.  Needs numpy, Pillow and Google Chrome."""
import math, pathlib, subprocess, sys, tempfile
import numpy as np
D = pathlib.Path(__file__).resolve().parent
sys.path.insert(0, str(D.parents[1] / "tools" / "card_art"))
from generate_card_art import Canvas, col, hexc, smooth, fbm
CHROME = "/Applications/Google Chrome.app/Contents/MacOS/Google Chrome"
WHITE, ORB = col(1, 1, 1), col(0.45, 0.95, 1.0)


def orb(cv, x, y, r=0.03, c=ORB, k=1.0):
    cv.glow(x, y, r * 1.7, c, 0.55 * k); cv.flare(x, y, r * 2.6, c, 0.7 * k, rays=2, thin=0.004); cv.glow(x, y, r * 0.5, WHITE, 1.6 * k)


def curve(cv, pts, w, c, k):
    for a, b in zip(pts, pts[1:]): cv.line(a[0], a[1], b[0], b[1], w, c, k)


def rock(cv, cx, base, w, h, c, seed=3, k=0.35):
    g = np.random.default_rng(seed); n = 8
    pts = [(cx - w, base)] + [(cx - w * (1 - t) ** 0.7 + (g.random() - .5) * w * .16, base - h * t) for t in np.linspace(.15, 1, n)]
    pts += [(cx + w * (1 - t) ** 0.8 + w * .18 + (g.random() - .5) * w * .16, base - h * t) for t in np.linspace(.97, .12, n)] + [(cx + w * 1.15, base)]
    m = cv.poly(pts, hexc("0c0d1c"), soft=0.002)
    face = smooth(0.35, 0.75, fbm(cv.rng, 9, 4))
    cv.add(m * (0.25 + face) * np.clip(1 - np.abs(cv.x - cx) / (w * 1.3), 0, 1), col(.2, .24, .4), 0.35)
    return m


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
        for j, (a, b) in enumerate(zip(pts, pts[1:])): cv.line(*a, *b, .0045, ORB * (1 - j / 25) + c * (j / 25), .3 + .5 * j / 25)
        orb(cv, x, y, .034)
    cv.sparkle_field(ex, ey - .1, .13, 26, c, .8); cv.reflection(cx, c, .4)


def full_net(cv, c):
    """A net of light with every orb of the chain in it."""
    A = cv.aspect; cv.scene(c, clouds=0.3)
    bx, by = A * .5, .47; cv.boat(bx, by + .1, .1, col(1, .8, .5))
    L, R, top, dip = A * .12, A * .88, .64, .3
    f = lambda u, v: (L + (R - L) * u + (.5 - u) * .24 * v, top + v * dip * (1 - (2 * u - 1) ** 2) ** .6 + .02 * math.sin(u * 9) * v)
    us, vs = np.linspace(0, 1, 40), np.linspace(0, 1, 20)
    for v in (0, .22, .45, .7, 1): curve(cv, [f(u, v) for u in us], .0032 if 0 < v < 1 else .0055, c, .55 if 0 < v < 1 else 1)
    for i in range(13):
        u0 = i / 12
        for sgn in (-1, 1): curve(cv, [f(min(1, max(0, u0 + sgn * .09 * v)), v) for v in vs], .0026, c, .42)
    cv.line(*f(0, 0), bx - .07, by + .11, .003, c, .8); cv.line(*f(1, 0), bx + .07, by + .11, .003, c, .8)
    for i, u in enumerate((.2, .35, .5, .65, .8)): orb(cv, *f(u, .42 + .16 * (i % 2)), .036)
    cv.glow(A * .5, .8, .34, c, .22, squash=.4)


def rose_gold(cv, c):
    """The orb hard up against the rock, and the boat going for it."""
    A = cv.aspect; cv.scene(c, stacks=False, clouds=.3)
    rock(cv, A * .77, .86, .3, .7, c, seed=5)
    rock(cv, A * .99, .9, .16, .4, c, seed=8)
    for i in range(3): cv.ring(A * .77, .86, .32 + i * .035, .005, col(.7, .8, 1), .5 - i * .14, squash=.16, arc=lambda a: smooth(-.5, .4, a))
    x, y = A * .5, .6
    cv.glow(x, y, .2, c, .7); cv.flare(x, y, .23, c * 1.25, 1.3, rays=4, thin=.008); cv.disc(x, y, .034, c * 1.3 + .15); cv.glow(x, y, .02, WHITE, 1.8)
    cv.ring(x, y + .07, .1, .005, c, .8, squash=.25); cv.sparkle_field(x, y, .15, 34, c, 1.0)
    curve(cv, [(A * (.02 + .24 * t), .97 - .17 * t ** .8) for t in np.linspace(0, 1, 14)], .007, c, .5)
    cv.boat(A * .27, .78, .115, col(1, .8, .5), tilt=-.12)
    for i, (px, py) in enumerate([(.05, .62), (.19, .6), (.33, .6)]): orb(cv, A * px, py, .017, k=.8)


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


def small_flame(cv, c):
    """A stub of candle, burning far too brightly."""
    A = cv.aspect; cv.scene(c, sea_glow=(A * .5, c), clouds=.25)
    cx, by = A * .5, .8
    cv.glow(cx, .5, .36, c, .75)
    cv.poly([(cx - .2, by - .03), (cx + .2, by - .03), (cx + .13, by + .055), (cx - .13, by + .055)], hexc("6b4a32"), soft=.002)
    cv.poly([(cx - .2, by - .03), (cx + .2, by - .03), (cx + .185, by - .008), (cx - .185, by - .008)], hexc("e6c598"), soft=.002)
    wax = cv.poly([(cx - .07, .655), (cx + .07, .655), (cx + .076, by - .028), (cx - .076, by - .028)], hexc("e9c79a"), soft=.003)
    cv.add(wax * np.exp(-((cv.y - .655) / .07) ** 2), c, .9)
    for dx, l in ((-.05, .05), (.022, .035), (.058, .065)): cv.line(cx + dx, .655, cx + dx, .655 + l, .009, hexc("fff0d2"), .5)
    cv.line(cx, .655, cx, .625, .004, col(.1, .05, .02), 1)
    for h, w, cc, k in ((.27, .06, c, 1.0), (.2, .04, col(1, .85, .5), 1.0), (.12, .024, WHITE, 1.4)):
        t = np.clip((.635 - cv.y) / h, 0, 1); half = w * np.sin(np.clip(t * .93 + .07, 0, 1) ** .62 * math.pi) + 1e-4
        lean = .012 * np.sin(t * 5)
        cv.add(np.exp(-(np.abs(cv.x - cx - lean) / half) ** 3) * ((cv.y < .635) & (cv.y > .635 - h)), cc, k)
    for i in range(9):
        a = i / 9 * math.tau + .35; x, y = cx + math.cos(a) * .47, .5 + math.sin(a) * .29
        if y > .74: continue
        cv.line(x, y, cx + (x - cx) * .42, .5 + (y - .5) * .42, .005, ORB, .7, taper="out"); orb(cv, x, y, .026)


def stone_hull(cv, c):
    """A boat folded from stone shoulders into a rock, and the rock is what breaks."""
    A = cv.aspect; cv.scene(c, clouds=.35, horizon_col=hexc("3c4a78"), stacks=False)
    bx, by, s = A * .4, .66, .31
    rock(cv, A * .83, .8, .2, .52, c, seed=11)
    P = lambda x, y: (bx + x * s, by + y * s)
    cv.boat(bx, by, s, col(1, .78, .48), paper=hexc("a3aec4"), k_lantern=.7)
    grain = smooth(.4, .7, fbm(cv.rng, 14, 5))
    hull = (np.abs(cv.x - bx) < s * 1.05) & (cv.y > by - .09 * s) & (cv.y < by + .3 * s) & (np.abs(cv.x - bx) < s * (1.05 - np.clip(cv.y - by + .08 * s, 0, 1) / s))
    sail = (cv.y < by - .08 * s) & (cv.x > bx - .68 * s * np.clip((cv.y - by + s) / (.92 * s), 0, 1)) & (cv.x < bx - .02 * s) & (cv.y > by - s)
    cv.img *= (1 - .45 * grain * (hull | sail))[..., None]
    for q in ([(-.5, -.1), (-.38, -.32), (-.24, -.36), (-.14, -.62)], [(-.38, -.32), (-.3, -.2), (-.16, -.16)], [(-.7, .0), (-.5, .12), (-.36, .06), (-.2, .24)], [(.3, .0), (.42, .12), (.6, .08)]):
        curve(cv, [P(*p) for p in q], .0032, hexc("ffbf73"), .7)
    for i in range(3): cv.ring(bx, by + .09, s * (1.1 + i * .15), .007 - i * .0015, col(.8, .92, 1), .9 - i * .25, squash=.18, arc=lambda a: smooth(-.2, .4, np.sin(a)))
    hx, hy = P(1.05, -.06); g = np.random.default_rng(4)
    cv.glow(hx, hy, .16, col(1, .8, .55), .5)
    for q in ([(0, 0), (.06, -.07), (.09, -.17), (.15, -.23)], [(0, 0), (.08, .0), (.15, -.05), (.2, -.04)], [(0, 0), (.05, .06), (.12, .08)]): curve(cv, [(hx + x, hy + y) for x, y in q], .005, col(1, .8, .55), .9)
    for i in range(17):
        a = -math.pi * (.3 + .5 * g.random()); r = .09 + g.random() * .3; x, y = hx + math.cos(a) * r, hy + math.sin(a) * r
        z = .012 + g.random() * .02; t = g.random() * 6
        cv.poly([(x + math.cos(t + q) * z, y + math.sin(t + q) * z * .8) for q in (0, 1.4, 2.7, 4.3)], hexc("59627f") * (.7 + .5 * g.random()), soft=.0015)
        cv.line(x, y, x - math.cos(a) * .06, y - math.sin(a) * .06, .002, c, .35)
    cv.flare(hx, hy, .2, col(1, .85, .6), 1.1, rays=4, angle=.5)


ART = {"last_ember": (last_ember, (1.0, .55, .3)), "full_net": (full_net, (.45, 1.0, .75)), "rose_gold": (rose_gold, (1.0, .6, .58)),
       "moonlit_gamble": (moonlit_gamble, (1.0, .45, .6)), "small_flame": (small_flame, (1.0, .76, .38)), "stone_hull": (stone_hull, (.62, .76, 1.0))}


def shot(name, w, h, q):
    with tempfile.TemporaryDirectory() as t:
        subprocess.run([CHROME, "--headless=new", f"--user-data-dir={t}", "--hide-scrollbars", "--allow-file-access-from-files", "--force-device-scale-factor=1.5", f"--window-size={w},{h}",
                        "--virtual-time-budget=2500", f"--screenshot={D / name}", f"{(D / 'index.html').as_uri()}?{q}"], check=True, capture_output=True, timeout=90)


if __name__ == "__main__":
    only = [a for a in sys.argv[1:] if a in ART]
    for i, (k, (fn, rgb)) in enumerate(ART.items()):
        if "--cards" in sys.argv or (only and k not in only): continue
        cv = Canvas(7000 + i * 13); fn(cv, col(*rgb)); cv.finish(col(*rgb)).save(D / "art" / f"{k}.jpg", quality=92)
    shot("1_instead_of_bright_wake.png", 1400, 820, "s=blessing"); shot("2_instead_of_moonlit_gamble.png", 1400, 820, "s=bargain")
