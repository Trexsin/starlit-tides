from PIL import Image,ImageDraw,ImageFont
S='shots/'; F=lambda s:ImageFont.truetype('/System/Library/Fonts/Avenir.ttc',s); W,H=800,533
R=[('wing','A   Black Wing'),('halo','B   Halo'),('four','C   Four Blades')]
s=Image.new('RGB',(3*(W+10)+10+0,3*(2*H+140)+10),(10,13,32)); g=ImageDraw.Draw(s)
for j,(i,t) in enumerate(R):
    y=j*(2*H+140); g.text((18,y+12),t,font=F(46),fill=(255,236,244)); y+=76
    for r,n in enumerate((2,3)):
        for q,v in enumerate(('hero','rear','side')):
            s.paste(Image.open(f'{S}sakura_evo{i}{n}_{v}.png').convert('RGB').resize((W,H),Image.LANCZOS),(10+q*(W+10),y+r*(H+10)))
        g.rectangle([10,y+r*(H+10),160,y+r*(H+10)+46],fill=(10,13,32)); g.text((22,y+r*(H+10)+3),'Form '+'II'+'I'*r,font=F(30),fill=(90,235,255))
        m=Image.open(f'{S}sakura_evo{i}{n}_game.png').convert('RGB').crop((660,520,1260,1034)).resize((230,197),Image.LANCZOS); X=10+3*(W+10)-10; Y=y+r*(H+10)+H; s.paste(m,(X-232,Y-199)); g.rectangle([X-233,Y-200,X-2,Y-2],outline=(150,166,214),width=2)
s.save('shots/evofinal.jpg',quality=88)
