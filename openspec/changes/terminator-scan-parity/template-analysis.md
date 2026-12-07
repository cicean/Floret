# Template analysis: what the reference videos actually contain

This file is the evidence for the proposal. It was made by stepping through every MP4 in
`D:\01Project\reference resource\vr filter plan source\terminater hud\` frame by frame (0.1–2.5 s steps).
Time codes are seconds into the clip.

## 1. The four files

| File | What it is | Used as |
|---|---|---|
| `5327aa789e0ebe6d455ca435dcc1c57a.mp4` (73.7 s, 960x448) | **The only film template**: the T-800 vision shots of Terminator 2 | The template to match |
| `28e0f03749404bbe74ea827f8f7cd504.mp4` | A headset recording of **our own earlier build**: person target box with zoom crop, criteria table, compass, grid | Baseline of what the app does today; not a template |
| `394fbac90c41919bc338f91da66c68bc.mp4` | Headset recording of our earlier build scanning a room (number columns, `SCAN LEVEL`, compass) | Baseline |
| `bb6f9e79e63ff51ec3e3ea28d1a5c02c.mp4` | Headset recording of our earlier build; ends on a person with a faint zoom box | Baseline |

So all template requirements below come from `5327aa78…`. The other three show where the app was, not where it should go.

## 2. Timeline of the film template

| Time | What the screen shows | Feature class |
|---|---|---|
| 0–3 | Wide shot of motorcycles and a sedan. Number columns, `SCAN MODE 03958`, `ACQUIRE TRANSPORT PRIORITY`, a small grid | Environment pages |
| 3–8 | Objects scanned **one after another** (bikes, sedan, bikes): `VISUAL:` label, white contour traced in a fraction of a second, name types in, `ANALYSIS: MATCH:` table fills, `ASSESS: SUITABLE`, next object. Solid contour where visible, dashed where hidden | **Object scan** |
| 8–13 | Sign (`THE CORRAL`), door: pages `SCAN MODE COMPLETE`, `ALL DEFENSE SYSTEMS`, `CHECKSUM`, `TRACKING MODE`, compass and grid | Environment pages |
| 15–16.5 | Bar: `PROBABILITY .87 / SCAN FOR ALTERNATIVE / LEVEL 563`, `SCAN MODE 43894 SIZE ASSESSMENT`, `ANALYSIS` table, `INITIAL MATCH SUITABLE` | Environment pages |
| **16.4–19** | **Person at medium distance**: `VISUAL: MALE HT 0601 WT 0212 ENDOMORPH`; at 17.5 s a thin white silhouette of the whole body; `MATCH PROBABILITY .99 / PROCEED TO LEVEL 480 SCAN`. The view tilts **down the body: face, torso, legs** | **Living, near: full-body scan** |
| **19.6–23** | Legs/torso close up. Pages `DEGREE ABSOLUTE`, `CHECKSUM 538904`, `EXTRAPOLATION LEVEL 230 B54`, `GRID PRECISION MODE 45854 223`, `Z-BUFFER 52903 ACCURACY MODE`, `ALL MEASUREMENTS SET LEVEL 3343 TOLERANCE`. `CRITERIA:` body table fills row by row (`HGHT WGHT NECK SHLD BACK INSM SLEV CHST COLR BICP TRIC QUAD THGH`). **Warped wire grids are laid over the body parts**: both knees (19.6–21.6), the arms, the whole jacket/torso (22.0–22.4), a band over the face (22.8). `AUTO SET LINE MODE 5892 TCB`, `LEVEL 586 SCAN` | **Living, near: grid meshes on body parts** |
| 24.4 | `ASSESSMENT COMPLETE / FIT PROBABILITY 0.99 / RESET TO ACQUISITION / PRIORITY OVERRIDE`, `MATCH ■` | Living: result page |
| 24.8–27.6 | Thermal-style bike rider, `TRACKING:` / `SCAN LEVELS:` columns; **compass rose (N NE E SE S SW W NW) at the top right, the cross spinning**; face crop resolves from big pixels (`IMAGE ENHANCE`, `SEQUENCERS`), `IDENT POSITIVE`, `TARGET ACQUIRED`, `MATCH CRITERIA … PERCENTAGE MATCH 99.45036 PROBABLE` | Identification (optional) |
| 27.5–31 | Road drive: compass, `IMAGE ENHANCE`, `LEVEL 3289 FSD MODE`, a square cursor `■` | Environment pages |
| 32–38 | Diagnostic overlay (`CYBERDYNE SYSTEMS SERIES 800 MODEL 101`, `PORT OPEN`, `DIAGNOSTIC`) | Out of scope |
| **40–46** | **Person far away, moving** (a man on a phone): compass top left, grid top right. `MOTION SELECT ■`: a white zoom rectangle jumps onto the **head**. The rectangle grows (**magnification**), caption `ANALYSIS ■`, a `✱` marker bottom left. A **triangle mesh builds over the mouth and jaw** from the chin round to the lips (42.1–43.6 s) while `MAGNIFICATION:` numbers sit on top and `PROCESSING`, `RESOLUTION` columns appear at the right. Last frame: the mesh alone on black | **Living, far, moving: head zoom + analysis** |
| 47–60 | Crosshair circle on vehicles and fire, `HUMAN CASUALTIES: 0.0 ■`, `THREAT ASSESSMENT ■`, `SEARCH MODE ■`, `TARGET NOT ACQUIRED` | Tactical (out of scope v1) |
| 62–70 | Circuit board pages (`REROUTE`, `ALTERNATE POWER`, `SYSTEMS FAILURE`) | Out of scope |

## 3. Recurring elements (the vocabulary of the template)

1. **Pages, not a static HUD**: text blocks appear at different places, type in, refresh numbers, are replaced.
2. **Compass rose** with N NE E SE S SW W NW; the cross and its needle **move**.
3. **`✱` marker** at the lower-left edge, which changes shape while analysis runs, and **`■` cursor** blinking after captions (`ANALYSIS ■`, `MATCH ■`, `SEARCH MODE ■`).
4. **Thin grid reticle** at the top right (static, appears on pages).
5. **Asterisk rule** under headings (`CODE:`, `CRITERIA:`).
6. **Object scan**: sequential, contour traced, dashed where hidden.
7. **Living thing scan**: three different presentations depending on the situation (silhouette + full-body sweep + grid meshes; head zoom + triangle mesh; identification).
8. White text with a mint tint, wide bold caps, no panels.

## 4. What the app does today (checked on a Quest 3 recording, 2026-12-06)

| Element | State |
|---|---|
| Red look, no frame, text style | Done |
| Pages with typewriter reveal, number tables, `CRITERIA`, `ANALYSIS` | Done (generic, fixed vocabulary) |
| Compass rose | Present but static; the cross does not move |
| `✱` marker, blinking `■` cursor | Missing |
| Grid reticle | Present |
| Object scan (sequential, contour, dashed) | Done in this session: segmentation model, queue, pen trace. Alignment improved; coverage limited to the COCO classes the model knows; order is nearest-neighbour, not centre-outward |
| Person: zoom box with head crop, criteria table | Present (rectangle + crop) |
| Person: silhouette outline, full-body sweep, grid meshes on limbs | **Missing** |
| Far moving person: `MOTION SELECT` → magnify head → triangle mesh analysis | **Missing** (only a static zoom box) |
| Animals | Detected (cat, dog, horse, sheep, cow, bear) but presented as people-group boxes only |
| Identification pages | Missing (optional) |
| Tactical crosshair | Missing (out of scope) |
| Typing sound | Done |

## 5. Similarity rubric used in the proposal

The goal is "60–80 % like the template". To make that measurable the template is split into ten scored elements (weights sum to 100). Each is judged on-device by recording the headset and comparing with the film frames.

| # | Element | Weight | Today | After this change |
|---|---|---|---|---|
| 1 | Red look, text style, no panels | 10 | 9 | 9 |
| 2 | Pages with typing and refreshing numbers | 10 | 7 | 8 |
| 3 | Compass with moving cross, `✱`, blinking `■` | 8 | 2 | 7 |
| 4 | Object scan: sequential, contour, dashed hidden parts | 15 | 7 | 10 |
| 5 | Scan order from the screen centre outward | 5 | 2 | 5 |
| 6 | Near living thing: silhouette outline + top-to-bottom sweep | 12 | 1 | 9 |
| 7 | Near living thing: grid meshes on body parts + body text pages | 12 | 0 | 8 |
| 8 | Far moving living thing: head zoom, magnification, analysis | 13 | 3 | 10 |
| 9 | Head mesh (triangle mesh built over the face region) | 10 | 0 | 6 |
| 10 | Identification / tactical pages | 5 | 0 | 0 (out of scope) |
| | **Total** | 100 | **31** | **72** |

These are judgements, not measurements. The "after" column is what the design below is expected to reach, assuming the open questions are answered as recommended.
