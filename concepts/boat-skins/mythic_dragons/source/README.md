Mythic dragons (2026-12-24). A, Sapphire Emperor, is in the game as the `wyrm` skin; B and C are concepts only.

- `dk.py` sculpting kit (signed-distance heads, scale plates, paint atlas, quick preview), `heads.py` heads and colours, `body.py` body, legs, wings, tail.
- `python3 body.py -f emperor tyrant leviathan` writes `out/` (mesh binaries and textures) in about 3 s; without `-f` it also draws previews. Needs numpy, Pillow and an `out/` folder.
- `DragonForge.cs` (editor script) turns `out/` into prefabs `Resources/BoatSkins/wyrm_<name>` (it copies the motes and lights from `wyrm.prefab`; the game uses the emperor saved as `wyrm.prefab`). `BoatShot.cs` + `run.sh` photograph them in a scratch copy of the project. Both hold scratch paths to update.
- One material per dragon, about 120k triangles including the wings.
