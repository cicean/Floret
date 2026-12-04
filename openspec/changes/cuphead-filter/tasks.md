# Tasks

## 1. Shader `Floret/CupheadToon`

- [x] 1.1 Sphere vertex/fragment skeleton, premultiplied alpha, scene lookup from `_SceneTex`, `_CamRot`, `_CamA` (as `FloretMatrixRain`), fade over the camera border
- [x] 1.2 Cel fills: five-tap flatten, exposure gain, brightness posterised to 4 anti-aliased bands, hue kept, saturation reduced
- [x] 1.3 Vintage grade: warm shadows (not black), cream highlights
- [x] 1.4 Ink outlines: luminance + chroma edge detection, noise-modulated width and breaks, warm near-black ink
- [x] 1.5 Paper/gouache texture from room direction (value noise + brush streaks + grain)
- [x] 1.6 Film layer, screen-space: grain, dust, vertical scratches, flicker, vignette
- [x] 1.7 Boil seed (stepped 12 Hz) driving line wobble, texture offset and grain; fills not displaced
- [x] 1.8 Entering wipe from `_Reveal`

## 2. Component and wiring

- [x] 2.1 Pure `BoilClock` helper in `Floret.Core` (step index and fraction from time and rate) with edit-mode tests
- [x] 2.2 `CupheadToon` component: camera texture, capture rotation, intrinsics, reveal over 1.5 s, boil seed, tune.json keys
- [x] 2.3 Scene builder: material, overlay prefab, `Assets/Filters/Cuphead.asset` (periphery sepia, auto exposure, no detection, no sound), fourth slot in `FilterController.filters`
- [x] 2.4 Edit-mode test: selection cycle HUD, Matrix, Minecraft, Cuphead, wrap to HUD

## 3. Verify

- [x] 3.1 Edit-mode tests pass (56, incl. BoilClock and four-filter cycle); scene regeneration run; Quest build pending
- [ ] 3.2 On device: A cycles through four filters; Cuphead shows flat bands, ink lines, texture, film effects; still scene shimmers at about 12 Hz
- [x] 3.3 Full view: overlay opaque over the whole view, no passthrough look (design revision 2); wearer to confirm there is no visible frame and no flicker
- [x] 3.4 Tuned on device (2026-12-03): fixed exposure gain 1.6, bands 5 soft 0.25, hue share 0.6, lines 0.18 to 0.36 width 2.2 gap 0.2, paper 0.15, grain 0.02, scratch 0.04, dust 0.12, flicker 0, boil 8 Hz wobble 0.6
- [ ] 3.5 Frame rate at least 66 fps in every 4 s window over 30 s
- [x] 3.6 Docs: README and CHANGELOG
- [ ] 3.7 Hand over for manual test by the wearer; record feedback

## 4. Follow-ups (not in this change)

- [x] 4.1 Sound profile: generated ragtime music and needle-drop entry (SoundSynth.CupheadMusic/CupheadEntry, SoundProfile.Cuphead)
- [ ] 4.2 Depth-based thicker outlines on silhouettes
- [ ] 4.4 Colour in the periphery: passthrough 3D colour LUT (SetColorLut) so the outside keeps hue while posterised
- [ ] 4.3 Hand-painted tileable paper/watercolour texture asset
