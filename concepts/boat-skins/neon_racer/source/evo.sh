S=/private/tmp/claude-501/s/537337507709/scratchpad; cd $S/sculpt && python3 -W ignore evo.py ${=1} || exit 1; cd $S
L=$(echo ${=1} | sed 's/[^ ]*/evo&/g;s/ /,/g'); t=$(date +%s)
FOX=$L /Applications/Unity/Hub/Editor/6000.6.11f1/Unity.app/Contents/MacOS/Unity -batchmode -quit -projectPath $S/unity -executeMethod StarlitTides.EditorTools.LacquerForge.Bake -logFile $S/shots/fox.txt; grep -E "error CS|\[WF\]|Exception" shots/fox.txt | sort -u | head; echo bake $(($(date +%s)-t))
zsh run.sh "" "" "sakura_${L//,/,sakura_}" | grep -E "took|size|ERR|DONE|error"
