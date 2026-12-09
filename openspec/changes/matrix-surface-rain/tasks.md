# Tasks

Scope: Matrix filter only. Do not edit other filters' scripts, shaders, scenes, assets or specs.

## 1. Cleanup

- [x] 1.1 Silhouette prototype discarded (`PersonDetector.cs`, `MatrixRain.cs`, `FloretMatrixRain.shader` back to `main`)

## 2. Depth plumbing (Matrix-owned)

- [ ] 2.1 `MatrixRain`: enable `EnvironmentDepthManager` while Matrix is active, request `USE_SCENE` if missing, release on disable; `_DepthOn` flag
- [x] 2.2 No fallback look: nothing drawn until depth is ready; toast with the reason (permission, waiting); `MatrixDeviceProfile` limits the filter to Quest 3 / 3S and is the hook for other hardware
- [ ] 2.3 Check that leaving Matrix restores the depth manager state the other filters expect (switch Matrix to every other filter and back)

## 3. Shader: surfaces

- [ ] 3.1 Reconstruct the surface point `P` per fragment from the depth texture (reprojection matrix, linear depth, 4.5 m cap)
- [ ] 3.2 Normal, planarity and wide-ring coherence from depth taps; depth-edge and crease detection
- [ ] 3.3 Orientation classes with snapped azimuth and hysteresis; smooth blend; tangent frame
- [ ] 3.3a Triplanar wrap (two strongest planes, flow projected onto the local surface) for seamless corners and curves
- [ ] 3.3b Depth cues: fine layer parallax offset, facing/rim shading, distance gain, crease dark band and glow (`depthParallax`, `facingShade`, `rim`)
- [ ] 3.4 World-fixed metric glyph grid (`cellSize`), per-line speed, length, patchy gain; mosaic front, 0/1 fine layer; fade below 3 px cells
- [ ] 3.4a Calm shimmer on world-fixed code: staggered slow glyph re-roll, travelling heads with glow and long tails (`shimmerRate`, `headSpeed`, `tailLength`); contour lines not animated
- [ ] 3.4b Film look: vertical fall on all vertical surfaces, dense columns with gaps and mixed brightness/width, soft near columns, floating glyph specks (depth-of-field), thin structures as strands
- [x] 3.4c People as luminous code figures: built, tried on the device and dropped (the mask lagged and read as a moving shape); people are ordinary objects now. `PersonDetector.cs` is back to `main`.
- [ ] 3.4d Entering as a falling front (about 2.5 s) converting surfaces from graded real view to code
- [ ] 3.5 Code weight `w` (planarity, coherence, grazing, range) so weak surfaces drop to lines; lines at full strength
- [ ] 3.6 Contour lines from depth edges, creases and picture edges with three brightness steps
- [ ] 3.6a Additive composition over the green passthrough: brightness-driven code gain, `codeCap`, soft bloom (`bloom`), vertical strands on glass/bright facades, depth-direction streaks on bright floor, almost no code on dark areas and people
- [ ] 3.7 Camera-brightness modulation inside the camera view; faint stipple underlay (`stippleGain`); keep face brightening

## 4. Tuning keys

- [ ] 4.1 `cellSize`, `surfaceGain`, `weakCut`, `lineDepth`, `lineCrease`, `stippleGain`, `flowFacing` through the `Tunables` table; update class and shader comments

## 5. Verify

- [ ] 5.1 Unity import without errors; edit-mode tests pass (add tests for any new Core helper, e.g. azimuth snapping with hysteresis)
- [ ] 5.2 Headset: plain wall, corridor, floor, ceiling, sofa, person: rain follows each surface's direction, shrinks with distance, stays stuck when the head moves
- [ ] 5.2a Headset: the real scene (shops, people, signs) stays readable under the code; people are dark silhouettes; windows and wet floor carry the boldest code
- [ ] 5.2d Headset: side walls carry vertical columns; people read as glowing code figures; specks drift in the air; selecting the filter shows the falling conversion
- [ ] 5.2c Headset: walking forward in a corridor expands the side-wall code outward and brings the floor code towards the wearer; standing still shows only a calm shimmer
- [ ] 5.2b Headset: the code feels solid: parallax when moving the head, seamless round a corner, brighter facing parts, glowing creases
- [ ] 5.3 Headset: weak or cluttered surfaces show lines only; large planes show obvious rain; far silhouette and door/window frames are drawn
- [ ] 5.4 66 fps for 30 seconds with depth, rain and lines active (debug readout); lever list in design if short
- [ ] 5.5 Permission denied and first launch: nothing drawn and toast
- [ ] 5.6 Tune on device (`tune.json`), bake values into the scene builder; `CreateMainScene` then `BuildAndroid`
- [ ] 5.7 Update `matrix-filter` main spec on archive
