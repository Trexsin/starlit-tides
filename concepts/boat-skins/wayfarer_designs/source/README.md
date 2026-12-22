# Paper-boat concept builders (kept for future skins)

The six concept designs (Swan Fold, Lotus Lantern, Fan-sail Junk, Koi Fold, Paper Moth, Scroll Galleon)
were built by these scripts. They are kept here, outside `Assets/`, so they don't compile into the game.

- `wayfarer3.py` paints the paper textures (ivory washi with a wave band, vermilion/ivory/indigo
  insides with gold-leaf flecks, plain sail washi, lantern paper):
  `python3 wayfarer3.py <out dir>`, which writes `wayfarer3_*.png`.
- `WayfarerForge.cs` holds the mesh helpers, lantern, materials and the first classic hull.
- `WayfarerForge.Designs.cs` holds the six designs (`Swan`, `Lotus`, `Junk`, `Koi`, `Moth`, `Galleon`)
  and `BakeDesign`, which writes `Resources/BoatSkins/wf_<name>.prefab` and its meshes and materials.

To use them, copy both .cs files into `Assets/_StarlitTides/Scripts/Editor/` in a copy of the project.
Set `TexSrc` in WayfarerForge.cs to the texture output folder, then run:

    Unity -batchmode -quit -projectPath <copy> -executeMethod StarlitTides.EditorTools.WayfarerForge.Designs

Set the env `WF_DESIGNS=swan,koi` to bake only some of them. Each vessel is built with +z forward,
the keel at y 0 and the waterline at y 0.17. BoatModel fits every vessel to the same size.
