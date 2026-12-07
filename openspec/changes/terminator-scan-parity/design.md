# Design

## Context

What exists (checked 2026-12-06): `PersonDetector` runs `yolo11n-seg` at 416 px about 2.5 times a second (390 ms a run), tracks people and objects, and gives every object an 80x104 segmentation mask. `ScanQueue` (pure logic) scans objects one at a time; `ObjectHighlight` traces the contour from the mask with a pen animation, dashes parts behind nearer objects, and types the label and table. `TerminatorHud` shows head-locked text pages, a compass, a grid, and for people a cream box with a zoom crop of the head and a criteria table (`TargetBox`). The film template is described in `template-analysis.md`; element numbers below refer to its rubric.

## Decisions

**1. One queue, ordered by distance from the screen centre (rubric 5).**
`ScanQueue` takes every live target (objects, people, animals) with its centre in view angles relative to the head-forward ray. The next target is always the unscanned one with the **smallest angular distance from the centre**; as soon as it finishes, the next smallest, so the scan spreads outward in rings. This replaces "nearest to the last object". A target is not rescanned for 6 s; targets that are out of view for 0.5 s are dropped. Two further rules that the template implies: (a) when the viewer turns the head, the order is recomputed from the new centre at the next hop (nothing is scanned "behind" the viewer); (b) a living thing is scanned for longer (see 2 and 3), the queue simply waits for it.

**2. Living thing, near: body scan (rubrics 6, 7).**
"Near" = the target's box is at least 55 % of the view height (a person about 3 m away is 37 %; first set to 40 %, raised after the device test) (tunable), or the depth map says it is closer than about 2.5 m when depth is available. The sequence follows 16.4–24 s of the template, about 6 s in total:
- 0.0 s: `VISUAL: MALE HT 0601 WT 0212 ENDOMORPH` style label (made from a fixed table; for animals the species name), white **silhouette** traced from the person's segmentation mask (the same contour shader as objects, since the mask is already there).
- 0.8 s: `MATCH PROBABILITY .99 / PROCEED TO LEVEL 480 SCAN`; a horizontal **scan band** moves from the top of the silhouette to the feet over about 3 s (the film's view tilts down the body; in VR the viewer's head does not tilt, so the band stands in for it).
- As the band passes a body part, a **warped wire grid** (cylindrical grid, 8 x 6 lines, cream-white) appears on it and stays: head band, torso, each upper arm and forearm, each thigh and shin. Parts are placed by rule or from a pose model (question 2). The grid is drawn on a screen-space quad per part, with the corners bent to follow the part's axis, and lines thinner than 2 px.
- Text pages in step with the band: `DEGREE ABSOLUTE`, `CHECKSUM`, `EXTRAPOLATION LEVEL`, `GRID PRECISION MODE`, `Z-BUFFER … ACCURACY MODE`, then `ALL MEASUREMENTS SET LEVEL 3343 TOLERANCE`; the `CRITERIA` table (`HGHT WGHT NECK SHLD BACK INSM SLEV CHST COLR BICP TRIC QUAD THGH`) fills one row per 0.25 s.
- End: `ASSESSMENT COMPLETE / FIT PROBABILITY 0.99 / MATCH ■`.

**3. Living thing, far and moving: head analysis (rubrics 8, 9).**
"Far" = not near (decision 2). "Moving" = the box centre has moved more than 4 % of the view width per second over the last 0.5 s (from the tracker's velocity). Sequence from 40–46 s of the template, about 5 s:
- `MOTION SELECT ■`: a white zoom rectangle jumps onto the head region (from the mask: the top 15 % of the person's box, clipped to the mask; for animals the top 30 %), showing a magnified live crop.
- The rectangle **grows** to about 45 % of the view width over 1 s (magnification), the caption `ANALYSIS ■` appears at the bottom with the `✱` marker, `MAGNIFICATION:` number rows run at the top.
- A **triangle mesh** is built over the face region: a fixed template mesh (jaw band, lips, cheeks, 140–200 triangles) fitted to the head rectangle, drawn progressively from the chin round to the lips over about 1.5 s (as at 42.1–43.6 s). `PROCESSING` and then `RESOLUTION` number columns appear at the right.
- Last second: the live crop fades to black behind the mesh (44.6 s of the template), then everything clears. A far target that is not moving only gets the plain cream box and the criteria table (as today).
No face landmarks are used (question 3): the mesh is a stylised template, which is what the film frame looks like anyway.

**4. Near / far from size, depth as a refinement (question 1).**
Primary rule: box height / view height. It needs no permission and works at once. Depth (Meta environment depth, the scene permission) is added later only if the size rule proves unreliable (for example, a small child close up, or a large person far away). Hysteresis of 10 % so a target at the threshold does not flip.

**5. Body parts: pose model recommended (question 2).**
- *Option A, recommended*: `yolo11n-pose` (17 keypoints) runs only while a near living thing is being scanned, on the person's box crop. Parts are the segments between keypoints (shoulder–elbow, elbow–wrist, hip–knee, knee–ankle, torso quad). Real joints make the grids follow arms and legs correctly. Cost: one more download (about 6 MB of weights from the same Ultralytics release page) and export, and about +100 ms for the few frames it runs.
- *Option B*: place parts by rule from the person's mask and box (torso = middle 35 %, legs = bottom 40 % split in two by the mask's vertical centre line, arms from the mask's left and right extremes). No new model, but arms in odd poses will look wrong.
Animals use option B only (there is no animal pose model in the set).

**6. Edge instruments (rubric 3, question 4).**
- Compass rose: the cross (the eight rays) **rotates slowly** (one turn per 12 s) with a fixed needle at N, and its position moves between the pages as in the template (left on some pages, top right on others).
- `✱` marker at the lower-left of the view (only while an analysis or zoom is on): eight rays whose tick marks change shape in steps of 0.15 s.
- `■` cursor: a small square after captions (`ANALYSIS ■`, `MATCH ■`, `SEARCH MODE ■`) blinking at 2 Hz.
All three are text/line meshes on the existing HUD overlay.

**7. What is reused.**
The segmentation mask and contour shader (object scan), the pen trace, `HudTypeSound` (typing clicks on every new character, also for the new pages), `TargetBox` zoom crop code, `FaceRegion`, `TerminatorHudModel` page/refresh machinery.

## Risks

- Latency: detection runs about 390 ms per run, so a moving person's grids lag. Mitigation: the grids are attached in room space like the zoom box and use the same lead and follow smoothing; the pose model runs only for near scans.
- Segmentation of people at 416 px is rough at the edges; the silhouette will be less clean than the film's. Accepted (rubric 6 target 9 / 12, not 12).
- False person detections in dark corners (seen on device: `TARGET 001` on a black area). Raise the person score threshold from 0.40 to 0.5 and require two detections in a row before a living-thing scan starts.
- Animals are detected by the COCO classes only; unusual animals will be missed.

## Verification

Record the headset (`adb shell screenrecord`), cut the recording into frame sheets and place them beside the matching film frames. Each rubric element is marked pass or fail from that comparison. Acceptance for this change: rubric score at least 70 / 100, and each of elements 5, 6, 7 and 8 at least 60 % of its own weight. Edit-mode tests cover the queue order, near/far with hysteresis, the motion rule and the page schedule.
