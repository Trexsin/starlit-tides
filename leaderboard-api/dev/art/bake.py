"""Makes the portal's pictures from the game's screenshots: the sea of all seven zones, one photo
per zone, the boats, and the cards from the game's card art. Run it again after retaking docs/images or
adding a card or a boat: python3 dev/art/bake.py (needs Pillow; name one to make only that: ... bake.py cards)."""
from pathlib import Path
import sys
from PIL import Image, ImageFilter

HERE = Path(__file__).resolve().parents[2]
ROOT, OUT = HERE.parent, HERE / 'public/portal'
ZONES = sorted((ROOT / 'docs/images').glob('zone-*.jpg'))
HORIZON = [330, 330, 330, 348, 348, 348, 372]
WORDS = {4: (520, 262, 1090, 332), 5: (600, 262, 990, 332), 6: (540, 262, 1080, 332)}   # messages in the sky, painted over


def clean(i):
    im = Image.open(ZONES[i - 1]).convert('RGB')
    if i in WORDS:
        x0, y0, x1, y1 = WORDS[i]
        above, below = im.crop((x0, y0 - 4, x1, y0)).resize((x1 - x0, 1)), im.crop((x0, y1, x1, y1 + 4)).resize((x1 - x0, 1))
        two = Image.new('RGB', (x1 - x0, 2)); two.paste(above, (0, 0)); two.paste(below, (0, 1))
        patch = two.resize((x1 - x0, (y1 - y0) * 2), Image.BILINEAR).crop((0, (y1 - y0) // 2, x1 - x0, (y1 - y0) // 2 * 3)).filter(ImageFilter.GaussianBlur(3))
        soft = Image.new('L', patch.size, 0); soft.paste(255, (10, 4, patch.width - 10, patch.height - 4))
        im.paste(patch, (x0, y0), soft.filter(ImageFilter.GaussianBlur(4)))
    return im


def sea():
    """One wide picture: every zone 400 px, melting into the next, with one horizon."""
    LEFT = [(860, 0.75), (420, 0.75), (640, 0.75), (400, 0.75), (400, 0.75), (870, 0.75), (480, 0.42)]   # (left edge, scale), clear of the score and the light meter
    W, H, LINE, MELT = 400, 420, 240, 90
    whole = Image.new('RGB', (W * 7, H))
    for i, (left, scale) in enumerate(LEFT):
        wide = W + (MELT if i else 0)
        x0, y0 = left - (MELT / scale if i else 0), HORIZON[i] - LINE / scale
        part = clean(i + 1).transform((wide, H), Image.EXTENT, (x0, y0, x0 + wide / scale, y0 + H / scale), Image.BICUBIC)
        if i == 6:   # the guardian's bar is in this sky, so it borrows Storm Reach's
            sky = clean(5).transform((wide, H), Image.EXTENT, (700, HORIZON[4] - LINE / 0.75, 700 + wide / 0.75, HORIZON[4] + (H - LINE) / 0.75), Image.BICUBIC)
            fade = Image.new('L', (wide, H), 255)
            for y in range(H):
                fade.paste(0 if y < 134 else min(255, int((y - 134) * 6)), (0, y, wide, y + 1))
            part = Image.composite(part, sky, fade)
        mask = Image.new('L', (wide, H), 255)
        if i:
            for x in range(MELT):
                mask.paste(int(255 * (x + 1) / MELT), (x, 0, x + 1, H))
        whole.paste(part, (i * W - (MELT if i else 0), 0), mask)
    whole.save(OUT / 'sea.jpg', quality=82, optimize=True, progressive=True)


def zones():
    for i in range(1, 8):
        box = (420, 40, 1420, 583) if i < 7 else (300, 190, 1560, 874)
        clean(i).crop(box).resize((560, 304), Image.LANCZOS).save(OUT / f'zones/{i}.jpg', quality=80, optimize=True)


def boats():
    ART = ROOT / 'concepts/boat-skins'
    for name, file, box in [('wayfarer', 'wider/A_broad_fold.png', (180, 110, 740, 530)), ('sakura', 'sakura_revamp/2_sakura_built.jpg', (100, 40, 860, 610)), ('indigo', 'vessels/2_indigo.png', (440, 350, 1240, 950)),
                            ('phoenix', 'vessels/3_phoenix_v2.png', (320, 170, 1280, 890)), ('crane', 'vessels/4_crane_v2.png', (300, 220, 1240, 925)), ('wanderer', 'vessels/6_drowned_wanderer.png', (320, 180, 1360, 960)),
                            ('nightblade', 'neon_racer/3_night_blade_in_game.jpg', (90, 50, 990, 550)),
                            ('wyrm', 'mythic_dragons/A_emperor.png', (980, 130, 1620, 590))]:
        im = Image.open(ART / file).convert('RGB').crop(box)
        im.resize((320, 240), Image.LANCZOS).save(OUT / f'boats/{name}.jpg', quality=82, optimize=True)


def cards():
    for art in sorted((ROOT / 'StarlitTides/Assets/_StarlitTides/Resources/CardArt').glob('*.jpg')):
        if not art.name.startswith('route_'):   # routes aren't cards a boat holds
            Image.open(art).convert('RGB').resize((128, 89), Image.LANCZOS).save(OUT / f'cards/{art.name}', quality=80, optimize=True)


MAKE = {'sea': sea, 'zones': zones, 'boats': boats, 'cards': cards}
for what in sys.argv[1:] or MAKE:
    MAKE[what]()
