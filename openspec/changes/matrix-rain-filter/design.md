# Design

## Context

Lessons from the Terminator filter (see terminator-hud-vision design, decisions 6 and 7): a filter built from camera-image quads shows a window edge and drops out when the head moves; colouring the system passthrough layer (colour map) covers the whole field head-locked and uniform. Adaptive exposure keeps dim and lit rooms both usable.

## Decisions

**1. Scene look = system passthrough colour map with a green ramp.**
`RampKind` on `FilterDefinition` selects red or green. `GreenRamp.Evaluate` gives black, deep green, saturated green, yellow-green highlights (the thumbnail's bright windows). `systemPassthroughOnly` and `autoExposure` are on. Slightly lower brightness than the Terminator look so the rain stands out.

**2. Rain = a procedural shader on an inside-out sphere around the head.**
A 2 m sphere follows the head position but not its rotation, so the rain is fixed in the room's directions: turning your head sweeps across it, walking carries it along. The shader works in yaw and tan(pitch) (a cylinder of rain): columns stay vertical and converge only toward the zenith. At 2 m both eyes see natural depth. Premultiplied alpha output lets the compositor show it over the passthrough layer.
- Alternative rejected: a head-locked screen quad. Rain would not move with the room and the quad's edges would show.

**3. Rain structure.**
About 200 columns around the head (about 1.8 degrees each). Per column, from hashes: active or not (density), fall speed, trail length, phase; bright head glyph, fading trail. Two layers: front = bold **mosaic** glyphs (5x7 random pixels with gaps); back = fine **binary 0/1**, 1.8x columns, 0.7x speed, 0.45x brightness (the thumbnail's fine digital rain on walls).

**4. Scene code: the whole picture is drawn as code (supersedes the first version's "people as 0/1 boxes").**
`MatrixRain` gives the shader the left camera texture, the rotation it was captured at (inverse of the capture pose) and the intrinsics as four numbers (the inverse of `CameraFrameDisplay.HeadPoint`). A static grid of glyph cells (1.5x the rain's columns) covers the sphere. For each cell the shader maps the cell's room direction into the picture and takes five taps (centre and four neighbours): average brightness (with the exposure gain) and edge strength (the neighbour differences).
- Dark cells are empty; the share of cells that show a glyph grows with brightness (halftone), and edge cells always show one. Brightness of a glyph follows the scene. So walls, lamps and people appear as patches of code with the shapes of the real objects.
- **0/1 versus mosaic is decided by the scene**: strong edge gives binary digits (outlines), flat surface gives mosaic glyphs.
- Only inside the camera's view, fading over the picture's border; the passthrough underneath is the same green everywhere, so there is no colour edge, only glyph density.
- The capture pose (not the head pose) keeps the lookup glued to the room between camera frames.
- Alternatives rejected: a bright 0/1 box on each detected person (first version: read as a white box); camera-image quads (window edge returns).

**5. Rain reacts to the scene too.**
Rain glyphs scale from 0.3x over dark parts to 1.7x over bright ones (one tap per cell).

**6. Entering effect.**
`_Reveal` ramps 0 to 1 over 2 s; a column rains only if its hash is below density times reveal, so columns switch on one after another. People are code from the start.

**7. Pole fade.** Beyond about 60 degrees up or down the rain fades out (very stretched or squeezed columns).

## Risks / Trade-offs

- The scene lookup needs the camera texture to have the orientation `HeadPoint` assumes; if brightness lands on the wrong things, flip it on device (one line in the shader).
- Full-view overdraw with two layers and per-pixel tap lookups: measure with the debug readout; drop the far layer or the taps if below 66 fps.
- The code follows the camera picture at the resolution of a glyph cell (about 1.2 degrees), so shapes are coarse; fine detail only shows as edges.

## Revision 2 (2026-12-02): new references and the first device tuning

New references from the user: (a) an After Effects project showing a woman's face drawn as a very fine green dot/glyph stipple, with shading carried by dot density (an "ASCII driver" layer); (b) two Matrix street shots where walls and ground are almost black, objects are drawn with thin glowing contour lines and rows of tiny glyphs on surfaces; (c) a clock where only the digits, hands and rim glow green. Direction: people look like (a); objects and streets like (b) and (c).

Device tuning (cast and headset captures, live `tune.json`) showed the first scene layer is too coarse to draw a face: its glyph cells are about 1.2 degrees (30 px), and it has no contour lines. The floor texture also produced noise edges. Changes:

**8. Scene code becomes a fine ASCII stipple.** The grid is 4x finer (about 0.3 degrees, roughly 8 px cells). Each cell has 3x4 sub-pixels; a sub-pixel is lit when a hash is below the cell's brightness, so shading is carried by dot density (halftone). Brightness is the camera luminance at the cell centre, shaped by a gamma and a dark cut-off, then exposure-corrected. One tap per cell. A face, clothes and walls therefore read as continuous shaded surfaces made of dots.

**9. Glowing contour lines.** At pixel resolution the shader takes four neighbouring taps of the camera image (offset by `_LineWidth` camera pixels), computes the gradient, and draws a thin bright line where it exceeds a threshold. Surfaces stay dark between lines, as in the street references. Thresholds are above the noise level the camera shows in dim rooms (tuned on device).

**10. Rain stays, quieter.** Falling code keeps its role as the Matrix signature but is dimmer, so it does not hide the stipple and contours.

**11. Live tuning.** `tune.json` in the app's files folder (read twice a second by `LiveTuning`) overrides the look's numbers on the headset, so values were chosen by looking at screen captures instead of rebuilding. The final numbers are baked into the scene builder.

Trade-off: contour lines cost four more texture taps per pixel inside the camera's view; measured with the debug readout (must stay at or above 66 fps).

**12. Boundary suppression (fix for "the filter disappears when I walk").** On the first device tests, moving around switched the whole view to the system's unfiltered passthrough. Locking the exposure gain did not stop it, which ruled out colour-map updates; the cause is the Guardian boundary: leaving the stationary boundary shows the system's own passthrough over the app. The app is meant to be worn outdoors, so it now asks the system not to show the boundary: `OVRProjectConfig.boundaryVisibilitySupport = Supported` (adds the `BOUNDARY_VISIBILITY` permission) and `OVRManager.shouldBoundaryVisibilityBeSuppressed = true`. The system may refuse; `FilterController` logs the system's answer. Walking outdoors with a filtered, single-colour view is a safety risk the user has accepted; no obstacle detection exists.

**13. Final tuned values (headset captures, 2026-12-02).** Matrix base: contrast 0.6, brightness -0.3, lift 1.0, exposure target 0.25 (arithmetic mean). Stipple: gain 2.2, dark cut 0.08, full density at 0.7, shading curve 1.3. Contour lines: gain 1.6, thresholds 0.12 to 0.3, width 1.5 camera pixels. Rain gain 0.6. Result: black background, glowing contours on objects and people, stipple on lit surfaces, quiet rain, as in the street and clock references; the face stipple of the AE reference is only partly reached (needs a face lit toward the camera).

## Revision 3 (2026-12-02): faces

After the tuning in revision 2 the user judged the global look right (black background, contour lines, sparse stipple on lit surfaces) and asked for one thing more: recognise the face and apply enhanced exposure to it, so the face can be seen clearly (reference: the AE face, a dense even green stipple). A device test showed why a global setting cannot do both: values dense enough for a face fill every bright object (bowl, plates) with a white mesh, and values that suit objects leave a face as a few dots.

**14. Face-aware enhancement, without a box.**
`PersonDetector` runs again for this filter (about 4 detections a second) but draws nothing (`showTargetBoxes = false`); it exposes the people's room-space boxes (`CopyTargets`). `MatrixRain` turns each box into a soft face ellipse with `FaceRegion.FromPersonBox` (pure, tested): the head at the top of the box, about half the box width wide, never taller than a quarter of the box, a third taller than wide; up to three faces. The shader gets the ellipses and computes a smooth mask (full inside 0.7 radius, zero beyond 1.25) so there is no visible outline. Inside the mask:
- exposure is multiplied (`_FaceGain`) and the stipple density curve is opened (dark cut 0.02, full density at 0.32, shading curve 0.8, cap 0.95), so a dim face reaches the density the AE reference has;
- contour lines are weakened (`_FaceLine` 0.5) and the falling rain is faded (`_FaceRain` 0.3), because both cut up the stipple that draws the face;
- everything else keeps the global look.
The detector finds bodies, not faces, so the ellipse is an estimate (the head at the top of the body box). A seated person, a raised arm, or a partly visible body can put it slightly off; `faceSize` in tune.json scales it. A dedicated face or head detector is the upgrade if this proves too rough.

**15. Person-aware enhancement is off by default (2026-12-02).** After the face and whole-body lift (decisions 14 and, below, the body lift with motion prediction) the user found the tracking odd and asked to cancel it for now. The Matrix filter therefore sets `detectPeople = false`: no detector runs, and the look is the global one. The code stays: `tune.json` `"people": 1` turns detection and the lift back on for experiments, and `faceSize` / `bodySize` set to 0 switch the lift off while detection runs. Known reasons it felt odd: the detector finds bodies, not faces (the face is an estimate at the top of the box), and its result is 0.2 to 0.5 s old, so the enhanced area trails a moving person even with velocity prediction.
