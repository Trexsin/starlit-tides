# Gameplay and tuning

## Core loop

The boat's light (`LightMeter`, 0 to 1) drains every second. Orbs refill it, collisions take a chunk out of it, and the run ends when it reaches zero. Score is distance plus orbs (multiplied by the combo) plus bonuses such as near misses; the Starburst power-up doubles everything for a few seconds.

Controls are in the [README](../README.md#controls). The boat steers at up to 12.5 m/s sideways and 6 m/s forward or back (`BoatController`), easing toward the stick over about a fifth of a second, so it feels light but not twitchy. The dash (24 m/s) moves left, right, forward or diagonally, has a 2.5 s cooldown and makes the boat untouchable for 0.2 s. A hit knocks the speed out of the boat: the sea drops to 45% of its speed (and steering to 70%) for about a third of a second, then picks up again over 1.6 s (`hitSlowdown`, `hitSlowHold`, `hitRecovery`). Holding forward speeds the whole sea up by up to 35% (more distance for the same light); holding back slows it by up to 20%.

## Levels and cards

Every orb also gives XP (`LevelSystem`): 1 per orb, +0.5 for each step of the combo multiplier, +2 for a secret orb, double during Starburst, times the XP bonus from cards. The next level needs 6, 10, 14, 18 ... XP (6 + 4 per level), which keeps level-ups coming at about the old pace now that orbs are scarcer.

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

A run is split into six zones by `VoyageDirector`. Zones are measured in **distance**, about 24 km a voyage: a zone ends where it ends, however fast you sail. At normal speed Lantern Bay takes about 4 minutes, Glow Reef 4.5 and every later zone about 5.5. After Aurora Deep the voyage loops back to Glow Reef, adding 2 m/s of tide speed per loop (up to 24 m/s) and a little more drain; the lengths stay the same, so later loops pass faster.

| # | Zone | Length | Par | Tide | Drain/s | Orb value | Wind | Waves | Encounters |
|---|---|---|---|---|---|---|---|---|---|
| 1 | Lantern Bay | 1.8 km | 3:45 | 8 m/s | 0.031 | 12.5% | none | calm | rocks and logs; bow-riding dolphins; a lone sea turtle; hidden orbs in the lighthouse beam |
| 2 | Glow Reef | 2.7 km | 4:30 | 10 | 0.035 | 10.8% | 0.1 | calm | moon-jelly blooms, sea turtles surfacing |
| 3 | Sunset Channel | 3.9 km | 5:25 | 12 | 0.039 | 10% | 0.3 | x1.15 | dolphin pods, manta rays |
| 4 | Orca Strait | 4.5 km | 5:21 | 14 | 0.042 | 9.2% | 0.45 | x1.3 | orca hunts, orca wave-wash |
| 5 | Storm Reach | 5.1 km | 5:19 | 16 | 0.045 | 8.5% | 0.8 + storm | x1.7 (storm) | humpback bubble-net lunges, lion's mane jellies, the giant whale |
| 6 | Aurora Deep | 5.7 km | 5:17 | 18 | 0.048 | 8% | 0.55 | x1.35 | everything, mixed |

The full voyage takes 18 to 29 minutes depending on how you sail: full throttle is x1.35 speed, the brake x0.8, and the boat can't stop.

### Par time and the rising dark

Each zone's **par time** is its length at the zone's normal speed plus 5% slack, so sailing at normal speed never sets off the dark (cards that change the speed change par too). Before par nothing happens. Past par the dark rises:

- the light drains 10% faster for every 10 s over par (up to x2.5)
- after 30 s over par, one more hunter may strike at once
- the screen edges darken, through the same darkness volume that `LightVision` uses for a dying light (up to 55% of its strength)

Finishing **under par** pays a score bonus of 500 points, up to 2,500 the further under you are, with an "UNDER PAR" popup. Speed is a real choice: going fast saves light per metre and keeps ahead of the dark, but leaves less time to react and makes chains harder to catch; going slow is safer to steer but costs light.

A boss holds the zone with `HoldProgress`: the sea keeps moving, but the zone's distance and clock stop until it's over (see Bosses).

### Beats (`PacingDirector`)

Inside a zone, `PacingDirector` runs a short script of beats at distance marks, so something new happens every 30-45 s:

| Beat | Starts at | What happens |
|---|---|---|
| Arrival | 0% | the zone banner and calm water, no new hazards (not in Lantern Bay, which has the intro and grace period) |
| Teach | 6% | only the zone's signature creature (the first in its encounter list) |
| Activity | 22% | an optional challenge; until activities exist, ordinary encounters |
| Sea event | 40% | one of the zone's sea events (below); zones without events run ordinary encounters |
| Hunt | 55% | mixed creatures, gaps between encounters x0.65 (Lantern Bay's beats change the gaps but show no banners) |
| Swarm | 75% | gaps x0.4, and one more hunter may strike at once (from Glow Reef on) |
| Approach | 92% | no new encounters, calm water before the end (the boss slot) |

It also watches how the run is going:

- **Struggling** (three hits within 20 s, or the light under 30%): a 9 s **breather** with no new encounters and a long, easy reward chain. At most one every 75 s, never mid-encounter, never in the arrival or approach.
- **Cruising** (light over 75%, no hit for 40 s): encounter gaps x0.8.

The music's intensity follows the beat (calm in arrival and breathers, loudest in the swarm). Other systems can listen to `PacingDirector.OnBeatStarted`.

### Sea events (`SeaEventDirector`)

When the sea-event beat starts, one of the zone's events is drawn from its deck (shuffled per run, so a zone visited again on a later voyage gets the other one) and runs for 20-30 s. If a creature encounter is still on, the event waits for it (up to 10 s). No new encounters start while an event runs, and no breathers interrupt one. A banner names it and the progress bar says what to do.

| Zone | Event | What happens | Clean run |
|---|---|---|---|
| Lantern Bay | Lantern Festival | The village sets its sky lanterns free. They rise and drift over the lane, and most drop a spark of light (an orb worth 60%) onto the water. A gift. | |
| Lantern Bay | Sea Fog | Fog rolls in over 5 s, holds 18 s and clears (`SkyController.eventFog`: dense fog, mist from 8 m). A few more rocks; each hazard lights a ring on the water as it comes out of the fog. | +12% light, 400 points |
| Glow Reef | The Jelly Queen | A giant lion's mane hovers 30 m ahead; her bell swells with every call and lash. She calls bands of moon jellies, each with a gap (30%). Four tentacle sweeps (five once enraged): a row of violet lights drifts in to your row, with a gap between two golden posts (9 m, then 6 m); be in the gap when it arrives (40%). Her bell sinks low 9 m ahead of you (stun her; she drops orbs), then she stings a 4 m ring under her as she rises (30%). |
| Glow Reef | Jelly Swarm | Three bands of moon jellies drift across the lane on their own currents, 7 s apart, each with one gap (an orb in it). A third of them sting. Rocks thin out. | +8% light, 400 points |
| Sunset Channel | The Manta Matriarch | A manta 2.4 times life size, glowing sunset orange. Three breaches: her shadow and a 4.2 m mark follow your course for 60% of the warning, then lock white; she leaps from ahead of the mark and belly-flops on it (40%). Two daughters (three once enraged) join in while she breaches twice more (30%). She glides close alongside (stun her), then two fast breaches (30%). |
| Sunset Channel | Bait Ball | Two balls of silver fish swirl down the lane, one on each side, each ringed by 8 orbs. As each nears, three dolphins dive through it and across your path (and a manta breaches on the second). | |
| Orca Strait | Frostfin | An orca matriarch 1.6 times life size, glowing ice blue. Her pod of three (four once enraged) circles ahead and takes turns to charge (30%). Four charges: a line of lights runs down the lane from her to your row, follows your course for 60% of the warning, then turns white and locks; she rams down it and hits anything within 2.6 m of the line, then sounds (30%). She spyhops beside you (stun her), then three tail slaps: she lies head-down beside a 3.4 m mark, tail high over it, and brings it down when the mark reaches you (30%). |
| Orca Strait | Ice Floe Maze | Twelve rows of flat ice floes, 15 m apart, each with one 8.5 m channel that wanders up to 7 m from row to row. Orbs mark every other channel. Rocks almost stop. | +12% light, 500 points |
| Storm Reach | The Storm Singer | A humpback 1.3 times life size with two calves (0.7). The calves surface across the lane showing their backs, one at a time, then side by side with a 5.8 m gap between golden posts (30%). Three high breaches: a whale-shaped mark follows your course, locks white as she leaves the water and stays until she lands on it (the whole flight is your time to get out); from the second, a bolt lands just after her where you'd dodge to (30%). She rests at the surface singing and blowing (stun her), then one great 7 m net closes around your row and she lunges up through it and falls back on her side (30%). |
| Storm Reach | Giant Swells | Four huge swells lift the sea (`OceanController.swell`), so the boat slides on the slopes and the helm goes light. A line of six orbs rides each crest. | +10% light, 500 points |
| Aurora Deep | The Star Whale | A whale 1.7 times life size (24 m) with two calves, the finale. Four rows of stars (five once enraged) fall out of the sky across the lane, each row with a gap between two golden posts (8 m, then 6.5 m) (25%). Her pod surfaces around you: a calf's back, a calf breaching on you, her own 24 m back across the lane, then two calves with a gap between them (30%). She breaches on you twice, glides close (stun her), then breaches once more, faster (30%). |
| Aurora Deep | New Moon | The moon sets below the horizon; moonlight, ambient light and haze go dark (`SkyController.eventDim`) and the screen edges close in. For 21 s every orb gives double light. | |

Lightning, meteors and whirlpool cores hit through `BoatController.TakeHit`, so the shield, dash and hit invulnerability all work against them. Ice floes are rocks reshaped at runtime into wide slabs with an icy material. Events spawn their visuals through the director's helpers (orbs, glowing props that drift with the sea, ripples) and restore anything they change in `Cleanup()`, which also runs if the run ends mid-event.

### Activities (`ActivityDirector`)

Once per zone, at the activity beat, a beacon (a pillar of light with a ring on the water, in the activity's colour) appears ahead and the progress bar names it. Sail into it to take the challenge on; sail past and it's gone. Lantern Bay always offers Lantern Gates (the tutorial); after that activities come from a deck shuffled per run. While one runs, its own line under the progress bar shows how it's going. The best reward is a free level (a card pick).

| Activity | What happens | Reward |
|---|---|---|
| Lantern Gates | Seven gates of two glowing posts, 30 m apart, each up to 9 m sideways from the last. A gate you pass through lights gold (+2% light); a missed one goes dark red. | All 7: a free level, +10% light. 5-6: +6% light, 500 points. Less: 120 points a gate. |
| Hold the Light | A ring of 16 lights (5 m radius) drifts from side to side at the boat's row. Inside, it charges over 20 s and lights up gold; outside, it drains slowly. Creatures come more often meanwhile. 45 s to fill it. | A free level, +15% light. |
| Lost Lanterns | Five unlit lanterns drift down the lane, 28 m apart. Touch one to relight it and it follows in your wake; every hit puts the last one out. They pay at the zone's end. | Each: +3% light, 250 points. All 5: a free level. |
| Marked Hunters | Three hunters marked in gold: a dolphin pod (zones 1-3) or orcas (from Orca Strait). Stun one with a burst of light, or survive its passes untouched, and it's taken; one that hits you escapes. No other encounters meanwhile. | All 3: a free level, +8% light. Otherwise +3% light and 300 points each. |

### Bosses (`BossDirector`)

When the boat reaches the end of a zone with a boss, the zone holds (`VoyageDirector.HoldProgress`): the sea keeps moving, but the distance and the par clock stop, and no new encounters, events or rocks crowd in (filler drops to 35%). The boss attacks in phases. Each phase you survive fills its share of the **Calm meter** (all of it without a hit, 60% after one hit, 30% after more), scaled so a round of phases with no hit fills the meter. Bosses are immune to stuns. The phases repeat until the meter is full; then the boss leaves, the light refills, you score 1500 points (+25% per zone crossed, doubled for a flawless fight) and get a free card pick, and the next zone begins. On later voyages phases are worth 15% less.

| Zone | Boss | Phases (calm share) |
|---|---|---|
| Lantern Bay | Old Bull and his pod | The pod crosses porpoising (30%). Bow riders leap across your path (25%). The Old Bull, a third bigger and marked in gold, makes three passes with two of his pod (45%); stun him and he yields (+25%). |
| Glow Reef | The Jelly Queen | A giant lion's mane hovers 30 m ahead. She calls two bands of moon jellies, each with a gap (30%). Four tentacle sweeps: a row of violet lights drifts in to your row, with a gap between two golden posts (12 m, then 7.5 m); be in the gap when it arrives (40%). Her bell sinks to 9 m beside you for 6.5 s (stun her; she drops orbs), then she stings a 4 m ring under her as she rises (30%). |
| Sunset Channel | The Manta Matriarch | A manta 2.4 times life size. Three breaches: her shadow and a 4.2 m ring follow your course for 60% of the warning, then hold; she leaps 7 m and belly-flops on the ring (40%). Two of her daughters join in while she breaches twice more (30%). She glides close alongside (stun her), then two fast breaches (30%). |
| Orca Strait | Frostfin | An orca matriarch 1.6 times life size. Her pod of four circles ahead and takes turns to charge (30%). Four charges: a line of lights runs down the lane from her to your row, follows your course for 60% of the warning, then locks; she rams down it and hits anything within 2.6 m of the line (30%). She spyhops beside you (stun her), then slaps three 3.4 m rings with her tail while two of her pod circle (30%). |
| Storm Reach | The Storm Singer | A humpback 1.3 times life size. Her calves blow five bubble nets in your path, two at a time at the end (30%). Three breaches out of a 5 m ring in the lightning, each with a bolt aimed where you'd dodge to (30%). She rests at the surface singing and blowing (stun her), then one great 7 m net closes around your row and she lunges up through it (30%). |
| Aurora Deep | The Star Whale | A whale 1.7 times life size, the finale. Five rows of falling stars across the lane, each with a gap between two golden posts (8 m, then 6.5 m) (25%). She calls the deep: two orcas, a manta and three bubble nets hunt at once (30%). She rises beneath you twice out of a 6 m ring, glides close (stun her), then rises once more, fast (30%). |

The Old Bull and the daughters are real creatures (their own hunting behaviour). The other bosses are puppets: the creature's prefab scaled up with its behaviour and colliders off, its own glow colour, moved by the boss's script, so the marks on the water are the exact danger. Every mark has a second ring that closes in on it as the hit comes, turns white once it stops following you, and stays on the water until the hit lands (even while a whale is in the air). A creature whose attack ends at the boat dives and comes back far ahead, so nothing surfaces from behind you. The boss's own ring strikes wait while one of its big attacks is under way, so one danger is read at a time. An invisible `BossBody` follows each; it is immune to stuns, like the Old Bull.

### Progress bar (`VoyageHud`)

At the top centre of the screen, in one row: the zone's name, a bar with the boat on it, and the distance sailed out of the zone's length (the combo and Starburst readouts sit just below). A pale ghost sails the zone at normal speed: stay ahead of it and you finish under par. When the ghost reaches the end, the bar turns violet and "THE DARK IS RISING +0:12" appears under it. Events show their objective there with `VoyageHud.SetObjective()`; an activity has its own line below it (`SetActivity()`), since one can outlast several events. During a boss fight the Calm meter sits between them (`SetBoss()`, `SetCalm()`).

The numbers live in `VoyageDirector.DefaultZones()`. They are applied over the scene's saved zones when the game starts (`codeTuning`), so changing the code is enough; the scene keeps each zone's look.

After Lantern Bay the coast slides away behind the boat and sinks below the horizon. Each zone also brings its own sky, sea colours, weather and scenery set, blended in as the boat approaches the border.

## Between runs

### Pearls

Pearls are kept between runs and banked the moment they are earned, so quitting mid-run keeps them. The Game Over screen shows how many this run gave.

| Source | Pearls |
| --- | --- |
| Zone cleared | 1 (3 under par) |
| Boss calmed | 3 (5 if flawless) |
| Activity completed | 1 |
| Distance, when the run ends | 1 per 800 m |
| Captain's Log goal, claimed in the harbour | 3–30 (once each) |

Every in-run amount is scaled by `RunModifiers.PearlMul` (Pearl Diver, risky routes, vows); fractions carry over within the run. Log rewards are paid as listed.

### Route choice (`RouteChoice`)

When a zone is cleared the run freezes (after any level-up picks) and the card screen offers two routes for the next zone: one safe route that helps, and one risky route that pays more pearls. The route holds until the next zone is cleared.

| Route | Effect | Pearls |
| --- | --- | --- |
| Calm Waters | light fades 15% slower | x1 |
| Plankton Drift | orbs give 20% more light | x1 |
| Moon Current | 30% more XP | x1 |
| Storm Lane | one more creature may strike at once | x2 |
| Dark Water | light fades 25% faster, 25% more score | x1.75 |
| Hunting Grounds | encounters 30% sooner, creatures hit 20% harder | x2 |

### The harbour (`Harbour`, `HarbourView`)

The **Harbour** button at the top right of the main menu (or H / gamepad X) opens the harbour. A badge on the button counts upgrades you can afford plus log goals ready to claim. Three tabs (Q / E, LB / RB): **Upgrades**, **Captain's Log**, **Tide Pact**.

Design goals: every run buys something (distance pearls + cheap tier I), later tiers are goals to work toward, capstones change how a run plays rather than adding numbers, and the bonuses stay modest (a maxed harbour helps about as much as one or two vows hurt) so skill still decides runs. Refund All gives every pearl back, so trying another build is free. The whole harbour costs 2211 pearls, deliberately steep: roughly 80–100 runs, faster under vows. The first purchase (Keen Eye, 6) is still within reach after a run or two.

Tiers open by pearls invested in the harbour as a whole: I at 0, II at 75, III at 300, IV (capstones) at 750. The harbour's rank name follows: Driftwood Dock, Lantern Pier, Moonlit Quay, Starlit Harbour.

| Wing | Upgrade | Tier | Per level | Costs |
| --- | --- | --- | --- | --- |
| Lantern | Deeper Lantern | I | +6% max light | 8 / 15 / 25 / 40 / 60 |
| Lantern | Slow Wick | I | light fades 3% slower | 8 / 15 / 25 / 40 / 60 |
| Lantern | Ember Catch | II | orbs give 4% more light | 20 / 35 / 55 |
| Lantern | Tempered Glass | III | hits cost 6% less light | 30 / 50 / 80 |
| Lantern | Lighthouse Keeper | IV | each new zone refills twice the light | 200 |
| Sails | Keen Eye | I | +8% XP | 6 / 12 / 22 / 35 |
| Sails | Swift Tack | I | dash recharges 5% faster | 10 / 18 / 30 / 45 |
| Sails | Ghost Hull | II | dash shield +0.04 s | 20 / 35 / 55 |
| Sails | Quick Hands | III | abilities recharge 5% faster | 30 / 50 / 80 |
| Sails | Weather Eye | III | 6% more warning before attacks | 30 / 50 / 80 |
| Sails | Head Start | IV | every run begins with a free card pick | 220 |
| Fortune | Pearl Diver | I | +10% pearls | 12 / 22 / 35 / 55 |
| Fortune | Lodestone | I | orbs drift in from 0.5 m | 8 / 15 / 25 |
| Fortune | Keepsake | II | start every run with a random blessing | 45 |
| Fortune | Wayfinder | II | route choices offer a third course | 40 |
| Fortune | Lucky Star | III | Rare+ cards 8% more likely | 30 / 50 / 80 |
| Fortune | Fortune's Favour | IV | choose the keepsake from three blessings | 200 |

### Captain's Log (`VoyageLog`)

24 one-off goals, from "set sail once" (3 pearls) to "calm a guardian under all 3 vows" (30), 240 pearls in all. Stats are lasting (`ST_Log_<stat>`), fed by game events; finished goals glow in the log tab until claimed. The tab opens first when something is ready.

### Tide Pact (`TidePact`)

Three vows on the harbour's Tide Pact tab (keys 1–3). Each one makes the sea harder and adds 25% score and 25% pearls; the number of vows is the pact level shown on the Game Over screen and the leaderboard. Vows stay on until turned off.

| Vow | Effect |
| --- | --- |
| Hungry Sea | one more creature may strike at once |
| Thin Wick | light fades 25% faster |
| Short Warning | 30% less warning before attacks |

### Daily Voyage (`DailyVoyage`)

Switched on in the harbour panel (D). Every run that day uses the UTC date as its seed, so spawns, encounters, power-ups, card offers and routes are the same for everyone. Harbour upgrades (and Keepsake) are left out so runs compare fairly; vows still count. The Game Over board shows that day's scores.

## Light economy

Orbs arrive one at a time in chains, followed by a calm break. Each orb is placed sideways from the previous one at a fraction of the distance the boat can actually steer in the gap (`orbReach`), so every orb is reachable but later zones demand committed steering.

The old stream was the same 38 orbs a minute in every zone, so at 8 m/s the bay was crowded (about 11 orbs in view, plus hidden orbs) and at 18 m/s the deep sea looked empty (about 5) while the share you had to catch climbed from ~45% to ~76%. Now later zones bring **more** orbs, each worth a little less and placed further apart sideways. The sea looks about equally rich all voyage, the break-even catch rate rises gently, and the rest of the difficulty comes from steering: reach, hazards, wind and waves.

Orbs are scarce on purpose. With a break-even around 50% a decent player sat at a full meter all through the first zones, so the light stopped mattering. Now perfect play gains only about a third more light than the drain takes, and you need to catch roughly 70-76% of the chain orbs to hold steady (a little less in Lantern Bay, where the hidden orbs and dodges add some back).

| Zone | Chain | Gap | Break | Orbs/min | Sideways spacing (of reach) | Break-even catch |
|---|---|---|---|---|---|---|
| 1 Lantern Bay | 3-4 | 1.25 s | 6.5-7.5 s | ~21 | 20-45% | ~72% |
| 2 Glow Reef | 4-5 | 1.2 s | 5.0-5.8 s | ~28 | 22-50% | ~69% |
| 3 Sunset Channel | 4-6 | 1.1 s | 4.4-5.0 s | ~33 | 25-54% | ~71% |
| 4 Orca Strait | 5-6 | 1.0 s | 3.9-4.5 s | ~38 | 27-57% | ~72% |
| 5 Storm Reach | 5-7 | 0.95 s | 3.3-3.9 s | ~43 | 29-60% | ~74% |
| 6 Aurora Deep | 6-7 | 0.9 s | 3.0-3.6 s | ~47 | 30-62% | ~76% |

Orbs per minute and break-even are worked out from the table (average chain over chain-plus-break time, at the zone's normal speed); they have not been re-measured in a play-test yet. Later loops add up to two orbs per chain and shorten the breaks by 6% per loop. Hidden orbs in Lantern Bay come every 15-22 s and give 12%.

### Pacing

The orb stream follows the action instead of running flat (tension and release):

- **Welcome chain:** the arrival beat that opens a zone gets an easy chain (orbs closer together sideways).
- **Breather:** when the pacing director sees you struggling, the next chain is a reward chain.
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

Every creature attacks hit-and-run, with a pattern based on what the real animal does (`SeaCreature.Hunting.cs`, `Jellyfish`). None of them follows the boat around: each comes in, makes **1 to 3 attempts** (more in later zones) and leaves, straight away if it lands a hit. Between attempts it backs off, and the pauses shrink through the voyage (`AttackDirector.Haste`: 1 in Lantern Bay, 0.45 in Aurora Deep) and again by 20% with each attempt the creature has made. Every attempt is warned (the creature glows hot orange, rings pulse on the water where it will land, a caution sign pops up over the spot and turns from amber to red as the strike nears, and an arrow at the screen edge points at anything off screen) and committed: once the aim locks, the attack doesn't steer after you. A creature is solid only during the attack itself.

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
- **Far-off whales breathing** (`SurfacingWhale`, on the whale-spout scenery) roll instead of lying on the water: the head comes up first and the whale blows, the back arches over a 10 m arc with only about 0.2 m and the dorsal hump showing, and it slips under nose-first. After 2-4 breaths it arches, lifts its flukes clear and dives (pitching to about 86 degrees around the tail stock), then stays down for 9-16 s.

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
