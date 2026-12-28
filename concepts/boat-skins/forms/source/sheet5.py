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
C=['IN PLAIN LIGHT','SIDE','BEHIND','WHILE SAILING']; V=['plain','side','rear','game']
def shot(i,v,old=shot):
    if v=='plain': return Image.open(f"{S}/ig/{i[7:] or 'base'}_0.png").convert('RGB').crop((60,10,1140,730)).resize((W,H),Image.LANCZOS)
    return old(i,v)
P=[('indigo','NOW','the Indigo you\nhave today'),('indigo_parasol3','M  Parasol','the fan sail opened\nall the way round,\nwith short silk\non its edge'),('indigo_shell3','N  Nautilus','the bow curl grown\ninto a shell, with\nthe lantern hanging\nat its mouth'),('indigo_twin3','O  Twin\nHulls','two slim hulls and\none wide fan'),('indigo_claw3','P  Curl Sail','one tall sail that\nrolls over like the\nbow curl')]
sheet('0_indigo_round5','Indigo Tide: four new shapes','Each one is the final form (Form III). Same white and blue porcelain, painted waves and gold as the Indigo.',C,[(l,n,[(i,v) for v in V]) for i,l,n in P])
