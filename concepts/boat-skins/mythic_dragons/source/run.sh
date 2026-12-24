# usage: run.sh "<bake list or empty>" "<prefab ids>"
S=/private/tmp/claude-501/s/750791504193/scratchpad; rm -f $S/shots/out.txt
BAKE=$1 BOATS=$2 SHOT_DIR=$S/shots /Applications/Unity/Hub/Editor/6000.6.11f1/Unity.app/Contents/MacOS/Unity -batchmode -projectPath $S/unity -executeMethod BoatShot.Run -logFile $S/shots/log.txt & P=$!
n=0; while kill -0 $P 2>/dev/null; do sleep 1; n=$((n+1)); [ $n -gt 400 ] && kill $P; grep -q "error CS" $S/shots/log.txt 2>/dev/null && [ $n -gt 40 ] && kill $P; done; echo "took $n s"
grep -E "error CS|\[DF\]" $S/shots/log.txt | sort -u | head -20; cat $S/shots/out.txt; ls $S/shots
