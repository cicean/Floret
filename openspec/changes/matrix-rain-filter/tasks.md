# Tasks

## 1. Look and filter plumbing

- [x] 1.1 Add `GreenRamp` in `Floret.Core` with edit-mode tests
- [x] 1.2 Add `RampKind` to `FilterDefinition` (rename `useRedRamp` to `useRamp`); `FilterController` builds the colour map by kind
- [x] 1.3 `CameraFrameDisplay.LeftCamera`

## 2. Rain and scene code

- [x] 2.1 Shader `Floret/MatrixRain`: rain (mosaic front, 0/1 back), reveal, pole fade, rain brightness from the scene
- [x] 2.2 `MatrixRain` component (inside-out sphere following the head position; reveal over 2 s; camera texture, capture rotation and intrinsics)
- [x] 2.3 Scene builder: overlay prefab and filter asset (Matrix); list order HUD, Matrix, Pixel art
- [x] 2.4 First device test showed a white box of 0/1 over a person; removed all person-specific drawing (shader, component, detector hooks, `RainRegion`)
- [x] 2.5 First scene code: glyph grid following scene brightness (halftone), 0/1 on edges, mosaic on surfaces (too coarse for a face; replaced by 2.6)
- [x] 2.6 Fine ASCII stipple (3x4 sub-pixel cells, density follows brightness) and glowing contour lines from pixel-level edge detection; rain dimmer
- [x] 2.7 Live tuning: `LiveTuning` reads tune.json; the look is tuned on device from screen captures and the final numbers are baked into the scene builder

## 3. Verify

- [x] 2.8 Face enhancement: `FaceRegion` (pure, tested), person detector feeds face ellipses, shader brightens and densifies the stipple over faces, fewer lines and quieter rain there
- [ ] 3.1 Run edit-mode tests and a Quest build with no errors
- [ ] 3.2 On device: A cycles HUD, Matrix, Pixel art; whole view green while turning; rain fixed to the room; entering effect
- [ ] 3.3 On device: a person and other objects appear as code with their own shape; 0/1 on outlines, mosaic on surfaces; no boxes; no colour edge
- [ ] 3.4 Check at least 66 fps for 30 seconds
- [ ] 3.5 Hand over for manual test by the wearer; record feedback
