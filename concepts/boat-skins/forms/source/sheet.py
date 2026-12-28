# Labelled sheets from the photo bot's shots:  python3 sheet.py <shots folder> <output folder> [wayfarer,wyrm,indigo]
import sys
from concurrent.futures import ThreadPoolExecutor
from PIL import Image,ImageDraw,ImageFont
S,O=sys.argv[1:3]
F=lambda n:ImageFont.truetype('/System/Library/Fonts/Supplemental/Georgia Bold.ttf',n)
BG,GOLD,INK=(12,17,38),(246,208,122),(226,232,246)
W,H,G=780,520,14
def shot(i,v):
    if v=='yard': return Image.open(f"{S}/ig/{i[7:] or 'base'}_1.png").convert('RGB').resize((W,H),Image.LANCZOS)
    im=Image.open(f'{S}/{i}_{v}.png').convert('RGB')
    if v=='game': im=im.crop((580,570,1345,1080))
    elif v in('hero','side','rear'): im=im.crop((120,110,1140,790)) if i!='wf_swan3' and not i.startswith('indigo') else im if i.startswith('indigo') else im.crop((60,50,1185,800))
    return im.resize((W,H),Image.LANCZOS)
def sheet(out,title,sub,cols,rows):   # rows: (label, note, [(id,view)])
    LW=330; w=LW+len(cols)*(W+G)+G; h=170+len(rows)*(H+G)+G
    o=Image.new('RGB',(w,h),BG); d=ImageDraw.Draw(o)
    d.text((30,20),title,font=F(52),fill=GOLD); d.text((32,88),sub,font=F(25),fill=INK)
    for k,c in enumerate(cols): d.text((LW+k*(W+G)+W/2,146),c,font=F(28),fill=GOLD,anchor='mm')
    for j,(l,n,cells) in enumerate(rows):
        y=170+j*(H+G); d.multiline_text((30,y+20),l,font=F(38),fill=GOLD,spacing=8); d.multiline_text((30,y+130),n,font=F(23),fill=INK,spacing=9)
        for k,(i,v) in enumerate(cells): o.paste(shot(i,v),(LW+k*(W+G),y))
    o.save(f'{O}/{out}.jpg',quality=90)
ROUND=int(sys.argv[4]) if len(sys.argv)>4 else 4   # 4th word: which Indigo round (1 wave koi fan, 2 silk gold, 3 prow canopy noren, 4 rim dress set)
ROUND2=ROUND==2; HV='yard' if ROUND==4 else 'hero'
SK={'wayfarer':('Wayfarer','wf_',[('swan','A  Swan','II: small paper\nwings and a tail\n\nIII: becomes a\nswan carrying the\nlantern'),('lotus','B  Lotus','II: blush petals\naround the hull\n\nIII: opens into a\nglowing lotus'),('fest','C  Lantern\nShip','II: a real sail and\nfour lanterns\n\nIII: two masts and\nstrings of lanterns')]),
    'wyrm':('Wyrm','wyrm_',[('gold','A  Imperial','II: cream mane and\nthe first gold plates\n\nIII: gold armour and\ngold-edged wings'),('storm','B  Storm','II: silver antlers,\nice-blue wings\n\nIII: near-black, four\nwings, crystal blades'),('moon','C  Moon','II: pale scales and\nrose wings\n\nIII: pearl, four wings,\nlong silk ribbons')]),
    'indigo':('Indigo Tide','indigo_',[('rim','J  Fan\nSilk','II: short silk on the\nback of the fan sail\n\nIII: a bigger fan and\ncurl, silk over the\nwhole fan'),('dress','K  Stern\nSilk','II: short silk over\nthe stern rail\n\nIII: a bigger curl,\ntwo layers of silk\nround the stern'),('set','L  Both','II: short silk over\nthe stern rail\n\nIII: a bigger fan and\ncurl, silk on the\nstern and the fan')] if ROUND==4 else [('prow','F  Silk\nShawl','II: a slimmer hull\nwith raised tips,\nshort silk on the\nfan sail\n\nIII: taller tips, two\nlayers of silk over\nthe fan'),('canopy','G  Silk\nCanopy','II: a small silk roof\non four thin posts\n\nIII: a larger roof in\ntwo tiers, with short\ntied curtains'),('noren','H  Curtain\nSail','II: short split silk\ncurtains for a sail,\none wave painted\nacross them\n\nIII: a second row\nin white silk')] if ROUND==3 else [('silk','D  Flowing\nSilk','II: the fan sail\'s silk\ncomes loose and\nstreams behind\n\nIII: two layers of\ndyed silk, open\nlike a cape'),('gold','E  Mended\nPorcelain','II: dipped in indigo\nglaze, cracks filled\nwith gold\n\nIII: all deep indigo\nand gold, a second\ncurl at the stern')] if ROUND2 else [('wave','A  Breaking\nWave','II: a small wave\nrises on one side\n\nIII: a great wave\ncurls over the deck'),('koi','B  Koi','II: scales, side\nfins and a tail\n\nIII: becomes a koi\nwith a sail for its\nback fin'),('fan','C  Peacock\nFans','II: a wide fan sail\nand a small one at\nthe stern\n\nIII: five fans, open\nlike a peacock')])}
if len(sys.argv)>3: SK={k:v for k,v in SK.items() if k in sys.argv[3].split(',')}
C3=['NOW  (Form I)','FORM II','FORM III']; jobs=[]
for base,(nm,pre,paths) in SK.items():
    jobs.append(((f'0_indigo_round{ROUND}' if base=='indigo' and ROUND>1 else f'0_{base}_all'),nm+(': two new ways to evolve' if base=='indigo' and ROUND2 else ': three ways to evolve'),('Pick one row. The first three pictures are in plain light, the last one is in the game.' if ROUND==4 and base=='indigo' else 'Pick one row. Every picture is taken inside the game.'),C3+(['FORM III from behind'] if base=='indigo' else []),[(l,n,[(base,HV),(f'{pre}{k}2',HV),(f'{pre}{k}3',HV)]+([(f'{pre}{k}3','rear')] if base=='indigo' else [])) for k,l,n in paths]))
    for k,l,n in paths:
        t=[base,f'{pre}{k}2',f'{pre}{k}3']; name=' '.join(l.split())
        jobs.append((f'{base}_{name.split()[0]}_{"_".join(name.split()[1:]).lower()}',f'{nm}  {name}','The same boat growing through its three forms.',C3,[(a,b,[(i,v) for i in t]) for a,b,v in(*((('In plain\nlight','the real colours,\nwithout the sunset','yard'),) if ROUND==4 else ()),('Front','','hero'),('Side','','side'),('Behind','','rear'),('While\nsailing',"the game's own\ncamera, zoomed in",'game'))]))
with ThreadPoolExecutor(4) as e: list(e.map(lambda j:sheet(*j),jobs))
