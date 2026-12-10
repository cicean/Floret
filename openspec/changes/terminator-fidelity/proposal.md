# Proposal

## Why

`terminator-scan-parity` made the Terminator filter do the right *things* (centre-outward scan, silhouettes, body scan, frozen head analysis). Watching a phone cast of the headset next to the film (`gap-analysis.md`) shows that the *quality* is still far from the film in four places the user named:

1. **Outlines are not on the edges.** The white line wanders, cuts corners and doubles back, like a child's drawing; a whole outline turns dashed when two boxes merely overlap.
2. **People are drawn late.** A detection takes about 305 ms (no person), 470 ms (person), 700 ms and more (person plus pose), and the line trails a walking person by about a body width.
3. **The magnified head is not analysed.** The mesh is one fixed ring scaled into the rectangle; in the film it is built over the captured face and follows its shape.
4. **The searching grid and cross are missing.** In the film (59.4–60.2 s) a grid grows on the screen, a bright horizontal and a bright vertical line jump around inside it, and a grey reticle disc hops over the picture, with `TARGET NOT ACQUIRED` and `SEARCH MODE ■`. The app has only a static grid.

## What Changes

- **Contours**: trace the mask into a smooth closed line (upsample and blur the mask, marching squares, smoothing, resampling), average it over detections, snap it to the strongest image edge within a small band, and draw it as a thin line that the pen follows along its length. Dashes only where the line is inside a *nearer target's real silhouette*, not where boxes overlap.
- **Latency**: measure first, then cut: pose only once per scan and on the person's crop, objects at a lower rate than people, a controlled benchmark for the per-frame layer budget. Target: person detection about 250 ms, frame rate at least 66.
- **Head analysis**: run a face-landmark model once on the frozen capture and build the mesh from the real landmarks (jaw, cheeks, lips with the mouth as the hole); keep the template fitted by pose keypoints as the fallback.
- **Search mode** (new): the growing grid with the two scanning lines, the hopping reticle disc, `TARGET NOT ACQUIRED / SCAN MODE nnnnn` and `SEARCH MODE ■`, shown when nothing is being scanned.
- **Overlaps**: the standing HUD pages are hidden while any target is scanned.
- Out of scope: identification pages, the tactical crosshair with `HUMAN CASUALTIES`, real face recognition, classes the model does not know.

## Capabilities

### Modified Capabilities
- `terminator-vision`: contour quality, latency budget, face-fitted mesh, search mode. Supersedes the contour and dash rules of `terminator-object-highlight` and the template mesh of `terminator-scan-parity`.

## Impact

- Code: new pure-logic `ContourTracer` and `SearchMode` in `Floret.Core`, `LineMesh`-based contour drawing replacing the mask-iso shader path, edge-map readback, `PersonDetector` scheduling, `LivingView` (mesh from landmarks), new `SearchHud`; tests.
- Models: one more ONNX (a face-landmark model, 1–2 MB) if question 1 below is answered yes; one more download and a conversion step.
- Performance: must hold 66 fps; the contour work is a few hundred points per scanned target.

## Questions for review (the answers change the design)

1. **Face mesh source**: MediaPipe Face Landmarker (468 points, Apache-2.0, about 1 MB) converted to ONNX, run once on the frozen capture. It needs a download from Google's model storage and a `tf2onnx` conversion on this machine. Yes, or stay with the fitted template?
2. **Contours**: do the smooth trace first and look at it on the cast, then add edge snapping, or both at once? (Recommended: in that order.)
3. **Search mode**: show it whenever nothing has been scanned for 1 s (also when the model knows nothing in view, like the cardboard box), or only when nothing at all is detected?
4. **Latency target**: person detection about 250 ms and the pose model only once per scan, at the cost of the body grids not following arms that move quickly. Acceptable?
5. **Standing pages**: hide them during any scan (recommended), or keep them dimmed as now?
