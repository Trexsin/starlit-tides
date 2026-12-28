S=/private/tmp/claude-501/s/537337507709/scratchpad; mkdir -p $S/shots/n; rm -f $S/shots/n/*(N)
BAKE=$1 SHOT_DIR=$S/shots/n /Applications/Unity/Hub/Editor/6000.6.11f1/Unity.app/Contents/MacOS/Unity -batchmode -projectPath $S/unity -executeMethod NightShot.Run -logFile $S/shots/n/log.txt & P=$!
n=0; while kill -0 $P 2>/dev/null; do sleep 1; n=$((n+1)); [ $n -gt 75 ] && kill $P; grep -q "error CS" $S/shots/n/log.txt 2>/dev/null && [ $n -gt 15 ] && kill $P; done; echo "took $n s"
grep -E "error CS|Shader error|\[WF\]" $S/shots/n/log.txt | sort -u | head; cat $S/shots/n/night.txt; ls $S/shots/n
