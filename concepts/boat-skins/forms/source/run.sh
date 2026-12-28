# usage: run.sh "<dragons to bake>" "<boats to bake>" "<prefab ids>"
S=/private/tmp/claude-501/s/537337507709/scratchpad; rm -f $S/shots/out.txt $S/shots/log.txt
[ -n "$2" ] && export WF_DESIGNS=$2 WF_CLASSIC=1
BAKE=$1 BOATS=$3 SHOT_DIR=$S/shots /Applications/Unity/Hub/Editor/6000.6.11f1/Unity.app/Contents/MacOS/Unity -batchmode -projectPath $S/unity -executeMethod BoatShot.Run -logFile $S/shots/log.txt & P=$!
n=0; while kill -0 $P 2>/dev/null; do sleep 1; n=$((n+1)); [ $n -gt 1100 ] && kill $P; grep -q "error CS" $S/shots/log.txt 2>/dev/null && [ $n -gt 60 ] && kill $P; done; echo "took $n s"
grep -E "error CS|\[DF\]|\[WF\]" $S/shots/log.txt | sort -u | head -30; cat $S/shots/out.txt; ls $S/shots
