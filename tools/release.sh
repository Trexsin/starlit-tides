#!/bin/bash
# release.sh: builds a new version for Mac, Windows and Android and publishes it.
# Every installed game that has the updater then gets it by itself (Scripts/Online/Updater.cs).
#
#   tools/release.sh 0.3.0 "What is new, in a line or two"
#   tools/release.sh 0.3.0 --dry-run     builds, packs and signs, but publishes nothing
#
# Close Unity first: it can't build a project that is open. The build takes whatever is in the
# project folder right now, committed or not.
#
# Two files on this computer decide who can update the game. Keep a copy of both somewhere safe:
#   ~/.starlit-tides/update_key.pem   signs latest.json (Mac, Windows and Android)
#   ~/.android/debug.keystore         signs the Android app
# Without them no installed game accepts another update. They must never go into git.

set -euo pipefail

fail() { echo "release: $*" >&2; exit 1; }

VERSION=${1:-}
[[ $VERSION =~ ^[0-9]+\.[0-9]{1,2}\.[0-9]{1,2}$ ]] || fail "give a version such as 0.3.0"
shift
DRY=0 NOTES=""
for arg in "$@"; do
    if [ "$arg" = "--dry-run" ]; then DRY=1; else NOTES=$arg; fi
done

ROOT=$(cd "$(dirname "$0")/.." && pwd)
PROJECT="$ROOT/StarlitTides"
SETTINGS="$PROJECT/ProjectSettings/ProjectSettings.asset"
UPDATER="$PROJECT/Assets/_StarlitTides/Scripts/Online/Updater.cs"
OUT="$PROJECT/Builds/Release/$VERSION"
REPO=Trexsin/starlit-tides
KEY="$HOME/.starlit-tides/update_key.pem"
ANDROID_KEY="$HOME/.android/debug.keystore"
UNITY_VERSION=$(sed -n 's/^m_EditorVersion: //p' "$PROJECT/ProjectSettings/ProjectVersion.txt")
UNITY="/Applications/Unity/Hub/Editor/$UNITY_VERSION/Unity.app/Contents/MacOS/Unity"

# ---------------------------------------------------------------- checks, before anything slow

number() { local IFS=.; set -- $1; echo $((10#$1 * 10000 + 10#$2 * 100 + 10#$3)); }

[ -x "$UNITY" ] || fail "Unity $UNITY_VERSION isn't installed"
[ -f "$KEY" ] || fail "the signing key is missing: $KEY"
[ -f "$ANDROID_KEY" ] || fail "the Android key is missing: $ANDROID_KEY"
# The game only trusts the key whose public half is in Updater.cs.
PUBLIC=$(openssl rsa -in "$KEY" -noout -modulus | sed 's/Modulus=//' | xxd -r -p | base64 | tr -d '\n')
grep -qF "$PUBLIC" "$UPDATER" || fail "$KEY isn't the key in Updater.cs: installed games would refuse this version"
if pgrep -f "Unity.app/Contents/MacOS/Unity.*$PROJECT" >/dev/null; then fail "close Unity first"; fi
if [ $DRY = 0 ]; then
    gh auth status >/dev/null 2>&1 || fail "sign in to GitHub first: gh auth login"
    NEWEST=$(gh release view --repo $REPO --json tagName --jq .tagName)
    NEWEST=${NEWEST#v}
    [ "$(number "$VERSION")" -gt "$(number "$NEWEST")" ] || fail "$VERSION has to be higher than the released $NEWEST"
fi

# ---------------------------------------------------------------- build

BEFORE=$(mktemp)
cp "$SETTINGS" "$BEFORE"
DONE=0
# A dry run or a failed build leaves the project's settings as they were.
finish() { if [ $DONE = 0 ]; then cp "$BEFORE" "$SETTINGS"; fi; rm -f "$BEFORE"; }
trap finish EXIT

# Android only installs a build over another if this number went up.
CODE=$(number "$VERSION")
sed -i '' -e "s/^  bundleVersion: .*/  bundleVersion: $VERSION/" -e "s/^  AndroidBundleVersionCode: .*/  AndroidBundleVersionCode: $CODE/" "$SETTINGS"

rm -rf "$OUT"
mkdir -p "$OUT"
build() {   # name, Unity target, GameBuilder method, what it makes
    echo "Building for $1..."
    rm -rf "${4:?}"
    "$UNITY" -batchmode -quit -projectPath "$PROJECT" -buildTarget "$2" \
        -executeMethod "StarlitTides.EditorTools.GameBuilder.$3" -logFile "$OUT/$1.log" || fail "the $1 build failed: see $OUT/$1.log"
    grep -q "\[Starlit Tides\] Build succeeded" "$OUT/$1.log" && [ -e "$4" ] || fail "the $1 build failed: see $OUT/$1.log"
}
# The Mac goes last, so Unity opens on the Mac platform again afterwards.
build Android Android BuildAndroid "$PROJECT/Builds/Android/StarlitTides.apk"
build Windows Win64 BuildWindows "$PROJECT/Builds/Windows"
build macOS OSXUniversal BuildMac "$PROJECT/Builds/macOS/StarlitTides.app"

# ---------------------------------------------------------------- pack and sign

echo "Packing..."
cp "$PROJECT/Builds/Android/StarlitTides.apk" "$OUT/StarlitTides-Android.apk"
ditto -c -k --norsrc --noextattr --keepParent "$PROJECT/Builds/macOS/StarlitTides.app" "$OUT/StarlitTides-macOS.zip"
STAGE=$(mktemp -d)
mkdir "$STAGE/StarlitTides"
rsync -a --exclude '*_BackUpThisFolder_ButDontShipItWithYourGame' --exclude '*_BurstDebugInformation_DoNotShip' --exclude .DS_Store \
    "$PROJECT/Builds/Windows/" "$STAGE/StarlitTides/"
ditto -c -k --norsrc --noextattr --keepParent "$STAGE/StarlitTides" "$OUT/StarlitTides-Windows.zip"
rm -rf "$STAGE"

package() {   # name in latest.json, file
    printf '"%s":{"url":"https://github.com/%s/releases/download/v%s/%s","sha256":"%s","size":%s}' \
        "$1" "$REPO" "$VERSION" "$2" "$(shasum -a 256 "$OUT/$2" | cut -d' ' -f1)" "$(stat -f %z "$OUT/$2")"
}
printf '{"version":"%s",%s,%s,%s}' "$VERSION" "$(package mac StarlitTides-macOS.zip)" \
    "$(package windows StarlitTides-Windows.zip)" "$(package android StarlitTides-Android.apk)" > "$OUT/data.json"
printf '{"data":"%s","sig":"%s"}\n' "$(base64 < "$OUT/data.json" | tr -d '\n')" \
    "$(openssl dgst -sha256 -sign "$KEY" "$OUT/data.json" | base64 | tr -d '\n')" > "$OUT/latest.json"

cat > "$OUT/notes.md" <<NOTES
${NOTES:-Version $VERSION.}

If you already have a version with automatic updates, you don't need to download anything: the game does it by itself.

**Windows 10/11 (64-bit):** download \`StarlitTides-Windows.zip\`, unzip it and run \`StarlitTides.exe\`. If SmartScreen warns about an unknown app, click *More info*, then *Run anyway*.

**macOS 12+ (Apple Silicon or Intel):** download \`StarlitTides-macOS.zip\`, unzip it and move \`StarlitTides.app\` to Applications (it can't update itself from the Downloads folder). The app isn't notarised, so the first time, open it once, then allow it in *System Settings > Privacy & Security*.

**Android 8+ (64-bit):** open \`StarlitTides-Android.apk\` on the phone and allow the install.
NOTES

if [ $DRY = 1 ]; then
    echo "Dry run: nothing was published. The files are in $OUT"
    exit 0
fi

# ---------------------------------------------------------------- publish

# GitHub shows the release only once every file is up, so no game sees half of it.
echo "Publishing..."
gh release create "v$VERSION" --repo $REPO --title "Starlit Tides $VERSION" --notes-file "$OUT/notes.md" --latest \
    "$OUT/StarlitTides-macOS.zip" "$OUT/StarlitTides-Windows.zip" "$OUT/StarlitTides-Android.apk" "$OUT/latest.json"
DONE=1
echo "Version $VERSION is out. Installed games pick it up the next time they are opened."
echo "Its version number is now in ProjectSettings.asset: commit that."
