S=/private/tmp/claude-501/s/537337507709/scratchpad; mkdir -p $S/shots/sk
SK=$1 SHOT_DIR=$S/shots/sk /Applications/Unity/Hub/Editor/6000.6.11f1/Unity.app/Contents/MacOS/Unity -batchmode -quit -projectPath $S/unity -executeMethod IgShot.Run -logFile $S/shots/sk/log.txt; grep -E "error CS|\[WF\]|Exception|Assertion" $S/shots/sk/log.txt | sort -u | head -20
cd $S/shots/sk; python3 - $1 <<'P'
import sys
from PIL import Image
n=sys.argv[1].split(','); s=Image.new('RGB',(4*500,len(n)*333))
for j,x in enumerate(n):
    for i in range(4): s.paste(Image.open(f'{x}_{i}.png').resize((500,333)),(i*500,j*333))
s.save('sk.png')
P
