# Proposal

## Why

The Cuphead filter (merged in #3) turns the view into a flat, posterised 1930s picture, but it still reads as *a photo with a colour grade and thin edge lines*. The wearer wants the whole view to look like **one painted frame of a 1930s animated cartoon**, as if the entire picture had been run through a cartoon "Photoshop" in one go: painted colour shapes, thick pen outlines, paper, the same look everywhere. An earlier plan (replace each recognised object with a drawn character) was dropped: per-object stickers fragment the picture, and the filter must not recognise anything.

This is an adjustment of the Cuphead filter; the filter keeps its name.

## Wearer's requirements (2026-12-08)

1. The product is **offline**: everything runs on the headset; no network, no cloud, no streaming.
2. **Full field of view**; the corners are treated like the other filters do (decorative frame and vignette in HUD, coarse average colour beyond the camera picture in Minecraft).
3. **The whole image becomes the animation look. No recognition**: no object, person or scene detection, and no auto exposure (fixed gain).
4. **Any American studio animation of the era may be a reference, and styles may be mixed.**
5. Build a first version.

## What Changes

- **Painted-frame pass on the camera picture**, one image-wide pipeline (no per-object logic), run once per camera frame into render textures:
  1. structure tensor (Sobel and Gaussian): local edge direction;
  2. anisotropic Kuwahara filter (Kyprianidis, Kang and Dollner 2009): textures merge into brush-stroke colour shapes that follow edges, edges stay sharp;
  3. the five-tone vintage palette (same function as the passthrough colour LUT: plum, mauve brown, terracotta, tan, cream; wide soft steps; scene hue kept);
  4. XDoG ink (Winnemoller 2012): thick, steady black pen lines from the painted result.
- **Full view with a film-cel frame.** The overlay sphere is opaque over the whole view. Inside the camera picture: painted colour and ink. Beyond it: a soft wash of the border colours that darkens into a vintage film-frame vignette tied to where the camera picture ends, so the picture seems to be one cel with dark rounded corners and no seam. Paper texture, scan lines, scratches, grain and dust (the existing film layer) lie over everything.
- Styles: free mixing of 1920s to 1940s American animation looks (rubber-hose ink, soft gouache backgrounds, Fleischer-style wobble, early Disney shorts, Cuphead itself); no characters, logos or recognisable trademarked designs are reproduced.
- Out of scope: any recognition, per-object characters, diffusion or cloud models, neural stylisation in this version (kept as an optional later spike, see the design).

## Capabilities

### New Capabilities
- `painted-frame`: whole-view painted cartoon look for the Cuphead filter.

### Modified Capabilities
<!-- cuphead-filter: the look is now produced by the painted-frame pass; its other requirements stay. -->

## Impact

- Code: shader `Hidden/Floret/PaintedFrame` (tensor, blur, Kuwahara, ink and palette passes); `CupheadToon` runs the pass chain per camera frame and feeds the result to the overlay shader; overlay shader gets a painted mode (colour, ink, wash, camera-aware vignette); scene builder wiring.
- Performance: the passes run at about 450 by 340 and at camera rate (30 Hz); per display pixel the overlay does a few taps. Must hold 66 fps.
- Privacy: camera images stay on the GPU, not stored or sent. No network use.
- Risk: the painted detail exists only where the camera sees; the film-frame vignette is the answer for the corners, and the wearer must judge it in the headset.
