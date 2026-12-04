# Proposal

## Why

The product plan's fourth look is "the real world as a 1930s hand-drawn cartoon", in the style of the game Cuphead.

Reference: a 58 s clip of Cuphead footage (`D:\01Project\reference resource\vr filter plan source\茶杯头\d7ab22e2df2b6ce330c6e561b5b2e668.mp4`). Frames show the look clearly:

- thick, slightly uneven **black ink outlines** around every shape (characters, vines, chips, curtains, waves);
- **flat cel fills** with only two or three tones per object (a light tone, a shadow tone), not photographic gradients;
- a **warm, faded gouache palette** (cream, orange, teal, plum, olive, brick red), softly desaturated, never neon;
- **painted paper texture** on backgrounds, plus **film grain, dust specks, vertical scratches, brightness flicker** and a **dark vignette** that make it read as old film;
- the picture is **alive**: outlines and fills "boil" (re-drawn about 12 times a second), so even a still scene shimmers.

Request: the whole view (not just objects) is turned into this animated, textured cartoon look.

## What Changes

- **New filter "Cuphead"**, fourth in the list (HUD, Matrix, Minecraft, Cuphead), same switch button.
- **Full-view cartoon overlay**: an inside-out sphere around the head (the proven Matrix/Minecraft approach) reads the camera picture per pixel and redraws it as:
  1. **Cel fills**: the picture is flattened (a few blurred taps) and its brightness posterised into 3 to 4 flat bands; colour kept from the real scene but pulled to a faded vintage palette.
  2. **Ink outlines**: edge detection on brightness and colour gives black lines whose width and breaks vary with noise, so they look hand-inked.
  3. **Paper and gouache texture**: procedural brush/paper grain over the fills, stronger in flat areas.
  4. **Old film**: grain, dust, vertical scratches, flicker, vignette.
  5. **Boil**: the line wobble, texture and grain are re-seeded about 12 times a second.
- Outside the camera's view the system passthrough layer carries a matching sepia, low-saturation look, so the whole field of view is stylised and there is no visible edge.
- Entering effect: a short ink-wipe reveal (about 1.5 s).
- Everything is procedural: no texture, model or audio files are added.
- Out of scope: character replacement (cartoon characters or rubber-hose bodies), depth-based outlines (the depth permission is not needed), sound (stays silent for now; a ragtime/projector sound profile is a follow-up), eye-tracking.

## Capabilities

### New Capabilities
- `cuphead-filter`: cel fills, ink outlines, paper texture, old-film effects, boil, full view, switching.

### Modified Capabilities
<!-- None. The filter list grows by one entry; the existing switching requirement is unchanged. -->

## Impact

- Code: new shader `Floret/CupheadToon`, new component `CupheadToon` (camera image, capture pose and intrinsics to the shader, reveal, tune.json keys), scene builder entries (overlay prefab, material, `Assets/Filters/Cuphead.asset`, fourth slot in `FilterController.filters`), tests for any pure helper (boil clock).
- Reuses: `CameraFrameDisplay`, the Matrix/Minecraft scene lookup maths, `LiveTuning`, `FilterDefinition` periphery settings.
- Docs: README, CHANGELOG.
- Performance: one full-view fragment pass, about 9 camera taps (centre, four for flattening, four for edges) and cheap noise; must hold 66 fps (the Matrix pass is comparable).
- Privacy: unchanged: the camera image only reaches the GPU; nothing stored or sent. No new permission.
