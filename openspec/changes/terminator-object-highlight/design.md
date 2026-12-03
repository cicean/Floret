# Design

## Context

Existing: `PersonDetector` runs YOLO11n at 320 px ~10×/s, tracks boxes (`DetectionTracker`), and slides `TargetBox` objects in room space. `TerminatorHud` is head-locked text with a typewriter reveal (`TerminatorHudModel.Reveal`). The clip was observed frame by frame at 0.5 s steps; the outline is a 1–2 px white line, solid + dashed, drawn tightly around the silhouette, with the label bottom-left of it and the analysis table at the right.

## Decisions

**1. "Looking at" = view centre inside a detected box, with dwell.**
Gaze is the head-forward ray (no eye tracking dependency). Each detection update, project the view-centre ray into the camera image (reverse of `CameraFrameDisplay.HeadPoint`); the smallest non-person box containing it is the candidate. It becomes the *scanned object* after 0.5 s of continuous candidacy and is released after 0.4 s without. Prefer the smaller box so a motorcycle in front of a car wins. Pure logic in `Floret.Core.GazeScan` (testable). Alternative rejected: highlight every object at once (clutter; the clip scans one at a time). Alternative to consider later: Quest eye tracking if permission is granted.

**2. Silhouette source — two tiers.**
- *Tier A (default, ships first)*: image contour inside the box. A compute/shader pass on the cropped camera texture (box + 10 % margin, downscaled to ≤128 px): luminance → Sobel → threshold + thinning, masked by a soft ellipse inside the box so the background outside the object is ignored; the result is an edge texture drawn white 1–2 px wide on a quad at the box's room position. Cheap, no extra model, and it reads as the "traced" line in the clip. Its quality depends on contrast.
- *Tier B (upgrade)*: swap the model for `yolo11n-seg` (same 320 input) and use the mask prototype output to get a real silhouette; the outline shader then takes the mask instead of the Sobel result. Same drawing path, only the texture source changes. Decide after measuring Tier A on device and the frame cost of the seg head.
Tier A is chosen first because the clip's outline is a thin hand-traced line, not a pixel-exact mask, and it avoids a model swap until we know it is needed.

**3. Solid vs dashed.**
Edge pixels that coincide with a strong depth/occlusion cue cannot be known without depth, so approximate: edge strength above a high threshold → solid, between low and high → dashed (screen-space stripe mask `step(0.5, frac(dot(uv, dir) * 40))`). Looks like the clip's mixed line without extra data.

**4. Draw-on animation.**
The outline reveals along its length by a radial sweep around the box centre over 0.4 s (`atan2` angle < progress), then stays; fades over 0.25 s on release.

**5. Object names.**
Fixed table COCO class → clip-style name (`motorcycle → HARLEY-DAVIDSON`, `car → PLYMOUTH SEDAN`, `bicycle → …`), with a generated `MODEL <3 digits>` from the track id (stable per id, like criteria). Analysis table rows `VEHI SIZE TSPD HPWR CODE RNGE` use stable per-id numbers for 3 s then settle, `ASSESS: SUITABLE` after. Reuses `TerminatorHudModel` number formatting. Text uses the existing off-white shadowed `ShadowText`.

**6. Detector change.**
Currently only person (class 0) and a few animals survive the class filter. Change the filter to a configurable set (all 80 classes by default for objects) and tag each `TrackedBox` with its class. Persons still go to `TargetBox` (zoom box); other classes go to the new `ObjectHighlight`. Score threshold for objects 0.35.

**7. Typing sound.**
`HudTypeSound` builds three 25–40 ms `AudioClip`s at startup (`AudioClip.Create` + noise burst shaped by a fast decay plus a 2.2 kHz tick), picks randomly with ±8 % pitch, and plays one via a pooled `AudioSource` each time `TerminatorHud` reveals a new character (rate-limited to 30/s so a full table does not buzz; table refreshes are silent). A softer two-tone beep plays when the analysis table completes. Volume 0.25, spatial blend 1 at the text position, global mute in settings. No audio file means no licensing question; if the user supplies a sample from the clip, `HudTypeSound` can take an optional `AudioClip[]` override.
- Alternative rejected: shipping the clip's audio (copyright).

**8. Scope of the HUD interplay.**
While an object is scanned the page text dims as it does for people (`TargetsVisible`), so the label and table stay readable.

## Risks

- Tier A contour is noisy on low-contrast objects → mitigate with blur before Sobel and the mask; fall back to Tier B.
- Sound on Quest: audio session may be muted by passthrough app settings → test early; fail silently.
- Detection runs at 10 Hz → outline follows with the same lead/follow smoothing as `TargetBox`.
