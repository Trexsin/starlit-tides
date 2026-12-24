# Zone 7: Kraken Hollow (design and build plan)

> This is the design document, kept as it was written, with "As built" notes. Some numbers were tuned later. [gameplay.md](gameplay.md) has the current ones: for example, the Kraken now surfaces 50 m ahead with 44 m arms, the Arms Wake has five pairs (six in rage), Ink and the Eye brings four Reachers and four Ringlets, and rage adds a third Embrace.

Status: built (all 8 steps of §13): the zone, the tentacle tech, the obstacles, the five creatures (`Creatures/Octopus.cs`, `Creatures/InkCloud.cs`; F10 cycles their encounters), the three sea events (`Events/KrakenHollowEvents.cs`; F4 cycles them), the Kraken (`Events/Kraken.cs`; Shift+F9) and the presentation (see "As built (step 7)" in §3 and §9). Wrap-up (step 8): two Captain's Log goals ("Into the Hollow", "Three Hearts"), docs and README, a clean Windows build (no shader errors), and a clean release tour on macOS through zone 7, the Kraken and the loop back to Glow Reef. With `-starlitZones` on the MacBook Air, Kraken Hollow ran at 59.6 fps average, 1% low 50.9, about the same as Aurora Deep.

> **KRAKEN HOLLOW**: *Something vast is waking in the dark*

This is the seventh zone, after Aurora Deep. It is the peak of the voyage and the main attraction: octopus-themed obstacles, five octopus creatures, three sea events, a set piece called the Forest of Arms, and the Kraken as the final guardian. After the Kraken is calmed, the voyage loops back to Glow Reef as it does now.

---

## 1. The idea in one paragraph

The whole game is about **light**: your lantern drains, orbs refill it, and creatures are bioluminescent. Octopuses fit this better than any other animal, because they control light and colour. They flash warning rings, send waves of colour over their skin, hide by camouflage, and fight with **ink**, which is darkness they can throw. Deep-sea octopuses even have suckers that glow. So Kraken Hollow is the zone where **darkness fights back**. The moon sinks, the water turns ink-black, and the light mostly comes from the creatures themselves. Every danger tells you it is coming with light it makes on its own body: rings flash, colour waves run down an arm, suckers light up on the water. Underneath it all is one huge animal. For the whole zone you get glimpses of it (an arm on the horizon, an "island" that sinks), and at the end it surfaces.

---

## 2. Real biology the design is built on

Each existing creature copies something the real animal does (orca carousel feeding, humpback bubble nets, manta breaches). Kraken Hollow does the same:

| Real behaviour | Animal | How the game uses it |
|---|---|---|
| Blue rings flash in under a second when threatened (deimatic display) | Blue-ringed octopus | **Ringlets**: the ring flash is the telegraph. Flash means it is about to dart |
| "Passing cloud": dark bands of colour roll across the skin to startle prey | Day octopus (*O. cyanea*) | **Kraken telegraph**: a colour wave runs down the arm that is about to strike |
| Jet propulsion, then an ink cloud | Common octopus | **Inkjets**: a fast dash across the lane that leaves a cloud of ink behind |
| Ink "pseudomorphs": blobs of ink shaped like the octopus, used as decoys | Many octopuses | Inkjets sometimes leave a decoy shadow; the real one is somewhere else |
| Copies other animals (lionfish, sea snake, flatfish) | Mimic octopus | **Mimics**: they pose as orbs, with tells you can learn |
| Suckers turned into glowing light organs (photophores) | *Stauroteuthis syrtensis* | Glowing sucker rows on every arm. A **curve of sucker lights** on the water shows where an arm will land |
| Arm reaches out of a den to grab prey | Giant Pacific octopus | **Deep Reachers**: an arm comes out of the water and slams along a curve |
| Flaps ear-like fins and hovers, harmless | Dumbo octopus | **Dumbos**: friendly; a flock leads you along a trail of orbs |
| The female grows a paper-thin shell and floats at the surface | Argonaut ("paper nautilus") | **Argonaut Drift**: "paper boats" of the sea that keep your paper boat company |
| Two-thirds of the neurons are in the arms, which act half on their own | All octopuses | The Kraken's arms attack separately, and in rage they attack together |
| Skin colour shows mood | All octopuses | The Kraken is crimson when angry. Calming it fades it to violet and then blue. The Calm meter shows on its body |
| The Kraken legend: Pontoppidan (1752) said it was big enough to be mistaken for an island | Norse legend | Foreshadowing: a dark "island" ahead in the zone, which then sinks. In the intro, that island opens an eye |
| Horizontal, rectangular pupils; three hearts; blue blood | All octopuses | The Kraken's gold eyes with bar pupils. A log goal called "Three Hearts" |

---

## 3. Place in the voyage

| # | Zone | Length | Tide | Drain/s | Sky |
|---|---|---|---|---|---|
| 6 | Aurora Deep | 5.7 km | 18 | 1.87% | aurora |
| **7** | **Kraken Hollow** | **6.3 km** | **19** | **1.92%** | **moon sinking, ink sky** |

**Difficulty curve.** `AttackDirector.Heat = (Progress / 1.2)^1.6` and `Progress = (Stage + ZoneProgress) / (zones.Length − 1)`. If we only add a zone, the denominator changes from 5 to 6. Every zone would get easier, and the tuning the user has done several times would be lost. Fix (built in step 1): `VoyageDirector.ProgressSpan = 5` replaces `zones.Length − 1`. Progress is 1 at the start of Aurora Deep and 1.2 at its end, so Heat reaches **1.0 by the end of Aurora Deep**. Kraken Hollow (Progress 1.2 → 1.4) **stays at full Heat** for the whole zone. Its extra difficulty comes from its own content (faster tide, tentacles, the Kraken), not from the Heat tables. Every value derived from Progress is already clamped.

Tide 19 rather than 20: tentacles need reading time. Tide is the easiest number to change after a play-test.

### Zone data (`VoyageDirector.DefaultZones()`)

```csharp
new Zone
{
    name = "Kraken Hollow", subtitle = "Something vast is waking in the dark", length = 6300f,
    tideSpeed = 19f, drainPerSecond = 0.0192f, orbValue = 1f / 30f, orbGap = 0.88f, orbReach = new Vector2(0.37f, 0.65f),
    orbChain = new Vector2Int(6, 8), orbBreak = new Vector2(2.2f, 3.0f), wind = 0.3f, seaState = 1.45f,
    fillerInterval = 0.7f, logChance = 0.2f, jellyChance = 0f,
    encounters = new[] { E(Ringlets, 3f), E(DeepReacher, 2.5f), E(Inkjets, 2f), E(Mimics, 1f), E(Dumbos, 0.8f) },
    encounterGap = 3.2f,
    customLook = true, weather = Weather.Calm, sunset = 0f, ambientAurora = 0f, scenerySet = 6,
    // ink-violet fog, low violet ambient, the moon's light dimmed and cold
    atmosphere = Atmo(new Color(0.05f, 0.02f, 0.1f), 0.0010f, new Color(0.22f, 0.12f, 0.4f), new Color(0.12f, 0.06f, 0.22f),
                      new Color(0.03f, 0.01f, 0.05f), new Color(0.7f, 0.6f, 1f), 1.1f),
    seaShallow = new Color(0.14f, 0.05f, 0.36f), seaDeep = new Color(0.01f, 0.004f, 0.04f), seaHorizon = new Color(0.2f, 0.06f, 0.3f),
    seaNear = new Color(0.1f, 0.04f, 0.3f), seaFoam = new Color(1.0f, 0.8f, 1.3f),
    seaBio = new Color(0.4f, 1.8f, 5.0f),      // electric blue: blue-ringed rings, sucker lights
    seaBio2 = new Color(4.6f, 0.5f, 3.0f),     // magenta: chromatophore flashes
},
```

Numbers to settle in the play-test: tide, encounterGap, drain.

### The look

- **Palette.** Ink-black and plum water, with two bioluminescent colours no other zone uses together: **electric blue** (rings, suckers, safe gaps) and **magenta-crimson** (anger, danger). Gold stays the "safe" colour, as it is everywhere else (gap posts). Coral `CourseObstacle.Danger` stays the danger colour.
- **Sky.** Night with no aurora. The moon sinks low and dims through a new zone channel, `moonDim` (0.35). It is a gentler, permanent version of `SkyController.eventDim`. The Ink Tide event pushes it further. When the Kraken is calmed, the moon comes back up (the payoff).
- **Sea state.** A heavy, slow, oily swell (seaState 1.45, wind only 0.3). It should feel like something big is moving underneath.
- **Readability rule.** Darker water must never hide the lane. The creatures and obstacles carry their own glow (sucker lights, rings, eye shine), and the lantern's pool of light does the rest. The Ink Tide event is the only time it gets truly dark, and it doubles orb glow to make up for it.
- **Rules from earlier feedback that apply here.** No rings, outlines, foam or round glows where water touches an object. Danger marks (sucker curves, ring marks) use the existing `BossMoves.Mark` / `EventProps` style, which is approved. Bands are organic archipelagos, never fences or evenly spaced rows.

### Foreshadowing through the zone

This is what makes it the main attraction: the Kraken is present the whole time before you meet it.

| Zone progress | What you see |
|---|---|
| 0% Arrival | The title rises on the horizon, and **one giant arm** curls up behind the wordmark and sinks back (an extra in `ZoneTitleCard`). The moon starts to set |
| 6% Teach | Ringlets only. The sea is beautiful and calm. Dumbos may lead you along an orb trail |
| 20-60% | Far band: giant arm silhouettes (40 m tall) slowly rise and sink 100-150 m away. Mid band: shipwrecks wrapped in arms, argonaut flotillas, den rocks with eyes that follow the boat |
| 44-54% | **The Forest of Arms** set piece |
| 75% Swarm | The sea's bioluminescence pulses in slow waves toward the horizon, like a heartbeat |
| 92% Approach | No encounters. A dark "island" sits dead ahead in the lane, which the course never does anywhere else. It is the Kraken's mantle, and it sinks as you come close |

**As built (step 7).** `Events/KrakenForeshadow.cs` (added by `RunSystems`) runs the beats: `SkyController.moonDim` (the deeper of it and `eventDim` wins) eases to 0.35 over the first 15% and back to 0 once the Kraken is calmed; `GiantArmDecor.Allowed` lets the far arms rise between 15% and 88%; from 72% `VoyageDirector.bioPulse` multiplies the sea's bio colours in a lub-dub every 1.7 s; at 90% the Kraken's head (eye shut) surfaces 300 m ahead in the middle of the lane as a low dome and sinks between 140 and 70 m out. It also builds the scenery set while Aurora Deep is on. `Environment/HollowScenery.cs` builds scenery set 6 at runtime (`AmbientSeaField.EnsureRuntimeSet`): near = den rocks (their octopus watches you), argonauts, borrowed cyan algae as plankton; mid = wrapped hulls, argonaut flotillas, den islets (all copies of the course pieces' visuals on `SeaDecor`, colliders stripped); far = `GiantArmDecor`, 46 m arms on a 17-24 s rise/sway/sink cycle, one every 90 m per side. `ZoneTitleCard` raises one giant arm (base deep under the sea) off the right of the wordmark, 40 m behind it, which curls over the letters and sinks before the title dissolves.

---

## 4. Tentacle technology (the core build)

Nothing in the project is skinned today. All creatures are procedural meshes animated in the vertex shader (`StarlitSeaCreature.shader`, vertex-colour masks). That works for fins, but tentacles need **exact collisions**: house rules say every mark is the exact danger and every attack can be cleared. So tentacles get their own small system.

### `Creatures/TentacleRig.cs` (new)

- **Spine.** 14-18 joints. Their pose comes from a few readable parameters, not physics: `baseYaw, rise (0 under water to 1 upright), curl (tip spiral), reach, whip (a travelling wave), lean`. Each attack sets these over time, so the motion is designed and identical every time, which the telegraphs need.
- **Skin.** A tapered tube swept along the spine with parallel-transport frames: 10 sides × ~30 rings ≈ 300 vertices per arm, rewritten each frame with `Mesh.SetVertices`. Eight arms ≈ 2,400 vertices on the CPU, roughly 0.1-0.2 ms. This costs less than skinning, needs no bones or bind poses, and the hitbox matches the visible shape exactly.
- **Suckers.** Two rows of small domes on the underside. They are baked into the same mesh as **vertex-colour glow masks** (the B channel, as in the creature shader), so they cost no extra draws. A `_Light` per-arm property lights them up in sequence: the **colour wave** telegraph that runs from base to tip.
- **Hits.** `TentacleRig.Hits(point, pad)` is the distance from the boat to the spine segments that are under the creature's `safeHeight` (1.1 m). An arm arching *over* you is harmless, as a breaching whale is. Course pieces also get a chain of 3-4 trigger capsules that follow the spine, so `BoatController.OnTriggerEnter` works unchanged.

### `Effects/OctopusKit.cs` (new, runtime mesh builder, like `ObstacleKit` and `BoatModel`)

- Mantle: a lofted, slightly bulbous sack. Head and eyes: two raised domes with **horizontal bar pupils**. Arm-base web: a translucent skirt with glowing veins.
- One builder at several scales: Ringlet 1.2 m, Inkjet / Mimic 3 m, Reacher arm 14 m, Kraken mantle 12 m with 30 m arms.
- Argonaut shell: port `CreaturesBuilder.NautilusMesh()`. It is editor-only today and its nautilus "doesn't belong", but an argonaut is a surface octopus, so the mesh comes back with a purpose.

### `Shaders/StarlitCephalopod.shader` (new, started from `StarlitSeaCreature`)

The existing creature shader's lighting (toon banding, wet highlight, iridescence, rim) plus:
- **Chromatophores.** Animated mottling (Voronoi cells that grow and shrink) and a **passing-cloud** band that travels along the arm's U coordinate. Speed and colour are driven per renderer, and it doubles as the telegraph.
- **Mood.** `_Mood` 0..1 blends crimson-magenta (angry) to blue-violet (calm). For the Kraken it follows the Calm meter.
- **Sucker photophores.** Glow from the B mask × `_Light` wave, electric blue.
- Depth and DepthNormals passes, as in the creature shader. **Windows:** keep `#pragma target 3.5` with the `StarlitNoise.hlsl` four-load path (the pink-shader bug), and grep the Win64 log for "Shader error".

---

## 5. Obstacles

### New pieces (`ObstacleKit.Piece`)

| Piece | Role | Look |
|---|---|---|
| `DenIslet` | islet (span 3) | dark basalt with violet coral and an **octopus den**. Two gold eyes in the den track the boat and blink (extra, 30% of copies) |
| `DenRock` | round filler | a smaller den rock, with eyes in some copies |
| `Argonaut` | round, floats | a paper-white spiral shell with a small octopus peeking out. Drifts and bobs |
| `ArmTip` | post / round | an arm tip standing out of the water, swaying slowly, with glowing suckers. Static danger |
| `WrappedHull` | long filler (replaces the log) | a sunken hull with an arm coiled around it. The classic kraken picture |
| `Arm` | moving course piece | a full `TentacleRig` arm driven by the course motions below |

### Reusing the course motions

`CourseObstacle` already has the timing, telegraphs and fairness for Slide, Spin, Topple, Rise and Pulse. The `Arm` piece **reuses those states** and only changes how they look:

| Existing motion | Arm version | Telegraph |
|---|---|---|
| Rise | the arm **bursts up** out of a boil of bubbles | a curve of sucker lights on the water (instead of spikes) |
| Topple | the arm **slams down across the lane**, then slides back under and can rise again | a colour wave runs down the standing arm, and the landing line lights up |
| Spin | a **sweeping arm** lying on the water, turning like a turnstile | the suckers pulse in time with the sweep |
| Pulse | **grasping pair**: two arms curl shut over a channel and open again | the arms tense and flicker crimson just before closing |
| Slide | an arm tip glides from side to side | — |

So gameplay risk is low. `RowGap`, `MaxSolid`, `AddSideOpenings` and every rule from the passability pass apply unchanged.

### Zone palette (`ObstacleCourse.PaletteFor(6)`)

```
islets = DenIslet   round = DenRock, Argonaut, ArmTip   longs = WrappedHull   posts = ArmTip
loose = Argonaut, WrappedHull, ArmTip   slider = Arm   toppler = Arm   hasSlider, hasToppler
isletShare 0.38, longShare 0.15, markerChance 0.3
```
Filler: `FillerSets[6] = { DenRock, Argonaut, DenRock, ArmTip }`, `FillerLongs[6] = WrappedHull`.

### Set piece: **The Forest of Arms**

> *"The arms are waking. Watch the suckers' light."*  Tint: magenta-violet.

Rooms (shuffled per run, arch ends kept): `Arch` (two arms crossed overhead) → `Rising` → `Topple` (slams) → `Turnstile` (sweeping arm) → `RuneGates` (grasping pairs) → `Doors` (two arms closing from the sides) → `Arch`. This is the longest set piece; the reward stays at +10% light, 1200 points and 0.2 level XP.

---

## 6. Creatures (five new encounter kinds)

They live in one new `Creatures/Octopus.cs : Obstacle`, with a `Kind` and the house hunting rules: 1-3 telegraphed attempts, aim locks when the caution sign appears, solid only during the strike, a stun gives orbs, and creatures regroup after a stun. `EncounterDirector` gets five routines, and `AttackDirector.Warn` / `CautionWindow` is used for every strike.

| Kind | Animal | Pattern | Escape (for `CautionWindow`) | Filler |
|---|---|---|---|---|
| **Ringlets** (signature) | blue-ringed | 5-9 small octopuses drift as a loose bloom (like the jelly bloom). When you pass close ahead, one **flashes its rings** (0.35 s, electric blue) and darts in a straight line at your predicted spot. One dart each, two from mid-zone. Low damage. Teaches "flash means move" | 2.0 m | 0.6 |
| **Deep Reacher** | giant Pacific | A curve of **sucker lights** surfaces ahead where you are heading. It follows your course for 60% of the warning, then locks white. An arm erupts and slams along the curve. 1-3 attempts, each curve different (S, hook, straight across with an end) | 2.2 m from the curve | 0.5 |
| **Inkjets** | common octopus | 2-3 surface at the lane edge, their mantles pulse, and they **jet** across the lane along a marked line (the line rule from Frostfin, but quick). They leave an ink cloud, and from mid-zone sometimes a **decoy** (a dark octopus shape that dissolves). | 2.4 m | 0.6 |
| **Mimics** | mimic octopus | A mimic poses as an orb **beside** a chain, never in it. Tells: no star flare, it bobs off the sea's rhythm, and there is a faint magenta tinge. Night Eyes shows it plainly. At about 11 m it unfurls (arms spread, colour flash) and lunges 2 m sideways toward you. Dodge or stun it and it **drops 3 real orbs**. At most one per chain; none in the teach beat | 2.0 m | 0.8 |
| **Dumbos** (friendly) | dumbo octopus | A flock of 4-6 flaps its ear fins ahead of the boat and leaves an easy orb trail. They are never solid. This breather is for wonder and pacing, like the Bow Riders | — | 0.7 |

**Ink clouds.** Soft, noise-broken puffs just above the water (a few large particles, dark violet with a few glitter motes). They have **no hard edge and no ring**. While the boat is inside one, light drains ×1.5 and the screen edges close a little (the `LightVision` darkness volume). Ink never hides an obstacle: pieces inside a cloud keep their glow. It costs light, not hits.

**Marked Hunters activity.** From this zone, the activity marks **Deep Reachers** instead of orcas (`Activities.cs:280`).

**As built (step 4).** Every octopus is an `Octopus : Obstacle` (`Creatures/Octopus.cs`), built once from `OctopusKit` into an inactive template (`OctopusCreatures`) and pooled; `EncounterDirector` has the pool filled one octopus at a time during the zone before. Hits are analytic: darts, jets and lunges test the boat against their path, and the Reacher's arm tests its own spine (`TentacleRig.Hits`). Only one Reacher curve is on the water at a time (the next may surface as an arm comes down). The ink cloud's drain is read in `DifficultyManager.DrainPerSecond` (`InkCloud.DrainMul`) and its darkness in `LightVision` (`InkCloud.Darkness`); at most three clouds are out at once.

**Reworked after the first play-test (octopuses now hunt like octopuses).** The first build read as jellyfish (drifting blooms that dart), and the user sailed past everything. Now, from octopus field studies (the pounce, the web-over / parachute attack, arms reaching out of a den) and the kraken legend (arms latch onto the ship and drag it): Ringlets lurk half-sunk and dull, stalk the line you sail, flare their rings and pounce through the air onto a red circle; Inkjets jet at a red-marked spot and throw their web over it; Mimics creep toward your line disguised and leap up to 3.6 m; the Reacher's den surfaces beside your course, its arm rises, leans at you while a red path follows you (locking at the caution sign), lashes flat along it anywhere within its 9.5 m reach and, on contact, coils round the boat and drags it toward the den. A landed hit becomes a GRAB (`BoatController.Grab`: helm at 30%, dragged toward the holder, lantern drain x2.5 via `BoatController.HoldDrainMul`); a dash tears free (`OnBreakFree`) and stuns a clinging octopus. Course arm tips (`Gameplay/ArmReach.cs`) reach for the boat within a 6.5 m circle round their base the same way, and toppling arms (`CourseObstacle.aimsAtBoat`) turn to fall at the boat when it is in reach. Every attack path, octopus and boss alike, is now red (`SeaEventDirector.Danger` / `DangerLocked`; the boss `Mark` class and `Slam` force it). Bot-checked at Heat 1 with a boat that never steers: Ringlets, Reacher, Inkjets, Mimics and arm tips all land hits and grabs.

---

## 7. Sea events (deck of three; two run per visit)

| Event | Kind | What happens | Clean run |
|---|---|---|---|
| **Argonaut Drift** | gift | Argonauts rise to the surface at night ("paper boats" of the sea) and drift in loose flotillas around your paper boat. Each one carries a pearl of light: brush past to take it (an orb worth 40%). A few ride alongside for a while. No damage. This is the zone's beautiful moment | — |
| **Ink Tide** | hazard | The Kraken's ink spreads over the sea. Over 5 s the moon disappears (`moonDim` + a violet `eventFog`), and only living light shows: sucker curves, rings, orbs. Deep Reachers strike from the dark, telegraphed by sucker light alone. For 20 s every orb gives double light and glows brighter | +12% light, 500 points |
| **The Watcher** | hazard, foreshadows the boss | A vast eye opens on the horizon. Its gaze is a soft beam that sweeps the water: lit air above, a gentle brightening of the sea's glitter, **no disc on the water**. If you stay in the gaze for more than 0.8 s, an arm strikes where you were (marked, so you can still dodge). Move between the dark gaps. The eye closes after 25 s | +12% light, 500 points |

Register them in `SeaEventDirector.Decks()` under `"Kraken Hollow"`, in a new `Events/KrakenHollowEvents.cs`.

**As built (step 5).** `Events/KrakenHollowEvents.cs` (ArgonautDrift, InkTide, TheWatcher) plus `Events/ArgonautDrifter.cs`, registered under "Kraken Hollow" (F4 now cycles a deck of any length). Argonaut Drift: flotillas of 4-7 argonauts (the course argonaut's look with its behaviour and colliders stripped) each holding a real orb worth 1.4x, drifting sideways together; three times one swims alongside the boat and hands over its pearl; a count of pearls taken at the end; `SeaEvent.SeaLashes` is false so the sea never strikes during it. Ink Tide: 5 s fade to dark (`eventDim`, violet `eventFog`, `LightVision.EventDarkness` 0.45), 2 Reacher dens (3 above Heat 0.6) with 2-3 strikes each, double light per orb, +12% light / 500 for no hits. The Watcher: the Kraken's head side-on on the horizon (175 m, x5.5), one vast glowing eye that opens; its gaze is a faint shaft from the eye plus a soft pool of light in the air at your row (nothing on the water); it sweeps the lane, slows when it finds you, warms toward red, and after 0.8 s in it a Reacher strikes at your lane position with its path locked from the start (`Octopus.BeginStrikeAt`); a second gaze from 11 s; +12% light / 500 for no hits. Bot-checked with screenshots: all three run, the Watcher's arm strikes a boat that sits still.

---

## 8. The boss: **The Kraken**

A new `Events/Kraken.cs`. It is a `Boss`, not a `PuppetBoss`, because there is no prefab to scale up. It still uses `BossMoves.Mark`, `Warn`, `StrikeAt`, `BossBody`, the Calm meter, Rage and `Quiet` the same way. It is immune to stuns except during its eye phase, like the other guardians' close glides.

**Scale.** Mantle 12 m, arms up to 30 m. It stays 35-45 m ahead, mostly under water. Only the top of the mantle, the eyes and the arms break the surface. The boat is 3 m, so the size difference does the storytelling.

**Mood in its skin.** It starts crimson. Every phase you survive pushes `_Mood` toward blue. Rage flushes it crimson again. You can read the fight from its colour as well as from the Calm meter.

### Intro (about 6 s, the main-attraction moment)
The sea goes still, and the music drops to a low drone and slow, distant taiko. The dark "island" that sank in the approach beat rises again 60 m ahead. Water pours off it, and it **opens one eye** (gold, bar pupil). The eye looks *at the boat* as it moves. Eight arm tips rise in a ring around the lane far ahead. Boss sting. Title: **THE KRAKEN**.

### Phases (each worth 25% of the Calm meter; Rage adds arms or speed)

1. **The Arms Wake.** *"The arms rise. Pass between them before they fall."* Pairs of arms rise from both sides of the lane, high enough to form a gate. The gap sits between two gold sucker-lights. A **colour wave** runs down both arms, the landing lines light up, and they slam down across the lane, leaving only the gate. 4 pairs; gates 9 m → 6.5 m; 5 pairs in Rage. Escape = distance to the gate edge.
2. **The Sweep.** *"An arm sweeps the sea. Get beyond its reach."* One arm lies on the water at the lane edge and sweeps across your row in an arc. A **gold post** marks the end of its reach, and you get past it. Next, the same from the other side. Last, both at once, leaving a gap in the middle (gap 8 m → 6 m). The sweep angle locks when the sign shows.
3. **Ink and the Eye.** *"It hides in its ink. Watch for the sucker lights."* It inks (Ink Tide, lighter version). Three Deep Reacher curves come from the dark, follow, lock and slam, while a few Ringlets dart. Then **the eye surfaces beside you** for 6 s, close and huge (the stun window; a stun gives +calm and drops orbs, as `BossStunned` does). Then it sinks, and the ink clears.
4. **The Embrace.** *"Its arms close around you. Find the way out."* Six arms surface in a **ring around your row** (as the Storm Singer's great net, but with arms). One **opening** is marked by gold suckers, and it drifts. The ring tightens over the warning, and you leave through the opening before it closes. Two embraces, the second with the opening on the far side. In Rage the ring closes 20% faster. It ends with one great overhead slam along a locked line.

**Ring strikes (`Boss.Strikes`).** Instead of the generic rings, the Kraken's background strike is a single **arm tip that stabs down** on a small mark. It is held off while `Quiet` (any big attack) runs, so there is one danger to read at a time.

**Damage.** Same scale as the Star Whale (0.15-0.25 per strike before `BossDirector.Hit`'s heat multiplier and the 0.4 cap).

### Outro (the payoff)
Its colour runs all the way to calm blue. It looks at the boat once more, and the eye softens (the pupil rounds out). It lets go a great cloud of **glowing** ink that bursts into motes (`SeaStardust`) and a ring of orbs, then sinks. **The moon rises again** (`moonDim` → 0), argonauts surface around the boat, and the calmed sting plays. Then the voyage loops to Glow Reef.

**As built (step 6).** `Events/Kraken.cs` (a `Boss`) + `Events/KrakenEyeBody.cs`; `BossDirector.For(6)`, `HasBoss` up to 6; Shift+F9 fights it. The head is `OctopusKit.BuildHead(KrakenSpec)` turned side-on so one eye faces the boat, 40 m ahead with the eye 1.2 m above the water, following the boat with its gaze; its `_Mood` follows the Calm meter (flushed crimson for 3 s on each rage). Ten 35 m `TentacleRig` arms (2.3 m base radius, `taper` 0.75 so they stay thick most of the way, then whip to a 0.3 m tip) are pooled for the attacks. Every attack places them with `Kraken.Emerge`: the arm comes straight up out of the sea with its base deep under the water (the rig's new `Pose.root` keeps that part straight), and a fold at the waterline (`Pose.bend` over `bendSpan`) rears it back or lays it flat along the water, so you only ever see a whole arm coming out of the deep, never a cut base. The Arms Wake gates no longer aim at the boat: each one is 7.5-13 m to one side of the last (mostly zigzagging) within 38% of the middle, so you have to steer for every gate. The Embrace arms rise one after another, each a little off its slot with its own height and lean, arch in over the boat with coiled tips and fold down over the middle when the ring shuts; the course's own Kraken arms use `ObstacleKit.KrakenArm` (1.4x radius, taper 0.9, still inside their colliders), and the great slam's mark is 2.3 m wide to match; arm hits use `TentacleRig.Hits`, except the sweep (an angle-crossing test, so a fast sweep can't skip the boat between frames) and the web/ring checks. The lane is 48 m wide (`PlayArea.ObstacleHalfWidth` 24), so Arms Wake gates stay within 40% of the middle (the arms always reach their edges), sweeps reach at most Lane+6 m from their edge (the far side is always safe) and start from the side you are on. Ink and the Eye spawns 3 Reachers and 3 Ringlets (4 in rage), sends the Ringlets away before the eye comes up 12 m beside you and 16 m ahead (the ink thins to 55% so it shows); `KrakenEyeBody` is stunnable only then. The Embrace is 9 arms on a 10-slot ring (radius 12 to 2.4 m) with a red web between them; touching the web or an arm is a hit, being inside when it shuts is a hit. The great slam uses `BossMoves.Mark` (1.8 x 10 m). Background strikes stay the generic red rings (held while `Quiet`); the arm-tip stab variant is not built. Bot-checked with screenshots of every phase, the eye and the outro; a boat that sits still is hit by the sweeps, the embraces and the slam.

---

## 9. Sound and music (procedural, soothing rule kept)

- **Zone piece** (`MusicComposer`, index 6): **E♭ dorian, 56 bpm**, the slowest and lowest piece. Bowed bass drone, glass harmonica, a slow music-box motif that appears and disappears, soft frame drum and brushes only (no heartbeat: it was taken out in the soothing pass), deep cello glides instead of whale moans. `ZoneKey[6] = 51`, `ZoneMinor[6] = true`. Warmth stays at 5500, and nothing goes above the existing centroid targets.
- **Boss piece:** 92 bpm (slow and heavy, unlike Storm Singer's 120). Taiko, low brass swells, a string ostinato in 3+3+2 that feels like arms coiling, and choir in rage.
- **Ambience** (`SoundBank.ZoneAmbience(6)`): deep groans of the sea, bubble streams, a soft "pop" of suckers far away, a slow tidal swell.
- **As built:** `MusicComposer.KrakenHollow()` (bed: glass harmonica pad, bowed drone, music-box motif `A..B.a..`, `CelloGlides`, sparkles; drive: frame drum, brushes, plucked bass, long strings), `ZoneKey[6] = 51` minor, `AudioManager.KeyShift[6] = -3`; boss zone 6 swaps the spiccato ostinato for a 3+3+2 one. SFX are `AudioManager.SeaCue` RingFlash, Jet, Ink, ArmRise, Slam, EyeOpen.
- **SFX:** ring flash (soft glass ping), jet (low whoosh), ink (muffled bloom), arm rise (water pouring), slam (low, warm thud, low-passed like other splashes), eye open (a deep exhale).

---

## 10. The wordmark (`tools/wordmarks/generate_wordmarks.py`)

`kraken_hollow.png`, 1600×520, BOTTOM = 0.82, Cinzel Black with tall first and last letters, and **HOLLOW** spaced underneath. This follows the house style.
- **Motif built into the letters.** The leg of the **K** becomes an arm that sweeps under **RAKEN** and curls up past the **N** into a spiral tip. Glowing sucker dots run along its underside.
- Letter fill: a gradient from magenta-violet to ink blue. The second word is pale blue-violet.
- One gold **eye** with a bar pupil sits in the second **O** of HOLLOW. Small and quiet.
- Flat glowing light only: no bevel, extrude or chrome. Add it to `ZONES` and render `preview.jpg`.

---

## 11. Meta and UI

- **Captain's Log:** `zone7` "Into the Hollow": reach the seventh zone (3 pearls). `kraken` "Three Hearts": calm the Kraken (3 pearls). `star_whale`'s line already says "sixth zone", which stays correct. `HandleZoneStarted`'s `Mathf.Min(6, …)` becomes 7. `finalboss` stays tied to the Star Whale (Stage ≥ 5), and a new `krakenboss` uses Stage ≥ 6.
- **Leaderboard:** no change (`maxZone` is 99).
- **Playtest keys:** **F9** = Kraken now, **Shift+F9** = jump to Kraken Hollow's set piece.
- **Card (optional, later):** an "Ink Sac" ability that drops an ink cloud behind the boat and blinds hunters that swim into it. Skip it unless you want it.

---

## 12. Integration checklist (every place that assumes six zones)

| File | What to change |
|---|---|
| `Core/VoyageDirector.cs` | add the zone to `DefaultZones()`; add the `Ringlets…Dumbos` values to `EncounterKind`. **Append any DefaultZones entry missing from the scene's serialized `zones` at Awake** (ApplyCodeTuning only matches by name, so without this the 7th zone never appears and no scene rebuild is needed); `ProgressSpan = 5` in `Progress` (l.196); new `moonDim` look channel |
| `Environment/SkyController.cs` | `moonDim` (zone) beside `eventDim` (events) |
| `Environment/AmbientSeaField.cs` | add scenery set 6 at runtime (the editor-built `zoneSets` has 6 entries): far giant arms, wrapped wrecks, argonaut flotillas, den rocks, drifting sucker-light plankton |
| `Audio/AudioManager.cs` | clamps `0, 5` at l.300, 488, 595, 600 → `zones.Length − 1` |
| `Audio/MusicComposer.cs` | `ZoneKey` / `ZoneMinor` arrays, `Zone()` and `Boss()` clamps, `BossPiece` bpm array and per-zone switches, the new `KrakenHollow()` |
| `Audio/SoundBank.cs` | `ZoneAmbience` clamp (l.418) + case 6 |
| `Gameplay/ObstacleKit.cs` | 6 new pieces, `Span`, `IsLong`, `IsIslet` range (keep the islets contiguous in the enum) |
| `Gameplay/ObstacleCourse.cs` | `PaletteFor` / `SetPieceFor` clamps (l.1032, 1081) + case 6; `FillerSets` / `FillerLongs` entries |
| `Gameplay/CourseObstacle.cs` | arm visual driver for each motion state; capsule chain |
| `Events/BossDirector.cs` | `For()` case 6, `HasBoss` (l.172) to ≤ 6 |
| `Events/SeaEventDirector.cs` | deck entry `"Kraken Hollow"` |
| `Events/Activities.cs` | Marked Hunters: Reachers in zone 7 |
| `Creatures/EncounterDirector.cs` | 5 routines in `Run()`; prewarm the new templates |
| `Core/VoyageLog.cs` | 2 goals, the zone cap, the kraken stat |
| `Core/PlaytestKeys.cs` | F9 / Shift+F9 |
| `UI/ZoneTitleCard.cs` | the arm that rises behind the title (Kraken Hollow only) |
| `Resources/Wordmarks/kraken_hollow.png` | from the generator |
| `docs/gameplay.md`, `README` | zone table, boss table, 7 zones, ~30 km voyage |

Everything new is added at runtime (RunSystems pattern, code-built meshes and materials, shaders in `Resources`), so **the scene file does not need a rebuild**.

---

## 13. Build order (lean mode: a compile check per step, you play-test feel)

| Step | What | You can test |
|---|---|---|
| 1 | **Foundation:** zone data, the runtime zone append, `ProgressSpan`, every clamp in §12, placeholder pieces and music (Aurora Deep's) | sailing from Aurora Deep into Kraken Hollow, looping after it |
| 2 | **Tentacle tech:** `TentacleRig`, `OctopusKit`, `StarlitCephalopod.shader` + a capture of one arm and the Kraken head | how the arms look (the riskiest visual: check it early) |
| 3 | **Obstacles:** 6 pieces, arm motions, palette, filler, Forest of Arms | the course and the set piece |
| 4 | **Creatures:** Octopus.cs, 5 encounters, ink clouds, Marked Hunters | fairness and feel of each creature |
| 5 | **Sea events:** Argonaut Drift, Ink Tide, The Watcher | F4 |
| 6 | **The Kraken:** intro, 4 phases, rage, outro | F9 |
| 7 | **Presentation:** scenery set, foreshadowing beats, title arm, wordmark, music, ambience, SFX | the full zone |
| 8 | **Wrap-up:** log goals, docs, perf run (`-starlitDiag -starlitZones`), Windows shader check, one bot run through zones 6 → 7 → loop | a build |

---

## 14. Risks and how to handle them

- **Performance.** The MacBook Air is GPU-bound (~42-45 fps, Aurora Deep worst). This zone has no aurora and no storm, so the sky is cheaper. The budget is ≤ 8 live arms on the CPU (one material, no transparency on the arms), ≤ 3 ink clouds, a few large particles. Measure with `-starlitCost` in step 8.
- **Darkness versus readability.** `moonDim` is capped at 0.35 outside Ink Tide, and everything dangerous glows. If the play-test reads as too dark, `moonDim` and `atmosphere` are the knobs.
- **Difficulty.** It is the hardest zone by design (full Heat, fastest tide), but every attack keeps the caution-window rule and a defined escape. The knobs are tide, `encounterGap`, the Reacher attempt count, and Mimic frequency (can be set to 0).
- **Procedural organic shapes can look blobby.** That is why step 2 is a dedicated look check before anything uses the arms. Arm silhouettes depend most on taper (a thick base, a whip-thin tip), the curl at the tip, and the sucker rows.
- **Mimics can feel unfair.** They are never inside a chain, have three tells, Night Eyes reveals them, and they reward a dodge. If they still annoy you, set their weight to 0.
