# Design

## Context

Existing: `PersonDetector` runs YOLO11n at 320 px ~10×/s, tracks boxes (`DetectionTracker`), and slides `TargetBox` objects in room space. `TerminatorHud` is head-locked text with a typewriter reveal (`TerminatorHudModel.Reveal`). The clip was observed frame by frame at 0.1–0.4 s steps; the outline is a 1–2 px white line, solid + dashed (dashed where occluded), drawn tightly around the silhouette as a ~0.45 s flash per object, with the label bottom-left of it and the analysis table at the right.

## Decisions

**1. Sequential scan queue (replaces gaze dwell).**
The clip scans the objects in view one after another; it does not follow the eyes. Pure logic `Floret.Core.ScanQueue` takes the current non-person object tracks (id, box centre in view angles, class) and returns the object being scanned. Order: the first scan starts at the object whose centre is nearest the view centre, then hops to the nearest *unscanned* object from the one just finished, so the scan sweeps across the scene like the clip's pan over the motorcycles. One object at a time. A finished object is on a 6 s cooldown (not rescanned); when the queue empties it waits for a new or cooled-down object. At most 6 objects per pass, smallest-distance first. A scanned object that leaves the view (track lost for 0.5 s) is abandoned and the scan hops on; with no object in view the scan idles and the page text shows as before. Per-object timeline (from the clip, 0.1 s resolution): 0.0 s `SCAN LEVEL` counter, 0.1 s `VISUAL:` appears, 0.3 s outline flash starts, 0.6 s name types, 1.0 s table fills, 1.7 s `ASSESS: SUITABLE`, 2.0 s hop to the next (about 2.4 s per object, a little slower than the clip so the tracing can be seen). Gaze still matters in one place only: it picks the first object of a pass. Alternative rejected: highlight the gazed object only (that is what the first version did; the clip does not behave that way). Alternative rejected: highlight every object at once (clutter; the clip scans one at a time).

**2. Silhouette source — two tiers.**
- *Tier A (default, ships first)*: image contour inside the box. A compute/shader pass on the cropped camera texture (box + 10 % margin, downscaled to ≤128 px): luminance → Sobel → threshold + thinning, masked by a soft ellipse inside the box so the background outside the object is ignored; the result is an edge texture drawn white 1–2 px wide on a quad at the box's room position. Cheap, no extra model, and it reads as the "traced" line in the clip. Its quality depends on contrast.
- *Tier B (upgrade)*: swap the model for `yolo11n-seg` (same 320 input) and use the mask prototype output to get a real silhouette; the outline shader then takes the mask instead of the Sobel result. Same drawing path, only the texture source changes. Decide after measuring Tier A on device and the frame cost of the seg head.
Tier A is chosen first because the clip's outline is a thin hand-traced line, not a pixel-exact mask, and it avoids a model swap until we know it is needed.

**3. Solid vs dashed = visible vs occluded.**
In the clip the line is solid along edges you can see and dashed where the object is hidden behind something nearer (the near motorcycle's rear wheel behind the sedan at 7.2 s). Primary source: the Meta environment depth map (already used by the Minecraft filter, `EnvironmentDepthManager`). For each outline pixel compare scene depth at that pixel with the scanned object's depth (median depth inside the inner box): pixel nearer than the object by more than 0.25 m → occluded → dashed (screen-space stripe `step(0.5, frac(dot(uv, dir) * 40))`), otherwise solid. Fallback when depth is not ready or not enabled: edge strength above a high threshold → solid, between low and high → dashed, plus any outline pixel inside the box of a *nearer* detected object (smaller box, or deeper centre) → dashed. The depth path costs one extra depth-texture sample per outline pixel on a small crop; depth is enabled only while the Terminator filter runs and an object is being scanned.

**4. Outline trace (draw-on, hold, fade).**
The clip draws the outline as a trace that goes round the object and is gone within about half a second (5.10 s half drawn → 5.20 s closed → 5.40 s gone); the clip is a ~10 fps video, and on a headset that speed reads as the outline popping up whole. So it is slowed to be seen as a drawing: a radial sweep around the box centre, starting at the top and going clockwise, traces the contour in 0.8 s with a brighter, fatter pen point at the front, holds 0.35 s, then fades in 0.25 s (about 1.6 s from the start of the scan). Only edges near the box rim count at normal strength; edges well inside need twice the strength, so the line reads as a contour and not as interior detail. It stays glued to the object in the room (same follow/lead smoothing as `TargetBox`) while it shows. The label/table keep typing after the outline has gone.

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
