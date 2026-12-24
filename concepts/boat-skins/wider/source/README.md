# Wider default boat: five concepts

`WayfarerForge.Wide.cs` holds the five designs (`broad`, `billow`, `petal`, `fan`, `canopy2`). The other
files are the same builder as in `../../wayfarer_designs/source/`, with two changes: `SimpleDesign` falls
through to `WideDesign`, and `SoftHull`'s sea mask runs nearly to both ends (it stopped short, so the sea
showed through the hull's points). Textures and how to run it: see that folder's README.

    WF_CLASSIC=1 WF_DESIGNS=broad,billow,petal,fan,canopy2 ... -executeMethod StarlitTides.EditorTools.WayfarerForge.Designs

Not measured for `billow`, `petal`, `fan` and `canopy2`: how the sea washes over them in a storm.

In the game: `broad`, baked with `WF_CLASSIC=1 WF_DESIGNS=broad WF_GAME_ID=wayfarer`. Copy only
`wayfarer.prefab` and `Meshes/wayfarer.asset`. No water came over its side in Lantern Bay or Storm Reach.
`softwide` is the earlier Soft Fold with only its hull widened (tried first, not used).
