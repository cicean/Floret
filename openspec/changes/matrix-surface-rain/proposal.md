# Proposal

## Why

The Matrix filter (`matrix-rain-filter`) draws falling code as a room-wide curtain of columns around the wearer, with a camera-brightness stipple and contour lines beneath. The direction from the user: the digital rain is **not a background curtain**. It is code that is **laid on the surfaces of everything the wearer sees**, running in the direction of each surface's texture, as in two reference images: [reference-corridor.webp](reference-corridor.webp) (a CG code corridor: how code is laid on surfaces) and [reference-street.webp](reference-street.webp) (an After Effects before/after of a wet night street: the base look, the real scene with the Matrix grade). It is a whole-scene effect: no object recognition, no per-object cut-outs.

Everything in this change is about the **Matrix filter only**. Other filters (HUD/Terminator, Minecraft, Cuphead, Pixel art) and their code, shaders, scenes and specs are not touched.

## Reference analysis (what the image shows)

1. **A CG corridor with no real scene.** Used only for how code is laid on surfaces (points 2 to 6), not for the base colour: see the second analysis below.
2. **Large planar surfaces carry the code.** The side walls are dense rows of tiny glyphs running along the wall, converging to the vanishing point; glyph size and row spacing shrink with distance (the code has a physical size on the wall). Short bright streaks (stream heads) sit in long dim rows.
3. **Direction follows the surface.** Walls seen obliquely: rows along the wall. The far wall and building faces: vertical columns. The floor: dashed streaks along the depth direction toward the vanishing point.
4. **3D structure is kept as thin glowing lines.** Window frames, door outline, panel borders, wall-floor creases and the building's silhouette against the far gap are drawn as clean contour lines. The far silhouette is a depth edge, not a picture edge.
5. **Hierarchy by area and facing.** Large, planar areas: clear, bold glyph rows (the rain is obvious). Narrow, oblique, small or ragged areas: weak code or only lines. Far surfaces: fine dots that fade out.
6. **Uneven light.** Brightness comes in patches and streaks, not evenly; some panels have a faint green fill with an outline (the doorway on the right).

## Required feel: code that flows over solid, three-dimensional surfaces

From the user: the code must feel like it **flows on surfaces that have volume**, not like a flat pattern stuck to the screen. Concretely: it is attached in 3D (parallax when the wearer moves, correct perspective foreshortening), it bends continuously over corners and curved shapes without seams, brightness follows the surface's angle (facing parts lit, grazing parts fading), the fine layer sits slightly behind the surface so depth is felt, near surfaces are bolder and far ones finer and dimmer, and creases and edges glow. This replaces the earlier assumption that flat, clipped rain is enough.

## Reference analysis 2: the real scene with the Matrix grade (reference-street)

1. **The base is the real scene, graded green.** Shop fronts, people, wet pavement and neon signs all stay visible in one green hue. Shadows are deep but not erased; the scene keeps its light and dark. This is the filter's existing green passthrough grade, and it stays.
2. **Code is laid over the scene, additively.** Glass shop fronts and facades carry fine vertical strands of digits hanging like curtains; the wet ground carries long bright streaks along the depth direction, like light reflections turned into code.
3. **Code strength follows light and surface.** Strongest on bright, large, reflective surfaces (lit windows, wet floor, around signs); almost none on dark areas and on people, who stay dark silhouettes against the lit background.
4. **Bright sources glow** (yellow-green bloom on windows and signs).
5. **Not everywhere.** Code sits on large planar surfaces with density varying with brightness; everything else is just the graded real picture.

Combined target: the real green-graded view as the base; code on large surfaces following their direction (corridor rules); bright and reflective surfaces bolder; people and dark clutter left as silhouettes; structure lines to keep the 3D shape.

## Reference analysis 3: the flow feel (opening of the clip `426d056e…mp4`, frames in [reference-opening-frames.png](reference-opening-frames.png))

The clip is the same code corridor, 1280x592 at 30 fps, 3.5 s; only the first about 0.45 s is clean (an ad overlay covers the rest), so the numbers below come from the first 15 frames.

1. **The code is stuck to the geometry; the camera moves through it.** Measured shift per frame: left wall 1.55 px left and 0.8 px up, right wall 1.60 px right and 0.9 px up (mirror images), far centre about 0, floor 0.4 px down. That is the pattern of a slow dolly forward: walls open outward from the vanishing point, the floor comes towards the viewer, the far end barely moves. No sliding of the code along the walls was found. So the "flowing" feeling comes mostly from perspective expansion and parallax of world-fixed code while moving, not from glyphs running along the surface.
2. **Shimmer on top.** Glyphs re-roll and short bright heads appear along the rows and columns (frame difference about a quarter of mean brightness, partly camera motion); heads are small, bright, with a soft glow and long dim tails. The rhythm is calm and steady, not frantic.
3. **Layers.** Rows of fine glyphs on the walls, a few brighter streak clusters, vertical strands on the far wall, dashed streaks on the floor radiating from the vanishing point; thin contour lines (far silhouette, door frame) stay constant while the code shimmers.

Consequence for the design: keep the code **world-fixed** so the wearer's own walking gives the corridor flow for free; add a **calm shimmer** (re-roll and travelling heads) rather than fast rain; tune speeds on device. Limit of this reference: one 0.45 s clean segment, so head speeds and re-roll rate are estimates, not measured values.

## Reference analysis 4: the original film, seeing the world as code (primary reference)

Source: the user's recording `Recording 2026-12-07 143101.mp4` (1306x692, 30 fps, 5 s). The first about 1.9 s is the film shot: a corridor ending in a doorway with three figures; after that a video-site pop-up covers the picture. Frames: [reference-film-frames.png](reference-film-frames.png), detail: [reference-film-doorway.png](reference-film-doorway.png). This is **what the filter should make the wearer feel: reality turned into the digital world.** Where it differs from the earlier references, this one wins.

1. **Vertical rain everywhere.** Side walls, far walls, ceiling: all carry vertical columns of code in perspective, whatever the wall's orientation (the CG corridor's horizontal rows on side walls is not this look). Only the floor differs: fine rows and streaks along the depth, with a bright reflection.
2. **Dense, layered, high contrast.** Measured on one frame: about 7 % near black gaps, 81 % mid green, 12 % bright, 2 % near white. Dark gaps between columns, columns of different brightness and width, near columns large and soft, far columns fine. Nearly the whole picture is code; the scene is rebuilt as code, not shown with some code over it.
3. **People are glowing code figures (reference only; dropped on the device, see "Decisions on the device").** The three figures are bright green bodies made of fine code with an edge glow and a halo, brighter than their surroundings and with shading that gives them volume. (This replaces the street reference's dark silhouettes.)
4. **Floating specks.** Sparse bright, whitish, soft glyph particles drift in the air at different depths (depth-of-field look). They give the space volume.
5. **Hanging strands.** Thin 3D things (the looping strands at upper left) are bright lines of code that follow their shape.
6. **Doorway pulls the eye.** The bright opening at the far end is the brightest and most detailed area.
7. **Motion.** The camera is static in this clip, so all motion is the code itself: columns stay in place, bright heads run down inside them and glyphs change; frame difference grows steadily (about 3 per 1 frame, 14 per 10 frames, 22 per 30 frames on a mean brightness of 49), so about half of the picture's pattern turns over in a second, while median flow is near zero. Estimate of head speed: several rows per second, consistent with the current rain (5 to 18 rows/s); only a coarse estimate from a 1.9 s clip.
8. **Entering.** The brief is a filter that makes the wearer enter the digital world: the real view should convert into this look, not just have rain added.

## What Changes

- **The base stays the real scene in the green grade** (as the filter already does). The code is added on top; it does not black out or redraw the room.
- **Code on all visible surfaces.** The filter measures the geometry of the view (depth), places a world-fixed glyph grid on each surface at a real-world cell size, and runs the code along the surface's texture direction: falling on facing walls, along the wall on side walls, along the depth direction on floor and ceiling.
- **Film look (from reference 4).** Vertical falling code on all vertical surfaces (not rows along walls); depth-direction streaks only on floor; dense coverage on large surfaces with strong contrast and dark gaps; people drawn as glowing code figures with edge glow and halo; sparse floating glyph specks with soft depth of field; thin 3D things (cables, rails, plant stems) as bright code strands; the brightest, most detailed area at the far opening if the geometry has one.
- **Entering the digital world.** Selecting the filter converts the view: code falls from above and surfaces turn into code as the rain passes over them (about 2.5 s), then settles into the steady look.
- **3D feel.** Code coordinates come from the measured surface point in world space (triplanar blend by the surface normal, so it wraps continuously over corners and curves), flow vectors are projected onto the local surface, shading follows the normal (facing lit, grazing fading, soft rim glow), the fine layer is offset behind the surface for parallax, and distance fades and shrinks the code.
- **Weaken or replace by lines.** Where a surface is small, oblique, noisy or not planar enough, or dark, the code fades; the surface then shows the graded real picture plus its contour lines. Large planar areas keep strong, obvious rain.
- **3D structure lines.** Contour lines from depth edges and creases (and the existing picture edges) keep the architecture readable. Lines stay full strength where code is weak.
- **No recognition needed.** The person detector's silhouettes are not used for the rain; no box or silhouette logic is added. (The existing face brightening stays as is.)
- **No older look.** The surface look is the only look. Without depth (permission denied, not ready yet) the filter draws nothing and shows a notice; on headsets other than Quest 3 / 3S it says so. `MatrixDeviceProfile` is the single place to add other hardware later.
- Out of scope: other filters; recognising objects; sound; a title card; drawing code outside the depth's field; a reconstructed mesh (the 3D feel comes from per-pixel depth and normals, not a mesh).

## Capabilities

### New Capabilities
<!-- None. -->

### Modified Capabilities
- `matrix-filter`: where the rain is drawn (on measured surfaces), its direction and scale, weak-surface behaviour, structure lines, fallback.

## Impact

- Code, Matrix only: `Floret/MatrixRain` shader (depth reconstruction, normals, surface grid, flow direction, planarity weight, depth and crease lines); `MatrixRain` component (enable and release the depth manager while the filter is active, scene permission, new tuning keys, depth-ready notice); Matrix overlay in the scene builder if needed. Reuses, without editing, the project's existing depth setup (package, OpenXR occlusion feature, `USE_SCENE` permission, `EnvironmentDepthManager` in the scene).
- Must leave the depth manager and permission state as the other filters expect when Matrix is left.
- Performance: depth taps per pixel (about 5 for normals plus lines) on a full-view pass; must hold 66 fps (Minecraft measured 72 with one depth tap, so budget exists but is unmeasured here).
- Offline: everything runs on the headset with no network. Geometry comes from the system's on-device depth; no model is added and nothing is downloaded or sent. The person detector is not used.
- Privacy: depth and camera images reach only GPU shaders; nothing stored or sent. The scene permission is requested (already used by another filter).

## Limitations (known before building)

1. **Depth is low resolution and noisy** (about 320 px wide per eye): normals jitter, edges swim, thin things (cables, chair legs, plates) flicker or vanish. Mitigations: normal azimuth snapped to steps with hysteresis, planarity weight, depth tap median.
2. **Range about 4 to 5 m.** Beyond it, no surface: no code, only the graded real picture. Outdoors, or a big hall, only the near ground and walls get code; the far vanishing-point detail of the reference is not reachable.
3. **Bad depth on glass, mirrors, screens, black or shiny surfaces and fast motion.** Holes or ghosts; people moving leave depth smear.
4. **Requires the scene permission** (`USE_SCENE`) and a supported device; the user must grant it once. Without it nothing is drawn and a notice asks for it.
5. **Normals are estimated, not a mesh.** Curved or cluttered surfaces (sofa, plants, people) have unstable orientation. Gentle curves wrap with the triplanar projection, but ragged ones are weakened to lines by design, and wrapped code can stretch where the normal changes fast. They will not look like the clean planes of the reference.
10. **The 3D feel is only as good as the depth.** Parallax of the offset layer and normal-based shading show every depth error (swimming, shimmer); smoothing trades stability against sharpness.
6. **Seams at plane changes.** Where the flow direction switches (wall to floor, wall corner) the glyph grid is discontinuous; a crease line is drawn on it to hide it.
7. **Grazing angles alias.** Cells shrink below a few pixels; they fade out into lines. Cell size has a floor on screen.
8. **Cost not yet measured** with depth plus lines plus rain in the same pass.
9. **Depth is aligned to the eyes, the camera picture to the left camera.** Brightness shading of the code uses the picture (inside the camera's narrower view only); outside it the code uses a flat brightness.

## Decisions taken from reference 4 (change these if wrong)

- Side walls: vertical falling code, not rows along the wall (`flowFacing` default 1; rows stay available as a tuning option).
- People: luminous code figures, not dark silhouettes. This needs the person detector's silhouette (its mask and box, already computed for the Terminator and faces) read-only from the Matrix side; a small accessor on `PersonDetector` is the only touch outside Matrix files, and changes nothing for other filters. If that is not wanted, people fall back to being surfaces like the rest (code from depth, brighter edge glow).
- The camera-brightness stipple becomes the faint shading underlay (kept for faces); the dense code carries the picture.

## Open questions for the user

- Should the camera-brightness stipple (the current look) stay as a faint shading underlay inside surfaces, or be dropped so only code and lines remain, as in the reference?
- Is a small read-only accessor on `PersonDetector` acceptable for the luminous people (see decisions above)?
- How much of the real room should still show through: nearly all code (film look) or a clearly readable room (street look)? Proposed: film density on large surfaces, `codeCap` default high, but never hiding the room's shapes.
- Is a first version without distant surfaces (range 4 to 5 m) acceptable?

## Decisions on the device (after trying it on a Quest 3)
- **One look, no fallback.** The surface look is the only look; the old room-wide rain, the backdrop rain and the floating white specks were removed. Without depth the filter draws nothing and shows a notice. Quest 3 and 3S only; `MatrixDeviceProfile` is the single place to add other hardware.
- **Depth range 7 m**, thin rings with no depth around objects are filled from neighbours (12 texels), and glancing surfaces are no longer faded out, so no large black areas remain.
- **Rain per column like the film:** each column has its own speed, loop length and a second stream; about a third of the columns run upward; now and then a glyph in a lit column flashes white.
- **Environment lines:** only the thin picture-edge contour lines; the thick depth-edge lines are off (`lineDepth`, `lineCrease` 0).
- **People and animals:** no recognition, no mask, no figure (see the requirement). Close up, any surface gets finer code (1 cm cells at arm's length, normal size beyond 2.6 m) and the camera picture shades the code slightly.
- **Not done:** a finer tone-dot layer to give faces volume (the existing dots can be strengthened with `stippleGain`, but it affects the whole picture); the triplanar wrap, azimuth hysteresis and wall-to-floor blending; the performance goal (about 55 to 61 fps measured, target 66 or more).

## Status: reverted on 2026-12-09

On the device the world-fixed surface grids made the code run diagonally towards the vanishing point on ceilings, floors and side walls, and change direction at corners. The user asked for the previous Matrix look back: columns vertical and rows horizontal on screen (a cylinder around the head). The Matrix scripts, shader, material and overlay prefab are restored to the state before this change; the spec and tasks stay as the record of what was tried. A surface look with screen-straight grids could be tried again as a separate change.
