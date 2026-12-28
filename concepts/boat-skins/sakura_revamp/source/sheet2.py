# 16 boats: a row for each idea, a column for each colour; front above, behind below with the sailing view in its corner
from PIL import Image, ImageDraw, ImageFont
S='/private/tmp/claude-501/s/537337507709/scratchpad/shots/'; F=lambda s:ImageFont.truetype('/System/Library/Fonts/Avenir.ttc',s); W,H=720,480; T=64
I=[('drift','Sleek boat, falling petals'),('inlay','Blossom in the hull'),('silk','Silk blossom sails'),('bower','The old idea, done properly')]; C=[('w','White and soft pink'),('d','Dark wood and pink'),('r','Deep rose and gold'),('n','Night blossom')]
s=Image.new('RGB',(4*(W+10)+10,64+4*(2*H+T+24)),(10,13,32)); g=ImageDraw.Draw(s); n=0
for k,(c,t) in enumerate(C): g.text((22+k*(W+10),14),t,font=F(32),fill=(160,176,222))
for j,(i,t) in enumerate(I):
    y=64+j*(2*H+T+24); g.text((22,y+6),t,font=F(42),fill=(255,226,236))
    for k,(c,_) in enumerate(C):
        n+=1; x=10+k*(W+10); im=lambda v:Image.open(f'{S}sakura_{i}_{c}_{v}.png').convert('RGB')
        s.paste(im('hero').crop((90,60,1110,740)).resize((W,H),Image.LANCZOS),(x,y+T)); s.paste(im('rear').crop((90,60,1110,740)).resize((W,H),Image.LANCZOS),(x,y+T+H+4)); q=im('game').crop((680,560,1240,1050)).resize((206,180),Image.LANCZOS); s.paste(q,(x+W-210,y+T+2*H-180)); g.rectangle([x+W-211,y+T+2*H-181,x+W-4,y+T+2*H],outline=(150,166,214),width=2)
        g.ellipse([x+10,y+T+10,x+74,y+T+74],fill=(10,13,32)); g.text((x+42,y+T+42),str(n),font=F(38),fill=(255,255,255),anchor='mm')
s.save(S+'sheet2.jpg',quality=88)
