# Rendering

Everything is drawn with the Universal Render Pipeline (Forward+) and a set of hand-written HLSL shaders in `Assets/_StarlitTides/Shaders/`. There are no imported models or textures: meshes come from `ProcMesh` and the builders, textures are generated in code.

## Why hand-written shaders

The ocean and sky need things Shader Graph handles poorly: an array of 32 disturbance points, a loop over URP's additional lights, and ray-marched aurora curtains. More importantly, gameplay needs the same wave maths on the CPU: `OceanController.GetWaterHeight()` mirrors the shader's Gerstner sum, so the boat and obstacles ride exactly the waves you see.

## Ocean (`StarlitOcean.shader`)

**Vertex stage**

1. The grid is sampled at `position + (0, 0, _TideOffset)`, so the wave pattern flows toward the camera.
2. Up to twelve Gerstner waves displace each vertex: four long swells and eight shorter wind waves spread around the wind direction, built by `OceanController`. With `k = 2π / wavelength` and deep-water speed `c = √(g / k)`:
   `f = k · (dir · p − c · t)`, `a = steepness / k`, `offset = (dir.x · a · cos f, a · sin f, dir.z · a · cos f)`.
   Points move in circles, which sharpens crests and flattens troughs.
3. Tangent and binormal derivatives are summed alongside, giving exact normals without a texture.
4. Amplitude fades with distance and inside the lagoon, and scales with `_WaveScale` (raised by storms).

**Fragment stage**

- **Waves again, per pixel:** the same sum gives exact normals at the crests, and its Jacobian shows where a crest folds over, which is where whitecaps break and glow.
- **Ripples** from short capillary waves, each moving at its own speed and brushed rougher in drifting patches by gusts.
- **Depth and refraction** from the camera depth and opaque textures, with a guard against refracting objects in front of the water.
- **Absorption** (Beer-Lambert, `exp(−depth × absorption)`), red absorbed first: shallow water reads teal, deep water navy.
- **Fresnel** (Schlick, F0 = 0.02) blends refraction with the reflection probe.
- **Moonlight**: a Blinn-Phong glint and a glittering moon path; lantern reflections from URP's cluster light loop.
- **Foam** on breaking crests only. Objects get no foam line where they meet the water.
- **Sea glitter**: tiny coloured glints fixed to the water, each twinkling on its own clock; the brightest flare into four-point stars.
- **Bioluminescence**: ambient plankton patches, glowing crests, twinkling sparkles, and a glow around each disturbance point, a core with a soft halo and no ring (boat, obstacles, wake). Values are HDR so bloom picks them up.
- **Stylized ramp**: `_StylizeAmount` blends between the physically based colour and a banded storybook ramp.

## Sky (`StarlitNightSky.shader`)

A procedural skybox driven only by view direction: a zenith-to-horizon gradient, three hashed star layers, a Milky Way band with dust lanes, a moon with craters and a halo, aurora built from stacked projected ribbons, storm clouds lit by `_LightningFlash`, and a sunset gradient for the intro. Near the horizon it fades to the scene's fog colour, so distant land has no seam.

`SkyController` exposes four sliders (sunset, storm, aurora, lightning) and blends fog, ambient and moonlight between Night, Storm and Sunset presets. All lighting is realtime, because the sky changes during play; Forward+ makes the ~45 lantern and window point lights affordable.

## Stylized surfaces (`StarlitStylized.shader`)

Almost every solid prop uses one toon-style shader rather than URP Lit: soft banded diffuse, a moonlit rim, paint noise, a height gradient, and an accent mask in vertex colour red (moss, snow caps). An inverted-hull outline pass extrudes along smoothed normals stored in UV3, so flat-shaded meshes still get clean outlines. `StylizedMaterials` defines presets (Prop, Detail, Natural, Foliage, Distant, Glow) that toggle the outline and tune the look.

## Other shaders

| Shader | Purpose |
|---|---|
| `StarlitAtmosphere` | full-screen pass before post: moon god rays (screen-space march) and height fog |
| `StarlitLightBeam` | lighthouse beams: additive cone with view-angle and depth fades and drifting noise |
| `StarlitSeaCreature` | fin, body-wave and glow animation driven by vertex-colour masks |
| `StarlitJellyBell` | jellyfish: a two-layer translucent bell that rows like a real one (a quick contraction, a slow relaxation), with tentacles and arms that follow late |
| `StarlitWhale`, `StarlitWaveCrest` | the glowing whale and its waves |
| `StarlitWake` | the boat's wake: one soft sheet that opens into a short V at the Kelvin angle (arcsin(1/3) ≈ 19.47°), made of glitter with white lace only in the freshest water |
| `StarlitCephalopod` | octopus skin: pigment cells, dark clouds of colour rolling along the arms, glowing suckers |
| `StarlitBoatSkin`, `StarlitSkinGhost` | the paper boat's printed paper, and the rim-lit light shells of the skins' effects |
| `StarlitDepthMask` | an invisible lid across the hull that keeps the sea out of the boat |
| `StarlitFish` | schools of small glowing fish, drawn instanced, that swim in the vertex shader |
| `StarlitHorizonTitle` | the zone's wordmark rising out of the horizon |
| `StarlitVfx` | every particle effect, additive or premultiplied |
| `StarlitSharpen` | contrast-adaptive sharpening after upscaling, plus the player's brightness, gamma, contrast and saturation |
| `StarlitAbilityGlow` | light made by the boat's abilities: additive mix of a flat core, a fresnel rim (bubble shells), a bright seam where the shape cuts the water (depth difference against the scene depth texture) and a fade along V (the moonbeam column), and a thin-film rainbow on the rim (the bubble shield). Kept in `Resources/` because its materials are created in code |
| `StarlitAbilityFx` | additive, texture-free effect shapes worked out from UVs: soft dot (particles, halos, pools of light on the water), ring (unused by abilities: an outlined ring on the water is kept for attack warnings), star flare, vertical beam (light pillars) and ribbon (trails, lines). Soft where it meets the water. Used by `AbilityFx`; in `Resources/` |

## Post-processing

Bloom, ACES tonemapping, a colour-grading LUT generated in code (`EnvironmentBuilder.StarlitGradeLut`: teal-indigo shadows, warm highlights, a gentle S-curve), vignette and SMAA. Separate volumes handle the hit flash, the darkness as the light fades, the speed pulse, photo-mode filters and the menu's depth of field.

## Performance

Measured on an M-series MacBook Air, High quality holds 60 fps at native resolution in every zone. The main techniques:

- **Quality tiers** (Low / Medium / High URP assets) plus a global `STARLIT_QUALITY_LOW` shader keyword that drops ripple octaves, outline passes and paint noise.
- **3D resolution scaling** with AMD FSR 1; menus stay at native resolution.
- **Dynamic resolution during play** (`DisplayManager`, the Adaptive resolution setting): the chosen 3D resolution is the ceiling; when more than 5% of frames arrive late over 1.5 s the 3D is drawn a step smaller (92 / 85 / 78 / 72%, never under 50% overall), and it steps back up after a calm spell when the GPU frame time says the bigger picture fits. A step up that fails at once doubles the wait before the next try. Nothing is saved; it protects 60 fps (30 when capped), never a 120 Hz target.
- **Phones** (`PhoneProfile`): 60 fps is the target on every phone.
  - The chip and memory give a rough tier (High, Mid, Low). It only decides where the first launch's auto-detect starts: that then times the GPU and picks the quality and 3D resolution.
  - High quality keeps every option at its most, as on a computer (MSAA 4x, Ultra shadows and reflections); only the 3D resolution gives way. Medium and Low trim what a small screen hides: a plain upscale without sharpening, SMAA instead of MSAA, hard shadows, a quarter-size bloom and a half-size refraction copy.
  - The 3D picture normally keeps at least 540 rows. In heavy moments the dynamic resolution may go down to 40% of the screen (at least 430 rows), and one step lower for the session if the phone still misses 60 fps.
  - Heat (`PhoneHeat`): once iOS calls the phone's heat "serious" it shows every game at 30 fps at most, whatever is drawn. So on High the 3D is drawn a step smaller as soon as the phone reports being warm, and again every 25 s while it stays warm (down to 44% of the screen), and grows back after 90 s of being cool. Medium and Low are light enough to wait until it is hot. While the phone itself holds the game at 30, the picture is not shrunk to chase 60. A first launch on a warm phone is measured again on the next one.
  - Measured on an iPhone 16 Pro Max (December 2026): Medium holds 60.0 fps in all seven zones for four minutes, also on the charger, and is what auto-detect picks there. High holds 60 fps too, but the phone can get so hot within a minute that iOS cuts it to 30 fps for a little over a minute; it then runs at 60 again, drawn at 40-44%.
- **Early-outs** in the expensive full-screen shaders: the sky skips work below the horizon (the ocean covers it), the ocean skips the wake loop outside its bounding box, distant ripples are skipped, and so are ripples too fine for the pixels they fall on and the foam and bloom noise away from the crests.
- **Tentacles bent only when seen.** Their skin is bent on the CPU, so `TentacleRig` waits until the cameras are in place for the frame and does only the arms in view.
- **Outlines drawn together** (`StarlitOutlineFeature`, a feature on the renderer asset). Mixed in with the objects, every outline and object started a new batch. All outlines now go first in a pass of their own (shader tag `StarlitOutline`), which cuts the batch switches by 60-80%. The picture is the same pixel for pixel; with MSAA 4x at most 0.007% of pixels, on edges, differ slightly. A renderer without this feature draws no outlines.
- **Made ahead, a piece at a time.** Kraken Hollow's octopuses and scenery are built during Aurora Deep (`OctopusCreatures.Prewarm`, `AmbientSeaField.PrepareRuntimeSet`), and each zone's title while the zone before is on (`ZoneTitleCard`).
- **Music buffers outside the garbage-collected heap** (`Mix`). A zone's music is made on another thread, but every large array it took set off a collection, and those stop the whole game.
- **Reflection probe** rendered on demand and time-sliced across frames during play.
- **Shader warm-up** while the menu is showing, to avoid first-use compile hitches on Metal.
- **GPU code made under the loading screen on Mac and PC** (`LoadingScreen`, `ShaderWarmup`), only at the first launch after an install or an update. Metal gives an empty recording on a real GPU, so nothing is recorded here: the scene, every prefab and every material are shown a few at a time under the cover. On an M4 Mac the title screen used to stand still for 4.5 s. Now the loading screen shows for about 9 s, with one pause of about 1.7 s near its start and others up to 0.8 s. Later launches go straight to the menu. Not tried on Windows yet.
- **GPU code made at launch on phones** (`LoadingScreen`). The driver turns a shader into GPU code the first time it is drawn with a given setup and keeps it on the phone. After an install the title screen's first frame needed about 190 of these at once and stood still for 8 seconds. Every setup is now recorded beforehand (`Resources/GpuCode`, one file per preset) and made a few at a time behind a loading screen; later launches find the code on the phone. On an iPhone 16 Pro Max the first launch after a fresh install shows the loading screen for about 15 seconds (8 after an update), with no frame longer than 0.55 s, and later launches need under a second (the picture still plays through for about 3 seconds; a tap skips it). iPhone only so far: Android has no recording yet, so there the loading screen just covers the slow first frame.
- **Full-screen passes without copies.** The atmosphere and sharpening passes use the game's own renderer feature (`StarlitFullScreenFeature`) instead of URP's Full Screen Pass, which copies the whole picture before each pass (multisampled when MSAA is on: 165 MB per copy at 2940 x 1846 with 4x MSAA and 64-bit colour). Fog is blended straight onto the picture; god rays are marched at half resolution (a bright-sky pass, then the march over it, one read per step on a quarter of the pixels) and added by that same fog pass, so there is no full-size copy at all; post-processing writes a single-sample texture, and sharpening draws straight to the screen in place of URP's final copy. The picture is the same (checked pixel for pixel with `-starlitCompare`), with up to 290 MB less GPU memory.
- **Frame rate never above the display's refresh rate**: extra frames are never seen but keep the GPU at full power.
- **SSAO removed** from the renderer entirely: deactivating it is not enough, because the player build strips its shaders and the pipeline then fails to start.

Launch a build with `-starlitDiag -starlitCost` to log the cost of each feature in milliseconds (see [building.md](building.md)).
