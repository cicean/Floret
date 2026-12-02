# Tasks

## 1. Look (terminator-vision: red monochrome)

- [x] 1.1 Add a pure ramp function (`RedRamp`) in `Floret.Core` with edit-mode tests: black at 0, pink-white at 1, monotonic brightness
- [x] 1.2 Add shader `Floret/FilterTerminator` (luminance, contrast, ramp) and a material; make the HUD filter use it
- [ ] 1.3 Add `peripheryRamp` to `FilterDefinition`; `FilterController` calls `SetColorMap` with the same ramp; verify on device there is no colour step at the feed edge

## 2. HUD model (terminator-vision: refreshing data, pages)

- [x] 2.1 Add `TerminatorHudModel` in `Floret.Core`: number rows (6/3/2 digits), page script, typewriter reveal, criteria per id; edit-mode tests for row format, row changes over time, stable criteria per id, page cycling
- [x] 2.2 Add `TerminatorHud` component that renders the model with pooled shadowed text meshes, compass rose and grid reticle
- [x] 2.3 Rebuild the HUD overlay prefab without frame, brackets and panels; verify on device that pages change, numbers refresh and text is readable

## 3. Person targeting

- [x] 3.1 Change `TargetBox` to a cream box with corner ticks and the criteria table from the model
- [x] 3.2 Add shader `Floret/ZoomCrop` and the zoom box on the head region using the left camera texture; hide it when no texture
- [ ] 3.3 Verify on device with a person in view: box, zoom box (not flipped) and stable criteria

## 3b. Full-field filter and adaptive exposure (from on-device recordings)

- [x] 3b.1 `RedRamp.Tone` takes an exposure gain; add `ExposureGain(mean, target, min, max)` with edit-mode tests
- [x] 3b.2 Add `AutoExposure` (16x16 downsample, async readback, smoothed gain) and have `FilterController` rebuild the colour map when the gain moves
- [x] 3b.3 Add `systemPassthroughOnly` to `FilterDefinition`; `CameraFrameDisplay.SetFeedHidden`; HUD filter uses it
- [ ] 3b.4 Verify on device: whole view red while turning the head, no darker rectangle, lights on and off both look right

## 4. Verify and compare

- [x] 4.1 Run edit-mode tests and a Quest build with no errors
- [ ] 4.2 Capture on-device screenshots while moving and compare with clip frames (red look, no frame, data blocks, compass, grid, person targeting); record differences
- [ ] 4.3 Check the debug readout stays at or above 66 fps for 30 seconds with a person in view
- [ ] 4.4 Hand over for manual test by the wearer; record their feedback
