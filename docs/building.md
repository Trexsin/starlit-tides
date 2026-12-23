# Building and testing

## Opening the project

1. Install Unity **6000.6.11f1** with Unity Hub. Add *Windows Build Support (Mono)* to build for Windows. For phones add *Android Build Support* (with OpenJDK and SDK & NDK Tools) or *iOS Build Support* (which also needs Xcode).
2. In Unity Hub choose *Add project from disk* and select the `StarlitTides/` folder.
3. Open `Assets/_StarlitTides/Scenes/StarlitBay.unity` and press Play.

The committed scene is already built. To regenerate it, use *Starlit Tides > Rebuild Everything*, or one of the *Starlit Tides > Scene* items to rebuild part of it (see [architecture.md](architecture.md#editor-builders)).

## Building players

*Starlit Tides > Build* has an item for Windows, macOS, Android and iOS. They write to `StarlitTides/Builds/` (ignored by git).

From the command line:

```bash
/Applications/Unity/Hub/Editor/6000.6.11f1/Unity.app/Contents/MacOS/Unity -batchmode -quit -projectPath StarlitTides -buildTarget OSXUniversal -executeMethod StarlitTides.EditorTools.GameBuilder.BuildMac
```

```bash
/Applications/Unity/Hub/Editor/6000.6.11f1/Unity.app/Contents/MacOS/Unity -batchmode -quit -projectPath StarlitTides -buildTarget Win64 -executeMethod StarlitTides.EditorTools.GameBuilder.BuildWindows
```

Add `-cleanBuild` to any of these to skip Unity's cached build results.

macOS builds use IL2CPP, which turns the scripts into machine code. Windows builds made on a Mac use Mono, because Unity has no Windows IL2CPP there: their scripts sit in `Assembly-CSharp.dll`, which is easy to read and change. For a Windows build that is harder to tamper with, build on Windows with *Windows Build Support (IL2CPP)* installed; `GameBuilder` then picks IL2CPP by itself.

When zipping the macOS app, use `ditto` so no `._` resource-fork files end up in the archive:

```bash
ditto -c -k --norsrc --noextattr --keepParent StarlitTides/Builds/macOS/StarlitTides.app StarlitTides-macOS.zip
```

Builds are published as GitHub Releases rather than committed.

## Phones

The phone builds are the same game in landscape, with touch controls (`TouchControls`) and their own graphics choices (`PhoneProfile`, see [rendering.md](rendering.md#performance)). No phone build has been released yet, and the Android one has not been tried on a real device.

**Android** makes `Builds/Android/StarlitTides.apk`: 64-bit ARM (IL2CPP), Android 8.0 or newer, signed with Unity's debug key. That is fine for installing it straight onto a phone, but not for Google Play.

```bash
/Applications/Unity/Hub/Editor/6000.6.11f1/Unity.app/Contents/MacOS/Unity -batchmode -quit -projectPath StarlitTides -buildTarget Android -executeMethod StarlitTides.EditorTools.GameBuilder.BuildAndroid
```

**iOS** makes an Xcode project in `Builds/iOS` for iOS 15 or newer. Open it in Xcode to run it on a device. `-teamId` sets your Apple developer team for signing.

```bash
/Applications/Unity/Hub/Editor/6000.6.11f1/Unity.app/Contents/MacOS/Unity -batchmode -quit -projectPath StarlitTides -buildTarget iOS -executeMethod StarlitTides.EditorTools.GameBuilder.BuildIOS -teamId YOUR_TEAM_ID
```

To run it in the iOS Simulator on an Apple silicon Mac, pass `-iosSimulator` instead of a team:

```bash
/Applications/Unity/Hub/Editor/6000.6.11f1/Unity.app/Contents/MacOS/Unity -batchmode -quit -projectPath StarlitTides -buildTarget iOS -executeMethod StarlitTides.EditorTools.GameBuilder.BuildIOS -iosSimulator
```

## Diagnostics in builds

`StarlitDiagnostics` is not in release builds, because it can jump between zones and keep the boat's light up. Add `-diagnostics` to a build command above to make a build that has it (never release that build). There it is off unless the game is launched with `-starlitDiag`. Results go to `Player.log` (`~/Library/Logs/Starlit Tides Team/Starlit Tides/` on macOS) and the game quits when done. It never changes saved settings.

| Flags | What it does |
|---|---|
| `-starlitDiag` | logs the real screen size in each fullscreen mode and the frame rate in every zone |
| `-starlitDiag -starlitCost` | measures the cost of each rendering feature in milliseconds |
| `-starlitDiag -starlitPhone` | the same cost run with the phone's own settings |
| `-starlitDiag -starlitZones` | runs every zone with vSync on, sailing across each border (a guardian holding the way is calmed at once) |
| `-starlitDiag -starlitCompare` | draws one frozen frame with the game's full-screen passes and with URP's stock Full Screen Pass under several quality, MSAA and colour-depth settings, and logs the pixel difference and GPU time of each |
| `-starlitDiag -starlitTour` | release check: screenshots the menu, the Settings screen, every zone, the last zone's guardian and the loop back round, then reports every error, exception and failed assertion |

```bash
open StarlitTides/Builds/macOS/StarlitTides.app --args -starlitDiag -starlitTour
```

Two more flags work in every build, without `-starlitDiag`, to try the phone graphics on a computer:

| Flags | What it does |
|---|---|
| `-starlitPhoneProfile` | runs a desktop build with the graphics choices made for phones |
| `-starlitTier 0` (or 1, 2) | forces the phone tier: 0 low, 1 mid, 2 high |

In the editor and in development builds, function keys jump to a boss, sea event, activity or zone (F8 shows the list; see `PlaytestKeys`). They are not compiled into release builds. A run that used one sets no records and can't be posted to the leaderboard.

## Leaderboard API

The online leaderboard is a separate Vercel project in [`leaderboard-api/`](../leaderboard-api/README.md). When a change touches both the API and the game, deploy the API first, then release the game. Its tests run with:

```bash
cd leaderboard-api && npm test
```
