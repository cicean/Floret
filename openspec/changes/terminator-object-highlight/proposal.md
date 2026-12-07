# Proposal

## Why

Reference clip `5327aa789e0ebe6d455ca435dcc1c57a.mp4` (73 s) shows a scan effect the Terminator HUD filter does not have yet. The HUD does not highlight "the thing you look at": it **scans the objects in view one after another, like a machine working down a list**. Watched frame by frame (0.1–0.4 s steps, 3–8 s: a row of motorcycles and a sedan):

| time | what is scanned |
|---|---|
| 3.2–4.4 s | the cluster of motorcycles on the left (label `MODEL 435 HARLEY-DAVIDSON`, `MODEL 236 YAMAHA`, table, `ASSESS: SUITABLE`) |
| 5.1–5.6 s | the sedan: `VISUAL:` appears, the outline traces in, `MODEL 453GT PLYMOUTH SEDAN` types, table fills |
| 6.0 s | the small motorcycle far right |
| 7.2 s | the near motorcycle (`MODEL 956 HARLEY-DAVIDSON`) |
| 7.3–8.0 s | the next motorcycle on the right (`MODEL 382 SLSTS 91 FATBOY`) |

Per object the beat is always the same: the `VISUAL:` label appears first, a **thin white outline is traced along the object's contour** (5.10 s half drawn, 5.20 s closed), is held briefly and is gone by 5.40 s in the clip (the clip is a ~10 fps video, so the real drawing is faster than it looks; on the headset it is slowed so that the tracing can be seen); then the model name types in, the `ANALYSIS: MATCH:` table fills row by row, `ASSESS: SUITABLE` appears, and the scan **moves on to the next object**. Where the contour is visible the line is solid; where part of the object is hidden behind another (the rear wheel of the near motorcycle behind the car at 7.2 s) the line is **dashed**. People get the zoom box (36–39 s) instead, already built in `terminator-hud-vision`.

The clip also has the typewriter/teletype sound as text types in. Today the HUD types silently.

## What Changes

- **Sequential scan**: while the Terminator filter is on, detected non-person objects are scanned one at a time. The scan starts at the object nearest the view centre and then hops to the nearest unscanned object, so it sweeps across the scene. Every object gets the same beat: `SCAN LEVEL` counter, outline trace, `VISUAL: MODEL <n> <NAME>` label, `ANALYSIS: MATCH:` table, `ASSESS: SUITABLE`, then the next object.
- **Outline trace**: a white contour drawn like a pen going once round the object (about 0.8 s, with a bright pen point), held 0.35 s, then faded in 0.25 s; stuck to the object in the room. Solid where the edge is visible, **dashed where it is occluded** (by environment depth where available, otherwise by edge strength).
- **Objects**: the detector today only keeps people (and some animals). It must keep all COCO classes the model already outputs and map the class to a clip-style name (`HARLEY-DAVIDSON` for motorcycle, `PLYMOUTH SEDAN` for car, …).
- **Typing sound**: a short teletype click per typed character (and a soft beep when an analysis table fills), synthesised in code so no audio file is required; spatialised at the text, volume-limited, mutable.
- Not changed: red look, text-only HUD, person zoom box, compass, controls, privacy rule.
- Out of scope: reading text from the scene, real object recognition beyond the 80 COCO classes, real model names (names are a fixed lookup), shipping the clip's original audio.

## Capabilities

### New Capabilities
<!-- none -->

### Modified Capabilities
- `terminator-vision`: adds the sequential object scan (outline flash with dashed occlusions + visual label + analysis table) and the typing sound.

## Impact

- Code: `PersonDetector` (keep non-person classes, expose per-object boxes), new `ObjectHighlight` component driven by a scan queue in `Floret.Core` (replaces the gaze-dwell logic), outline shader `Floret/ObjectOutline` (adds the occlusion-dashed mode), new `HudTypeSound` (procedural `AudioClip`), edits to `TerminatorHud` (fire the sound on reveal), `FloretSceneBuilder`; edit-mode tests.
- Model: `Assets/Models/yolo11n-320.onnx` is box-only, so a true silhouette needs either a segmentation model (yolo11n-seg, +mask head, more GPU work) or an image-based contour; see design.
- Performance: must keep ≥ 66 fps with detection running; outline work happens on a small crop only.
- Privacy: unchanged; the crop is processed on the GPU, nothing stored or sent.
