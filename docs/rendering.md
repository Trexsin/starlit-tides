# Rendering

Everything is drawn with the Universal Render Pipeline (Forward+) and a set of hand-written HLSL shaders in `Assets/_StarlitTides/Shaders/`. There are no imported models or textures: meshes come from `ProcMesh` and the builders, textures are generated in code.

## Why hand-written shaders

The ocean and sky need things Shader Graph handles poorly: an array of 32 disturbance points, a loop over URP's additional lights, and ray-marched aurora curtains. More importantly, gameplay needs the same wave maths on the CPU: `OceanController.GetWaterHeight()` mirrors the shader's Gerstner sum, so the boat and obstacles ride exactly the waves you see.

## Ocean (`StarlitOcean.shader`)

**Vertex stage**

1. The grid is sampled at `position + (0, 0, _TideOffset)`, so the wave pattern flows toward the camera.
2. Four Gerstner waves displace each vertex. With `k = 2π / wavelength` and deep-water speed `c = √(g / k)`:
   `f = k · (dir · p − c · t)`, `a = steepness / k`, `offset = (dir.x · a · cos f, a · sin f, dir.z · a · cos f)`.
   Points move in circles, which sharpens crests and flattens troughs.
3. Tangent and binormal derivatives are summed alongside, giving exact normals without a texture.
4. Amplitude fades with distance and inside the lagoon, and scales with `_WaveScale` (raised by storms).

**Fragment stage**

- **Ripples** from a scrolling procedural height field; its finite-difference slope tilts the normal.
- **Depth and refraction** from the camera depth and opaque textures, with a guard against refracting objects in front of the water.
- **Absorption** (Beer-Lambert, `exp(−depth × absorption)`), red absorbed first: shallow water reads teal, deep water navy.
- **Fresnel** (Schlick, F0 = 0.02) blends refraction with the reflection probe.
- **Moonlight**: a Blinn-Phong glint and a glittering moon path; lantern reflections from URP's cluster light loop.
- **Foam** on shores and crests, drawn as soft flowing contour lines.
- **Bioluminescence**: ambient plankton patches, glowing crests, surf lines, twinkling sparkles, and a core-and-ring glow around each disturbance point (boat, obstacles, wake). Values are HDR so bloom picks them up.
- **Stylized ramp**: `_StylizeAmount` blends between the physically based colour and a banded storybook ramp.

## Sky (`StarlitNightSky.shader`)

A procedural skybox driven only by view direction: a zenith-to-horizon gradient, three hashed star layers, a Milky Way band with dust lanes, a moon with craters and a halo, aurora built from stacked projected ribbons, storm clouds lit by `_LightningFlash`, and a sunset gradient for the intro. Near the horizon it fades to the scene's fog colour, so distant land has no seam.

`SkyController` exposes four sliders (sunset, storm, aurora, lightning) and blends fog, ambient and moonlight between Night, Storm and Sunset presets. All lighting is realtime, because the sky changes during play; Forward+ makes the ~45 lantern and window point lights affordable.

## Stylized surfaces (`StarlitStylized.shader`)

Every solid prop uses one toon-style shader rather than URP Lit: soft banded diffuse, a moonlit rim, paint noise, a height gradient, and an accent mask in vertex colour red (moss, snow caps). An inverted-hull outline pass extrudes along smoothed normals stored in UV3, so flat-shaded meshes still get clean outlines. `StylizedMaterials` defines presets (Prop, Detail, Natural, Foliage, Distant, Glow) that toggle the outline and tune the look.

## Other shaders

| Shader | Purpose |
|---|---|
| `StarlitAtmosphere` | full-screen pass before post: moon god rays (screen-space march) and height fog |
| `StarlitLightBeam` | lighthouse beams: additive cone with view-angle and depth fades and drifting noise |
| `StarlitSeaCreature` | fin, body-wave and glow animation driven by vertex-colour masks |
| `StarlitJellyBell` | translucent moon-jelly bell with a contraction/relaxation pulse |
| `StarlitWhale`, `StarlitWaveCrest` | the glowing whale and its waves |
| `StarlitWake` | foam ribbons of the boat's Kelvin wake (arms at arcsin(1/3) ≈ 19.47°) |
| `StarlitVfx` | every particle effect, additive or premultiplied |
| `StarlitSharpen` | contrast-adaptive sharpening after upscaling |
| `StarlitAbilityGlow` | light made by the boat's abilities: additive mix of a flat core, a fresnel rim (bubble shells), a bright seam where the shape cuts the water (depth difference against the scene depth texture) and a fade along V (the moonbeam column), and a thin-film rainbow on the rim (the bubble shield). Kept in `Resources/` because its materials are created in code |
| `StarlitAbilityFx` | additive, texture-free effect shapes worked out from UVs: soft dot (particles, halos, pools of light on the water), ring (unused by abilities: an outlined ring on the water is kept for attack warnings), star flare, vertical beam (light pillars) and ribbon (trails, lines). Soft where it meets the water. Used by `AbilityFx`; in `Resources/` |

## Post-processing

Bloom, ACES tonemapping, a colour-grading LUT generated in code (`EnvironmentBuilder.StarlitGradeLut`: teal-indigo shadows, warm highlights, a gentle S-curve), vignette and SMAA. Separate volumes handle the hit flash, the darkness as the light fades, the speed pulse, photo-mode filters and the menu's depth of field.

## Performance

Measured on an M-series MacBook Air, High quality holds 60 fps at native resolution in every zone. The main techniques:

- **Quality tiers** (Low / Medium / High URP assets) plus a global `STARLIT_QUALITY_LOW` shader keyword that drops ripple octaves, outline passes and paint noise.
- **3D resolution scaling** with AMD FSR 1; menus stay at native resolution.
- **Dynamic resolution during play** (`DisplayManager`, the Adaptive resolution setting): the chosen 3D resolution is the ceiling; when more than 5% of frames arrive late over 1.5 s the 3D is drawn a step smaller (92 / 85 / 78 / 72%, never under 50% overall), and it steps back up after a calm spell when the GPU frame time says the bigger picture fits. A step up that fails at once doubles the wait before the next try. Nothing is saved; it protects 60 fps (30 when capped), never a 120 Hz target.
- **Mobile:** phones run at an explicit 60 fps cap (they ignore vSync and default to 30), start on Medium with MSAA 2x (resolved on-chip) instead of SMAA.
- **Early-outs** in the expensive full-screen shaders: the sky skips work below the horizon (the ocean covers it), the ocean skips the wake loop outside its bounding box, and distant ripples are skipped.
- **Reflection probe** rendered on demand and time-sliced across frames during play.
- **Shader warm-up** while the menu is showing, to avoid first-use compile hitches on Metal.
- **Full-screen passes without copies.** The atmosphere and sharpening passes use the game's own renderer feature (`StarlitFullScreenFeature`) instead of URP's Full Screen Pass, which copies the whole picture before each pass (multisampled when MSAA is on: 165 MB per copy at 2940 x 1846 with 4x MSAA and 64-bit colour). Fog is blended straight onto the picture; god rays are marched at half resolution (a bright-sky pass, then the march over it, one read per step on a quarter of the pixels) and added by that same fog pass, so there is no full-size copy at all; post-processing writes a single-sample texture, and sharpening draws straight to the screen in place of URP's final copy. The picture is the same (checked pixel for pixel with `-starlitCompare`), with up to 290 MB less GPU memory.
- **Frame rate never above the display's refresh rate**: extra frames are never seen but keep the GPU at full power.
- **SSAO removed** from the renderer entirely: deactivating it is not enough, because the player build strips its shaders and the pipeline then fails to start.

Launch a build with `-starlitDiag -starlitCost` to log the cost of each feature in milliseconds (see [building.md](building.md)).
