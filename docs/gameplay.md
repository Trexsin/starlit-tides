# Gameplay and tuning

## Core loop

The boat's light (`LightMeter`, 0 to 1) drains every second. Orbs refill it, collisions take a chunk out of it, and the run ends when it reaches zero. Score is distance plus orbs (multiplied by the combo) plus bonuses such as near misses; the Starburst power-up doubles everything for a few seconds.

Controls are in the [README](../README.md#controls). The dash moves left, right, forward or diagonally, has a 2.5 s cooldown and makes the boat untouchable for 0.2 s. Holding forward speeds the whole sea up by up to 35% (more distance for the same light); holding back slows it by up to 20%.

## Levels and cards

Every orb also gives XP (`LevelSystem`): 1 per orb, +0.5 for each step of the combo multiplier, +2 for a secret orb, double during Starburst, times the XP bonus from cards. The next level needs 8, 13, 18, 23 ... XP (8 + 5 per level). In testing, a bot chasing orbs through Lantern Bay reached level 2 at 12 s and level 6 at 100 s.

On a level-up the sea flashes, the run freezes and three cards are offered (`CardPickView`): click one, press 1 / 2 / 3, or use the arrows (d-pad) and Enter (A). The cards stay locked for 0.55 s so a dash press can't pick one by accident. Several level-ups are picked one after another, then the game eases back in from slow motion over half a second. Each new zone after the first gives back 15% light.

### Abilities

Abilities fire by themselves, so the controls stay steer-and-dash. Each waits until it's ready *and* something is in reach. They all work with light: a stunned creature stops its attack (even mid-strike), dims, drifts away, leaves 1-4 orbs (light and XP) and swims off. Each has 5 ranks.

| Ability | What it does | Rank 1 → rank 5 |
|---|---|---|
| Lantern Flare | when a creature comes close, a bubble of light bursts from the boat and stuns everything inside | 5 → 7.5 m, every 7 → 5 s, stun 1.5 → 2.5 s |
| Wisp Orbit | wisps of light circle the boat at 2.8-3.2 m; one that touches a creature stuns it, dims and recharges | 1 → 3 wisps, recharge 3 → 1.8 s |
| Moonbeam | a column of moonlight drops 7 m ahead and sweeps across the lane in 1.3 s, stunning everything it crosses | 2.2 → 3.5 m wide, every 8 → 5 s |
| Starcall | a falling star strikes a creature within 30 m (one winding up an attack first, so it can cut the attack short) and stuns everything around it | 3 → 4.8 m, every 9 → 5 s, two stars at rank 5 |
| Glow Trail | a dash leaves glowing plankton where you were; creatures that swim into it are stunned | lasts 2.5 → 4.5 s, 1.6 → 2.3 m |
| Bubble Shield | a bubble around the boat blocks the next hit, then grows back | regrows in 22 → 12 s |

You can hold 4 abilities and 4 blessings (bargains don't count). Once a group is full, only upgrades of what you hold are offered from it. Until you have an ability, every offer includes one.

### Evolutions

An ability at rank 5, while you hold its partner blessing, can evolve. The evolution is a gold card that the next offer always includes; it takes no slot. Ability cards say which blessing they evolve with.

| Evolution | Ability + blessing | What changes |
|---|---|---|
| Supernova | Lantern Flare + Deep Lantern | a 15 m nova that stuns for 3 s and gives back 10% light; it waits for a creature that is attacking (or one within 4 m) |
| Constellation | Wisp Orbit + Moon Magnet | six wisps joined by threads of light; crossing a thread stuns |
| Meteor Shower | Starcall + Starfall | two stars, 30% more often; during Starburst a star falls every 0.6 s on creatures in sight |
| Nautilus Shell | Bubble Shield + Thick Paper | two charges (an inner pearl layer); every blocked hit bursts into a 6 m flare |
| Full Moon | Moonbeam + Bright Wake | two 30% wider beams sweep in from both sides and cross |
| Comet Tail | Glow Trail + Tidewalker | the boat always leaves plankton behind it; dash trails are 50% wider and last 6 s |

The cards you hold also tint the boat's lantern (its light and the glow through the paper) toward their colours, weighted by rank, so a build shows on the boat.

### Blessings and bargains

| Card | Kind | Per rank (3 ranks) |
|---|---|---|
| Swift Sail | blessing | dash recharges 18% faster |
| Deep Lantern | blessing | lantern holds 15% more light |
| Steady Hands | blessing | combo window +0.5 s |
| Moon Magnet | blessing | orbs drift in from 3 / 4.5 / 6 m |
| Starfall | blessing | golden stars 20% more often, Starburst +1.5 s |
| Close Call | blessing | near misses give back 3% light |
| Thick Paper | blessing | hits cost 12% less light |
| Bright Wake | blessing | +10% score |
| Tidewalker | blessing | dash untouchable +0.1 s |
| Plankton Sense | blessing | +15% XP |
| Moonlit Gamble | bargain (from level 3) | +40% score, orbs give 20% less light |
| Reckless Current | bargain (from level 3) | sea 15% faster, hits cost 20% more |
| Plankton Feast | gift (only when little else is left) | restore 30% light |
| Supernova and the other evolutions | evolution | see above |

Offers never repeat a card, hold at most one bargain, and favour cards you already have (weight 1.3 against 1, abilities a little more, bargains 0.4), so builds form.

## The voyage

A run is split into six zones by `VoyageDirector`. Lantern Bay lasts 90 s so a run has time to warm up; after it, each zone lasts 25% longer than the last, starting from 56 s (capped at 5 minutes). Every zone after the first opens with a 5 s rest with no new hazards and a banner naming it. After Aurora Deep the voyage loops back to Glow Reef, adding 2 m/s of tide speed per loop (up to 24 m/s) and a little more drain.

| # | Zone | Tide | Drain/s | Orb value | Wind | Waves | Encounters |
|---|---|---|---|---|---|---|---|
| 1 | Lantern Bay | 8 m/s | 0.031 | 14% | none | calm | rocks and logs; bow-riding dolphins; a lone sea turtle; hidden orbs in the lighthouse beam |
| 2 | Glow Reef | 10 | 0.035 | 12.5% | 0.1 | calm | moon-jelly blooms, sea turtles surfacing |
| 3 | Sunset Channel | 12 | 0.039 | 11.5% | 0.3 | x1.15 | dolphin pods, manta rays |
| 4 | Orca Strait | 14 | 0.042 | 10.5% | 0.45 | x1.3 | orca hunts, orca wave-wash |
| 5 | Storm Reach | 16 | 0.045 | 9.8% | 0.8 + storm | x1.7 (storm) | humpback bubble-net lunges, lion's mane jellies, the giant whale |
| 6 | Aurora Deep | 18 | 0.048 | 9.4% | 0.55 | x1.35 | everything, mixed |

The numbers live in `VoyageDirector.DefaultZones()`. They are applied over the scene's saved zones when the game starts (`codeTuning`), so changing the code is enough; the scene keeps each zone's look.

After Lantern Bay the coast slides away behind the boat and sinks below the horizon. Each zone also brings its own sky, sea colours, weather and scenery set, blended in as the boat approaches the border.

## Light economy

Orbs arrive one at a time in chains, followed by a calm break. Each orb is placed sideways from the previous one at a fraction of the distance the boat can actually steer in the gap (`orbReach`), so every orb is reachable but later zones demand committed steering.

The old stream was the same 38 orbs a minute in every zone, so at 8 m/s the bay was crowded (about 11 orbs in view, plus hidden orbs) and at 18 m/s the deep sea looked empty (about 5) while the share you had to catch climbed from ~45% to ~76%. Now later zones bring **more** orbs, each worth a little less and placed further apart sideways. The sea looks about equally rich all voyage, the break-even catch rate rises gently, and the rest of the difficulty comes from steering: reach, hazards, wind and waves.

| Zone | Chain | Gap | Break | Orbs/min | In view (measured) | Sideways spacing (of reach) | Break-even catch |
|---|---|---|---|---|---|---|---|
| 1 Lantern Bay | 4-5 | 1.25 s | 4.6-5.4 s | ~29 | 8.1 | 20-45% | ~46% |
| 2 Glow Reef | 5-6 | 1.2 s | 3.4-4.0 s | ~36 | 8.5 | 22-50% | ~46% |
| 3 Sunset Channel | 5-7 | 1.1 s | 3.0-3.6 s | ~41 | 8.2 | 25-54% | ~50% |
| 4 Orca Strait | 6-8 | 1.0 s | 2.7-3.3 s | ~47 | 8.1 | 27-57% | ~51% |
| 5 Storm Reach | 6-8 | 0.95 s | 2.1-2.7 s | ~52 | 7.7 | 29-60% | ~53% |
| 6 Aurora Deep | 7-9 | 0.9 s | 1.9-2.5 s | ~57 | 7.3 | 30-62% | ~54% |

Orbs per minute were checked in a batch play-test (within ~1 per minute of the table from Glow Reef on). Later loops add up to two orbs per chain and shorten the breaks by 6% per loop. Hidden orbs in Lantern Bay come every 15-22 s and give 12%.

### Pacing

The orb stream follows the action instead of running flat (tension and release):

- **Welcome chain:** the calm rest that opens a zone gets an easy chain (orbs closer together sideways).
- **During a hunt:** while a creature encounter is on, chains are one orb shorter and breaks 30% longer. The creature is the challenge.
- **Reward chain:** when the encounter ends, the next chain has three extra orbs and easy spacing, so surviving pays out right away.
- **Perfect chain:** catching every orb of a chain of 4 or more gives one more orb's worth of light, with a flash on the water.
- **Safety net:** with the light under 25%, chains come 20% closer together sideways; over 85%, 8% further apart. It's small enough that players don't notice it.
- In a rough sea the boat's reach shrinks (`BoatController.Handling`), and chains are spaced to match.

Dodging a creature's attack restores 3% light, and a creature that misses every attempt leaves an orb behind as it goes, so facing the creatures well keeps the meter up, not only chasing orbs.

The combo window is 2 s, so missing one orb in a chain breaks the combo.

### Distance, not time

Orbs, rocks and logs are spaced in **metres of sea** (the zone's interval in seconds times its normal tide speed), while the light drains **per second**. Holding back doesn't bring more orbs; it brings the same orbs further apart in time, so it costs light. Holding forward brings them closer together in time, which saves light but makes chains harder to catch. Creatures hunt on the clock, so their pressure doesn't depend on your speed.

## Wind and waves

Real small boats get harder to steer in wind and big waves, and the game models the three main reasons (`BoatController`, `WeatherManager`):

- **Leeway:** the wind pushes the hull sideways, so you have to hold some steering against it. It blows across the lane in gusts (slow noise, squared, so strong gusts are rarer than moderate ones) and veers to the other side every 12-22 s through a lull. A full gust pushes about 4.5 m/s, and the boat heels away from the wind and points slightly into it.
- **Wave slide:** on a sloping wave face, gravity pulls the boat downhill. The push follows the real slope of the waves under the boat (the same Gerstner waves as the shader), so big waves shove it around.
- **Lost grip:** in steep waves the rudder works in disturbed water (wave orbital motion, crests lifting the stern). The boat answers the helm up to 65% more slowly on a steep face in the roughest sea, and its top sideways speed drops by up to 18%.

Each zone sets its own wind and wave height. A storm adds up to 0.9 wind and raises the waves to x1.7, and the giant whale's swell briefly makes the sea as rough as it gets. The first real gale of a run shows a tip.

## Encounters

Creatures are scheduled by `EncounterDirector` rather than rolled on every spawn. Only one encounter runs at a time, chosen by weight from the zone's list, with a gap between encounters. The first encounter in a zone is always that zone's signature creature on its own, so the player sees it before it is mixed with anything else. During big encounters (orca hunts, humpback lunges) the rock and log filler thins out. An encounter lasts until its creatures have used their strikes and left.

### Attack patterns

Every creature attacks hit-and-run, with a pattern based on what the real animal does (`SeaCreature.Hunting.cs`, `Jellyfish`). None of them follows the boat around: each comes in, makes **1 to 3 attempts** (more in later zones) and leaves, straight away if it lands a hit. Between attempts it backs off, and the pauses shrink through the voyage (`AttackDirector.Haste`: 1 in Lantern Bay, 0.45 in Aurora Deep) and again by 20% with each attempt the creature has made. Every attempt is warned (the creature glows hot orange, rings pulse on the water where it will land, and an arrow at the screen edge points at anything off screen) and committed: once the aim locks, the attack doesn't steer after you. A creature is solid only during the attack itself.

Most attacks are *anchored in the sea*: the danger spot appears ahead, where you're heading, and the tide carries it to you like everything else, so you watch it come and steer around it. Only just getting out of the way counts as a near miss.

| Creature | Real behaviour it's based on | Attack | Light lost |
|---|---|---|---|
| Orca pod | carousel feeding (circling prey), taking turns to ram, tail slaps that stun fish | the pod circles in a tight arc ahead, fins showing; an orca turns in (splash, its back breaks the surface, rings mark its line) and rams at 15-22 m/s through the point where its charge meets you, then swims straight back to the circle and goes again. Several can be lining up at once. From Orca Strait on, some surface ahead, lift their tail and slap a marked ring | 35% |
| Orca wave-wash | wave washing seals off ice floes | the pod dives together and a wave shoves the boat ~6 m toward the nearest rock | push only |
| Dolphin pod | porpoising: long leaps between short stretches at the surface | the pod crosses the lane ahead in a staggered line, timed to cross your path; each landing is marked a leap ahead. They're solid only at the surface between leaps, so you thread the gaps. 1-2 crossings | 20% |
| Bow-riding dolphins (Lantern Bay) | riding a boat's bow wave | ride beside the boat out of the way, then one leap each across your path onto a marked spot, then away | 5% |
| Sea turtle | swims submerged and surfaces to breathe; large turtles ram and bite | it swims in under your bow and shadows you (a dark shape, a trail of bubbles), then picks its spot: the bubbles boil there and it shoots straight up and snaps. Move when the bubbles boil. At least 2 attempts, quicker each time | 15% |
| Manta ray | glides just under the surface, barrel-rolls, breaches with a splash | its shadow slides into your path ahead and holds; it breaches up out of the shadow and belly-flops on the ringed spot | 20% |
| Humpbacks | group bubble-net feeding: rings of bubbles, then lunges up through them | a volley of 3-4 nets goes down ahead one after another, each sliding after your course before it settles; the whale bursts up through each as you arrive. Late in the voyage nets come in pairs: one where you're heading, one where you'd dodge to | 40% |
| Jelly bloom | box jellyfish have eyes and swim toward light | a field drifting on one current; when you pass close ahead, a jelly contracts (glows hot, rings mark its line) and darts straight at where you'll be, stinging on the way and with a pulse at the end. 1 dart each, 2 from Orca Strait on | 15% |
| Lion's mane | trails the longest tentacles in the sea, a net many metres long | holds station ahead and lashes its glowing tentacle curtain down a line across your row: the line slides after you, locks, then slams down. 2-3 lashes, quicker each time | 30% |

### How the animals move

- **Orcas** swim in the water's frame: the sea flows past at the tide speed, so an orca pacing the boat is really swimming forward at that speed. The body always points along its velocity through the water (no sliding sideways or turning on the spot). It turns with a limited rate (about half a body length of radius), speeds up and slows down at realistic rates, and banks into turns. The flukes beat up and down at about 1.4 x speed / body length, so a sprinting orca beats faster (`SeaCreature.Hunting.cs`, "orca swimming"). While circling, an orca rolls up to breathe every 4.5-8 s: head and blowhole first, a blow of spray, then the back arches and the fin follows it down. It finishes a breath before it turns in. Before a ram it starts the turn while still pacing the boat, so the charge grows out of a curve, then snaps onto its line at the burst.
- **Breaching whales** (the far-off humpback and the giant glowing whale) follow `BreachMotion`, based on tagged humpbacks (Segre et al. 2020): they leave the water steep (66-82 degrees), clear about two thirds of the body while the tail stays low, roll 95-170 degrees in the air, and slam down on their side. The centre of mass flies a ballistic arc under real gravity, so a 14 m humpback is out of the water for about 2.4 s and the 30 m giant hangs a little longer. They never fly level.

### Fairness (`AttackDirector`)

| Zone | Creatures attacking at once | Attempts per creature | Warning |
|---|---|---|---|
| 1 Lantern Bay | 1 | 1 (turtles 2) | 1.2 s (dolphins 1.9 s) |
| 2 Glow Reef | 1 | 2 | 1.07 s |
| 3 Sunset Channel | 2 | 2 | 0.94 s |
| 4 Orca Strait | 2 | 3 | 0.81 s |
| 5 Storm Reach | 3 | 3 | 0.68 s |
| 6 Aurora Deep | 3 | 3 | 0.55 s |

Targeting uses a model of the boat: smoothed velocity and turning, the real intercept point for a charge of a given speed, and the lane edges. Each attack aims either where the boat is heading (Lead), where this player usually dodges to once they have a habit (Read), or where the boat is now (Direct). Weaving back and forth is spotted and answered by aiming at the middle of the weave. Attacks use 35% of the prediction in Lantern Bay rising to 85% in Aurora Deep. Anchored spots slide to follow your course for the first 60% of the warning, then hold still; charges lock at 80%.

Two attacks never start within 0.45 s of each other. Later voyages add one attacker and one attempt (never more than 3), and shorten warnings by 10% per loop, never below 0.45 s. Anchored attacks (turtles, mantas, tail slaps, bubble nets) get extra warning: the time it takes the tide to bring the spot to you.

A burst of light stuns a creature (`Obstacle.Stun`): it stops attacking, dims, drifts away, leaves 1-4 half-value orbs and swims off.

Each hit flashes the light ring and shows the exact amount lost.

## Feeling the speed

`SpeedFx` widens the field of view with tide speed, punches it on dashes and zone changes, streaks glowing lines across the water, throws bow spray, adds faint speed lines at the screen edges, a slow camera sway, and a short chromatic-aberration pulse.

## Audio

`ProceduralAudio` synthesizes every sound at startup on a background thread: layered pink-noise rain, stereo surf, wind, a warm pad with soft bells and a reverb, and a marimba-and-heartbeat layer that `AudioManager` fades in with speed, combo, storms and Starburst. Loops are seamless because every frequency fits a whole number of cycles in the loop and effects are run over it twice so their tails wrap.
