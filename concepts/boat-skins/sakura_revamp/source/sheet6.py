# each rejected Sakura form beside the skin it copied, both from behind and in front
from PIL import Image, ImageDraw, ImageFont
import sys
S='/private/tmp/claude-501/s/537337507709/scratchpad/shots/'; F=lambda s:ImageFont.truetype('/System/Library/Fonts/Avenir.ttc',s); W,H=600,400; T=56
R=[(('wayfarer_3',"Wayfarer, Form III (in the game)"),('sakura_ship3_w','Sakura A, Blossom Ship')),(('indigo_3','Indigo, Form III (in the game)'),('sakura_fan3_w','Sakura B, Fan Sails')),(('indigo_3','Indigo, Form III (in the game)'),('sakura_blade3_w','Sakura C, Sword Hull'))]
s=Image.new('RGB',(4*(W+8)+32,3*(H+T+14)+8),(10,13,32)); g=ImageDraw.Draw(s)
for j,r in enumerate(R):
    for k,(i,t) in enumerate(r):
        x=8+k*(2*W+32); y=j*(H+T+14); g.text((x+8,y+10),t,font=F(34),fill=(255,226,236))
        for q,v in enumerate(('hero','rear')): s.paste(Image.open(f'{S}{i}_{v}.png').convert('RGB').resize((W,H),Image.LANCZOS),(x+q*(W+8),y+T))
s.save(sys.argv[1],quality=88)
