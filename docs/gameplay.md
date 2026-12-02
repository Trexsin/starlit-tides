# Gameplay and tuning

## Core loop

The boat's light (`LightMeter`, 0 to 1) drains every second. Orbs refill it, collisions take a chunk out of it, and the run ends when it reaches zero. Score is distance plus orbs (multiplied by the combo) plus bonuses such as near misses; the Starburst power-up doubles everything for a few seconds.

Controls are in the [README](../README.md#controls). The dash moves left, right, forward or diagonally, has a 2.5 s cooldown and makes the boat untouchable for 0.2 s. Holding forward speeds the whole sea up by up to 35% (more distance for the same light); holding back slows it by up to 20%.

## The voyage

A run is split into six zones by `VoyageDirector`. The first lasts 45 s and each one after it lasts 25% longer (capped at 5 minutes). Every zone after the first opens with a 5 s rest with no new hazards and a banner naming it. After Aurora Deep the voyage loops back to Glow Reef, adding 2 m/s of tide speed per loop (up to 24 m/s) and a little more drain.

| # | Zone | Tide | Drain/s | Orb value | Encounters |
|---|---|---|---|---|---|
| 1 | Lantern Bay | 8 m/s | 0.034 | 12% | rocks and logs; dolphins bow-riding (harmless); hidden orbs in the lighthouse beam |
| 2 | Glow Reef | 10 | 0.039 | 11.5% | moon-jelly blooms, sea turtles surfacing |
| 3 | Sunset Channel | 12 | 0.043 | 11% | dolphin pods, manta rays |
| 4 | Orca Strait | 14 | 0.046 | 10.5% | orca hunts, orca wave-wash |
| 5 | Storm Reach | 16 | 0.048 | 10% | humpback bubble-net lunges, lion's mane jellies, the giant whale |
| 6 | Aurora Deep | 18 | 0.053 | 10% | everything, mixed |

The numbers live in `VoyageDirector.DefaultZones()`.

After Lantern Bay the coast slides away behind the boat and sinks below the horizon. Each zone also brings its own sky, sea colours, weather and scenery set, blended in as the boat approaches the border.

## Light economy

Orbs arrive one at a time in chains of 5 to 8, about 1.1 s apart, followed by a 2.6 to 3.6 s break. Each orb is placed sideways from the previous one at a fraction of the distance the boat can actually steer in that gap (`orbReach`), so every orb is reachable but later zones demand committed steering. That fraction, and the share of orbs you must catch to break even, rise through the voyage:

| Zone | Sideways spacing (of reach) | Break-even catch rate |
|---|---|---|
| 1 Lantern Bay | 20-45% | ~40% |
| 2 Glow Reef | 25-55% | ~48% |
| 3 Sunset Channel | 30-62% | ~55% |
| 4 Orca Strait | 35-70% | ~62% |
| 5 Storm Reach | 40-78% | ~68% |
| 6 Aurora Deep | 45-85% | ~75% |

The combo window is 2 s, so missing one orb in a chain breaks the combo.

## Encounters

Creatures are scheduled by `EncounterDirector` rather than rolled on every spawn. Only one encounter runs at a time, chosen by weight from the zone's list, with a gap between encounters. The first encounter in a zone is always that zone's signature creature on its own, so the player sees it before it is mixed with anything else. During big encounters (orca hunts, humpback lunges) the rock and log filler thins out.

Creatures are roughly life-size and dangerous only while actually in the way:

| Hazard | Size | Behaviour | Light lost | Tell |
|---|---|---|---|---|
| Rock | | static | 25% | |
| Log | | rolls and drifts sideways | 22% | |
| Moon jelly | 0.4 m (drawn ~1.2 m) | blooms of 10-16 drifting together, with gaps | 15% | follow the gap and its drift |
| Lion's mane | 2 m bell, long tentacles | single, slow | 30% | never pass behind it |
| Sea turtle | 1.9 m | harmless underwater, solid while surfacing to breathe | 15% | bubbles rise first |
| Dolphin pod | 3 m | porpoise across in a staggered line; harmless mid-leap | 20% | time the leaps |
| Manta ray | 5.5 m | lazy S-curve, may breach | 20% | shadow and splash |
| Orca | 7.5 m / 6 m | fins stalk the lane edge (harmless), then the pod charges across | 35% | 2.5 s of fins, a splash as they turn |
| Orca wave-wash | | the pod dives and a wave shoves the boat ~6 m | push only | foam front |
| Humpback | 14 m | a ring of bubbles glows, then the whale lunges up through it | 40% | don't be inside the ring |

Each hit flashes the light ring and shows the exact amount lost.

## Feeling the speed

`SpeedFx` widens the field of view with tide speed, punches it on dashes and zone changes, streaks glowing lines across the water, throws bow spray, adds faint speed lines at the screen edges, a slow camera sway, and a short chromatic-aberration pulse.

## Audio

`ProceduralAudio` synthesizes every sound at startup on a background thread: layered pink-noise rain, stereo surf, wind, a warm pad with soft bells and a reverb, and a marimba-and-heartbeat layer that `AudioManager` fades in with speed, combo, storms and Starburst. Loops are seamless because every frequency fits a whole number of cycles in the loop and effects are run over it twice so their tails wrap.
