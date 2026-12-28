# sk2.sh "<idea_colour,...>" : bake, then the game's pictures
S=/private/tmp/claude-501/s/537337507709/scratchpad; cd $S; mkdir -p shots/sk; [ -z "$NOBAKE" ] && { SK=$1 /Applications/Unity/Hub/Editor/6000.6.11f1/Unity.app/Contents/MacOS/Unity -batchmode -quit -projectPath $S/unity -executeMethod StarlitTides.EditorTools.WayfarerForge.BakeSakura -logFile $S/shots/sk/log.txt; grep -E "error CS|\[WF\]|Exception|Assertion" shots/sk/log.txt | sort -u | head -30; grep -q "error CS" shots/sk/log.txt && exit 1; }
ids=$(echo $1 | sed 's/^/sakura_/;s/,/,sakura_/g'); zsh run.sh "" "" "$ids" | grep -E "took|size|ERR|DONE|error"
python3 - $1 <<'Q'
import sys
from PIL import Image
S='/private/tmp/claude-501/s/537337507709/scratchpad/shots/'; n=sys.argv[1].split(','); s=Image.new('RGB',(2000,len(n)*333))
for j,x in enumerate(n):
    for i,v in enumerate(('hero','side','rear','top')): s.paste(Image.open(f'{S}sakura_{x}_{v}.png').convert('RGB').resize((500,333)),(i*500,j*333))
s.save(S+'skg.png')
Q
