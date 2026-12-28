# The labelled overview: each design from the front, from behind, and as the sailing camera sees it.
import sys
from PIL import Image, ImageDraw, ImageFont
S,out=sys.argv[1:3]; D=[('tree','A  Old Cherry Tree'),('sail','B  Petal Sail'),('petal','C  Fallen Petal'),('house','D  Blossom House'),('parasol','E  Parasol Basket')]
F=lambda s:ImageFont.truetype('/System/Library/Fonts/Avenir.ttc',s)
W,H=840,560; s=Image.new('RGB',(2*W+560+40,70+len(D)*(H+66)),(10,13,32)); g=ImageDraw.Draw(s)
for x,t in ((20,'From the front'),(W+30,'From behind'),(2*W+40,'While sailing')): g.text((x,20),t,font=F(28),fill=(150,166,214))
for j,(n,t) in enumerate(D):
    y=70+j*(H+66); s.paste(Image.open(f'{S}/sakura_{n}_hero.png').convert('RGB').resize((W,H),Image.LANCZOS),(10,y)); s.paste(Image.open(f'{S}/sakura_{n}_rear.png').convert('RGB').resize((W,H),Image.LANCZOS),(W+20,y))
    im=Image.open(f'{S}/sakura_{n}_game.png').convert('RGB'); s.paste(im.crop((960-290,820-290,960+290,820+260)).resize((560,H),Image.LANCZOS) if 0 else im.crop((680,520,1240,1080)).resize((560,H)),(2*W+30,y)); g.text((22,y+H+10),t,font=F(38),fill=(255,226,236))
s.save(out,quality=90)
