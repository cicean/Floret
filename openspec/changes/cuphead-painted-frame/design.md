# Design

## Context

Today (merged in #3 and refined on device) the system passthrough layer draws the whole field of view (3D colour LUT of five tones plus 1 px edges) and the overlay only adds film effects. It is calm and frame-free but the picture is still a posterised photo.

Hard facts from the device work on this filter (see `cuphead-filter` design revisions 2 and 3 and the project notes):
- The app reads only the left passthrough camera picture; its field of view is smaller than the display. Pixel processing exists only where the camera sees. The system passthrough layer is the only full-field source and offers only colour mapping and 1 px edges.
- Drawing detail from the camera picture only in the middle, next to a different looking surround, read as a framed patch (several variants). Giving both sides the same simple look worked; so did Minecraft's approach (coarse average colour beyond the camera view) and the HUD's frame at the edge.
- The project is in linear colour space: camera taps must be converted to display values; the overlay writes linear.
- Banded or noisy looks flicker when sensor noise flips pixels; fixed exposure and wide soft tone steps are required.
- `BuildAndroid` does not regenerate the scene; run `CreateMainScene` after builder changes.

## Research (2026-12-08): what can run offline on the headset

| Option | Offline on Quest 3 | Verdict |
|---|---|---|
| GPU painting filters (structure tensor, anisotropic Kuwahara, XDoG, palette) | Yes; real-time GPU video was the point of the 2009 paper | **Version 1** |
| Neural cartoonisation (CartoonGAN, AnimeGANv2, White-box cartoonization, fast style transfer) via the Inference Engine already in the project | Possible in principle; no headset speed data found (only desktop CPU numbers of seconds per image); styles are anime, not 1930s; frame-to-frame flicker is typical | Later spike only |
| AnimeGANv2 weights specifically | Generator about 8 MB (ONNX export 8.6 MB) | Licence is non-commercial; commercial use needs the author's authorisation; the ONNX export has no separate licence. Do not ship without clearing it |
| Own network trained on public-domain frames | Needs training and a speed test | Possible later; Steamboat Willie (1928) entered the US public domain on 2024-01-01 and The Skeleton Dance (1929) on 2025-01-01; trademarks and later character versions stay protected; the owner should confirm legal details |
| Diffusion models, cloud APIs | No (network or PC needed) | Excluded: the product is offline |

Sources: the AnimeGANv2 repository and its ONNX export on Hugging Face; Kyprianidis, Kang, Dollner: "Image and Video Abstraction by Anisotropic Kuwahara Filtering" (2009); public-domain coverage of the 2024 and 2025 releases (news sources, not legal advice).

## Decisions (version 1)

**1. No recognition, fixed exposure.** The Cuphead filter keeps `detectPeople = false` and `autoExposure = false` (fixed gain 1.6). Nothing in this change identifies objects, people or scenes.

**2. A render-texture pipeline at camera rate.** `CupheadToon` blits the camera texture through the painted-frame shader once per new camera frame (about 30 Hz), at about 450 by 340 (aspect of the camera). All render textures are linear and hold display values. Passes:
1. *Tensor*: Sobel on luminance gives (gx*gx, gx*gy, gy*gy).
2. *Blur* (horizontal, vertical): 5-tap Gaussian of the tensor.
3. *Anisotropic Kuwahara*: ellipse aligned to the smoothed tensor (axes grow with anisotropy), eight angular sectors with smooth weights, per sector weighted mean and variance, result = sum over sectors of mean times 1/(1 + (255*sigma)^q). Radius 3 to 4 px, q about 8.
4. *Ink and palette*: XDoG on the painted luminance (difference of two Gaussians, soft threshold), thickness scaled by a width factor; colour = palette tones by luminance with wide soft steps and a share of the scene hue (the same function and constants as `CupheadRamp` and `CupheadLut`). Output colour in RGB, ink in alpha.

**3. Overlay in painted mode** (the film-only mode stays for fallback). Per display pixel: one lookup of the camera picture position (capture pose and intrinsics, as before); colour from the painted texture; ink from the painted alpha sampled with a small stepped wobble (boil, 8 Hz); beyond the camera picture the colour is a wash (average of a few wide taps at the clamped border); a camera-aware film vignette darkens towards and beyond the picture's border (`_VigWidth`), so the corners fall into dark rounded film edges. Output is opaque over the whole view (alpha is the entering reveal), so no passthrough shows, and no frame between two different looks exists; the film layer (paper, scan lines, scratches, grain, dust) is composed on top as in the film-only mode. The passthrough LUT stays configured as the fallback while the camera is not ready.

**4. Calm in time.** Kuwahara and the soft palette steps remove most sensor noise; the wide tone steps (CupheadRamp.SoftStart 0.5) keep remaining noise from flipping bands; only the ink wobble and film layer move, in steps at 8 Hz. Verified with the frame-difference method on headset recordings.

**5. Corner treatment (answers "like the other filters").** HUD frames the edge of the view; Minecraft uses coarse average colour beyond the camera; here the equivalent is the wash plus the film-cel vignette. If a visible frame remains, the next steps are a wider vignette, or depth-based ink for the whole field (the headset depth covers more than the camera does, as the Minecraft filter shows); neither is part of version 1.

**6. Style mixing.** The look is a mix on purpose: rubber-hose-era thick wobbling ink, soft gouache washes and paper (backgrounds of early Disney and Fleischer shorts), cel-flat colour with a vintage palette, film grain, scratches and scan lines. Parameters are properties so the mix can be shifted. Original treatment only.

## Later spike (not version 1): neural stage

Load an ONNX cartoon network at about 256 px through the Inference Engine, 10 to 15 Hz, with temporal smoothing; measure ms, fps, flicker; only with weights whose licence allows shipping (own training on public-domain frames). Decision recorded here after the spike.

## Risks / Trade-offs

- Seam and corners: judged by the wearer in the headset; the vignette hides the camera border at the cost of darker corners.
- Kuwahara cost: radius, sector weights and texture size are properties; target below 3 ms per camera frame.
- "Painted photo" may not read as hand-drawn; ink thickness, palette and the later neural spike are the levers.
- The opaque overlay hides the real periphery (as Minecraft does); the corners are darker than the real room.
