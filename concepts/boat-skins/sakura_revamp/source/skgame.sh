# bake + plain pictures, then the game's own pictures
S=/private/tmp/claude-501/s/537337507709/scratchpad; cd $S; zsh sk.sh $1; ids=$(echo $1 | sed 's/^/sakura_/;s/,/,sakura_/g'); zsh run.sh "" "" "$ids" | grep -E "took|size|ERR|DONE|error"
python3 - $1 <<'P'
import sys
from PIL import Image
S='/private/tmp/claude-501/s/537337507709/scratchpad/shots/'; n=sys.argv[1].split(','); s=Image.new('RGB',(2000,len(n)*333))
for j,x in enumerate(n):
    for i,v in enumerate(('hero','side','rear','top')): s.paste(Image.open(f'{S}sakura_{x}_{v}.png').convert('RGB').resize((500,333)),(i*500,j*333))
s.save(S+'skg.png')
P
