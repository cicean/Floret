# Design

## Context

State on the `feature/terminator-scan-parity` branch (PR #5): `yolo11n-seg` at 416 px gives each target a 104 x 104 mask; `ObjectOutline.shader` draws the 0.5 level of the bilinear mask on a quad; `PersonDetector` runs the model about 3 times a second and a pose model during living-thing scans; `LivingView` draws the body scan and the head analysis. See `gap-analysis.md` for what the phone cast shows.

## Decisions

**1. Contour: trace on the CPU, draw as a line (outline quality).**
A pure-logic `ContourTracer` (Floret.Core, unit tested on synthetic masks):
1. Upsample the mask to 4x (416 x 416) with bicubic interpolation and blur it with a Gaussian of sigma 1.5 px: this removes the texel staircase.
2. Marching squares at level 0.5 gives closed polylines; keep the largest outer one (holes under 2 % of its area are dropped).
3. Chaikin smoothing (2 rounds), then resample at a constant spacing of 1 % of the perimeter and simplify with Ramer-Douglas-Peucker at 0.15 % of the box size.
4. Temporal: the contour is stored in box-relative coordinates; a new detection is blended into the previous one point by point (matched by arc-length phase after aligning the start at the topmost point), weight 0.5, so the line settles instead of jumping.
5. **Edge snap** (second step): the camera crop's Sobel edge map (the 192 x 192 map of the earlier design, read back asynchronously, 37 KB) is used to move each contour point along its normal, within plus or minus 3 % of the box size, to the strongest edge, with a dynamic-programming pass that charges 0.5 per texel of offset change between neighbours, so the line follows an edge but cannot zig-zag. Smoothed again afterwards.
6. Draw as a `LineMesh` strip (screen-space width 1.5 px) in the target's plane. The pen follows the line along its length (arc-length parameter), start at the topmost point, clockwise, instead of the angle sweep used so far.
7. **Dashes** are decided per contour point: dashed if the point lies inside the (dilated by 2 texels) mask of a target that is nearer, "nearer" being the one whose bottom edge is lower in the view unless depth says otherwise. Overlapping boxes alone never dash a line.
Why not a better model: `yolo11s-seg` would give cleaner masks but costs about 2.5 times the time, which hurts decision 2. Revisit only if 1–5 are not enough.
Acceptance (pure logic): on a synthetic disc with 5 % noise on the mask the traced contour keeps the turning angle per 1 % of perimeter under 12 degrees and stays within 1.5 % of the disc radius; on the phone cast, no line leaves the object's edge by more than 2 % of the box size over 80 % of its length.

**2. Latency: measure, then cut.**
Measured: 305 ms (objects only), 470 ms (person), 700 ms and more (person plus pose); the line trails a walking person by about a body width.
1. A benchmark mode (`tune.json {"bench": 1}`): a still scene, logs GPU time per stage (seg, pose, readback, mask upload) and the frame time, for several values of `detectLayers`; it replaces the inconclusive test.
2. Pose runs on the person's crop (192 x 192) instead of the whole 416 frame, once at the start of a scan and again every 1.5 s while the body scan runs; the head analysis needs it once, at capture.
3. Objects are detected every third cycle, people every cycle (objects hardly move; the contour is still averaged over time).
4. The layer budget per frame is raised as far as the 66 fps allows, from the benchmark.
5. The box is drawn ahead by the measured detection age plus the display delay instead of the fixed 0.18 s.
Target: person detection about 250 ms, pose at most +80 ms, 66 fps.

**3. Face mesh from landmarks (head analysis).**
The head analysis already captures and freezes the magnified head. On the frozen capture (one still picture, so latency does not matter) run MediaPipe Face Landmarker (468 landmarks, 192 x 192 input) once through Sentis. Draw the mesh with MediaPipe's canonical triangulation restricted to the lower face (jaw line, cheeks, lips, with the mouth opening as the hole, about 250 triangles), progressively from the chin as now. The upper-face landmarks are not drawn. If no face is found (too small or too blurry: under 24 px of face width) fall back to the fitted template, scaled and rotated by the pose keypoints (nose, eyes), so the hole sits on the mouth.
Model: the MediaPipe `face_landmark` network (Apache-2.0) converted with `tf2onnx` to ONNX opset 17; not in the repository until the user approves the download (question 1).

**4. Search mode (new `SearchHud`, pure-logic `SearchMode` for the timing).**
From film 59.4–60.2 s:
- **Reticle**: a translucent grey disc (diameter 12 % of the view width, alpha 0.5) with a thin dark cross, hops to a new place every 0.25 s. While detections exist it hops between their centres; otherwise to random places inside the central 70 % of the view (seeded).
- **Grid**: at the lower right, grows from a 0.05-wide patch to 0.28 of the view width, 12 x 11 cells, over 0.3 s, then stays while search mode lasts. White lines 1 px.
- **Scan cross**: one bright horizontal and one bright vertical line (3 px, alpha 1) inside the grid, each jumping to a new cell boundary every 0.1 s.
- **Text**: top right `TARGET NOT ACQUIRED` and `SCAN MODE` with five numbers (typed, refreshing); bottom left `SEARCH MODE` with the blinking `■`.
- **When**: the queue has been idle for 1 s (nothing scanned, nothing in cooldown that is still being worked on). When a scan starts, the reticle snaps onto the target for 0.3 s and the caption changes to `TARGET ACQUIRED`, then the normal presentation takes over.
Typing clicks as for the other pages.

**5. Standing pages.**
While any target scan shows, the standing pages (`CRITERIA`, `ANALYSIS`, number columns) are faded to 0 in 0.3 s, as they already are during the head analysis, so they no longer overlap the scan's own tables. Search mode brings them back.

## Risks

- Edge snapping can pull the line onto a stronger neighbouring edge (a shelf behind a bottle). The dynamic-programming smoothness term and the band limit (3 %) reduce it; if it still happens on the cast, snap only where the edge strength beats the mask boundary by 1.5 times.
- Face Landmarker on a 24–60 px face is poor. The fallback template keeps the picture usable.
- Pose on a crop needs the person's box to be stable; the crop is taken from the latest detection plus 15 % margin.
- A new model and a conversion step. If question 1 is answered no, decision 3 reduces to the fitted template.

## Verification

Each step ends with a phone cast (`adb -s <phone> shell screenrecord`, 60 s) turned into frame sheets and put next to the film frames; the table in `gap-analysis.md` is re-scored. Edit-mode tests cover the tracer (noise, closed shape, resampling, temporal blend), the snap (offset limit, smoothness), the dash rule, the search-mode timeline, and the latency benchmark's statistics.
