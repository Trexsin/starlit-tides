#!/usr/bin/env python3
"""Little Star, the guide that shows the player where to go (UI/LittleStar.cs), baked to pictures.
Bodies point straight up and are turned in the game; faces lie over them and stay upright; the tail is drawn by the game.
One star radius is 96 px in a 448 px picture. Needs Google Chrome and Pillow.
Writes StarlitTides/Assets/_StarlitTides/Resources/LittleStar/*.png"""
import pathlib, subprocess, tempfile, uuid
from PIL import Image
ROOT = pathlib.Path(__file__).resolve().parents[2]
OUT = ROOT/"StarlitTides/Assets/_StarlitTides/Resources/LittleStar"
CHROME = "/Applications/Google Chrome.app/Contents/MacOS/Google Chrome"
NAMES = ["body_go", "body_rest", "body_hot_go", "body_hot", "face_go", "face_rest", "face_blink", "face_scared", "face_happy", "heart"]
JS = r"""
const T=Math.PI*2,S=448,r=96,c=document.querySelector('canvas'),g=c.getContext('2d'),ink='#3a2208',hot='#5a120c';
function sp(R,k,a,b,far){const P=[];for(let i=0;i<10;i++){const q=-T/4+i*T/10,d=i%2?R*k:R*(i==0?far:1);P.push([Math.cos(q)*d,Math.sin(q)*d])}
  const m=(p,q)=>[(p[0]+q[0])/2,(p[1]+q[1])/2];g.beginPath();g.moveTo(...m(P[9],P[0]));for(let i=0;i<10;i++){const n=P[(i+1)%10],e=m(P[i],n);g.arcTo(...P[i],...e,i%2?R*b:R*a);g.lineTo(...e)}g.closePath()}
const body=(red,far)=>()=>{sp(r*1.3,.6,.12,.3,far);const q=g.createRadialGradient(0,0,0,0,0,r*1.5);q.addColorStop(0,'#fffef2');q.addColorStop(.5,red?'#ffb090':'#ffe27a');q.addColorStop(1,red?'#f0452c':'#ffa81e');g.lineJoin='round';g.lineWidth=r*.1;g.strokeStyle='#fffbe6';g.stroke();g.fillStyle=q;g.fill()};
const oval=(x,y,a,b,f)=>{g.fillStyle=f;g.beginPath();g.ellipse(x,y,a,b,0,0,T);g.fill()};
const bead=(x,y,w,h,f)=>{oval(x,y,w,h,f);oval(x-w*.28,y-h*.4,w*.4,w*.4,'#fff');oval(x+w*.35,y+h*.42,w*.18,w*.18,'rgba(255,255,255,.85)')};
const shut=(x,y,R,w,f)=>{g.lineCap='round';g.lineWidth=w;g.strokeStyle=f;g.beginPath();g.arc(x,y+R*.5,R,Math.PI+.35,T-.35);g.stroke()};
const mouth=(y,w)=>{g.fillStyle='#7a2416';g.beginPath();g.moveTo(-w,y);g.quadraticCurveTo(0,y+w*.3,w,y);g.quadraticCurveTo(w*.8,y+w*1.5,0,y+w*1.5);g.quadraticCurveTo(-w*.8,y+w*1.5,-w,y);g.fill();oval(0,y+w*1.12,w*.45,w*.28,'#ff8a86')};
const eyes=f=>{for(const s of[-1,1])bead(s*r*.25,-r*.03,r*.115,r*.19,f)},shuts=()=>{for(const s of[-1,1])shut(s*r*.25,-r*.04,r*.13,r*.085,ink)};
const D=[body(0,1.5),body(0,1.12),body(1,1.5),body(1,1.12),()=>{eyes(ink);mouth(r*.23,r*.13)},()=>{eyes(ink);mouth(r*.21,r*.11)},()=>{shuts();mouth(r*.23,r*.13)},
 ()=>{eyes(hot);oval(0,r*.34,r*.065,r*.081,hot);for(const k of[-1,1]){g.lineCap='round';g.lineWidth=r*.06;g.strokeStyle=hot;g.beginPath();g.moveTo(k*r*.36,-r*.3);g.lineTo(k*r*.184,-r*.3825);g.stroke()}},()=>{shuts();mouth(r*.21,r*.14)},
 ()=>{const s=r*1.15;g.fillStyle='#fff';g.beginPath();g.moveTo(0,s);g.bezierCurveTo(-s*1.6,-s*.2,-s*.7,-s*1.2,0,-s*.35);g.bezierCurveTo(s*.7,-s*1.2,s*1.6,-s*.2,0,s);g.fill()}];
D.forEach((f,i)=>{g.save();g.translate(S*(i+.5),S/2);f();g.restore()});
"""
w = 448*len(NAMES)
with tempfile.TemporaryDirectory() as t:
    p = pathlib.Path(t)/"a.html"
    p.write_text(f'<!doctype html><style>body{{margin:0;background:transparent}}canvas{{display:block}}</style><canvas width={w} height=448></canvas><script>{JS}</script>')
    subprocess.run([CHROME, "--headless=new", "--hide-scrollbars", f"--user-data-dir={t}/u", f"--window-size={w},448", "--force-device-scale-factor=1", "--default-background-color=00000000", f"--screenshot={t}/s.png", p.as_uri()], check=True, capture_output=True, timeout=120)
    im = Image.open(f"{t}/s.png").convert("RGBA")
    assert im.getpixel((2, 2))[3] == 0, "the background is not clear"
    OUT.mkdir(parents=True, exist_ok=True)
    meta = (OUT.parent/"HarbourIcons/pearl.png.meta").read_text()
    for i, n in enumerate(NAMES):
        im.crop((448*i, 0, 448*(i+1), 448)).save(OUT/f"{n}.png")
        m = OUT/f"{n}.png.meta"
        if not m.exists():
            m.write_text("\n".join("guid: "+uuid.uuid4().hex if l.startswith("guid: ") else l.replace("enableMipMap: 0", "enableMipMap: 1") for l in meta.split("\n")))
print("done")
