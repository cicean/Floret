# Proposal

## Why

The Terminator HUD filter is done. The product plan's second look is "entering the Matrix": the surroundings turn green and fill with code. References: a 3 s clip of a green code tunnel, a 12 s clip (sparse single columns, the title card, then dense fine rain over a cyan-green scene) and an After Effects tutorial thumbnail of a real night street (scene darkened and tinted green, fine vertical code on walls and reflections, bright windows glowing yellow-green, people as silhouettes made of the same code).

Direction from the user, in two steps. First: mosaic glyphs and binary 0/1 are one effect; use both, chosen by the scene. Second, after the first device test (cast recording): the effect must apply to **everything in view, people included**, not only falling digits. The first version drew a rectangle of bright white 0/1 over each detected person, which read as a white box; that is dropped.

## What Changes

- One filter, **Matrix**, added to the filter list (the right controller A button already cycles filters; HUD stays the default).
- Look: green monochrome through the system passthrough layer for the whole field (uniform, always on, adaptive exposure), as learned from the Terminator filter.
- **Scene code**: everything the camera sees is drawn as code. A grid of glyph cells whose density and brightness follow the picture: bright objects (walls, lamps, windows, people) are many bright glyphs, dark areas are empty. Edges of objects are drawn with **0/1 digits**, flat surfaces with **mosaic glyphs**.
- **Falling rain** on top, fixed to the room's directions: bold mosaic columns in front, a finer dimmer layer of 0/1 behind, bolder over bright things.
- No person-specific drawing; person detection is off in this filter. People get the effect because every object does.
- Entering effect: code builds up column by column over about 2 s when the filter is selected.
- Out of scope: the title card, sound, drawing the code outside the camera's view (there only the green passthrough and the rain show).

## Capabilities

### New Capabilities
- `matrix-filter`: green look, scene code, falling rain, entering effect, switching.

### Modified Capabilities
<!-- None. The filter list and A-button switching exist in the MVP change (live-filter-rendering). -->

## Impact

- Code: new shader `Floret/MatrixRain`, `MatrixRain` component, `GreenRamp` (Core, tested), `RampKind` on `FilterDefinition`, `CameraFrameDisplay.LeftCamera`; edits to `FilterController` and `FloretSceneBuilder`.
- Performance: one full-view fragment pass; scene lookups only for cells that can show a glyph; no detection model running in this filter. Must hold 66 fps.
- Privacy: unchanged; the camera image reaches only the GPU shader, nothing is stored or sent.
