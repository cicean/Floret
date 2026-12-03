# Tasks

## 1. Detector: objects with classes

- [x] 1.1 Detector outputs a second, object-only result (all classes except person and animals) with class id; classes are carried by index through a second `DetectionTracker` (no change to `TrackedBox`)
- [x] 1.2 Route person tracks to `TargetBox`, other classes to a new object list exposed by `PersonDetector`

## 2. Gaze logic (pure, in `Floret.Core`)

- [x] 2.1 `GazeScan`: view-centre-in-box, smallest box wins, 0.5 s dwell, 0.4 s release; edit-mode tests (dwell, release, overlap, flicker)
- [x] 2.2 `ObjectNames`: class → clip-style name, stable `MODEL` number and table values per track id; tests

## 3. Outline (Tier A: image contour)

- [x] 3.1 Shader `Floret/ObjectOutline`: blur + Sobel on the box crop, inside-ellipse mask, solid/dashed by edge strength, radial draw-on, fade
- [x] 3.2 `ObjectHighlight` component: places the outline quad on the scanned object in room space with the same follow/lead smoothing as `TargetBox`; hides when no camera texture
- [ ] 3.3 Verify on device on a motorcycle/chair/bottle: line is thin, tracks, looks traced; measure fps. If the contour is too noisy, do 3.4
- [ ] 3.4 (conditional) Swap in `yolo11n-seg` and feed the mask to the outline shader

## 4. Scan text

- [x] 4.1 Label `VISUAL: MODEL <n> <NAME>` under the outline, `ANALYSIS: MATCH:` table at the right, `SCAN LEVEL` counter, `ASSESS: SUITABLE`; sequence timing; page text dims while scanned
- [x] 4.2 Edit-mode test for the sequence order and timing

## 5. Typing sound

- [x] 5.1 `HudTypeSound`: generate 3 click clips + beep, pooled sources, pitch jitter, 30/s limit, volume and mute setting
- [x] 5.2 `TerminatorHud` calls it per newly revealed character (not on number refresh); beep when a table completes; test the rate limiter in edit mode
- [ ] 5.3 Verify on device that sound is audible and not annoying; optional `AudioClip[]` override for a user sample

## 6. Wrap-up

- [x] 6.1 Add components to `FloretSceneBuilder`, rebuild the scene, run edit-mode tests
- [ ] 6.2 Device check of the whole clip sequence; update CHANGELOG
