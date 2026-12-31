<img src="docs/images/icon.png" width="112" alt="The Starlit Tides app icon: a glowing paper boat with a star on its sail">

# Starlit Tides

[![Release](https://img.shields.io/github/v/release/Trexsin/starlit-tides)](https://github.com/Trexsin/starlit-tides/releases)
[![API tests](https://github.com/Trexsin/starlit-tides/actions/workflows/api-tests.yml/badge.svg)](https://github.com/Trexsin/starlit-tides/actions/workflows/api-tests.yml)

A 3D arcade game made in Unity 6 (URP) for my Computer Graphics course.

You sail a small glowing paper boat out of a sleeping harbour and into the open sea at night. The boat's light slowly fades, so you keep it alive by collecting glowing plankton orbs, which also level you up and earn cards that change how your boat plays. The sea creatures are drawn to that light and hunt the boat, and every hit costs light. When it runs out the boat sinks into the dark. The voyage passes through seven zones, each with its own sky, sea and animals, and each one longer and harder than the last.

![Main menu](docs/images/menu.jpg)

## Download

Get the latest build from the [Releases](https://github.com/Trexsin/starlit-tides/releases) page.

- **Windows 10/11 (64-bit):** unzip and run `StarlitTides.exe`. If SmartScreen warns about an unknown app, click *More info*, then *Run anyway*.
- **macOS 12+ (Apple Silicon or Intel):** unzip, move `StarlitTides.app` to Applications and open it. macOS blocks it the first time, because the app isn't notarised by Apple. Click *Done* (not *Move to Trash*), go to *System Settings > Privacy & Security*, scroll down and click *Open Anyway*. This is needed only once.

  Or paste this into Terminal, which installs the latest version and opens it without the warning:

  ```bash
  curl -fL https://github.com/Trexsin/starlit-tides/releases/latest/download/StarlitTides-macOS.zip -o /tmp/StarlitTides.zip && rm -rf /Applications/StarlitTides.app && ditto -x -k /tmp/StarlitTides.zip /Applications && open /Applications/StarlitTides.app
  ```

On first launch the game measures your machine and picks a 3D resolution and quality level that hold around 60 fps. Everything can be changed later in Settings.

There are also Android and iPhone versions of the game (landscape, with touch controls), but no phone build has been released yet. You can build them from source: see [docs/building.md](docs/building.md#phones).

### Controls

| Action | Keyboard | Gamepad |
|---|---|---|
| Steer | WASD / arrow keys | Left stick / d-pad |
| Speed up / slow down | W / S (up / down arrows) | Left stick |
| Dash (left, right or forward) | Space | A / Cross |
| Cast an active ability | Q, E, F, C, V (or 1 to 5) | X, B, RB, LB, RT / Square, Circle, R1, L1, R2 |
| The Celestial Wyrm's own ability, once it has grown | X | LT / L2 |
| Pause / back | Esc | Start |
| Retry after game over | R | Y / Triangle |
| Look around the ship | Move the mouse or a finger on the touchpad, no button (phone: swipe the right side) | |
| Your skills: what you hold and what each does | Tab (phone: the cards button beside pause) | Right stick pressed in |
| Photo mode | P | Select |
| Pick a level-up card | Click, 1 / 2 / 3, or arrows + Enter | D-pad + A / Cross |
| Draw new cards (a grown Wayfarer's Fold) | R | X / Square |
| Skip the intro | Space, Enter or Esc | A or Start |
| Open the harbour (main menu) | H | X / Square |

The dash makes you briefly untouchable but takes 3.5 seconds to recharge. Menus work with the mouse, keyboard or a gamepad. *Auto-accelerate* in Settings keeps the boat at full speed, so you only steer, brake and dash.

On a phone, drag anywhere on the left half of the screen to steer (or switch to arrow buttons in Settings). On the right, tap DASH, hold SLOW to ease off, or tap an active ability's picture to cast it. Pause is at the top right. Auto-accelerate is on by default there.

## The voyage

| | |
|---|---|
| ![Lantern Bay](docs/images/zone-1-lantern-bay.jpg) **1. Lantern Bay**: leaving the harbour | ![Glow Reef](docs/images/zone-2-glow-reef.jpg) **2. Glow Reef**: jellyfish blooms drifting with the current |
| ![Sunset Channel](docs/images/zone-3-sunset-channel.jpg) **3. Sunset Channel**: dolphin pods racing across | ![Orca Strait](docs/images/zone-4-orca-strait.jpg) **4. Orca Strait**: orcas hunting the boat |
| ![Storm Reach](docs/images/zone-5-storm-reach.jpg) **5. Storm Reach**: humpbacks feeding under the storm | ![Aurora Deep](docs/images/zone-6-aurora-deep.jpg) **6. Aurora Deep**: a whale breaching under the aurora |
| ![Kraken Hollow](docs/images/zone-7-kraken-hollow.jpg) **7. Kraken Hollow**: octopuses hunt in ink-dark water, and the Kraken waits at the end | |

Zones are measured in distance (about 30 km a voyage, 4 to 5.5 minutes a zone at normal speed), and each has a par time: sail too slowly and the dark starts rising, so the light drains faster and more hunters close in. Inside a zone the action comes in beats: the zone's signature creature first, then an optional challenge, sea events, mixed hunts, a set piece of obstacles, a swarm, and a calm approach to the boss. The light drains faster and the sea gets busier as you go. After the last zone the voyage starts again, a little harder each time.

The animals are modelled on real ones, at roughly real size, and attack hit-and-run with moves based on how they really behave: orcas circle ahead like a hunting pod and ram in quick succession (and later tail-slap), dolphin pods porpoise across your path, turtles shadow you from below and burst up under the bow, mantas breach and belly-flop, humpbacks lunge up through volleys of bubble nets, light-drawn jellies dart at the lantern, and a lion's mane lashes its tentacles across the lane. In Kraken Hollow, octopuses stalk, pounce and grab hold of the boat until a dash tears it free. Each creature makes one to four telegraphed attempts and leaves: the creature glows hot, marks on the water show where the attack lands, a caution sign gives the last moment to move, and an arrow at the screen edge points at anything you can't see.

![Moon jellies in Glow Reef](docs/images/moon-jellies.jpg)
*Moon jellies drifting through Glow Reef.*

## Features

**Graphics**
- Hand-written HLSL ocean: up to 12 summed Gerstner waves evaluated per pixel, depth colour, refraction, Fresnel reflections, foam and bioluminescent plankton
- Procedural night sky with stars, the Milky Way, the moon, aurora, storm clouds with lightning, and a sunset
- A storybook look: a custom toon shader with banded light, a moonlit rim and outlines, plus a colour-grading LUT generated in code
- Every model is generated in code, from the village and lighthouse to the whales, jellyfish and the Kraken's arms
- Layered particle effects on a custom particle shader, and runtime-built light shapes for abilities and pickups
- A glittering sea surface, splashes, and schools of fish that scatter from the boat
- A boat wake based on the Kelvin wake angle (19.47°)
- Moon god rays, volumetric lighthouse beams, bloom, depth of field and contrast-adaptive sharpening

**Gameplay**
- Light meter, orbs, obstacles and a camera with impulse shake
- Hit-and-run creature attacks based on real behaviour, each telegraphed and limited to 1-4 attempts, with attack tokens so a crowd stays readable
- Orbs give XP: every level-up freezes the sea and offers three cards in five rarities: 17 light abilities, each with a job of its own, 8 cast with a key and 9 that work by themselves (orbiting wisps, a paper decoy, a charmed ally, a whale that carries you over trouble and more), 15 blessings, and an evolution for every maxed ability. Risky bargains are offered on their own after each zone
- One revive a voyage: when the light goes out, start the zone again with everything you hold
- An obstacle course that changes every run: rocks, reefs, ice and wrecks laid out as formations to read ahead, plus one themed set piece in each zone
- Combos, a golden shooting star that triggers *Starburst*, near-miss slow motion, and weather that changes over a run
- A glowing whale event, a living village with hidden orbs, and a photo mode with filters
- Music and sound made in code: each zone has its own piece that builds with the action, and so does each boss. Only the creature splashes are recordings
- A boss at the end of every zone, plus the harbour: spend pearls on upgrades and eight boat skins, tick off goals in the Captain's Log, take Tide Pact vows or sail the Daily Voyage
- An illustrated Voyage Guide in the main menu that explains it all
- Saved high scores and stats, plus a global leaderboard (Vercel + Neon Postgres)

**Settings**
- Volumes, fullscreen, display resolution, 3D resolution (FSR upscaling), anti-aliasing (SMAA / MSAA), shadows, reflections, colour depth, frame-rate cap, battery saver, auto-accelerate, and auto-detect
- A display page with brightness, gamma, contrast, saturation and glow, shown over the live picture
- If the game crashes or freezes on some graphics settings, the next launch goes back to safe ones

## Building from source

1. Install Unity **6000.6.11f1** (add *Windows Build Support (Mono)* to build for Windows).
2. In Unity Hub choose *Add project from disk* and select [`StarlitTides/`](StarlitTides/).
3. Open `Assets/_StarlitTides/Scenes/StarlitBay.unity` and press Play.

The scene and its assets are generated by editor scripts. *Starlit Tides > Rebuild Everything* regenerates the scene, and *Starlit Tides > Build* makes the Windows, macOS, Android and iOS players. See [docs/building.md](docs/building.md) for command-line builds, phone builds and in-game diagnostics.

## Repository layout

| Folder | Contents |
|---|---|
| [`StarlitTides/`](StarlitTides/) | The Unity project |
| [`docs/`](docs/) | Technical notes: [architecture](docs/architecture.md), [rendering](docs/rendering.md), [gameplay and tuning](docs/gameplay.md), [building](docs/building.md), and the [Kraken Hollow design](docs/zone7-kraken-hollow.md) |
| [`leaderboard-api/`](leaderboard-api/README.md) | The online leaderboard and the run data portal: a small serverless API on Vercel with a Postgres database |
| [`tools/`](tools/) | Offline painters for the level-up card art, the harbour icons, the zone wordmarks and the app icon |
| [`concepts/`](concepts/) | Concept renders of the boat skins, loading screens and app icon |
| [`SplashSource/`](SplashSource/SOURCES.md) | The original splash recordings and where they come from |

## Credits

- Fonts: Cinzel and Quicksand, both under the SIL Open Font License 1.1 (see `StarlitTides/Assets/_StarlitTides/UI/Fonts/`)
- Creature splashes: recordings from [freesound.org](https://freesound.org), all CC0, by paulprit (507091, 507092), craigsmith (482850, 482852), blaukreuz (195877) and SieuAmThanh (484197). They are listed in [`SplashSource/SOURCES.md`](SplashSource/SOURCES.md)
- All models, textures, card art, shaders and music, and every other sound effect, are generated by the project's own code

## Security

To report a security problem, see [SECURITY.md](SECURITY.md). Please don't open a public issue for it.

## License

Copyright © 2026 Trexsin. All rights reserved. See [LICENSE](LICENSE).
