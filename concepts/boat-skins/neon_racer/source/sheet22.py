from PIL import Image, ImageDraw, ImageFont
import sys
S='/private/tmp/claude-501/s/537337507709/scratchpad/shots/'; F=lambda s:ImageFont.truetype('/System/Library/Fonts/Avenir.ttc',s); W,H,T=930,620,64
I=[('blade','A   Night Blade'),('bike','B   Street Bike'),('shard','C   Ghost Unit')]
s=Image.new('RGB',(3*(W+8)+8,3*(H+T+12)),(10,13,32)); g=ImageDraw.Draw(s)
for j,(i,t) in enumerate(I):
    y=j*(H+T+12); g.text((18,y+10),t,font=F(38),fill=(255,236,244)); im=lambda v:Image.open(f'{S}sakura_neon{i}_{v}.png').convert('RGB')
    for q,v in enumerate(('hero','rear','side')): s.paste(im(v).resize((W,H),Image.LANCZOS),(8+q*(W+8),y+T))
    m=im('game').crop((610,480,1310,1080)).resize((280,240),Image.LANCZOS); X=8+2*(W+8)-8; s.paste(m,(X-282,y+T+H-242)); g.rectangle([X-283,y+T+H-243,X-2,y+T+H-2],outline=(150,166,214),width=2)
s.save(sys.argv[1],quality=90)
