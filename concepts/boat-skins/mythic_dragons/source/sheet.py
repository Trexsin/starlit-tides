import sys
from PIL import Image,ImageDraw,ImageFont
D=sys.argv[1]; f=lambda z:ImageFont.truetype('/System/Library/Fonts/Supplemental/Georgia Bold.ttf',z)
def lab(im,xy,t,z=40): d=ImageDraw.Draw(im); d.text(xy,t,font=f(z),fill='white',stroke_width=3,stroke_fill=(10,14,40))
N=[('emperor','A  Sapphire Emperor'),('tyrant','B  Amethyst Tyrant'),('leviathan','C  Pearl Leviathan')]
for k,(s,t) in enumerate(N):
    im=Image.new('RGB',(1800,1800))
    for i,n in enumerate(['face','hero','rear','side']): im.paste(Image.open(f'shots/dragon_{s}_{n}.png').resize((900,600),3),((i%2)*900,(i//2)*600))
    g=Image.open(f'shots/dragon_{s}_game.png'); im.paste(g.crop((510,680,1410,980)).resize((1800,600),3),(0,1200)); lab(im,(28,22),t); lab(im,(28,1222),'while sailing (zoomed in)',28); im.save(f'{D}/{t[0]}_{s}.png')
o=Image.new('RGB',(1800,1240)); old=Image.open('shots/wyrm_hero.png')
o.paste(old.crop((270,110,810,490)).resize((900,620),3),(0,0)); lab(o,(24,18),'Now (in the game)')
for (s,t),p in zip(N,((900,0),(0,620),(900,620))): o.paste(Image.open(f'shots/dragon_{s}_hero.png').crop((250,130,950,612)).resize((900,620),3),p); lab(o,(p[0]+24,p[1]+18),t)
o.save(f'{D}/0_all.png')
