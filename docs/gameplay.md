# Gameplay and tuning

## Core loop

The boat's light (`LightMeter`, 0 to 1) drains every second. Orbs refill it, collisions take a chunk out of it, and the run ends when it reaches zero. Score is distance plus orbs (multiplied by the combo) plus bonuses such as near misses; the Starburst power-up doubles everything for a few seconds.

Controls are in the [README](../README.md#controls). The boat steers at up to 12.5 m/s sideways and 6 m/s forward or back (`BoatController`), easing toward the stick over about a fifth of a second, so it feels light but not twitchy. The dash (24 m/s for 0.18 s) moves left, right, forward or diagonally, has a 3.5 s cooldown and makes the boat untouchable for 0.2 s. A press up to 0.12 s early still counts. A hit knocks the speed out of the boat: the sea drops to 45% of its speed (and steering to 70%) for about a third of a second, then picks up again over 1.6 s (`hitSlowdown`, `hitSlowHold`, `hitRecovery`).

Holding forward speeds the whole sea up by up to 35% (more distance for the same light); holding back slows it by up to 20%. With *Auto-accelerate* on (Settings; the default on phones) the boat holds full speed by itself and only braking is left to the player.

## Levels and cards

Orbs also give XP (`LevelSystem`): 0.5 per orb (half that for the orbs a stunned creature drops), a little more with the combo multiplier, +1 for a secret orb, double during Starburst, times the XP bonus from cards. A perfect chain adds 1. A completed activity gives 35% of a level, a sea event or set piece without a hit a fifth, and a calmed boss half a level; hits or a part-finished challenge give part of it.

The first level needs 30 XP and each one after that 1.4 times more: 30, 42, 59, 82, 115, 161, 226, 316, 442, 619.

On a level-up the sea flashes, the game slows for just under half a second, then freezes, and three cards (two with Moonlit Gamble) are offered (`CardPickView`): click one, press 1 / 2 / 3, or use the arrows (d-pad) and Enter (A). The cards stay locked for 0.55 s so a dash press can't pick one by accident. Several level-ups are picked one after another, then the game eases back in from slow motion over half a second. Each new zone after the first gives back 15% light.

### Slots and offers

You hold **3 abilities**, a 4th from level 8, and one more with Heart of the Sea. You also hold **4 blessings**; bargains and Heart of the Sea don't take a slot. New cards keep coming when the slots are full: taking one asks which held card it replaces, and the new card starts at rank 1. Until you have an ability, every offer includes one.

Every card has a rarity, and each rarity opens at a level:

| Rarity | Opens at level | Weight, levels 2-5 | Levels 6-11 | Level 12 on |
|---|---|---|---|---|
| Common | 1 | 50% | 34% | 22% |
| Uncommon | 2 | 32% | 30% | 28% |
| Rare | 3 | 18% | 23% | 28% |
| Legendary | 6 | - | 10% | 16% |
| Mythic | 10 | - | 3% | 6% |

Every offer in a row without a Rare or better adds 6 to the Rare weight, and luck (Lucky Current, Lucky Star) multiplies Rare and above. Cards you hold weigh 3 times as much as new ones, and abilities x1.15, so builds form. An offer never repeats a card, never holds a bargain, and always includes an evolution that is ready.

### Abilities

Abilities come in two kinds, and every ability card says which it is.

- **Active** abilities wait for their key: Q, E, F, C, V (or 1-5), the gamepad's X, B, RB, LB, RT, or on a phone a button with the card's picture. Each held one keeps its key; a new one takes the first free key, or the key of the active ability it replaces. The key cap on the ability bar turns gold when this is a good moment to cast. A press up to 0.35 s before it has recharged still counts; an earlier one, or one with nothing to use it on (Siren Song with no hunter in earshot), only shakes the slot.
- **Passive** abilities work by themselves: they are always on, or act when there is something to do. On the bar they sit after the active ones, smaller and without a key.

There are 17 abilities, each with 5 ranks, and **each has a job no other one has**. Recharges are long on purpose: they are a safety net, and steering stays the main defence. Rarity goes by how much further an ability takes you. No ability is about score: score comes from sailing well.

| Ability | Job | Kind | Rarity | What it does | Rank 1 → rank 5 |
|---|---|---|---|---|---|
| Firefly Lure | collect | passive | Common | a firefly fetches an orb you would have missed, for part of its light | 40 → 80% of the orb's light, every 22 s |
| Moonbeam | recover | passive | Common | after a hit, moonlight falls on the sea ahead; reach it to win back part of the light you lost | 20 → 30% of the hit, every 40 → 28 s |
| Starcall | recharge | passive | Common | a blue star falls ahead; catch it and your other abilities get part of their recharge back. Only offered once you hold another ability | 20 → 30%, every 50 → 40 s |
| Bottled Light | save | active | Common | an orb caught with a full lantern spills what doesn't fit; a bottle towed behind the boat keeps half of that until you pour it back. Only orbs fill it, it starts half full, and pouring takes only what fits | holds 10 → 20% light, no recharge |
| Lantern Flare | push | active | Uncommon | a burst of light throws creatures and loose rocks back. A hunter loses the attack it was making but not the attempt, so it comes again | 8 → 10 m, every 28 → 22 s |
| Lotus Bloom | heal | passive | Uncommon | a lotus opens on the far side of the lane; reach it for light | 10 → 16% light, every 60 → 48 s |
| Wisp Orbit | stun | passive | Rare | wisps circle the boat; one that touches a creature stuns it, dims and recharges | 2 → 3 wisps, faster, recharge 24 → 16 s |
| Glow Trail | trap | passive | Rare | a dash with a hunter within 26 m leaves a wall of glowing plankton that keeps level with the boat; a hunter that swims into it is stunned, once per wall. When the wall is full it bursts | stuns 3 hunters (4 from rank 4) for 1.5 → 2.1 s, lasts 6 → 8 s, reaches 3 → 3.4 m, every 16 → 13 s |
| Breakwater | smash | active | Rare | the boat smashes through loose rocks, logs and wrecks; creatures still hurt, and islands, gates, arches, moving traps and Kraken arms stand | 2 → 3 s, every 44 → 34 s |
| Paper Double | decoy | passive | Rare | a dash with a hunter within 26 m leaves a paper boat; the next hunter to attack goes for that instead, and can't hurt the boat while it does | every 14 → 9 s |
| Siren Song | ally | active | Rare | charms a hunter within 18 m: it swims at your side and takes the next creature's attack, then leaves for good | 8 → 12 s, every 38 → 28 s |
| Moon Mirror | parry | active | Rare | a mirror stands at the bow for a moment; an attack that lands on it (creature, boss or sea event) is turned back. A parry gives back half the recharge, a miss costs all of it. Rocks and islands are not attacks | window 0.3 → 0.4 s, every 36 → 28 s |
| Dark Lantern | hide | active | Rare | the lantern shuts, and attacks aimed in that time (creatures that hunt, bosses, sea events) go for where the boat was last seen. It is no shield: stay there, or sail back, and the strike lands. Orbs give no light while it is shut. Flying fish, storm oarfish, glass squid, moon terns and lightning are not fooled | 2.5 → 3.5 s, every 38 → 30 s |
| Little Mimic | copy | passive | Rare | a tame mimic swims behind the boat and learns the active ability you used last. At the next trouble that ability is for, it does it again, weaker, then rests until it has seen another. Only offered once you hold an active ability | 50 → 70% strength, every 40 → 30 s |
| Bubble Shield | block | passive | Legendary | a bubble takes one hit of any kind, then grows back | every 110 → 75 s |
| Whale Leap | escape | active | Legendary | a whale of starlight carries the boat over everything, orbs included | 3 → 3.6 s, every 42 → 30 s |
| Tide Memory | undo | active | Legendary | the tide carries the boat back along its own wake to where it was 3 s ago and returns the light that hits cost since. Light that faded stays lost, and it can't help once the light is out. A folded boat of light shows where you would land while there is a hit to undo | every 90 → 65 s |

A **stunned** creature (Wisp Orbit, Glow Trail and Second Wind) stops its attack (even mid-strike), dims and drifts, and the first time drops 1-4 orbs worth half an orb each. A stun costs it one attempt. If it has any left it regroups and hunts again, and for 4 s it can't be stunned a second time. Bosses can't be stunned, pushed or charmed. The one exception is the Kraken's open eye, which a Lantern Flare blinds from 32 m.

**Timing Moon Mirror.** The caution sign shows 0.6-1 s before most hits (measured), so pressing the moment it appears is too early nearly every time at rank 1 and about two times in three at rank 5. A player who waits for the hit and is off by about 0.15 s turns back two in three at rank 1. A boss strike turned back also adds 4% calm, at most 12% in one fight.

**Using Dark Lantern.** Shut it and sail one way. In a test with six kinds of hunter, a simple bot that did this was hit in about 1 warned attack in 8, against 1 in 2 without it. A boat that weaves over the same water gains nothing.

### Evolutions

An ability at rank 5, while you hold its partner blessing, can evolve. The evolution is a Mythic card that the next offer always includes; it takes no slot. Ability cards say which blessing they evolve with. Each does more of the same job.

| Evolution | Ability + blessing | What changes |
|---|---|---|
| Firefly Crown | Firefly Lure + Moon Magnet | fetches two orbs at a time from up to 16 m, for all their light, every 16 s |
| Full Moon | Moonbeam + Last Ember | wins back half the light lost, every 18 s |
| Meteor Shower | Starcall + Starfall | two blue stars, one on each side; each gives back 40% of every recharge, every 28 s |
| Bottled Dawn | Bottled Light + Steady Hands | holds 30% and keeps all the light that orbs spill |
| Supernova | Lantern Flare + Deep Lantern | reaches 18 m, throws harder, and a second wave follows 1.2 s later |
| Maelstrom | Lotus Bloom + Close Call | a whirl of petals reaches 6.5 m round the lotus; 22% light, every 36 s |
| Constellation | Wisp Orbit + Moon Magnet | six wisps joined by threads of light that stun what crosses them; wisps recharge in 12 s |
| Comet Tail | Glow Trail + Tidewalker | the wall reaches 3.8 m, lasts 9 s and stuns seven hunters for 3.5 s, every 11 s |
| Icebreaker | Breakwater + Thick Paper | lasts 5 s, every 28 s, and every dash smashes rocks too |
| Paper Fleet | Paper Double + Swift Sail | a dash leaves three paper boats, each fooling its own hunter, every 9 s |
| Leviathan Lullaby | Siren Song + Night Eyes | charms three hunters within 24 m for 14 s, and each takes an attack, every 26 s |
| Eclipse | Moon Mirror + Night Eyes | a 0.5 s window, and the mirror stands one more second after a parry; every 22 s |
| Midnight Sail | Dark Lantern + Swift Sail | dark for 4.5 s, and orbs still give their light; every 20 s |
| Perfect Mimic | Little Mimic + Lucky Current | copies at full strength, every 24 s |
| Nautilus Shell | Bubble Shield + Thick Paper | blocks two hits; each grows back in 55 s |
| Sky Whale | Whale Leap + Echo Lantern | flies for 5 s and gathers the orbs it passes over, every 25 s |
| Turning Tide | Tide Memory + Plankton Sense | goes back 5 s, every 50 s |

The cards you hold also tint the boat's lantern (its light and the glow through the paper) toward their colours, weighted by rank, so a build shows on the boat.

### Blessings and bargains

Blessings have 3 ranks unless the table says otherwise.

| Card | Rarity | Per rank |
|---|---|---|
| Swift Sail | Common | dash recharges 18% faster |
| Steady Hands | Common | combo window +0.5 s |
| Last Ember | Common | while the lantern is below 30%, orbs give 15% more light |
| Night Eyes | Common | 25% more warning before attacks; shows Mimics plainly |
| Moon Magnet | Uncommon | orbs drift in from 3 / 4.5 / 6 m |
| Close Call | Uncommon | near misses give back 2% more light |
| Tidewalker | Uncommon | dash untouchable +0.1 s |
| Plankton Sense | Uncommon | +15% XP |
| Lucky Current | Uncommon | Rare and better cards 15% likelier |
| Deep Lantern | Rare | lantern holds 15% more light |
| Thick Paper | Rare | hits cost 10% less light |
| Starfall | Rare | golden stars 20% more often, Starburst +1.5 s |
| Echo Lantern | Legendary | 10 / 15 / 20% chance that an ability recharges at once |
| Second Wind | Legendary, 1 rank | once per zone, a light that goes out comes back at 30%, with 2 s untouchable |
| Heart of the Sea | Mythic, 1 rank | one more ability slot |

Bargains are never among a level's cards. After each zone, before the route choice, up to two of the ones not struck yet are offered on a screen of their own (`RouteChoice`, `RunCards.OfferBargains`): take one, or press K (Y) to sail on without. Rare bargains open at level 3 and Legendary ones at level 6, like other cards. On the HUD they sit after the blessings, framed in crimson.

| Bargain or gift | Rarity | Effect |
|---|---|---|
| Moonlit Gamble | Rare bargain | two more cards at once (three to choose from each time), then every level offers 2 cards instead of 3 |
| Reckless Current | Rare bargain | sea 15% faster, hits cost 20% more |
| Blood Moon | Legendary bargain | abilities recharge 30% faster, light drains 20% faster |
| Plankton Feast | gift (only when little else is left) | restores 20% light |

## Revive

When the light goes out for the first time in a run, `ReviveView` asks before the run ends. **Revive** starts the zone again from its first metre with a full lantern; cards, level, score, distance and pearls stay. The zone's events and activities come round again, and so does its guardian if it wasn't calmed. **End voyage** goes to the Game Over screen. There is one revive a run, in Daily Voyages too, and Second Wind doesn't use it up. The run is only recorded and reported as sunk once it is really over.

## The voyage

A run is split into seven zones by `VoyageDirector`. Zones are measured in **distance**, about 30 km a voyage: a zone ends where it ends, however fast you sail. After Kraken Hollow the voyage loops back to Glow Reef, adding 2 m/s of tide speed per loop (up to 24 m/s) and a little more drain; the lengths stay the same, so later loops pass faster.

| # | Zone | Length | Normal speed | Par | Tide | Drain/s | Wind | Waves | Encounters |
|---|---|---|---|---|---|---|---|---|---|
| 1 | Lantern Bay | 1.8 km | 3:45 | 3:56 | 8 m/s | 0.0155 | none | calm | rocks and logs; bow-riding dolphins; **moon terns**; a lone sea turtle; hidden orbs in the lighthouse beam |
| 2 | Glow Reef | 2.7 km | 4:30 | 4:44 | 10 | 0.0160 | 0.1 | calm | moon-jelly blooms, **moon wells**, sea turtles surfacing |
| 3 | Sunset Channel | 3.9 km | 5:25 | 5:41 | 12 | 0.0165 | 0.3 | x1.15 | dolphin pods, **flying fish**, manta rays, now and then bow riders and jellies |
| 4 | Orca Strait | 4.5 km | 5:21 | 5:38 | 14 | 0.0175 | 0.45 | x1.3 | orca hunts, the **frozen ship**, orca wave-wash, dolphin pods |
| 5 | Storm Reach | 5.1 km | 5:19 | 5:35 | 16 | 0.0182 | 0.8 + storm | x1.7 (storm) | humpback bubble-net lunges, **storm oarfish**, lion's mane jellies, the giant whale, orcas |
| 6 | Aurora Deep | 5.7 km | 5:17 | 5:33 | 18 | 0.0187 | 0.55 | x1.35 | **glass squid**, and everything, mixed |
| 7 | Kraken Hollow | 6.3 km | 5:32 | 5:48 | 19 | 0.0192 | 0.3 | x1.45 (slow, oily swell) | blue-ringed Ringlets, Deep Reachers, Inkjets, Mimics, Dumbos; **black smokers**; tentacle course pieces and the Forest of Arms |

An orb gives 1/30 of a full lantern (3.3%) in every zone. The full voyage takes about 26 minutes at full throttle (x1.35) and 35 at normal speed, plus the boss fights. The brake is x0.8, and the boat can't stop.

The design and build notes for the seventh zone are in [zone7-kraken-hollow.md](zone7-kraken-hollow.md).

### Par time and the rising dark

Each zone's **par time** is its length at the zone's normal speed plus 5% slack, so sailing at normal speed never sets off the dark (cards that change the speed change par too). Before par nothing happens. Past par the dark rises:

- the light drains 10% faster for every 10 s over par (up to x2.5)
- after 30 s over par, one more hunter may strike at once
- the screen edges darken, through the same darkness volume that `LightVision` uses for a dying light (up to 55% of its strength)

Finishing **under par** pays a score bonus of 500 points, up to 2,500 the further under you are, with a small "Fast!" beside the boat, and one pearl. Speed is a real choice: going fast saves light per metre and keeps ahead of the dark, but leaves less time to react and makes chains harder to catch; going slow is safer to steer but costs light.

A boss holds the zone with `HoldProgress`: the sea keeps moving, but the zone's distance and clock stop until it's over (see Bosses).

### Beats (`PacingDirector`)

Inside a zone, `PacingDirector` runs a short script of beats at distance marks, so something new happens every 30-45 s:

| Beat | Starts at | What happens |
|---|---|---|
| Arrival | 0% | the zone banner and calm water, no new hazards (not in Lantern Bay, which has the intro and grace period) |
| Teach | 5% | only the zone's signature creature (the first in its encounter list) |
| Activity | 14% | an optional challenge (below) |
| Sea event | 30% | a sea event: one of the zone's own or a roaming one (below) |
| Hunt | 44% | mixed creatures, gaps between encounters x0.65; the set piece starts around here |
| Swarm | 56% | gaps x0.4, and one more hunter may strike at once (from Glow Reef on) |
| Sea event | 68% | a sea event of the other kind |
| Hunt | 80% | mixed creatures again |
| Approach | 93% | no new encounters, calm water before the boss |

It also watches how the run is going:

- **Struggling** (three hits within 20 s, or the light under 30%): a 9 s **breather** with no new encounters and a long, easy reward chain. At most one every 75 s, never mid-encounter, never in the arrival or approach.
- **Cruising** (light over 75%, no hit for 40 s): encounter gaps x0.8.

The music's intensity follows the beat (calm in arrival and breathers, loudest in the swarm). Other systems can listen to `PacingDirector.OnBeatStarted`.

### Obstacle course (`ObstacleCourse`, `ObstacleKit`)

Most of the sea is scattered rocks and logs (`ObstacleSpawner`), but up to a third of the obstacles come as designed **formations**: gates, zigzags, slaloms, forks, lagoons, sliding doors, crossings, turnstiles, columns that burst up, masts that topple and rune gates. Each zone has its own pieces (harbour wreckage, coral, ice, wrecks, ruins, tentacles) and its own mix. Openings are sized from how far the boat can really steer at the zone's speed, long walls always get a second, narrower opening, and every formation can be cleared without a hit. Orb chains follow the openings (`GuideOrbX`). Formations go light while a creature hunts and stand down during events, activities and bosses.

Once per zone, between 44% and 54% of the way, a **set piece** takes over for about half a minute, with no hunters:

| Zone | Set piece |
|---|---|
| Lantern Bay | Old Harbour |
| Glow Reef | Coral Maze |
| Sunset Channel | Sunken Temple |
| Orca Strait | Ice Field |
| Storm Reach | Ship Graveyard |
| Aurora Deep | Temple of the Deep |
| Kraken Hollow | Forest of Arms |

Clearing it without a hit pays +15% light, 1500 points and a fifth of a level. Hits cost part of that, as in a sea event (below). Each run rolls its own leanings and shuffles the rooms, so the course is never the same twice (the Daily Voyage's seed fixes it for everyone).

### Sea events (`SeaEventDirector`)

Each zone has two sea-event beats. One brings an event of the zone's own (it has two or three), the other a **roaming** event, which can turn up in any zone; which comes first is random. Events not met before come first, across runs too (`ST_EventsMet`, not used on the Daily Voyage), then one of those met longest ago, and no roaming event comes twice in a run until all of them have been. An event runs for about 20-35 s. If a creature encounter is still on, the event waits for it (up to 10 s), and it waits for a set piece to end. Most events hold new encounters while they run; in the Lantern Festival, Coral Spawning, Giant Swells and New Moon the hunters keep coming. No breathers interrupt one. The comet says what to do as it starts, a small count under the zone's name says how it is going, and the comet holds up the prize when it is won.

**What an event pays.** The last column is the full reward; each also gives a fifth of a level of XP. Events you have to survive pay it all without a hit, 60% after one, 40% after two and 25% after more (`HitShare`). Events about gathering light pay by the orbs caught while they run, in full from the number shown (`PayCaught`).

**Prizes (`SeaPrizes`).** An event done well also gives the prize its banner names. Survival events forgive no hit in the first two zones and one after that; gathering events want the full count.

| Prize | What it does |
|---|---|
| A free card | a level-up, so a card pick |
| A pearl | one pearl |
| Starburst | the Starburst power-up |
| Recharge | every ability is ready (a ward if none needs it) |
| A ward | the next hit is taken for you; a light circles the boat. Two at most |
| A full lantern | fills the light |
| Bright orbs | orbs give 40% more light for 60 s |
| A slow flame | light fades 40% slower for 60 s |

| Zone | Event | What happens | Full reward | Prize |
|---|---|---|---|---|
| Lantern Bay | Lantern Festival | The village sets its sky lanterns free. They rise and drift over the lane, and up to ten drop a spark of light (an orb) onto the water. | 12 orbs: +12% light, 800 points | Starburst |
| Lantern Bay | Sea Fog | Fog rolls in over 5 s, holds 18 s and clears (`SkyController.eventFog`: dense fog, mist from 8 m). A few more rocks; each hazard lights a ring on the water as it comes out of the fog. | +15% light, 800 points | A ward |
| Glow Reef | Coral Spawning | The reef spawns: glowing motes rise all over the sea and clusters of 4-6 hidden orbs drift down the lane. A plume bursts up through each cluster as it nears and reveals it; the boat's own light reveals any within 4.5 m. | 14 orbs: +12% light, 900 points | Bright orbs |
| Glow Reef | Jelly Swarm | Three bands of moon jellies drift across the lane on their own currents, 7 s apart, each with one gap (an orb in it). A third of them sting. Rocks thin out. | +14% light, 1000 points | Recharge |
| Sunset Channel | Rogue Wave | The sea heaves and three walls of water roll in 11 m/s faster than the tide, each with one gap marked by two faint lights. A dash goes straight through. | +15% light, 1000 points | A ward |
| Sunset Channel | Bait Ball | Two balls of silver fish swirl down the lane, one on each side, each ringed by 6 orbs. As each nears, three dolphins dive through it and across your path (and a manta breaches on the second). | 12 orbs: +14% light, 1000 points | A free card |
| Orca Strait | Whirlpool | Two whirlpools open, one after the other. Each pulls the boat in from 18 m and swings it round; the 2.2 m core hurts. Eight orbs circle each one, for a brave pass along the rim. | +15% light, 1000 points | A slow flame |
| Orca Strait | Ice Floe Maze | Twelve rows of flat ice floes, 15 m apart, each with one 8.5 m channel that wanders up to 7 m from row to row. Orbs mark every other channel. Rocks almost stop. | +16% light, 1100 points | A full lantern |
| Storm Reach | Lightning | For 24 s a bolt falls every 1.4-2.2 s on a 3.2 m ring, most of them where you're heading, 1.5 s after the ring appears. A bolt that misses leaves an orb. | +16% light, 1100 points | Recharge |
| Storm Reach | Giant Swells | Four huge swells lift the sea (`OceanController.swell`), so the boat slides on the slopes and the helm goes light. A line of six orbs rides each crest. | +16% light, 1100 points | A slow flame |
| Aurora Deep | Meteor Shower | Stars fall on 2.7 m golden rings, where you're heading or where you'd dodge to. Every fourth time a whole row sweeps across the lane, all but a gap. What a star leaves behind is an orb worth 1.2x. | +17% light, 1200 points | Starburst |
| Aurora Deep | New Moon | The moon sets below the horizon; moonlight, ambient light and haze go dark (`SkyController.eventDim`) and the screen edges close in. For 21 s every orb gives double light. | 14 orbs: +15% light, 1200 points | A free card |
| Kraken Hollow | Argonaut Drift | A gift: argonauts (little octopuses in paper-thin shells) surface in loose flotillas, each with a pearl of light (an orb worth 1.4x) in its shell's mouth; brush past to take it, and now and then one swims alongside and hands its pearl over. Nothing strikes. | 10 pearls: +15% light, 1200 points | A pearl |
| Kraken Hollow | Ink Tide | The Kraken's ink spreads over the sea: the moon goes out, a violet murk closes in and only living light shows. Den arms strike from the dark, seen by their red paths alone. Every orb gives double light. | +18% light, 1200 points | A free card |
| Kraken Hollow | The Watcher | A vast eye opens on the horizon and its gaze sweeps the lane as a soft shaft of light; linger in it over 0.8 s and an arm strikes where you are. Later the second eye opens too. Closes after 25 s. | +18% light, 1200 points | A free card |

**Roaming events** (`RoamingEvents.cs`, `RoamingEvents.Bold.cs`). Each asks for something no other event does. The full reward is +15% light and 1000 points, by how well it went.

| Event | What happens | Prize |
|---|---|---|
| Shell Game | A pearl goes under one of three shells, they swap places 3, 5 and then 7 times, quicker each round, and drift in: sail into the one that has it (+6% light each). | All 3 found: a pearl |
| Silver Shoal | 28 silver fish swim ahead and shy away from the boat. Drive them between the posts of five moon nets; each net holds 7. | 14 netted: bright orbs |
| Lost Calf | A whale calf swims at your side for 25 s, so you need room for two (it dives under the boat to the other side near the edges). Three knocks and it slips away. At the end its mother breaches ahead. | Brought home: a full lantern |
| Star Geodes | Golden geodes that only a dash breaks, in rows of 1, 2 and 3 (one more row later on). Each one smashed readies the dash again and leaves two orbs; touching one without a dash hurts. | All but one: recharge |
| Moonlit Market | Two rows of three stalls, each selling a prize for light: 10-15% for the small ones, 35% for a card, 40% for a pearl. One purchase a row. Nothing strikes. | What you buy |
| Light Thief | From the second zone. A pink fish takes up to 15% of your light and runs. It tires every few seconds and drops back beside you: touch it. Each catch gives back about half of what it took. | 3 catches: Starburst |
| Cursed Treasure | From the second zone. A chest fills while you stay within 7 m of its line: light at 5 s, Starburst at 11 s, a card at 19 s. The curse strikes at you faster the fuller it is, and a hit costs the best of it. Steer 11 m away to keep what it holds. | What it holds |

**The sea strikes too.** While an event runs, rings of light mark strikes aimed at the boat (`Lash`): 2.6 m wide, 11% light before multipliers, every 9 s early in the voyage down to every 2.6 s, and later on a second one lands where you'd dodge to. There are none in Lantern Bay on the first voyage and none during Argonaut Drift or the Moonlit Market; Cursed Treasure does its own. All event and boss hazards hit harder through the voyage (`hazardDamageMul`: x1 to x2.2, +0.2 per later voyage).

Lightning, meteors and whirlpool cores hit through `BoatController.TakeHit`, so the shield, dash and hit invulnerability all work against them. Orbs that sea events hand out stop at 20 on screen (11 for bosses). Ice floes are rocks reshaped at runtime into wide slabs with an icy material. Events spawn their visuals through the director's helpers (orbs, glowing props that drift with the sea, ripples) and restore anything they change in `Cleanup()`, which also runs if the run ends mid-event.

### Activities (`ActivityDirector`)

Once per zone, at the activity beat, a beacon (a pillar of light with a ring on the water, in the activity's colour) appears ahead and its line under the zone plate names it. Sail into it to take the challenge on; sail past and it's gone. Lantern Bay always offers Lantern Gates (the tutorial); after that activities come from a deck shuffled per run. While one runs, the same line shows how it's going. The full reward includes bonus XP worth 35% of a level, and part of the way pays part of everything. The beacon's line also names a prize (a ward, Starburst, bright orbs, a slow flame, recharge or a full lantern) for an activity that succeeds.

Gates, lanterns and beacons only appear on open water: `OrbPlacement.ClearX` finds the nearest clear place, `ObstacleCourse.Reserve` keeps rocks from spawning there afterwards, and no formations are laid while there are gates or lanterns to reach (`Activity.NeedsOpenSea`).

| Activity | What happens | Reward |
|---|---|---|
| Lantern Gates | Seven gates of two glowing posts, 30 m apart, each up to 9 m sideways from the last. A gate you pass through lights gold (+3% light); a missed one goes dark red. | All 7: +15% light, 1500 points. 5-6: 60% of that. Less: 8% of it a gate. |
| Hold the Light | A ring of 16 lights (5 m radius) drifts from side to side at the boat's row. Inside, it charges over 20 s and lights up gold; outside, it drains slowly. Creatures come more often meanwhile. 45 s to fill it. | +20% light, 1500 points. If time runs out at 30% or more: up to 60% of that, by the charge. |
| Lost Lanterns | Five unlit lanterns drift down the lane, 28 m apart. Touch one to relight it and it follows in your wake; every hit puts the last one out. They pay at the zone's end. | All 5: +25% light, 2000 points. Otherwise 17% of that each. |
| Marked Hunters | Three hunters marked in gold: a dolphin pod (zones 1-3), orcas (from Orca Strait) or Deep Reachers (Kraken Hollow). Stun or charm one, or survive its passes untouched, and it's taken; one that hits you escapes. No other encounters meanwhile. | All 3: +18% light, 1500 points. Otherwise 27% of that each. |

### Bosses (`BossDirector`)

When the boat reaches the end of a zone with a boss, the zone holds (`VoyageDirector.HoldProgress`): the sea keeps moving, but the distance and the par clock stop, and no new encounters, events or rocks crowd in (filler drops to 35%). The boss attacks in phases. Each phase you survive fills its share of the **Calm meter** (all of it without a hit, 60% after one hit, 30% after more), so one round without a hit calms the boss. Otherwise it is **enraged** and the phases repeat, faster and with more in them, for up to five rounds. On later voyages phases are worth 15% less.

When the meter is full the boss leaves, the light refills, you score 1500 points (+25% per zone crossed, doubled for a flawless fight), earn a pearl (two if flawless) and half a level of XP, and the next zone begins.

Bosses can't be stunned, pushed or charmed, so it comes down to dodging (Bubble Shield and Whale Leap still work). Apart from Old Bull they also send ring strikes at the boat between their own attacks, every 4.5 s down to 2 s as the voyage heats up. Those wait while one of the boss's big attacks is under way, so there is one danger to read at a time. A single hit never costs more than about 40% of the light from Old Bull, 49% from the others and 55% from the Kraken.

Every boss arrives in a short film of its own (`BossCinematic`, `BossEntrances.cs`): about five seconds, skipped with dash, Enter or a tap. Each boss has three, and each can be filmed from the left or the right. A boss shows all three, in a random order remembered between runs, before one comes back, and never the same one twice in a row.

| Boss | Films |
|---|---|
| Old Bull | He leaps across the bow in slow motion. His crown breaks the surface first and the camera circles him. The camera runs along his pod to its leader. |
| The Jelly Queen | From straight above, winding out until the boat is in view. Her bell rises in front of a lens on the water. Over her shoulder, her court lighting up round her. |
| The Manta Matriarch | Her shadow passes under the boat. She leaps over the camera. One wing stands out of the sea like a sail, then she rolls through the air. |
| Frostfin | Her fin comes straight at the lens and she passes beneath the boat. She stands up in front of the bow. Her tail rises, hangs and comes down. |
| The Storm Singer | A breach lit by lightning. Her calves blow, then the sea ahead turns out to be her. Her flukes lift past the boat and slide under. |
| The Star Whale | She carries the camera up into the aurora. Along the whole of her side, then far out. Her family among hanging stars, from high up. |
| The Kraken | One closed eye, and it opens. Its arms rise round the boat. Over its head at the little boat. |

During a film the boat can't steer or be hit (nor for 1.4 s after), the light doesn't drain, the combo waits, nothing spawns, and any creatures and rocks still about are cleared. Orbs, buoys and beacons are only hidden until the sailing view is back. The films never draw from `GameRandom`, so a daily run's sea stays the same.

| Zone | Boss | Phases (calm share) |
|---|---|---|
| Lantern Bay | Old Bull and his pod | A dolphin twice life size with a gold glow and a crown. Six dolphins cross porpoising, the last two from the other side (25%). Five bow riders leap across your path (25%). He makes four passes with four of his pod while two bow riders cut across (40%). |
| Glow Reef | The Jelly Queen | A giant lion's mane (4.4x) hovers 34 m ahead. She falls back to 64 m and calls four bands of moon jellies from there, about 6 s away and 3.2 s apart, most of them stinging, each with a gap (30%), then comes back in. Five tentacle sweeps, up to seven once enraged: a row of violet lights drifts in to your row, with a gap between two golden posts (8.5 m, then 6 m); be in the gap when it arrives (40%). Her bell sinks to 11 m ahead for 4.5 s, she stings a 5 m ring under her as she rises, then sweeps once more (30%). |
| Sunset Channel | The Manta Matriarch | A manta 3.2 times life size, glowing sunset orange. Four breaches: her shadow and a 5.2 m mark follow your course, then lock white; she leaps and belly-flops on it (40%). Three daughters (four once enraged) join in while she breaches three times more (30%). She glides close alongside, then three fast breaches, four once enraged (30%). |
| Orca Strait | Frostfin | An orca matriarch 2.2 times life size, glowing ice blue. Her pod of four (five once enraged) circles ahead and takes turns to charge (30%). Five charges, straight and slanting, the last ones quicker: a line of lights runs down the lane from her to your row, then turns white and locks; she rams down it and hits anything within 3.2 m of the line (30%). She spyhops beside you, then four tail slaps on 4.2 m marks (30%). |
| Storm Reach | The Storm Singer | A humpback 1.75 times life size with two calves. The calves surface across the lane showing their backs, one at a time, then side by side with a gap between golden posts (30%). Four high breaches: a whale-shaped mark follows your course and locks white as she leaves the water; from the second, a bolt lands just after her where you'd dodge to (30%). She sings at the surface, then one great 8 m net closes around your row and she lunges up through it (30%). |
| Aurora Deep | The Star Whale | A whale 2.3 times life size with two calves. Five rows of stars (six once enraged) fall across the lane, each with a gap between two golden posts (7.5 m, then 6.2 m) (25%). Her pod surfaces around you: a calf's back, a calf breaching on you, her own back across the lane, then two calves with a gap between them (30%). She breaches on you twice, glides close, then breaches once more, faster (30%). |
| Kraken Hollow | The Kraken | The finale. The dark island ahead opens one eye and the Kraken surfaces side-on 50 m ahead. The Arms Wake: five pairs of 44 m arms (six once enraged) rise at the lane edges and slam across it, leaving one gate between gold lights, 9 m wide down to 6.5 m, each a good step to one side of the last (25%). The Sweep: arms lie along the edge and sweep round across your row, one side, the other, then both with a gap (25%). Ink and the Eye: the sea goes black, four Reachers and four Ringlets hunt, and the eye surfaces beside you for 6 s, when a Lantern Flare can blind it (+12% calm) (25%). The Embrace: arms rise round you and close like a hand; leave through the gap before it shuts, twice (three times once enraged), then one great arm slams down the lane (25%). Calmed, it turns blue, lets go a cloud of glowing ink and sinks, and the moon rises again. |

Shares are scaled so that a round of phases with no hit fills the meter, even where they add up to less than 100%.

The Old Bull and the daughters are real creatures (their own hunting behaviour). The Kraken has its own rig of arms (`Kraken`, `TentacleRig`). The other bosses are puppets: the creature's prefab scaled up with its behaviour and colliders off, its own glow colour, moved by the boss's script, so the marks on the water are the exact danger. Every mark has a second ring that closes in on it as the hit comes, turns white once it stops following you, and stays on the water until the hit lands (even while a whale is in the air). A creature whose attack ends at the boat dives and comes back far ahead, so nothing surfaces from behind you. An invisible `BossBody` follows each puppet.

### Zone plate (`VoyageHud`)

At the top centre of the screen a small glass plate shows the zone's name and how far you have sailed this run. How much of the zone is left is not shown on purpose; the old progress bar with its par ghost is still in the code, switched off (`ShowProgressBar`).

Under the plate is no writing, only a small count while something is being counted ("7 / 12": `VoyageHud.SetCount()` for events, `SetActivity()` for an activity, which can outlast several events). During a boss fight a thin bar there fills as the boss grows calm (`SetBoss()`, `SetCalm()`). When light fades faster, past par or in a zone the harbour is not ready for, the plate's edge glows violet.

**What to do is told by a small comet** (`LittleStar`). It flies out of the boat's lantern, floats beside the boat, says one short plain line and flies home. Its colour is the message: gold is go, red is danger, and holding an orb means something was won. If the line is about a place (a challenge's beam, the next gate, the safe gap between the Kraken's arms), its body stretches at it, small stars run there and rings spread on the water. Every instruction or warning is said once and never again, kept between voyages: after that it only comes out to point. News (a prize, a quest done, a guardian calmed) is said each time. It does not point at what a player is meant to work out: the shell with the pearl, the gap in the rogue wave.

**Your Skills** (`SkillsView`) lists every ability, blessing and bargain held, and the boat's own power, with what each does at its present rank. Tab, the right stick pressed in, the cards button on a phone or the pause menu opens it, and the voyage waits.

Everything else is a few small words that rise from the boat ("+30", "+1 pearl", "Blocked": `HudView.Popup()`), and "-25" under the light dial after a hit.

The zone numbers live in `VoyageDirector.DefaultZones()`. They are applied over the scene's saved zones when the game starts (`codeTuning`), so changing the code is enough; the scene keeps each zone's look.

After Lantern Bay the coast slides away behind the boat and sinks below the horizon. Each zone also brings its own sky, sea colours, weather and scenery set, blended in as the boat approaches the border.

## Between runs

### Pearls

Pearls are kept between runs and banked the moment they are earned, so quitting mid-run keeps them. The Game Over screen shows how many this run gave.

| Source | Pearls |
| --- | --- |
| Zone cleared under par | 1 |
| Guardian calmed | 1 (2 if flawless) |
| Shell Game with all three found, or Argonaut Drift with all ten pearls of light | 1 |
| Moonlit Market | 1, for 40% light |
| Distance, when the run ends | 1 per 5 km |
| Captain's Log goal, claimed in the harbour | 1–3 (once each) |

Pearls are rare on purpose: a good run finds two or three, a short one often none. Other sea events and activities pay XP and prizes, not pearls.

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

The **Harbour** button at the top right of the main menu (or H / gamepad X) opens the harbour. A badge on the button counts upgrades you can afford plus log goals ready to claim. Four tabs (Q / E, LB / RB): **Upgrades**, **Captain's Log**, **Tide Pact**, **Shipyard**.

Design goals: the harbour as a whole opens the voyage (see "The pull of the deep"), later tiers are goals to work toward, capstones change how a run plays rather than adding numbers, and each bonus stays small. Refund All gives every pearl back, so trying another build is free. The whole harbour costs 493 pearls, well over a hundred runs, faster under vows.

The tree reads top to bottom: tier I at the top of each wing, the capstone at the bottom. Upgrades open one by one with the Captain Level (below); pearls pay for them. The harbour's name follows the level (1, 4, 8, 13): Driftwood Dock, Lantern Pier, Moonlit Quay, Starlit Harbour.

| Wing | Upgrade | Tier | Captain Level | Per level | Costs |
| --- | --- | --- | --- | --- | --- |
| Lantern | Deeper Lantern | I | 1 | +4% max light | 2 / 4 / 6 / 9 / 12 |
| Lantern | Slow Wick | I | 1 | light fades 2% slower | 2 / 4 / 6 / 9 / 12 |
| Lantern | Ember Catch | II | 4 | orbs give 3% more light | 4 / 8 / 12 |
| Lantern | Tempered Glass | III | 8 | hits cost 4% less light | 6 / 10 / 15 |
| Lantern | Lighthouse Keeper | IV | 13 | each new zone refills half again as much light | 45 |
| Sails | Keen Eye | I | 3 | +5% XP | 2 / 4 / 6 / 9 |
| Sails | Swift Tack | I | 1 | dash recharges 3% faster | 2 / 4 / 7 / 10 |
| Sails | Ghost Hull | II | 6 | dash shield +0.025 s | 4 / 8 / 12 |
| Sails | Quick Hands | III | 10 | abilities recharge 3% faster | 6 / 10 / 15 |
| Sails | Weather Eye | III | 9 | 4% more warning before attacks | 6 / 10 / 15 |
| Sails | Head Start | IV | 14 | every run begins with a free card pick | 50 |
| Fortune | Pearl Diver | I | 2 | +6% pearls | 3 / 6 / 9 / 13 |
| Fortune | Lodestone | I | 1 | orbs drift in from 0.35 m | 2 / 4 / 7 |
| Fortune | Keepsake | II | 7 | start every run with a random blessing | 15 |
| Fortune | Wayfinder | II | 5 | route choices offer a third course | 12 |
| Fortune | Lucky Star | III | 11 | Rare+ cards 5% more likely | 6 / 10 / 15 |
| Fortune | Fortune's Favour | IV | 15 | choose the keepsake from three blessings | 45 |

#### Captain Level (`CaptainLevel`)

A lasting level, separate from the card levels of a run. Every run pays Captain XP, however short:

| Source | Captain XP |
| --- | --- |
| Distance | 1 per 50 m |
| Zone cleared | 20 for Lantern Bay, 10 more for each zone after it, 80 at most |
| Guardian calmed | 40 |
| Sea activity finished | 10 |
| Captain's Log goal | 25 for each pearl it pays, when claimed |
| Tide Pact | +25% per vow |

Card XP bonuses (Keen Eye, skins, routes) don't touch it. Daily Voyages count. Level 2 costs 150 and each level after that 100 more than the one before, so level 15, where the last upgrade opens, is at 11,200. The four upgrades open from the start have room for 102 pearls, so the level never keeps a player from investing what the next zones need. XP is banked at zone borders, when the light runs out, when a run is left and when the game closes. Tampered runs earn none. Saves from 0.5.0 and older start at a level worked out from the Captain's Log, and never lose an upgrade that was open to them.

#### The pull of the deep

Every zone after Lantern Bay needs some pearls invested in the harbour (`Harbour.ZoneNeeds`). Any upgrade counts. Short of that, light fades faster there and hits cost more. The pull shrinks in step with what is invested and is gone once the need is met, so from there the zone plays at its normal numbers.

| Zone | Pearls invested | Light fades, with nothing invested | Hits cost, with nothing invested |
| --- | --- | --- | --- |
| Lantern Bay | 0 | as usual | as usual |
| Glow Reef | 6 | x1.6 | x1.15 |
| Sunset Channel | 15 | x2.3 | x1.33 |
| Orca Strait | 35 | x2.8 | x1.45 |
| Storm Reach | 60 | x3.1 | x1.53 |
| Aurora Deep | 110 | x3.3 | x1.58 |
| Kraken Hollow and later voyages | 160 | x3.5 | x1.63 |

The pull builds up over the first 15% of a zone. The line under the zone's name says how many pearls are missing, the Game Over screen repeats it, and the harbour's header names the last zone the boat is ready for. On a Daily Voyage nobody's upgrades count, so every player sails with the full pull of an empty harbour.

The icons are painted by `tools/harbour_icons/generate_harbour_icons.py` into `Resources/HarbourIcons`.

### Captain's Log (`VoyageLog`)

26 one-off goals, from "set sail once" (1 pearl) to "calm a guardian under all 3 vows" and "calm the Kraken" (3 each), 48 pearls in all. Stats are lasting (`ST_Log_<stat>`), fed by game events; finished goals glow in the log tab until claimed. The tab opens first when something is ready.

### Tide Pact (`TidePact`)

Three vows on the harbour's Tide Pact tab (keys 1–3). Each one makes the sea harder and adds 25% score and 25% pearls; the number of vows is the pact level shown on the Game Over screen and the leaderboard. Vows stay on until turned off.

| Vow | Effect |
| --- | --- |
| Hungry Sea | one more creature may strike at once |
| Thin Wick | light fades 25% faster |
| Short Warning | 30% less warning before attacks |

### Shipyard (`BoatSkins`, `SkinForms`, `BoatModel`, `VesselFx`)

The harbour's Shipyard tab sells boat skins for pearls. Every boat handles the same in its first form; all of them evolve as you sail them, into forms with a small stat and an ability of their own (see [Forms](#forms-skinforms)). The tab shows the chosen boat on a live stage (`BoatPreview`, its own camera and layer) next to the list; Enter or a click buys the skin or sets sail in it.

| Skin | Rarity | Pearls | Look |
|---|---|---|---|
| Wayfarer's Fold | Common | free | plain ivory paper boat with a fine gold edge, paper lantern on a bamboo pole |
| Indigo Tide | Rare | 150 | blue-and-white porcelain boat mended with gold, a porcelain wave curling at the bow, a folding-fan sail, a lantern on a crook |
| Emberwing Phoenix | Legendary | 450 | a firebird in black coal feathers with red fire along every edge: feather-plumed hull and swan neck, crested head, great feathered wings raised as sails, tail plumes, a brazier on deck, rising red embers |
| Frostveil Crane | Legendary | 450 | a red-crowned crane: white and ink-blue plumage over a glacier-ice hull with icicles, frost-tipped wings raised in the crane's dance, a silver pavilion, a frost lantern at the stern, falling snow |
| The Drowned Wanderer | Legendary | 450 | a ghost galleon overgrown with moss and weed, torn sails, green ghost lanterns and wisps; locked until the Kraken is calmed (`krakenboss` in the Captain's Log) |
| Night Blade | Legendary | 450 | a black cyberpunk racer: needle nose, glass canopy, neon seams in pink and blue, swept tail fins, a big jet engine with five shutters and a small one each side |
| Celestial Wyrm | Mythic | 1000 | no boat at all: a living dragon in pearl-white scales with a pale flowing mane, wide leather wings and a long swimming tail; form II, the Elder, adds a mane and antlers of gold, form III, the King, a gold crown and armour and burning wings |

The Sakura Drift (Rare, 150 pearls) is out of the game for now: it sits in `BoatSkins.Shelved`, its files and who owns it are kept, and moving its entry back into `BoatSkins.All` brings it back.

Each skin is a prefab in `Resources/BoatSkins/<id>`, baked from its concept render (meshes, materials and textures in `Generated/BoatSkins`; the renders are in [`concepts/boat-skins/`](../concepts/)). `BoatModel` hides the paper hull and puts the vessel in its place:

- **Same size for all.** `BoatModel.FitScale` fits every vessel into the same box (3.6 m long, 3 m wide, 2.6 m above the waterline), then grows the ones whose neck, wings or mast used the box up (`Growth`, up to 30%), so they all look about as large from the sailing camera. At sea every vessel is then drawn 35% larger (`SeaSize`), for the look only. The hitbox never changes. Tall sails don't block the view ahead: the camera climbs for a tall ship, only as far as that ship needs (`BoatModel.SightHeight`, `CameraAspectFit`).
- **Dry decks.** Each vessel floats on its own dry line (`BoatModel.DryLine.cs`): the points of its hull that must stay above the waves. The hull's sea mask takes the vessel's shape, so waves don't show through an open boat.
- **Moving parts.** `VesselFx` animates what the bake left loose: motes twinkle and drift (embers rise, snow falls, wisps climb), petals fall, rune rings turn and lanterns flicker. The Wayfarer's lantern burns with the light meter. Legendary and Mythic vessels also trail their own particles.
- **A dash for each skin** (`VesselFx.Legend.cs`, `.Motion.cs`, `.Surge.cs`): the Wayfarer's lantern flares and lets fireflies go and the Indigo throws a burst of spray; the Phoenix beats its wings twice in flame, the Crane once in frost, and the Wanderer leaves ghostly echoes. The Night Blade lights its afterburner (`VesselFx.Engine.cs`, `StarlitJetFlame.shader`): a straight plume longer than the boat, blue at the nozzle and pink at the tip with white shock diamonds in it, stabs out of the big engine while the shutters spin up, the wings sweep back and the prow blades slide out; a sideways dash adds a barrel roll. It also moves as it sails (`VesselFx.Racer.cs`): wings and fins work in turns, open as air brakes, and unfold as the neon stutters on at the start of a voyage. The Wyrm turns into a comet while stars fall around it, in its form's own colours: pearl, gold, then fire.

The Shipyard preview shows a dash every few seconds, and dragging the boat (or the gamepad's right stick) turns it all the way round (`StageTurn`). The skin you wear is saved as `ST_BoatSkin` in PlayerPrefs, and each skin you own as `ST_BoatSkinOwned_<id>` in the `SaveVault`. Clicking a boat in the list puts it on the stage and, if you own it, to sea; only the BUY button spends pearls. Clicking I, II or III wears any form you have earned. The power and bonus are always the highest earned form's, whatever the look. A form you haven't seen yet is marked NEW on the menu's harbour button, the Shipyard tab, the boat's row and its form button (`SkinForms.IsNew`). In the editor, F11 tries on each skin and form in turn during a run without buying it.

#### Forms (`SkinForms`)

Every skin has three forms. The next one is earned, never bought: clear zones in the skin and finish the form's quests. It sails from the next voyage on. Form II wakes the skin's ability, form III makes it stronger, and the rarer the skin, the longer the way:

| Rarity | Zones for II / III | Quests for II / III |
|---|---|---|
| Common | 5 / 15 | 2 / 2 |
| Rare | 8 / 30 | 2 / 3 |
| Legendary | 12 / 45 | 3 / 3 |
| Mythic | 16 / 60 | 3 / 4 |

| Skin | Quests for form II | Quests for form III |
|---|---|---|
| Wayfarer's Fold | reach a 15 combo; finish 3 sea activities | use Blank Page 5 times; reach the fourth zone |
| Indigo Tide | clear 3 zones under par; reach a guardian without a hit, twice | ride 40 waves to their end without a hit; calm 3 guardians without a hit; reach the fifth zone |
| Night Blade | 100 near misses; clear 5 zones under par; reach a guardian without a hit, 3 times | come through Bullet Time 30 times without a hit; calm 4 guardians without a hit; reach the sixth zone |
| Emberwing Phoenix | go from under 25% light to over 60%, 3 times; calm a guardian with under 20% light; reach a 25 combo | be reborn From the Ashes 5 times; reach a guardian without a hit, 5 times; reach the sixth zone |
| Frostveil Crane | sail a full minute without a hit, 10 times; 80 near misses; reach a 20 combo | cross 40 Ice Roads without a hit; calm 4 guardians without a hit; reach the sixth zone |
| The Drowned Wanderer | finish 6 sea activities; 90 near misses; reach the fifth zone | have Kraken's Debt drag 40 hunters under; calm 4 guardians without a hit; reach Kraken Hollow |
| Celestial Wyrm | reach a 30 combo; clear Storm Reach 3 times; calm 5 guardians without a hit | with The Dragon Wakes, frighten off 30 hunters and shatter 30 rocks; clear 5 zones, guardian and all, without a hit; calm the Kraken |

Zones and quests count only while sailing in the skin, and add up from voyage to voyage. The Shipyard and the pause screen show them all (`QuestStrip`), a finished one is told at sea, and the Game Over screen says what the voyage added.

What each form brings:

| Skin | Form II | Form III |
|---|---|---|
| Wayfarer's Fold | a festival boat with a square sail and hanging lanterns. **Blank Page:** once a voyage, draw new cards on a level-up. +5% XP | the Lantern Ship: two sails, a petal stern and lanterns all round. Blank Page twice a voyage. +10% XP |
| Indigo Tide | a small second hull alongside, silk slung between. **Wave Ride:** a dash forward rides a painted wave for 2 s of speed, then 24 s to recharge. It protects from nothing, and a hit ends it. Hits cost 8% less light | two full hulls. 3 s, then 18 s. Hits cost 12% less light |
| Night Blade | wider wings, tail fins and two more engines. **Bullet Time:** as an attack is about to land the sea slows to a third for 1.2 s while the boat keeps its speed, then 40 s to recharge. It blocks nothing. Dash back 6% sooner, near misses give 1% light | the Black Wing: a flat flying wing with five engines in a row. 1.6 s, then 30 s. Dash back 10% sooner, near misses give 1.5% light |
| Emberwing Phoenix | no boat any more: a bird in black steel plates with red-hot edges, its breast rising out of the water, wings and tail of blades. **From the Ashes:** once a voyage, when the light runs out, the boat burns on for 6 s; catch 5 orbs in that time and it is reborn with 25% light. It comes after Second Wind and before the revive, and uses up neither. +6% light from orbs, +6% ability recharge | a bird of fire with a masked head, flying clear of the water. 4 orbs, back at 40% light. +9% light from orbs, +9% ability recharge |
| Frostveil Crane | no boat any more: a bird in white porcelain plates, rising out of the water, wings and tail of blades. **Ice Road:** the lane freezes for 4 s, then 60 s to recharge. No creature begins an attack on a boat on the ice, and one already on its way slides off; rocks, waves and guardians still hurt. +8% attack warning, hits cost 8% less light | a bird of night sky edged in northern light, flying clear of the water. 6 s, then 50 s. +12% attack warning, hits cost 12% less light |
| The Drowned Wanderer | a galleon again: a tall stern with lit cabin windows, glowing torn sails. **Kraken's Debt:** an arm of the kraken comes up beside the most dangerous hunter within 34 m, winds round it and drags it under for good, then 45 s to recharge. The hunter goes limp the moment the key goes down, so it also breaks off an attack. It can't take guardians or shoals of flying fish, and with no hunter in reach the key does nothing and costs nothing. Light fades 6% slower, hits from creatures cost 8% less light | the kraken's own ship: four stacked old sails with the kraken painted on them, kelp all over, a grander stern, the bow torn open over a green ghost light. Two arms for two hunters, then 40 s. Light fades 9% slower, hits from creatures cost 12% less light |
| Celestial Wyrm | the Elder: a golden mane and antlers, gold along its back. **The Dragon Wakes:** for 6 s every 90 s hunters flee, loose rocks shatter and orbs within 10 m fly in. +8% max light and attack warning, +6% ability recharge | the King: a crown and armour of gold, a mane of fire, burning wings. 8 s every 75 s, orbs within 13 m. +12% max light and attack warning, +9% ability recharge |

The Dragon Wakes, Ice Road and Kraken's Debt have a key of their own (X, or the gamepad's left trigger; a button on a phone) and take no ability slot. Blank Page is a button on the level-up screen (R, or the gamepad's X); none of the turned-down cards come back in the new draw, except an evolution that is ready.

The highest form earned gives the power; any earned form can be worn as the look, picked with I / II / III on the Shipyard's stage (left / right on the keyboard). On a Daily Voyage the look stays and the power is off. Progress is kept in the `SaveVault` (`ST_FormZones_<id>`, `ST_FormQuest_<id>_<quest>`) and counts only on runs that count. To try a form in the editor: Starlit Tides > Tools > Boat Skins > Every Skin at Form II / III. Runs are practice runs until Form I puts it back.

### Daily Voyage (`DailyVoyage`)

Switched on in the harbour panel (D). Every run that day uses the UTC date as its seed, so spawns, encounters, power-ups, card offers and routes are the same for everyone. Harbour upgrades (and Keepsake) are left out so runs compare fairly, and everyone feels the full pull of the deep, as with an empty harbour; vows still count. The Game Over board shows that day's scores.

## Light economy

Orbs arrive one at a time in chains, followed by a calm break. Each orb is placed sideways from the previous one at a fraction of the distance the boat can actually steer in the gap (`orbReach`), so every orb is reachable but later zones demand committed steering.

Every orb gives the same 3.3% in every zone. Later zones drain the light faster, and they bring more orbs a minute, each a little further apart sideways. The share you have to catch falls slowly on paper, but chains get harder to follow as the tide, wind, waves and hunters pick up.

| Zone | Chain | Gap | Break | Orbs/min | Sideways spacing (of reach) | Break-even catch |
|---|---|---|---|---|---|---|
| 1 Lantern Bay | 3-4 | 1.25 s | 2.4-3.1 s | ~36 | 32-60% | ~78% |
| 2 Glow Reef | 4-5 | 1.2 s | 2.4-3.2 s | ~39 | 32-60% | ~75% |
| 3 Sunset Channel | 4-6 | 1.1 s | 2.2-3.0 s | ~43 | 33-61% | ~69% |
| 4 Orca Strait | 5-6 | 1.0 s | 2.3-3.1 s | ~46 | 34-62% | ~69% |
| 5 Storm Reach | 5-7 | 0.95 s | 2.2-3.0 s | ~49 | 35-63% | ~67% |
| 6 Aurora Deep | 6-7 | 0.9 s | 2.2-3.0 s | ~52 | 36-64% | ~65% |
| 7 Kraken Hollow | 6-8 | 0.88 s | 2.2-3.0 s | ~53 | 37-65% | ~65% |

Orbs per minute and break-even are worked out from the table (average chain over chain-plus-break time, at the zone's normal speed), not measured in play. They leave out hits, combo light and other bonuses on one side, and hunts, events and paid-back orbs (below) on the other. Later loops add up to two orbs per chain and shorten the breaks by 6% per loop. Hidden orbs in Lantern Bay come every 15-22 s and give 12%.

### Pacing

The orb stream follows the action instead of running flat (tension and release):

- **Welcome chain:** the arrival beat that opens a zone gets an easy chain (orbs closer together sideways).
- **Breather:** when the pacing director sees you struggling, the next chain is a reward chain.
- **During a hunt:** while a creature encounter is on, chains are one orb shorter and breaks 30% longer. The creature is the challenge.
- **Reward chain:** when the encounter ends, the next chain has three extra orbs and easy spacing, so surviving pays out right away.
- **Perfect chain:** catching every orb of a chain of 4 or more gives one more orb's worth of light and 1 XP, with a flash on the water.
- **Dare orbs:** about one chain in three ends with an orb 1.4 m from a rock, worth half as much again.
- **Never inside a rock:** an orb that spawns on an obstacle moves to the nearest clear water, an obstacle that lands on orbs moves them, and one that drifts or falls onto an orb still ahead of the boat makes it slide clear. Logs and sliding pieces are judged by where they will be when the boat arrives, and an orb needs a short straight run in and out (`OrbPlacement`).
- **Paying back:** orbs handed out by creatures and bosses count against the next chains at 80%, so the total stays even; those from sea events at 28%, so an event is mostly extra. The debt is forgiven when the light is under 30%.
- **Safety net:** with the light under 25%, chains come 20% closer together sideways; over 85%, 8% further apart. It's small enough that players don't notice it.
- In a rough sea the boat's reach shrinks (`BoatController.Handling`), and chains are spaced to match.

Dodging a creature's attack restores 2% light, and a creature that misses every attempt leaves an orb behind as it goes, so facing the creatures well keeps the meter up, not only chasing orbs.

The combo window is 2 s, so missing one orb in a chain usually breaks the combo. Every 5 orbs add 0.5 to the multiplier (up to x6), and each step also makes orbs give 2% more light.

### Distance, not time

Orbs, rocks and logs are spaced in **metres of sea** (the zone's interval in seconds times its normal tide speed), while the light drains **per second**. Holding back doesn't bring more orbs; it brings the same orbs further apart in time, so it costs light. Holding forward brings them closer together in time, which saves light but makes chains harder to catch. Creatures hunt on the clock, so their pressure doesn't depend on your speed.

## Wind and waves

Real small boats get harder to steer in wind and big waves, and the game models the three main reasons (`BoatController`, `WeatherManager`):

- **Leeway:** the wind pushes the hull sideways, so you have to hold some steering against it. It blows across the lane in gusts (slow noise, squared, so strong gusts are rarer than moderate ones) and veers to the other side every 12-22 s through a lull. A full gust pushes about 4.5 m/s, and the boat heels away from the wind and points slightly into it.
- **Wave slide:** on a sloping wave face, gravity pulls the boat downhill. The push follows the real slope of the waves under the boat (the same Gerstner waves as the shader), so big waves shove it around.
- **Lost grip:** in steep waves the rudder works in disturbed water (wave orbital motion, crests lifting the stern). The boat answers the helm up to 65% more slowly on a steep face in the roughest sea, and its top sideways speed drops by up to 18%.

Each zone sets its own wind and wave height. A storm adds up to 0.9 wind and raises the waves to x1.7, and the giant whale's swell briefly makes the sea as rough as it gets. The first real gale of a run shows a tip.

## Encounters

Creatures are scheduled by `EncounterDirector` rather than rolled on every spawn. Only one encounter runs at a time, chosen by weight from the zone's list, with a gap between encounters. The first encounter in a zone is always that zone's signature creature on its own, so the player sees it before it is mixed with anything else. The next one is always the zone's own newcomer (see below), so every run meets it. After that they are picked by weight, never the same one twice running. During big encounters (orca hunts, humpback lunges) the rock and log filler thins out. An encounter lasts until its creatures have used their strikes and left.

### One of a kind per zone

Most creatures ask for the same thing: leave a marked spot in time. Each zone also has one creature or trap that asks for something else (`WildLife`, laid out by `EncounterDirector.Wild.cs`). The later half of a zone, and later voyages, bring the fuller version.

| Zone | Newcomer | What it does | What it asks | Light lost |
|---|---|---|---|---|
| Lantern Bay | Moon terns (2, then 3) | dive on an orb of the chain ahead and carry it off, weaving low in front of you for about 7 s | sail under the thief: it drops two orbs | none |
| Glow Reef | Moon wells (rows of 3) | domes of water that throw the boat off the side it touched, with coral on one side and sometimes an orb on the other | choose the side you touch, go round, or dash straight through | none |
| Sunset Channel | Flying fish (2 rows, then 3) | a curtain of fish crosses the whole lane with one gap 7-9 m wide; the gap moves with them at 3.4-4.8 m/s, and each row goes the other way | steer for where the gap will be, not where it is. Light opens a second hole | 13% |
| Orca Strait | Frozen ship (1, then 2) | its cracked mast leans the way it will fall, creaks, and comes down across that side of the lane | go round by the other side, or sail well forward and pass under it for the three orbs behind | 24% |
| Storm Reach | Storm oarfish (1 row of 3, then 2) | lightning jumps between their crowns; the two spans go dark in turn on a 2.3 s beat | read the beat: cross the span that is dark as you arrive | 17% |
| Aurora Deep | Glass squid (6, then 8) | follow your turns a moment late, glow, dart and cling (5 at most), drinking 1.1% of the light a second each for up to 6 s | lead them into rocks (each gives an orb), turn hard as one glows, or dash to shake them all off | drained |
| Kraken Hollow | Black smokers (1 row of 6, then 2) | chimneys bar most of the lane; the vents in front of them blow in turn, 1.15 s apart, and each glows before it blows | sail onto a blowing vent to be thrown over the rocks onto three orbs, or take the open end of the row | 22% |

The traps keep other rocks out of their water; the squid come with the usual rocks, because those are the way to beat them. In the editor, Shift+F10 brings the next newcomer.

### Attack patterns

Every creature attacks hit-and-run, with a pattern based on what the real animal does (`SeaCreature.Hunting.cs`, `Jellyfish`, `Octopus`). None of them follows the boat around: each comes in, makes **1 to 4 attempts** (more in later zones) and leaves, straight away if it lands a hit. Between attempts it backs off, and the pauses shrink through the voyage (`AttackDirector.Haste`: 0.95 in Lantern Bay, 0.45 by the end of Aurora Deep) and again by 20% with each attempt the creature has made. Every attempt is warned (the creature glows hot orange, rings pulse on the water where it will land, a caution sign pops up over the spot and turns from amber to red as the strike nears, and an arrow at the screen edge points at anything off screen) and committed: once the caution sign is up, the attack doesn't steer after you. A creature is solid only during the attack itself.

Most attacks are *anchored in the sea*: the danger spot appears ahead, where you're heading, and the tide carries it to you like everything else, so you watch it come and steer around it. Only just getting out of the way counts as a near miss.

"Light lost" is the hit at the start of a voyage; it grows to x1.6 by the end of Aurora Deep, and by another 0.15 on each later voyage. A rock costs 21% and a log 19% wherever you meet them.

| Creature | Real behaviour it's based on | Attack | Light lost |
|---|---|---|---|
| Orca pod | carousel feeding (circling prey), taking turns to ram, tail slaps that stun fish | the pod circles in a tight arc ahead, fins showing; an orca turns in (splash, its back breaks the surface, rings mark its line) and rams at 15-22 m/s through the point where its charge meets you, then swims straight back to the circle and goes again. Several can be lining up at once. From Orca Strait on, some surface ahead, lift their tail and slap a marked ring | 30% |
| Orca wave-wash | wave washing seals off ice floes | the pod dives together and a wave shoves the boat ~6 m toward the nearest rock | push only |
| Dolphin pod | porpoising: long leaps between short stretches at the surface | the pod crosses the lane ahead in a staggered line, timed to cross your path; each landing is marked a leap ahead. They're solid only at the surface between leaps, so you thread the gaps | 17% |
| Bow-riding dolphins (Lantern Bay) | riding a boat's bow wave | ride beside the boat out of the way, then one leap each across your path onto a marked spot, then away | 10% |
| Sea turtle | swims submerged and surfaces to breathe; large turtles ram and bite | it swims in under your bow and shadows you (a dark shape, a trail of bubbles), then picks its spot: the bubbles boil there and it shoots straight up and snaps. Move when the bubbles boil. At least 2 attempts, quicker each time | 13% |
| Manta ray | glides just under the surface, barrel-rolls, breaches with a splash | its shadow slides into your path ahead and holds; it breaches up out of the shadow and belly-flops on the ringed spot | 17% |
| Humpbacks | group bubble-net feeding: rings of bubbles, then lunges up through them | a volley of 3-4 nets goes down ahead one after another, each sliding after your course before it settles; the whale bursts up through each as you arrive. Late in the voyage nets come in pairs: one where you're heading, one where you'd dodge to | 34% |
| Jelly bloom | box jellyfish have eyes and swim toward light | a field drifting on one current; when you pass close ahead, a jelly contracts (glows hot, rings mark its line) and darts straight at where you'll be, stinging on the way and with a pulse at the end. 1 dart each, 2 from Orca Strait on. In Glow Reef one more may dart at once than the zone's other creatures (so two on the first voyage), half a second apart at least; elsewhere two more may | 13% |
| Lion's mane | trails the longest tentacles in the sea, a net many metres long | holds station ahead and lashes its glowing tentacle curtain down a line across your row: the line slides after you, locks, then slams down. 2-3 lashes, quicker each time | 26% |
| Ringlet (Kraken Hollow) | blue-ringed octopus: camouflage, a warning flash of rings, a cat-like pounce | lurks half-sunk and edges across to cut you off, flares its rings, then pounces onto a red circle and drops its web over it | 10%, and a grab |
| Deep Reacher | giant Pacific octopus reaching out of its den | an arm rises from a drifting den and leans at you while a red path follows you, then lashes along it, anywhere within about 9 m. If it touches the boat it coils round and drags it toward the den | 24%, and a grab |
| Inkjet | common octopus: jet propulsion and ink | waits at the lane edge, then jets at a red-marked spot and throws its web over it, leaving an ink cloud (light drains x1.5 inside) | 17%, and a grab |
| Mimic | mimic octopus | poses as an orb beside a chain (no star flare, an odd bob, a magenta tinge), then unfurls and throws itself over you. Beat it and it drops three real orbs | 13%, and a grab |
| Dumbo | dumbo octopus | friendly: a flock flaps ahead and leaves a trail of orbs | none |

A **grab** holds the boat after the hit: the helm barely answers and the lantern drains 2.5 times faster until you dash free or it lets go.

### How the animals move

- **Orcas** swim in the water's frame: the sea flows past at the tide speed, so an orca pacing the boat is really swimming forward at that speed. The body always points along its velocity through the water (no sliding sideways or turning on the spot). It turns with a limited rate (about half a body length of radius), speeds up and slows down at realistic rates, and banks into turns. The flukes beat up and down at about 1.4 x speed / body length, so a sprinting orca beats faster (`SeaCreature.Hunting.cs`, "orca swimming"). While circling, an orca rolls up to breathe every 4.5-8 s: head and blowhole first, a blow of spray, then the back arches and the fin follows it down. It finishes a breath before it turns in. Before a ram it starts the turn while still pacing the boat, so the charge grows out of a curve, then snaps onto its line at the burst.
- **Breaching whales** (the far-off humpback and the giant glowing whale) follow `BreachMotion`, based on tagged humpbacks (Segre et al. 2020): they leave the water steep (66-82 degrees), clear about two thirds of the body while the tail stays low, roll 95-170 degrees in the air, and slam down on their side. The centre of mass flies a ballistic arc under real gravity, so a 14 m humpback is out of the water for about 2.4 s and the 30 m giant hangs a little longer. They never fly level.
- **Far-off whales breathing** (`SurfacingWhale`, on the whale-spout scenery) roll instead of lying on the water: the head comes up first and the whale blows, the back arches over a 10 m arc with only about 0.2 m and the dorsal hump showing, and it slips under nose-first. After 2-4 breaths it arches, lifts its flukes clear and dives (pitching to about 86 degrees around the tail stock), then stays down for 9-16 s.

### Fairness (`AttackDirector`)

Everything here follows one number, `AttackDirector.Heat`: 0 at the start of a voyage, rising slowly at first, 1 at the end of Aurora Deep, where it stays through Kraken Hollow. `->` shows a value that changes inside the zone.

| Zone | Creatures attacking at once | Attempts per creature | Warning |
|---|---|---|---|
| 1 Lantern Bay | 1 | 1 (turtles 2) | 0.80-0.78 s |
| 2 Glow Reef | 1 | 1 (turtles 2) | 0.78-0.73 s |
| 3 Sunset Channel | 1 | 1 -> 2 | 0.73-0.67 s |
| 4 Orca Strait | 1 -> 2 | 2 | 0.67-0.59 s |
| 5 Storm Reach | 2 | 2 -> 3 | 0.59-0.50 s |
| 6 Aurora Deep | 2 -> 3 | 3 | 0.50-0.40 s |
| 7 Kraken Hollow | 4 | 4 | 0.40 s |

The swarm beat, 30 s past par, a Storm Lane route and the Hungry Sea vow each let one more creature attack at once.

Targeting uses a model of the boat: smoothed velocity and turning, the real intercept point for a charge of a given speed, and the lane edges. Each attack aims either where the boat is heading (Lead), where this player usually dodges to once they have a habit (Read), or where the boat is now (Direct). Weaving back and forth is spotted and answered by aiming at the middle of the weave. Attacks use 40% of the prediction in Lantern Bay rising to 95% in Aurora Deep.

The caution sign shows for just long enough to react and steer clear: 0.3 s to see it, 0.15 s to turn, and the time to cover that attack's escape distance, times 1.3 early on and 1.05 late (more with Night Eyes). The aim locks when the sign appears.

Every gap in a line of jellies (blooms, the Jelly Swarm, the Jelly Queen's rows) is placed where the boat can sail straight through: `OrbPlacement.OpenGap` looks for water with no rock, log or stray jelly in it, and keeps new rocks out of it afterwards. Every other attack that leaves one way through is checked too, for what will lie there when it reaches the boat, and never moves the gap further than the boat can steer: the Queen's violet lights, the star rows (Star Whale, Meteor Shower), the flying fish, the ice floes, the Kraken's arm gates and double sweeps (`OpenGapNear`), and the walls of water, which overtake the rocks on their way in (Rogue Wave, the giant whale: `OpenSlot`).

Two attacks never start within 0.4 s of each other. Later voyages add one attacker and one attempt (never more than 4 attempts), and shorten warnings by 10% per loop, never below 0.34 s. Anchored attacks (turtles, mantas, tail slaps, bubble nets) get extra warning: the time it takes the tide to bring the spot to you.

Each hit flashes the light ring and shows the exact amount lost.

## Feeling the speed

`SpeedFx` widens the field of view with tide speed, punches it on dashes and zone changes, streaks glowing lines across the water, throws bow spray, adds faint speed lines at the screen edges, a slow camera sway, and a short chromatic-aberration pulse.

## Audio

Almost every sound is synthesized in code, on background threads: the shared effects at startup and each zone's and boss's music just before it is needed. The exception is the splashes creatures make, which are CC0 recordings in `Resources/Audio/Splash` (sources in [`SplashSource/SOURCES.md`](../SplashSource/SOURCES.md)).

- **`MusicComposer`** writes one piece per zone, each with its own key, tempo and instruments (Lantern Bay is a harbour lullaby in D major at 68 bpm, Kraken Hollow a slow E♭ dorian at 56). Every piece is two stems in sync: a calm **bed** that always plays and a **drive** that fades in as the voyage heats up. Each boss has its own faster piece with a core stem and a rage stem.
- **`SoundBank`** builds the effects and the ambience loops from `Synth` and `Instruments`. Tonal effects are pitched into the zone's key so they sit inside the music.
- **`Loudness`** levels every one-shot to the same short-term loudness (-15 dB) and every loop to -20 dB, so the mix table in `AudioManager` alone decides how loud things are.
- **`AudioManager`** plays it all: it crossfades zones, lands musical moments on the beat, ducks the music under big ones, and pans and fades sea sounds by where they are.
- **`MasterBus`** sits on the audio listener: a soft top-end shelf, gentle glue compression and a limiter at -1 dBFS.
