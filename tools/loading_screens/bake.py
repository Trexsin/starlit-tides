#!/usr/bin/env python3
"""Paints the loading screens' picture layers for the game.

The designs live in concepts/loading-screens/index.html (open it to see them move). This runs that
page in headless Chrome with bake.js added, which paints every layer once, then packs each screen's
sprites into one atlas:

    Resources/LoadingArt/<screen>.png    the atlas, with <screen>.txt naming where each sprite is
    Resources/LoadingArt/<name>.jpg/png  full-screen pictures

    python3 tools/loading_screens/bake.py       (needs Pillow, Google Chrome and a network for the fonts)

UI/LoadingArt.cs puts the layers together and moves them.
"""
import base64, io, json, pathlib, re, subprocess, sys, tempfile
from PIL import Image

ROOT = pathlib.Path(__file__).resolve().parents[2]
PAGE = ROOT / "concepts/loading-screens/index.html"
OUT = ROOT / "StarlitTides/Assets/_StarlitTides/Resources/LoadingArt"
CHROME = "/Applications/Google Chrome.app/Contents/MacOS/Google Chrome"


def swap(text, old, new):
    if text.count(old) != 1:
        sys.exit(f"bake.py: the page changed, can't find once: {old[:70]}")
    return text.replace(old, new)


def page():
    s = PAGE.read_text()
    s = swap(s, "const $=i=>", "let NOGLOW=false,PART='body',PAPERSHADE=a=>a;\nlet $=i=>")   # the bake paints on other canvases
    s = swap(s, "const glow=(x,y,r,rgb,a)=>{if(a<=0)return;", "const glow=(x,y,r,rgb,a)=>{if(a<=0||NOGLOW)return;")
    s = swap(s, "g.shadowColor=`rgba(12,2,36,${a})`", "g.shadowColor=`rgba(12,2,36,${PAPERSHADE(a)})`")
    # the whale in parts, held still
    s = swap(s, "Math.sin(T*.9+ph-s*2.4)", "0")
    s = swap(s, "const sw=Math.sin(T*.9+ph-2.4)*.16;" if "const sw=" in s else "sw=Math.sin(T*.9+ph-2.4)*.16;", "sw=0;")
    s = swap(s, "g.rotate(ang+Math.sin(T*.8+ph)*.09)", "g.rotate(ang)")
    s = swap(s, "tw=.75+.25*Math.sin(T*2.2+k*1.7);", "tw=1;")
    s = swap(s, " // far fin\n", " if(PART=='body'){\n")
    s = swap(s, " // lights, tail to head\n", " }if(PART=='lights'){\n")
    s = swap(s, " // eye\n", " }if(PART=='shut'||PART=='open'){\n")
    s = swap(s, ",.9*op)}\n g.restore()}", ",.9*op)}\n }g.restore()}")
    # no preview: bake once the fonts are in
    start = s.index("const tabs=$('tabs')")
    end = s.index("}\n</script></body>")
    bake = pathlib.Path(__file__).with_name("bake.js").read_text()
    return s[:start] + "Promise.all(['500 40px Cinzel'].map(f=>document.fonts.load(f))).then(()=>{\n" + bake + "\n});\n" + s[end:]


def pack(sprites, width=2048, gap=4):
    """Shelves, tallest first."""
    x = y = shelf = 0
    spots = {}
    for s in sorted(sprites, key=lambda s: -s["h"]):
        if x + s["w"] > width:
            x, y, shelf = 0, y + shelf + gap, 0
        spots[s["name"]] = (x, y)
        x += s["w"] + gap
        shelf = max(shelf, s["h"])
    return spots, (width, (y + shelf + 3) // 4 * 4)


def main():
    with tempfile.TemporaryDirectory() as tmp:
        html = pathlib.Path(tmp) / "bake.html"
        html.write_text(page())
        run = subprocess.run([CHROME, "--headless=new", f"--user-data-dir={tmp}/chrome", "--enable-unsafe-swiftshader", "--virtual-time-budget=20000",
                              "--enable-logging=stderr", "--dump-dom", html.as_uri()], capture_output=True, text=True, timeout=240)
    found = re.search(r'<pre id="baked">(.*?)</pre>', run.stdout, re.S)
    if not found:
        sys.exit("bake.py: nothing was painted\n" + "\n".join(l for l in run.stderr.splitlines() if "CONSOLE" in l))
    layers = json.loads(found.group(1).replace("&amp;", "&").replace("&lt;", "<").replace("&gt;", ">"))
    OUT.mkdir(parents=True, exist_ok=True)
    for l in layers:
        data = base64.b64decode(l["url"].split(",", 1)[1])
        if not l["set"]:
            (OUT / (l["name"] + (".jpg" if "jpeg" in l["url"][:24] else ".png"))).write_bytes(data)
            print(f'{l["name"]}: {l["w"]}x{l["h"]}')
        l["image"] = Image.open(io.BytesIO(data)).convert("RGBA")
    for name in dict.fromkeys(l["set"] for l in layers if l["set"]):
        sprites = [l for l in layers if l["set"] == name]
        spots, size = pack(sprites)
        atlas = Image.new("RGBA", size)
        lines = [f"{size[0]} {size[1]}"]
        for s in sprites:
            x, y = spots[s["name"]]
            atlas.paste(s["image"], (x, y))
            lines.append(" ".join([s["name"]] + [str(v) for v in (x, y, s["w"], s["h"])] + [f"{v:g}" for v in s["box"]]))
        atlas.save(OUT / f"{name}.png", optimize=True)
        (OUT / f"{name}.txt").write_text("\n".join(lines) + "\n")
        print(f"{name}: {len(sprites)} sprites, {size[0]}x{size[1]}")


main()
