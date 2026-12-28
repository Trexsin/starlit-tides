from PIL import Image, ImageDraw, ImageFont
import sys
S='/private/tmp/claude-501/s/537337507709/scratchpad/shots/'; F=lambda s:ImageFont.truetype('/System/Library/Fonts/Avenir.ttc',s); W,H,T=930,620,64
I=[('origami','1   Paper Boat'),('oni','2   Kabuki Demon'),('castle','3   Floating Castle'),('racer','4   Neon Racer'),('taiko','5   Festival Drum'),('cloud','6   Cloud Chariot')]
s=Image.new('RGB',(3*(W+8)+8,2*(H+T+14)),(10,13,32)); g=ImageDraw.Draw(s)
for j,(i,t) in enumerate(I):
    x,y=8+j%3*(W+8),j//3*(H+T+14); g.text((x+10,y+10),t,font=F(38),fill=(255,236,240)); im=lambda v:Image.open(f'{S}sakura_opt{i}_{v}.png').convert('RGB'); s.paste(im('hero').resize((W,H),Image.LANCZOS),(x,y+T)); r=im('rear'); w,h=r.size; m=r.crop((int(w*.16),int(h*.10),int(w*.84),int(h*.90))).resize((330,258),Image.LANCZOS); s.paste(m,(x+W-332,y+T+H-260)); g.rectangle([x+W-333,y+T+H-261,x+W-2,y+T+H-2],outline=(170,184,226),width=2)
s.save(sys.argv[1],quality=90)
