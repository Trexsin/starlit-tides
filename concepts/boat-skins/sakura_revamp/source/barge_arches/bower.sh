S=/private/tmp/claude-501/s/537337507709/scratchpad; cd $S/sculpt && python3 bower.py || exit 1; cd $S
FOX=bower2,bower3 /Applications/Unity/Hub/Editor/6000.6.11f1/Unity.app/Contents/MacOS/Unity -batchmode -quit -projectPath $S/unity -executeMethod StarlitTides.EditorTools.FoxForge.Bake -logFile $S/shots/fox.txt; grep -E "error CS|\[WF\]|Exception" shots/fox.txt | sort -u | head
grep -q "baked sakura_bower3" shots/fox.txt || exit 1
zsh run.sh "" "" "sakura_bower2,sakura_bower3" | grep -E "took|size|ERR|DONE|error"
python3 sakura/sheet17.py shots/bower.jpg
