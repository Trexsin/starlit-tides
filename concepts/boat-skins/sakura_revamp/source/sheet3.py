# Form II and III of each idea: front, behind, and the sailing view in the corner
from PIL import Image, ImageDraw, ImageFont
import sys
S='/private/tmp/claude-501/s/537337507709/scratchpad/shots/'; F=lambda s:ImageFont.truetype('/System/Library/Fonts/Avenir.ttc',s); W,H=690,460; T=66
I=[('weep','A   Weeping Cherry'),('garden','B   Floating Garden'),('bough','C   Long Bough')]
s=Image.new('RGB',(4*(W+8)+32,60+3*(H+T+22)),(10,13,32)); g=ImageDraw.Draw(s)
for k,t in enumerate(('Form II','Form III')): g.text((20+k*(2*W+32),14),t,font=F(34),fill=(160,176,222))
for j,(i,t) in enumerate(I):
    y=60+j*(H+T+22); g.text((20,y+6),t,font=F(42),fill=(255,226,236))
    for k,f in enumerate('23'):
        x=8+k*(2*W+32); im=lambda v:Image.open(f'{S}sakura_{i}{f}_w_{v}.png').convert('RGB')
        for q,v in enumerate(('hero','rear')): s.paste(im(v).crop((75,50,1125,750)).resize((W,H),Image.LANCZOS),(x+q*(W+8),y+T))
        m=im('game').crop((660,520,1260,1045)).resize((206,180),Image.LANCZOS); X=x+2*W+8; s.paste(m,(X-208,y+T+H-182)); g.rectangle([X-209,y+T+H-183,X-2,y+T+H-2],outline=(150,166,214),width=2)
s.save(sys.argv[1],quality=89)
