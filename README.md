# Starlit Tides

[![Release](https://img.shields.io/github/v/release/Trexsin/starlit-tides)](https://github.com/Trexsin/starlit-tides/releases)
[![API tests](https://github.com/Trexsin/starlit-tides/actions/workflows/api-tests.yml/badge.svg)](https://github.com/Trexsin/starlit-tides/actions/workflows/api-tests.yml)

A 3D arcade game made in Unity 6 (URP) for my Computer Graphics course.

You sail a small glowing paper boat out of a sleeping harbour and into the open sea at night. The boat's light slowly fades, so you keep it alive by collecting glowing plankton orbs, which also level you up and earn cards that change how your boat plays. The sea creatures are drawn to that light and hunt the boat, and every hit costs light. When it runs out the boat sinks into the dark. The voyage passes through six zones, each with its own sky, sea and animals, and each one longer and harder than the last.

![Main menu](docs/images/menu.jpg)

## Download

Get the latest build from the [Releases](https://github.com/Trexsin/starlit-tides/releases) page.

- **Windows 10/11 (64-bit):** unzip and run `StarlitTides.exe`. If SmartScreen warns about an unknown app, click *More info*, then *Run anyway*.
- **macOS 12+ (Apple Silicon or Intel):** unzip and open `StarlitTides.app`. The app isn't notarised, so the first time, right-click it and choose *Open*, or allow it in *System Settings > Privacy & Security*.

On first launch the game measures your machine and picks a 3D resolution and quality level that hold around 60 fps. Everything can be changed later in Settings.

### Controls

| Action | Keyboard | Gamepad |
|---|---|---|
| Steer | WASD / arrow keys | Left stick / d-pad |
| Speed up / slow down | W / S (up / down arrows) | Left stick |
| Dash (left, right or forward) | Space | A / Cross |
| Pause / back | Esc | Start |
| Retry after game over | R | Y / Triangle |
| Photo mode | P | Select |
| Pick a level-up card | Click, 1 / 2 / 3, or arrows + Enter | D-pad + A / Cross |
| Skip the intro | Space, Enter or Esc | A or Start |
| Open the harbour (main menu) | H | X / Square |

The dash makes you briefly untouchable but takes 2.5 seconds to recharge. Menus work with the mouse, keyboard or a gamepad.

## The voyage

| | |
|---|---|
| ![Lantern Bay](docs/images/zone-1-lantern-bay.jpg) **1. Lantern Bay**: leaving the harbour | ![Glow Reef](docs/images/zone-2-glow-reef.jpg) **2. Glow Reef**: jellyfish blooms drifting with the current |
| ![Sunset Channel](docs/images/zone-3-sunset-channel.jpg) **3. Sunset Channel**: dolphin pods racing across | ![Orca Strait](docs/images/zone-4-orca-strait.jpg) **4. Orca Strait**: orcas hunting the boat |
| ![Storm Reach](docs/images/zone-5-storm-reach.jpg) **5. Storm Reach**: humpbacks feeding under the storm | ![Aurora Deep](docs/images/zone-6-aurora-deep.jpg) **6. Aurora Deep**: everything at once, under the aurora |

Zones are measured in distance (about 29 km a voyage, roughly 6 minutes a zone at normal speed), and each has a par time: sail too slowly and the dark starts rising, so the light drains faster and more hunters close in. Inside a zone the action comes in beats: the zone's signature creature first, then mixed hunts, a swarm, and a calm approach to the end. The light drains faster and the sea gets busier as you go. After the last zone the voyage starts again, a little harder each time.

The animals are modelled on real ones, at roughly real size, and attack hit-and-run with moves based on how they really behave: orcas circle ahead like a hunting pod and ram in quick succession (and later tail-slap), dolphin pods porpoise across your path, turtles shadow you from below and burst up under the bow, mantas breach and belly-flop, humpbacks lunge up through volleys of bubble nets, light-drawn jellies dart at the lantern, and a lion's mane lashes its tentacles across the lane. Each creature makes one to three telegraphed attempts and leaves: the creature glows hot, rings mark where the attack lands, and an arrow at the screen edge points at anything you can't see.

![Moon jellies and an orb](docs/images/jellyfish-and-orb.jpg)
*Moon jellies (left), a lion's mane jellyfish (back) and a light orb (right).*

## Features

**Graphics**
- Hand-written HLSL ocean: Gerstner waves, depth colour, refraction, Fresnel reflections, foam and bioluminescent plankton
- Procedural night sky with stars, the Milky Way, the moon, aurora, storm clouds with lightning, and a sunset
- A storybook look: a custom toon shader with banded light, a moonlit rim and outlines, plus a colour-grading LUT generated in code
- Every model is generated in code, from the village and lighthouse to the whales and jellyfish
- Layered particle effects on a custom particle shader, and runtime-built light shapes for abilities and pickups
- Up to 12 summed Gerstner waves evaluated per pixel, with a glittering sea surface, splashes and schools of fish that scatter from the boat
- A boat wake based on the Kelvin wake angle (19.47°)
- Moon god rays, volumetric lighthouse beams, bloom, depth of field and contrast-adaptive sharpening

**Gameplay**
- Light meter, orbs, obstacles and a camera with impulse shake
- Hit-and-run creature attacks based on real behaviour, each telegraphed and limited to 1-3 attempts, with attack tokens so a crowd stays readable
- Orbs give XP: every level-up freezes the sea and offers three cards: light abilities that stun creatures (flare, orbiting wisps, a sweeping moonbeam, falling stars, a glowing dash trail, a bubble shield), blessings with ranks, risky bargains, and gold evolutions that transform a maxed ability
- Combos, a golden shooting star that triggers *Starburst*, near-miss slow motion, and weather that changes over a run
- A glowing whale event, a living village with hidden orbs, a photo mode with filters, and procedural music and sound (no audio files)
- A boss at the end of every zone, plus the harbour: spend pearls on upgrades, pick a route, take Tide Pact vows or sail the Daily Voyage
- Saved high scores and stats, plus a global leaderboard (Vercel + Neon Postgres)

**Settings**
- Volumes, fullscreen, display resolution, 3D resolution (FSR upscaling), anti-aliasing (SMAA / MSAA), shadows, reflections, colour depth, frame-rate cap, battery saver, and auto-detect

## Building from source

1. Install Unity **6000.6.11f1** (add *Windows Build Support (Mono)* to build for Windows).
2. In Unity Hub choose *Add project from disk* and select [`StarlitTides/`](StarlitTides/).
3. Open `Assets/_StarlitTides/Scenes/StarlitBay.unity` and press Play.

The scene and its assets are generated by editor scripts. *Starlit Tides > Rebuild Everything* regenerates the scene, and *Starlit Tides > Build* makes the Windows and macOS players. See [docs/building.md](docs/building.md) for command-line builds and in-game diagnostics.

## Repository layout

| Folder | Contents |
|---|---|
| [`StarlitTides/`](StarlitTides/) | The Unity project |
| [`docs/`](docs/) | Technical notes: [architecture](docs/architecture.md), [rendering](docs/rendering.md), [gameplay and tuning](docs/gameplay.md), [building](docs/building.md) |
| [`leaderboard-api/`](leaderboard-api/README.md) | The online leaderboard: a small serverless API on Vercel with a Postgres database |
| [`tools/`](tools/) | Offline helpers, such as the procedural painter for the level-up card art |

## Credits

- Fonts: Cinzel and Quicksand, both under the SIL Open Font License 1.1 (see `StarlitTides/Assets/_StarlitTides/UI/Fonts/`)
- All models, textures, card art, shaders, music and sound effects are generated by the project's own code

## Security

To report a security problem, see [SECURITY.md](SECURITY.md). Please don't open a public issue for it.

## License

Copyright © 2026 Trexsin. All rights reserved. See [LICENSE](LICENSE).
