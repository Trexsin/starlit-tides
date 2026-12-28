# New designs for the Sakura Drift (2026-12-28)

Concepts, none of them in the game: A Old Cherry Tree, B Petal Sail, C Fallen Petal, D Blossom House, E Parasol Basket (`../0_sakura_designs.jpg`).

- `tex.py` paints the textures (`sk_*.png`).
- `SakuraForge.cs` builds the boats (`SK=tree,sail,petal,house,parasol`, method `BakeSakura`). It needs the `WayfarerForge*.cs` and `IndigoForge.cs` files in `../../forms/source/`, all in a scratch copy's `Scripts/Editor`.
- `IgShot.cs` and `BoatShot.cs` (in `Assets/_Verify/Editor`) take the pictures, `skgame.sh` runs everything, `sheet.py` makes the sheet. Paths inside point at the old scratch folder.
- 21-59k triangles each (the present Sakura Drift is baked from another, lost builder). `Growth` not set yet, storms and dash not checked.

# Second round (2026-12-28), after "none" of A-E ("looked cheap")
Four ideas x four colours, `../1_sakura_every_option.jpg`, numbered 1-16: rows drift, inlay, silk, bower; columns w white, d dark wood, r rose and gold, n night. None in the game.
`tex2.py` paints (needs `tex.py`), `SakuraForge.Two.cs` builds (`SK=inlay_d,...`), `sk2.sh` bakes and photographs, `sheet2.py` makes the sheet. 26k / 26k / 46k / 64k triangles. Storms, dash, growth not checked.

# Built into the game (2026-12-28)
13, the bower in white and soft pink, with a trail of falling petals (`VesselFx.Petals.cs`). `SK=final` bakes it onto the game's own `sakura.prefab`. Picture `../2_sakura_built.jpg`. `Growth` 0.98.

# Forms II and III (2026-12-28), concepts
`../3_sakura_forms.jpg`: A Weeping Cherry (`weep`), B Floating Garden (`garden`), C Long Bough (`bough`). `SakuraForge.Forms.cs`, textures `tex3.py`, `SK=weep2_w,weep3_w,...`, sheet `sheet3.py`. 69-111k triangles (C III more). Dropped before showing: blossom wings (too near Phoenix and Crane) and an avenue of arches. `Growth` in the photos: weep 1.0 / 1.03, garden 1, bough 1.10 / 1.24.

# Forms, second round: Japanese heritage (2026-12-28), concepts
Round one (weep, garden, bough) was rejected: "just more tree, not special enough, looked cheap or messy"; the user asked for "something different harnessing Japanese heritage and sakura blossom". `../4_sakura_heritage_forms.jpg`: A Shrine Gate (`torii`), B Silk Robe (`robe`), C Samurai Armour (`armour`). `SakuraForge.Heritage.cs`, `tex4.py`, `sheet4.py`; the cloth shader is the game's `StarlitSilk`. 36k-148k triangles (torii3 needs trimming). `Growth` in the photos: torii3 1.04, robe 1.04 / 1.24, armour 1.06 / 1.10.

# Forms, third round: the boat itself changes (2026-12-28), concepts
Round two (torii, robe, armour) was rejected: "how's it a boat skin wtf" (objects stood on a boat). `../5_sakura_boat_forms.jpg`: A Blossom Ship (`ship`), B Fan Sails (`fan`), C Sword Hull (`blade`). `SakuraForge.Boats.cs`, `tex5.py`, `sheet5.py`. 35k-101k triangles.

# White fox
Drawn for the Sakura forms, then set aside by the user as a separate skin for the future: see `../../white_fox/`.

# Forms, fifth round (2026-12-28), concepts
`../9_sakura_new_forms.jpg`: A Fallen Petal (`petal2_w`, `petal3_w`), B Flower Wheels (`wheel2_w`, `wheel3_w`; the half-sunk flower wheels of old Japanese painting). `SakuraForge.Fresh.cs`, `tex6.py`, `sheet9.py`; line-up check `../10_new_forms_beside_all_skins.jpg`. 27k / 69k and 64k / 124k triangles. Still, storms, dash and phone not checked.

# Forms, sixth round (2026-12-28), concept: Blossom Stag
The user turned down round five and asked for "a majestic design". `../11_blossom_stag.jpg`, line-up `../12_stag_beside_all_skins.jpg`. A white stag is the bow, its antlers are cherry boughs, the hull is hollow, great petals rise from the stern. `stag/stag.py` (needs `fox.py`, `dk.py`, `heads.py`, `body.py` from `../../white_fox/source`), finished sculpts `stag2*`, `stag3*`, baked by `stag/FoxForge.cs`. 152k / 275k triangles. Size in the photos: `Growth` 1.12 / 1.06. Still; storms, dash and phone not checked.

The stag was turned down: "why every skin needs to be animalified". No animals for Sakura.

# Forms, seventh round (2026-12-28), concept: Royal Blossom Barge
`../13_royal_blossom_barge.jpg`, line-up `../14_barge_beside_all_skins.jpg`. A long white hull, bow and stern swept high, wrapped in petals as long as the boat (II two pairs, III three) whose tips open like a crown at both ends; blossom inlaid along them, one great blossom in the deck. An earlier draft with small scale-like petals looked like a bird from behind, so keep the petals long and smooth. `barge/barge.py` (needs the helpers in `../../white_fox/source`), sculpts `barge2*`, `barge3*`. 150k / 209k triangles. `Growth` 1.22 / 1.27. Still; storms, dash and phone not checked.

The user on the barge: "too simple".

# Forms, eighth round (2026-12-28), concept: the barge made richer
`../15_royal_barge_richer.jpg`, line-up `../16_richer_barge_beside_all_skins.jpg`. Same hull; the stern now sweeps up into one great open double blossom facing the player, a smaller one is the figurehead, ruffled petals, carved vines, pearl strings, blossom boughs on the bow, a double blossom in the deck. `barge_richer/barge4.py` (helpers in `../../white_fox/source`), sculpts `bloom2*`, `bloom3*`. 337k / 459k triangles: needs a much lighter mesh before the game. `Growth` 1.16 / 1.20. Still; storms, dash and phone not checked.

The user on the richer barge: "still something missing looks empty".

# Forms, ninth round (2026-12-28), concept: the barge with petal arches
`../17_royal_barge_petal_arches.jpg`, line-up `../18_petal_arches_beside_all_skins.jpg`. The middle is filled: tall petals grow from both rails and meet overhead (II three pairs, III four), a blossom wreath along the top, hanging strands, a great pearl on the deck blossom, fallen blossom over the deck. A first try with wide petals looked like walls; keep them slender with gaps. `barge_arches/bower.py`, sculpts `bower2*`, `bower3*`. 559k / 819k triangles: a concept mesh only, must be rebuilt far lighter for the game. Still; storms, dash and phone not checked.

The user on the petal arches: "not that good". Asked on a card: the shape is wrong and it looks cheap; wanted feeling: "Calm and elegant".

# Forms, tenth round (2026-12-28), concept: White Lacquer
`../19_white_lacquer.jpg`, line-up `../20_white_lacquer_beside_all_skins.jpg`. A sleek closed boat whose outline from above is one cherry petal (needle prow, notched stern), pearl white with a real painted cherry branch (4096 texture), thin gold line, a cockpit filled with fallen petals. Form III: two more petal hulls open beneath the first. `white_lacquer/lacquer.py` (needs only `dk.py`), `LacquerForge.cs`. 95k / 173k triangles. `Growth` 1.30 / 1.36. Still; storms, dash and phone not checked.

The user on White Lacquer: "can you get out of this tunnelvision all are shitty designs".

# Eleventh round (2026-12-28): six rough directions, none made of petals
`../21_six_new_directions.jpg`: 1 Paper Boat, 2 Kabuki Demon, 3 Floating Castle, 4 Neon Racer, 5 Festival Drum, 6 Cloud Chariot. Quick sketches to choose a direction from, not finished designs. `six_directions/six.py` (needs `lacquer.py`, `dk.py`; builds in seconds), `six.sh`.
