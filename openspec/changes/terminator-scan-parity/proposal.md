# Proposal

## Why

The Terminator HUD filter should look like the film template `5327aa789e0ebe6d455ca435dcc1c57a.mp4`. Several rounds of piecemeal changes (object outline, scan order, zoom box) have each fixed one thing and missed others, because the template was never turned into one checklist. `template-analysis.md` in this change is that checklist: every beat of the 73 s clip, which of them the app has, and a scored rubric for "how similar is it". Today the app scores about **31 / 100** on that rubric. The aim of this change is about **70 / 100** (the requested 60–80 %).

Three gaps are named by the user and are the core of this change:

1. **Scan order.** The template scans what is in front of the viewer first and then works outwards. The app currently starts near the centre but then hops to the *nearest neighbour* of the last object, which can wander to one side.
2. **Living things (people and animals).** The template treats them differently from objects, and differently by distance:
   - *Near* (16.4–24 s): a white silhouette of the body, the view sweeps from the face down to the legs (`PROCEED TO LEVEL 480 SCAN`), warped wire grids are laid over the knees, arms, torso and face band, body text pages (`DEGREE ABSOLUTE`, `GRID PRECISION MODE`, `Z-BUFFER … ACCURACY MODE`, `ALL MEASUREMENTS SET`) and the `CRITERIA` body table fill.
   - *Far and moving* (40–46 s): `MOTION SELECT`, a zoom rectangle jumps on the head and **magnifies**, caption `ANALYSIS ■`, and a **triangle mesh is built over the face region** while `MAGNIFICATION`, `PROCESSING` and `RESOLUTION` numbers run.
   The app has a static zoom rectangle and a criteria table, nothing of the above.
3. **Edge instruments.** The template's compass cross **moves**, there is a `✱` marker at the lower-left edge that changes while analysing, and a `■` cursor blinks after captions. The app's compass is static and the other two are missing.

## What Changes

- **Scan order**: one queue for everything, ordered by distance from the *screen centre* (the head-forward ray), nearest first, then outward. Living things and objects are in the same queue. (Replaces the nearest-neighbour hop of `terminator-object-highlight`.)
- **Living-thing scan, near**: silhouette outline (the segmentation mask the app already has), then a top-to-bottom sweep with grid meshes fitted to head band, torso, arms and legs, body text pages and the criteria table filling.
- **Living-thing scan, far and moving**: `MOTION SELECT`, head zoom rectangle that grows to a magnified view, `ANALYSIS` caption, a triangle mesh built over the face region, numeric `MAGNIFICATION / PROCESSING / RESOLUTION` columns.
- **Near / far decision** from the size of the living thing in the view (and the headset depth map where available).
- **Animals** (cat, dog, horse, sheep, cow, bear) use the same two presentations as people.
- **Edge instruments**: compass rose whose cross rotates, `✱` marker that changes shape while analysis runs, blinking `■` cursor after captions.
- Not changed: red look, text style, object contour scan, typing sound, controls, privacy rule (nothing leaves the device).
- **Out of scope** (listed so that nobody expects them): identification pages (`IDENT POSITIVE`, `TARGET ACQUIRED`, `MATCH CRITERIA`, 25–27 s), tactical crosshair and `HUMAN CASUALTIES` (47–60 s), diagnostic and circuit-board pages (32–38 s, 62–70 s), real measurements, real face recognition.

## Capabilities

### New Capabilities
<!-- none -->

### Modified Capabilities
- `terminator-vision`: scan order becomes centre-outward; adds the living-thing scans (near body scan, far head analysis) and the animated edge instruments. Supersedes the nearest-neighbour ordering in `terminator-object-highlight`.

## Impact

- Code: `ScanQueue` (ordering, living-thing flows), `PersonDetector` (near/far, motion, head and body regions from the mask), new `BodyGrid` and `FaceMesh` presentation components with their pure-logic models in `Floret.Core`, `TerminatorHud` (new pages, animated compass, `✱`, `■`), shaders for the wire grid and the mesh; edit-mode tests.
- Models: the person segmentation mask from `yolo11n-seg-416` is reused. Body-part placement needs either a pose model (`yolo11n-pose`, about 6 MB of weights, one more download and export) or a rule based on the mask and box (see design, question 2).
- Performance: must hold 66 fps. Detection is now about 390 ms per run at 416 px; a pose model would add to that, so it runs only when a living thing is being scanned.
- Privacy: unchanged.

## Questions for review (answers change the design)

The user asked to review the design before any code is changed. These are the decisions where the film template does not decide and the choice matters:

1. **Near/far**: by size in view, or by the headset depth map (needs the scene-data permission the Minecraft filter already asks for)?
2. **Body grids**: real joints from a pose model, or placed by rule from the segmentation mask?
3. **Face mesh**: a stylised triangle mesh fitted to the head region (no face landmarks), or real landmarks from a face model?
4. **The edge "cross"**: is it the compass rose with a moving cross, the `✱` marker, or both? (Design assumes both.)
5. **Identification pages** (`IDENT POSITIVE`, `TARGET ACQUIRED`): leave out, as proposed?

Recommended answers are in `design.md`.
