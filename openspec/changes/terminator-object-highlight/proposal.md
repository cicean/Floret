# Proposal

## Why

Reference clip `5327aa789e0ebe6d455ca435dcc1c57a.mp4` (73 s) shows a scan effect the Terminator HUD filter does not have yet: when the T-800 "looks at" an object (a motorcycle at 3–7 s, a sedan, a pool table, a face at 36–39 s), a **thin white outline traces the object's silhouette** (solid line where the edge is visible, dashed where it is hidden behind something), and a text block names it:

```
SCAN LEVEL  234i                       ANALYSIS:   MATCH:
VISUAL:                                359 VEHI    65378
MODEL 956                              690 SIZE    38022
HARLEY-DAVIDSON                        ... (TSPD, HPWR, CODE, RNGE)
                                       ASSESS: SUITABLE
```

The scan sequence in the clip (watched in full, 0–73 s): `CRITERIA` / `ACQUIRE TRANSPORT` lists and grid at 0–3 s → `SCAN LEVEL` counter appears → outline appears on the object while `VISUAL: MODEL …` types in under it and the `ANALYSIS: MATCH:` table fills → `ASSESS: SUITABLE` → the scan moves to the next object (a different model name each time). People get the zoom box (36–39 s) instead of a silhouette, already built in `terminator-hud-vision`.

The clip also has the typewriter/teletype sound as text types in. Today the HUD types silently.

## What Changes

- **Gaze highlight**: the object the wearer is looking at (the detected object whose box contains the view centre, held for a short dwell) gets a white silhouette outline, solid where the edge is visible and dashed where it is not, plus a `VISUAL: MODEL <n> <NAME>` label under it and an `ANALYSIS: MATCH:` table beside it. The outline stays glued to the object in the room while the head moves and fades out when the gaze leaves.
- **Scan sequence**: `SCAN LEVEL` counter ticks up while an object is held; on dwell completion the outline draws on (traced over ~0.4 s) and `ASSESS: SUITABLE` appears.
- **Objects**: the detector today only keeps people (and some animals). It must keep all COCO classes the model already outputs (vehicles, furniture, bikes, bottles…) and map the class to a clip-style name (`HARLEY-DAVIDSON` for motorcycle, `PLYMOUTH SEDAN` for car, …).
- **Typing sound**: a short teletype click per typed character (and a soft beep when an analysis table fills), synthesised in code so no audio file is required; spatialised at the text, volume-limited, mutable.
- Not changed: red look, text-only HUD, person zoom box, compass, controls, privacy rule.
- Out of scope: reading text from the scene, real object recognition beyond the 80 COCO classes, real model names (names are a fixed lookup), shipping the clip's original audio.

## Capabilities

### New Capabilities
<!-- none -->

### Modified Capabilities
- `terminator-vision`: adds the gaze highlight (white silhouette outline + visual label + analysis table) and the typing sound.

## Impact

- Code: `PersonDetector` (keep non-person classes, expose per-object boxes and a gaze query), new `ObjectHighlight` component and pure-logic model in `Floret.Core` (gaze dwell, class→name, outline path), new outline shader `Floret/ObjectOutline`, new `HudTypeSound` (procedural `AudioClip`), edits to `TerminatorHud` (fire the sound on reveal), `FloretSceneBuilder`; edit-mode tests.
- Model: `Assets/Models/yolo11n-320.onnx` is box-only, so a true silhouette needs either a segmentation model (yolo11n-seg, +mask head, more GPU work) or an image-based contour; see design.
- Performance: must keep ≥ 66 fps with detection running; outline work happens on a small crop only.
- Privacy: unchanged; the crop is processed on the GPU, nothing stored or sent.
