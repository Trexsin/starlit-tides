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

The app icon is a drawing in `concepts/app-icons/round5/index.html`. After changing it, run `python3 tools/app_icon/bake.py` to paint every size, then *Starlit Tides > Set App Icon* in Unity.

When zipping the macOS app, use `ditto` so no `._` resource-fork files end up in the archive:

```bash
ditto -c -k --norsrc --noextattr --keepParent StarlitTides/Builds/macOS/StarlitTides.app StarlitTides-macOS.zip
```

Builds are published as GitHub Releases rather than committed.

## Releasing an update

```bash
tools/release.sh 0.3.0 "What is new, in a line or two"
```

This builds the Mac, Windows and Android versions from the project folder as it is, signs them and publishes a GitHub release. Close Unity first. Add `--dry-run` to do everything except publishing; the files land in `StarlitTides/Builds/Release/`.

Installed games find the new version the next time they are opened (or within an hour), and download it by themselves:

| System | How it gets installed |
|---|---|
| macOS | When the game is closed, or at once with the plate on the main menu. The app has to be in Applications or another folder it can change, not run straight from Downloads. |
| Windows | The same. The game's folder has to be writable, so not `Program Files`. |
| Android | Tap the plate. The first time, Android asks to allow installs from the game. On mobile data the game asks before downloading. |
| iOS | Not possible from inside an app: use TestFlight or the App Store, which update by themselves. |

When something goes wrong, the game keeps running as it is and:

- **The connection drops or stalls:** it tries again after a minute, then after longer waits up to an hour. What was already downloaded is kept, even when the game is closed.
- **The download is damaged, or can't be unpacked:** it tries once more, then the plate opens the download page instead. The same after three failed installs.
- **The game is opened again before the install starts:** the install waits for the next time the game is closed.
- **Two copies are open at once** (Mac, Windows): only one of them looks after the update.
- **Android's install question is cancelled or left alone:** the plate offers the update again.
- **A Windows install is cut short** (the PC was switched off, say): the next launch installs that version again, as long as the game still starts.

The game's log has `[Starlit Update]` lines, and an install leaves `log.txt` in the `update` folder next to the save until the game's next check.

The script checks the packages before publishing (version numbers, the Android signature, that they unpack properly), and afterwards checks that the live files are the ones it made. To take back a bad version, publish a fixed one with a higher number: games never go back to a lower one.

Versions without the updater (0.2.0 and older) have to be replaced by hand once.

Two files on the release computer decide who can update the game. Back both up, and never commit them: without them installed games refuse every later version.

- `~/.starlit-tides/update_key.pem` signs `latest.json`. Its public half is in `Updater.cs`.
- `~/.android/debug.keystore` signs the Android app.

To try the updater without publishing, build with `-diagnostics` and start the game with `-starlitUpdate file:///path/to/latest.json`, a note signed with the same key.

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

### Recording the GPU code

This is for phones only: Mac and PC need no recording (see [rendering.md](rendering.md)). Phones prepare the game's GPU code behind the loading screen at first launch (`LoadingScreen`), from the recordings in `Assets/_StarlitTides/Resources/GpuCode`. Record them again after changing shaders, materials, quality settings or render passes. An old recording breaks nothing, but the setups it misses are made when they are first drawn, which can pause the game for a moment.

1. Make a simulator build with `-iosSimulator -diagnostics` and install it in the iOS Simulator. Use a test install: the recorder changes the saved quality. (Recording on a real iPhone gave an empty file; recordings from the simulator work on the iPhone.)
2. Start it once for each preset (`High`, `Medium`, `Low`) with the environment variable `STARLIT_RECORD_GPU`. It goes through the menus, every zone, new creature, sea event, boss, boat skin and ability by itself, saves a file and quits after about 4 minutes. The three presets can be recorded at once, each in its own simulator.

   ```bash
   SIMCTL_CHILD_STARLIT_RECORD_GPU=High xcrun simctl launch booted APP_ID
   ```

3. Copy `iOS_High.graphicsstate` and the others from the app's Documents folder into `Resources/GpuCode`, replacing the old ones.

Android recordings would be named `Android_High.graphicsstate` and so on; none has been made or tried yet.

### Painting the loading screens

The five loading screens were designed in [`concepts/loading-screens/index.html`](../concepts/loading-screens/index.html) (open it in a browser to see them move). After changing a design there, paint its layers again. This needs Pillow, Google Chrome and a network connection for the fonts:

```bash
python3 tools/loading_screens/bake.py
```

It writes the pictures into `Resources/LoadingArt`. How they move is in `UI/LoadingArt.cs`. Desktop builds import the pictures at up to 2160 px wide. Unity compresses a picture only when its width and height are multiples of 4 (an uncompressed one is four times as big), so check the format in the Inspector after changing a size.

Mac and PC show a loading screen only at the first launch of a build. To see it again, delete the `ST_GpuCodeFor` preference. The pause itself comes back only when the graphics driver's own cache is empty too.

Before the game can draw anything, iOS shows a still launch picture: the opening moment of Moonrise, without the title. It is stored in `Scripts/Editor/LaunchScreen` (iPhone and iPad), and `IosLaunchScreen.cs` puts it into every iOS build. After changing Moonrise, make it again with **Starlit Tides > Build > Repaint iOS Launch Picture**. iOS remembers the launch picture of an installed app, so a test device may keep showing the old one until it is restarted.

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
