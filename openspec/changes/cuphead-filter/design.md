# Design

## Context

Previous full-view filters taught what works on this device (see matrix-rain-filter and minecraft-world-filter):
- Camera-image quads show a window edge and drop out when the head moves; a **head-position sphere that looks the camera picture up by room direction** (capture pose + intrinsics) is glued to the room and covers everything.
- The system passthrough layer can be coloured around the camera's field of view (`stylePeriphery`, ramp), so the edge of the camera picture is not visible.
- `LiveTuning` (`tune.json`) lets values be tuned on the headset from screen captures.

The Cuphead look is a 2D image-space effect (no geometry needed), so it is closer to Matrix than to Minecraft: no depth permission.

## Decisions

**1. Overlay = inside-out sphere + camera lookup (the MatrixRain pattern), opaque inside the camera view.**
New component `CupheadToon` copies `MatrixRain`'s scene plumbing (left camera texture, inverse capture rotation `_CamRot`, intrinsics `_CamA`, `_SceneOn`, reveal). Shader `Floret/CupheadToon` runs per pixel on the sphere: the pixel's room direction is mapped to a camera UV, and the shader redraws the picture there. Inside the camera's view the output is opaque; over the picture's border it fades to transparent so the periphery below shows (decision 7).
- Alternative rejected: a screen-space post effect. XR passthrough layers are composited by the system; the app cannot post-process them.

**2. Cel fills: flatten, then posterise.**
Take five taps (centre + four at about 0.4 degrees) and average, which removes sensor noise and fine detail. Luminance L is exposure-corrected (reuse `AutoExposure`'s gain as Matrix does) and quantised into 4 bands with a smooth-step of about 1.5% width at each step (anti-aliased, no shimmer). Hue and a reduced saturation come from the averaged colour; band brightness replaces the original luminance (`rgb * bandL / L`). Result: flat tone per band.

**3. Vintage palette.**
Colour = lerp(gray, colour, 0.55 saturation), then a warm grade: lift shadows toward plum/brown (not black: the black is reserved for ink), highlights toward cream (`~(1.0, 0.93, 0.78)`). Constants in the shader, tunable. This matches the frames: cream sky, orange/teal accents, brick red, olive.

**4. Hand-inked outlines.**
Edge strength = Sobel-like difference from four taps at `_LineWidth` camera pixels, taken on luminance **and** on chroma (so red-on-brown objects still get lines). Line width and darkness are modulated by low-frequency noise along the edge (value noise at the boil seed), with a small hash gap probability, so lines thin out and break. Output colour is near-black warm ink `(0.05, 0.04, 0.05)`, never pure shaded gray. Threshold above the noise level seen on device in dim rooms (tuned on device, as in Matrix decision 9).

**5. Paper and gouache texture, room-fixed.**
Procedural: two octaves of value noise plus fine hash grain, computed from the room direction (yaw, tan pitch, as the Matrix rain does) so it stays on the room when the head turns. Applied as a multiply (about 0.9 to 1.05) stronger on the light bands, plus a few "brush stroke" streaks (anisotropic noise) on the mid tones. No texture asset.

**5b. Old-film layer, screen-space.**
Grain, dust, scratches and flicker belong to the "film", not to the room, so they are computed from the pixel's view-space position (head-locked). Scratches: 1 to 3 thin vertical lines per boil step at random x, bright or dark, low alpha. Dust: sparse hash blobs. Flicker: global brightness multiplier from a smooth random of time (about +-4%). Vignette: darken and warm toward the edge of the field of view.

**6. Boil.**
A boil clock `floor(time * 12)` (pure function in `Floret.Core`, tested) seeds the line wobble (UV displacement of the edge lookup by up to ~1 camera pixel and the line noise), the paper-brush noise offset and the grain. Fills are **not** displaced, so objects stay put; only lines and texture re-draw.

**7. Periphery and entering effect.**
`FilterDefinition`: `stylePeriphery = true`, saturation about -0.5, brightness slightly down, contrast low, `useRamp = false`, `systemPassthroughOnly = false` (the overlay supplies the main picture; this is the Matrix/Minecraft arrangement, whichever the scene builder already uses for Minecraft). `autoExposure` on. Entering: `_Reveal` 0 to 1 over 1.5 s as a noise-edged wipe growing from the view's centre (reads as ink spreading); until the camera picture is usable nothing is drawn.

**8. Live tuning.**
`CupheadToon` exposes tune.json keys (`bands`, `sat`, `lineGain`, `lineLo`, `lineHi`, `lineWidth`, `paper`, `grain`, `scratch`, `vignette`, `flicker`, `boilHz`) mapped to shader properties, like `MinecraftWorld.Tunables`. Final values are baked into the shader defaults after device tuning.

**9. Wiring.**
`FloretSceneBuilder` builds the overlay prefab (`CupheadOverlay`), material from `Floret/CupheadToon`, filter asset `Assets/Filters/Cuphead.asset` (like `MinecraftFilterAsset`), and puts it in slot 4 of `FilterController.filters`. `FilterSelection` already takes any count. HUD remains the launch filter.

## Risks / Trade-offs

- The camera picture is lower resolution and noisier than the display; outlines at pixel level may shimmer on noise. Mitigations: flatten taps before edge detection, thresholds tuned on device, boil displacement kept to about 1 camera pixel (the shimmer is a feature, noise is not).
- Camera-view limit: the periphery is the system passthrough with a coarse matching grade, so the periphery is not cartoon (no outlines). Fade over the border hides the step; if still visible, shrink the opaque area slightly (tune `fadeBorder`).
- Cost: about 9 taps + noise per pixel full view. Matrix is comparable; measure with the debug readout, and drop the flatten taps (use one mip-biased tap) if below 66 fps.
- The look depends on lighting: dim rooms give few bands and noisy lines. `AutoExposure` helps; accept.
- "Texture" is procedural noise, not real Cuphead art. A hand-painted tileable texture (paper, watercolour) could be added later as an asset; kept out of scope to avoid licensing and asset size.

## Revision 2 (2026-12-03): device tests, one picture for the whole view

Device captures and the wearer's cast recordings showed that the first design (overlay only inside the camera picture, system passthrough with a sepia look around it) reads as **a framed patch**: the centre has ink, texture and detail, the surround is a coarse, lower-resolution, differently coloured picture. Three attempts to hide the seam inside that design (shared palette for overlay and passthrough, a 3D colour LUT for the passthrough, film layer over everything) reduced it but the wearer still saw a frame. Findings on the way:

- The project is in linear colour space: the camera texture is sampled as linear light, the passthrough colour map works on display values. The shader must convert (`LinearToGammaSpace` on taps, `GammaToLinearSpace` on the output) or the same object lands in different bands inside and outside the picture.
- `BuildAndroid` does not regenerate the scene: filter assets, materials and prefabs only change after `CreateMainScene`.
- Auto exposure drifts with what the wearer looks at; with five flat bands that shifts every band edge over the whole view and reads as flicker.

**Decision 10 (replaces 7 and the periphery part of 1): the overlay draws the whole view itself.**
The filter has no passthrough look (`stylePeriphery` off, no ramp, no LUT) and the overlay is opaque everywhere. Beyond the camera picture the lookup is clamped to the picture border and averaged over a wide area (diagonal taps about 9% of the picture, plus a row of taps along the border) so it becomes soft colour patches, not streaks. Detail and ink fade smoothly from the picture's centre outwards (weight `wInk`, 40% of the picture). Paper texture, colour, grain, scratches, dust and vignette are the same everywhere. The old-film layer is composed separately and does not depend on the camera at all.
- Trade-off accepted: beyond the camera picture there is no real detail (soft colour patches only). `CupheadRamp` / `CupheadLut` and `RampKind.Cuphead` stay in the project (tested) but the filter no longer uses them.

**Decision 11: fixed exposure, calmer film.** Auto exposure off (`AutoExposure.Active = false` resets the global gain to 1), shader gain 1.6, band softness 0.25, brightness flicker 0, dust 0.12, scratches 0.04, boil 8 Hz with wobble 0.6 camera pixels.

**Decision 12: ink from display-value edges.** Line thresholds 0.18 to 0.36, width 2.2, so carpet and other texture do not turn into black speckle.

## Revision 3 (2026-12-03): reference palette, TV stripes, music

Requested after the full-view version worked: more of the reference's look, "the TV stripes of the first version", and background music.
- **Palette**: `CupheadRamp` tones are now dark plum, mauve brown, terracotta, tan, cream; the LUT keeps 0.9 of the input hue with a wider chroma range (0.45 to 1.9), so blues and greens stay as muted pastel colour. Soft step between tones stays wide (decision on flicker).
- **Film layer (overlay, whole view, no camera)**: room-fixed paper/gouache mottling (static, no flicker), fine horizontal scan lines (300 lines, head-locked), and the first version's long thin vertical scratches (two at most, any length, 8 Hz), plus grain, dust, vignette.
- **Music**: `SoundSynth.CupheadMusic` (16 bars of ragtime at 144 BPM: stride piano, syncopated swung melody, slap echo, record crackle; about 26.7 s, rendered on a worker thread like the Matrix music) and `CupheadEntry` (needle drop and flourish), `SoundProfile.Cuphead`, played by `FilterAudio`; mute works as for the other filters. All original and generated: no audio files, no copyrighted game music.
