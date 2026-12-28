# the fox beside every skin's strongest form, all from behind
from PIL import Image, ImageDraw, ImageFont
import sys
S='/private/tmp/claude-501/s/537337507709/scratchpad/shots/'; F=ImageFont.truetype('/System/Library/Fonts/Avenir.ttc',30); W,H=600,400
I=[('sakura_lacquer2','NEW  Sakura, Form II'),('sakura_lacquer3','NEW  Sakura, Form III'),('sakura_fox3','White fox (future skin)'),('wayfarer_3','Wayfarer, Form III'),('indigo_3','Indigo, Form III'),('phoenix','Phoenix'),('crane','Crane'),('wyrm_3','Wyrm, Form III')]
s=Image.new('RGB',(4*(W+8)+8,2*(H+58)),(10,13,32)); g=ImageDraw.Draw(s)
for j,(i,t) in enumerate(I): x=8+j%4*(W+8); y=j//4*(H+58); g.text((x+6,y+10),t,font=F,fill=(255,170,200) if j<2 else (215,222,245)); s.paste(Image.open(f'{S}{i}_rear.png').convert('RGB').resize((W,H),Image.LANCZOS),(x,y+52))
s.save(sys.argv[1],quality=88)
