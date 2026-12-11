# Gap analysis: the filter on the headset against the film template (2026-12-10)

Measured on a **phone cast** of the headset (`evidence/phone-cast-2026-12-10.png`, 60 s, upright, what the wearer sees), compared frame by frame with the film `5327aa78…mp4`. Earlier checks used `adb screenrecord` of the headset's eye buffer, which is rolled and distorted; the cast is the reference from now on.

## 1. Outlines (objects and people)

| What the film does | What the app does | Evidence |
|---|---|---|
| One thin, continuous white line that follows the real edge of the thing (the man's jacket, the bike frame), smooth, no loops | The line wanders: it cuts corners, doubles back on itself and sits several percent of the object's size away from the edge, like a child's drawing | cast 5 s (person), 15 s, 40 s (person; at 50 s the whole line is left of the person); headset recording 45 s (a loop that is not an object) |
| Dashed only where the object is behind something | A whole outline turns dashed when another box overlaps its box (a laptop is dashed all round at 40 s of the headset recording) | headset recording 40 s |

Causes found in the code:
- The mask is 104 x 104 over a 416 px input: one mask texel is 4 input pixels, the nano segmentation model's mask is blobby at that size, and the line is the 0.5 level of a *bilinear* texture, so it follows the texel grid (steps and wobble).
- The line width is computed from screen-space derivatives of the mask value, which jump between texels and make the line break up and thicken.
- "Hidden" is decided from box overlap (`occluders`), not from the real silhouettes of the nearer objects.
- The contour is not smoothed over time: every detection (3 per second) gives a slightly different shape.

## 2. Latency of people

From the logs on the headset (`detect: … ms per run`): **305–325 ms** per detection with no person, **about 470 ms** with a person, **about 700–730 ms** while the pose model also runs (near body scan and head analysis). On top of that the box is drawn about 0.18 s ahead along its measured velocity. In the cast the outline of a walking person trails the person (50 s: the line is a body width to the left).
A first attempt to see whether the per-frame layer budget (`detectLayers`) is the limit gave **no usable result**: the timings followed whether a person was in view, not the setting. It needs a controlled test (a still scene, a still person, GPU frame times logged).

## 3. Magnified head and its mesh

| Film (40.4–47.3 s) | App (cast 30–55 s) |
|---|---|
| The mesh is built over the captured face: its outer edge follows the jaw and cheeks, the hole is the mouth, so it moves with the shape of the actual face | The mesh is one fixed ring (a "crescent") scaled into the rectangle; it does not follow the face. At 55 s it is roughly on the mouth, at 35 s it is just a ring on black |
| The magnified picture is sharp enough to see teeth | The magnified head at 3 m is a few dozen pixels, so it is a blur |

## 4. The searching grid and cross (new, not in the app at all)

Film 59.4–60.2 s (`evidence/film-search-grid-59.4-60.2s.png`):
- A **grid grows** from a small patch (59.4 s) to about 12 x 11 cells (59.7 s) and then stays.
- A **bright horizontal line and a bright vertical line move inside the grid**, jumping to a new place about every 0.1 s: the cross that scans.
- A **translucent grey disc with a thin cross** (the search reticle, about 12 % of the view width) jumps to a new place about every 0.25 s.
- Text: `TARGET NOT ACQUIRED` and `SCAN MODE 34303 73477 23922 56435 34593` top right, `SEARCH MODE ■` bottom left.
The app has a static grid at the top right, no growth, no scanning lines, no reticle, no search caption.

## 5. Smaller things seen in the cast

- Text overlaps: the `ANALYSIS:` table sits on top of the standing `CRITERIA` page (10 s, 15 s, 20 s).
- Nothing is scanned when the camera looks at things the model does not know (a cardboard box for 35 s): the filter looks idle. The film's search mode (section 4) is exactly what it shows when nothing is acquired.
- The magnified head and the person's outline are good enough in layout; the remaining gaps are shape quality and timing, not structure.

## 6. Colour (measured 2026-12-10, review round 2)

Method: frames of the film and of the phone cast were decoded in the browser; pixels were bucketed into the picture's mid-tones (brightness above black, not white), near-white (lines, frames), and pale cyan (text, mesh), and each bucket's mean colour taken.

| | Film (7 moments) | App (5 moments of the cast) | Gap |
|---|---|---|---|
| Picture mid-tones, mean R G B | about 130 37 35 | about 114 14 37 | green is a third of blue in the app, equal in the film |
| Hue of the mid-tones | 0 to +8 degrees (pure red, slightly warm) | **-10 to -16 degrees (crimson / magenta)** | 10 to 24 degrees off |
| Saturation | 0.68 to 0.83 | 0.82 to 0.90 | too strong |
| Main text and tables | **pale cyan-grey, about 168 198 193** (also 184 210 228 on the profile pages) | white-mint (0.86 1 0.94 = about 219 255 240) | much brighter and whiter than the film |
| Outlines, frames, grids | **warm white, about 240 232 228** | white 245 240 239 | close |
| Mesh and thin grids on black | light cyan, about 160 185 191 | light cyan, 143 181 184 | close |

So the picture is the wrong red (too much blue, too little green) and the text is too bright and too white.

## 7. Jitter of the outline

In the cast the outline of a person who stands still changes shape from detection to detection (3 per second), so the line shimmers; when the person walks it also lags. The cause is that each detection's mask is traced on its own, with nothing carried over (decision 1, step 4 of the design addresses it). Acceptance is measured: for a still target the contour must not move by more than 0.3 % of the box size between two consecutive frames of the cast.

## 8. What the analysis is for (user's framing, 2026-12-10)

"Think of yourself as an AI and the headset as your vision": a close look at a face is for seeing whether the person is speaking, their expression and movements, and for looking them up in a database to check who they are (made up, but it has to feel like that). The app's head analysis stops at a mesh; the film continues with image enhancement and a database match (25–27.5 s: `IMAGE ENHANCE`, `MATCH CRITERIA`, `PERCENTAGE MATCH`, `IDENT POSITIVE`, `TARGET ACQUIRED`). That part was out of scope before; it is in scope now.
