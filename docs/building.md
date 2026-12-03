# Building and testing

## Opening the project

1. Install Unity **6000.6.11f1** with Unity Hub. Add *Windows Build Support (Mono)* to build for Windows.
2. In Unity Hub choose *Add project from disk* and select the `StarlitTides/` folder.
3. Open `Assets/_StarlitTides/Scenes/StarlitBay.unity` and press Play.

The committed scene is already built. To regenerate it, use *Starlit Tides > Rebuild Everything*, or one of the *Starlit Tides > Scene* items to rebuild part of it (see [architecture.md](architecture.md#editor-builders)).

## Building players

*Starlit Tides > Build > Windows* and *Starlit Tides > Build > macOS* write to `StarlitTides/Builds/` (ignored by git).

From the command line:

```bash
/Applications/Unity/Hub/Editor/6000.6.11f1/Unity.app/Contents/MacOS/Unity -batchmode -quit -projectPath StarlitTides -buildTarget OSXUniversal -executeMethod StarlitTides.EditorTools.GameBuilder.BuildMac
```

```bash
/Applications/Unity/Hub/Editor/6000.6.11f1/Unity.app/Contents/MacOS/Unity -batchmode -quit -projectPath StarlitTides -buildTarget Win64 -executeMethod StarlitTides.EditorTools.GameBuilder.BuildWindows
```

When zipping the macOS app, use `ditto` so no `._` resource-fork files end up in the archive:

```bash
ditto -c -k --norsrc --noextattr --keepParent StarlitTides/Builds/macOS/StarlitTides.app StarlitTides-macOS.zip
```

Builds are published as GitHub Releases rather than committed.

## Diagnostics in builds

`StarlitDiagnostics` is off unless the game is launched with `-starlitDiag`. Results go to `Player.log` (`~/Library/Logs/Trexsin/Starlit Tides/` on macOS) and the game quits when done. It never changes saved settings.

| Flags | What it does |
|---|---|
| `-starlitDiag` | logs the real screen size in each fullscreen mode and the frame rate in every zone |
| `-starlitDiag -starlitCost` | measures the cost of each rendering feature in milliseconds |
| `-starlitDiag -starlitZones` | runs every zone with vSync on |
| `-starlitDiag -starlitCompare` | draws one frozen frame with the game's full-screen passes and with URP's stock Full Screen Pass under several quality, MSAA and colour-depth settings, and logs the pixel difference and GPU time of each |
| `-starlitDiag -starlitTour` | release check: screenshots the menu, the Settings screen and every zone, then reports every error, exception and failed assertion |

```bash
open StarlitTides/Builds/macOS/StarlitTides.app --args -starlitDiag -starlitTour
```

## Leaderboard API

The online leaderboard is a separate Vercel project in [`leaderboard-api/`](../leaderboard-api/README.md). Its tests run with:

```bash
cd leaderboard-api && npm test
```
