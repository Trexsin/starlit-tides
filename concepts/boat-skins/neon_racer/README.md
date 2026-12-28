# Neon Racer (2026-12-28): A is in the game
The user picked "4 Neon Racer" from `../sakura_revamp/21_six_new_directions.jpg`: "ok neon racer a cyberpunk scifi skin should be rare and cool".
A Night Blade, B Street Bike, C Ghost Unit. The user picked A and asked for a Legendary skin whose dash is fire running out of a boosted engine.
Known: lettering on the bike's side panel is crowded; not tested moving, in storms, dashing or on a phone.
`source/neon.py` (needs `dk.py`) builds the models, `neon.sh` bakes and photographs them.

In the game as the skin `nightblade` (Legendary, 450 pearls): `BoatSkins.cs`, `VesselFx.Engine.cs`, `Resources/StarlitJetFlame.shader`. `neon.py game` exports it in parts (hull, engine shutters, fins), `NightForge.cs` bakes the prefab, `NightShot.cs` with `night.sh` sails and photographs it.

## Evolved forms (2026-12-28, A Black Wing picked and in the game)

`5_night_blade_forms.jpg`: three directions, each with Form II and Form III (`source/evo.py`). A Black Wing was picked; B Halo and C Four Blades were not. In the game: `6_black_wing_dash.gif`, `7_black_wing_in_game.jpg`. Built by `source/nbforms.py` (parts, hinges, anchors) and `NightForge.Forms`. Ability: Bullet Time (`BulletTime.cs`).
