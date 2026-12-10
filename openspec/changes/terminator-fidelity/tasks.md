# Tasks

Nothing here is started. Section 0 waits for the review.

## 0. Review

- [ ] 0.1 (round 2 added: sections 6 to 8 of the gap analysis, design 1b, 6 and 7, question 6) Review `gap-analysis.md`, `proposal.md`, `design.md`, `specs/…/spec.md`; answer the five questions in the proposal
- [ ] 0.2 If question 1 is yes: confirm the download of the MediaPipe face-landmark model and the `tf2onnx` install

## 1. Contour (design 1)

- [ ] 1.1 `ContourTracer` (pure logic): mask upsample and blur, marching squares, Chaikin, resample, simplify; tests on synthetic discs, rings and noisy masks
- [ ] 1.2 Temporal blend in box coordinates; tests
- [ ] 1.3 Draw the contour as a line strip, pen along the line; remove the iso-level shader path for outlines
- [ ] 1.4 Dash by the silhouettes of nearer targets (per point); tests
- [ ] 1.5 Phone-cast check: smoothness and edge distance against the acceptance numbers
- [ ] 1.6 Edge snap with the 192 x 192 edge map and the dynamic-programming pass; tests (offset limit, smoothness); phone-cast check

## 2. Latency (design 2)

- [ ] 2.1 Benchmark mode: per-stage GPU time and frame time for several `detectLayers` values, written to the log; a table of results in this file
- [ ] 2.2 Pose on the person's crop, once per scan and every 1.5 s during the body scan
- [ ] 2.3 Objects every third cycle, people every cycle
- [ ] 2.4 Layer budget and the measured prediction lead
- [ ] 2.5 Phone-cast check: the outline trails a walking person by less than half the person's width

## 3. Face mesh (design 3)

- [ ] 3.1 Export or convert the face-landmark model (after approval); import into `Assets/Models`
- [ ] 3.2 Run it once on the frozen capture; lower-face triangulation; progressive drawing from the chin
- [ ] 3.3 Fallback template fitted by the pose keypoints; tests for the fit
- [ ] 3.4 Phone-cast check against film frames 40–47 s

## 4. Search mode (design 4)

- [ ] 4.1 `SearchMode` timeline (pure logic): when it starts, grid growth, line jumps, reticle hops, acquire; tests
- [ ] 4.2 `SearchHud`: grid with growth, scan lines, reticle disc, texts, blinking square, typing clicks
- [ ] 4.3 Acquire hand-over to the scan
- [ ] 4.4 Phone-cast check against film frames 59.4–60.2 s

## 5. Overlaps (design 5)

- [ ] 5.1 Fade the standing pages during any scan

## 6. Wrap-up

- [ ] 6.1 Re-score the gap table in `gap-analysis.md` from a new 60 s phone cast
- [ ] 6.2 Edit-mode tests, build, install; update the CHANGELOG

## 7. Round 2 (2026-12-10)

- [ ] 7.1 Colour: new red ramp for the feed, the zoom crop and the frozen capture; text, line and mesh colours from the palette; measure on a new cast against the numbers in `design.md` decision 7
- [ ] 7.2 Outline stability: spring smoothing and dead zone; test: a still synthetic target with noisy masks moves by less than 0.3 % of the box size per frame
- [ ] 7.3 Image enhancement stage (blocks resolve, `HUE1 … BLUR` numbers)
- [ ] 7.4 Read-outs: speech, expression, gaze, motion (landmark-driven, seeded fallback); tests for the mouth-open rule
- [ ] 7.5 Database stage: list of made-up profiles (12), chosen by track id; `QUERYING DATABASE` dots; `MATCH CRITERIA` typing; `IDENT POSITIVE`, `PERCENTAGE MATCH`; `TARGET ACQUIRED`; tests (same id, same profile)
- [ ] 7.6 Phone-cast check against film frames 24.9–27.5 s and 40–47.3 s
