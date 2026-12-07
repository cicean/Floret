# Tasks

Nothing here is started. Section 0 waits for the review of the proposal and design.

## 0. Review

- [ ] 0.1 Review `template-analysis.md`, `proposal.md`, `design.md`, `specs/…/spec.md`; answer the five questions in the proposal
- [ ] 0.2 If question 2 is "pose model": confirm the download of the `yolo11n-pose` weights and the export on this machine

## 1. Scan order (rubric 5)

- [x] 1.1 `ScanQueue`: order by angular distance from the screen centre; include people and animals in the same queue; tests (centre first, outward, head turn re-orders, cooldown, lost target)
- [x] 1.2 `PersonDetector`: feed living things into the queue with their view angles; keep the object path unchanged

## 2. Living thing classification (rubrics 6, 8)

- [x] 2.1 Pure logic `LivingScan`: near/far with hysteresis (40 % / 30 % of view height), moving rule (4 % of view width per second over 0.5 s), two-detections-at-score-0.5 gate; tests
- [x] 2.2 Head region from the person mask (top 15 %, animals top 30 %); body parts by rule (option B) first; tests
- [x] 2.3 (if question 2 = pose) export `yolo11n-pose` at 416, add it to `PersonDetector`, run only during a near scan; keypoints to body parts; fall back to 2.2 when no keypoints

## 3. Near body scan (rubrics 6, 7)

- [x] 3.1 Silhouette contour for living things from the person mask (reuse the contour shader)
- [x] 3.2 Scan band top to bottom over about 3 s
- [x] 3.3 `BodyGrid`: warped wire grid shader and part quads (head band, torso, arms, legs); appear as the band passes; follow in room space
- [x] 3.4 Text pages (`DEGREE ABSOLUTE` … `ALL MEASUREMENTS SET`), criteria table one row per 0.25 s, `ASSESSMENT COMPLETE … MATCH ■`; typing clicks
- [ ] 3.5 Device check against film frames 16.4–24 s

## 4. Far head analysis (rubrics 8, 9)

- [x] 4.1 `MOTION SELECT ■` and the zoom rectangle jumping onto the head, then growing to 45 % of the view width
- [x] 4.2 `FaceMesh`: template triangle mesh (140–200 triangles), fitted to the head rectangle, drawn progressively chin to lips; shader for white lines on the live crop and on black
- [x] 4.3 `MAGNIFICATION`, `PROCESSING`, `RESOLUTION` number blocks and the `ANALYSIS ■` caption
- [ ] 4.4 Device check against film frames 40–46 s

## 5. Edge instruments (rubric 3)

- [x] 5.1 Compass cross rotating (12 s a turn), needle fixed at N
- [x] 5.2 `✱` marker with changing ticks, visible only during analysis
- [x] 5.3 Blinking `■` cursor after captions

## 6. Wrap-up

- [x] 6.1 Two-in-a-row gate at score 0.5 (the detector threshold itself stays 0.4)
- [x] 6.2 Scene builder wiring, rebuild, edit-mode tests
- [ ] 6.3 Rubric scoring on device: record, cut frame sheets, compare with the film; target at least 70 / 100; write the result into this file
- [ ] 6.4 Update `terminator-object-highlight` tasks 3.3–3.6 (superseded or done) and the CHANGELOG

## 7. Review round 2 (2026-12-07)

- [x] 7.1 Remove the person target frame, `TARGET` / `PERSON` labels, standing criteria table and empty red zoom rectangle
- [x] 7.2 (superseded by 7.5) Head analysis only when the head region is at least 3.5 % of the camera image height
- [ ] 7.3 Device check: far moving person, head analysis against film frames 40–46 s
- [ ] 7.4 Hand grids on the real arms (pose keypoint mapping looked offset on device); grids wrapped more like the film
- [x] 7.5 Head analysis for every far living thing, moving or not (face cannot be seen well from where the viewer is); lower limit 1.2 % head height; mesh texture kept
- [x] 7.6 Re-read of the film 40.4–47.3 s: head analysis is a 7 s captured/frozen sequence with the scan paused and the HUD pages hidden (round 4)
- [x] 7.7 Zoom rectangle 60 % wide, 1.8:1, tighter crop; feed frozen during the head analysis (CameraFrameDisplay.Freeze)
