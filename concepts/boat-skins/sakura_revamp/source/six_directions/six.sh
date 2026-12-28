S=/private/tmp/claude-501/s/537337507709/scratchpad; cd $S/sculpt && python3 -W ignore six.py ${=1} || exit 1; cd $S
L=$(echo ${=1:-origami oni castle racer taiko cloud} | sed 's/[^ ]*/opt&/g;s/ /,/g')
FOX=$L /Applications/Unity/Hub/Editor/6000.6.11f1/Unity.app/Contents/MacOS/Unity -batchmode -quit -projectPath $S/unity -executeMethod StarlitTides.EditorTools.LacquerForge.Bake -logFile $S/shots/fox.txt; grep -E "error CS|\[WF\]|Exception" shots/fox.txt | sort -u | head
grep -q "baked sakura_opt" shots/fox.txt || exit 1
zsh run.sh "" "" "sakura_${L//,/,sakura_}" | grep -E "took|size|ERR|DONE|error"
python3 sakura/sheet21.py shots/six.jpg
