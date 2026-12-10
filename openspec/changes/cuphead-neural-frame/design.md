# Design

## Architecture (built and verified in the spike)

```
camera frame (30 Hz) -> painted pass (448 x 336, display values)  -> pen lines (alpha), painted colour (fallback)
                      -> downscale to the network's size -> NeuralStylizer (async) -> neural picture + CAPTURE ROTATION
overlay shader (72 Hz): per pixel, direction -> lookup in the painted picture by the latest camera rotation (pen lines)
                                              -> lookup in the neural picture by ITS capture rotation (colour)
```
- The overlay already draws any camera-derived picture by the rotation it was captured at; that is the "time warp". The network may be slow: the picture stays glued to the room for head rotation.
- `NeuralStylizer.Run` is one run at a time; `ScheduleIterable` is stepped a few layers per rendered frame so rendering never waits for the whole network. The result carries the rotation of the frame it was computed from.
- The painted pass stays as fallback (no model, model failed to load) and as the source of the sharp pen lines.

## Measurements (2026-12-09, Quest 3)

| Setup | Render rate | Network time per picture |
|---|---|---|
| Painted pass only | 72 / 72 | none |
| Candy network, 224 x 224, 6 layers per frame, up to 8 runs per second | 23 to 32 / 72 | 340 to 460 ms, about 2.5 pictures per second |
| Cartoon characters (recognition + six character quads) | 44 to 60 / 72 | none |

The candy network is about 1.7 M parameters and 15.5 GFLOPs per picture. The recordings of the cast and the screen are limited to 30 fps and cannot show rates above that; the app's own log line (`perf: fps`, `neural: results, lastRun`) is the measurement.

## Decisions

**1. Budget first.** The goal is at least 66 fps with the network on. Levers, in order: layers per frame (6 down to 1 or 2), runs per second (8 down to 3 or 4), smaller input, smaller or half-precision network. The render loop never waits; if the network is late, the previous picture is shown.

**2. Palette on the output.** After the neural picture is read, its luminance is banded and coloured by the five-tone palette of `CupheadRamp` (same constants as the painted pass), with a share of the network's hue; the network keeps giving the shapes and tonal structure, the palette gives the 1930s colour. A property sets the share.

**3. Temporal calm.** Keep the previous and the new neural picture, each with its own capture rotation, and cross-fade over about 150 ms after every result. A flicker measurement (frames 0.1 s apart on a still scene) must stay below 0.3% as in `painted-frame`.

**4. Time-warp limits are accepted and softened.** Rotation is corrected exactly; walking and moving things lag by the picture age and ghost. Beyond the captured picture's field of view there is no data: the film-cel vignette and wash hide it (shorter picture age means less dark edge when the head turns).

**5. Own small model.** Fast neural style (perceptual losses, instance normalisation, Johnson et al.) is trained from a single style picture: use a frame of public-domain 1928 to 1930 American studio animation (Steamboat Willie 1928 entered the US public domain on 2024-01-01, The Skeleton Dance 1929 on 2025-01-01; trademarks and later character versions stay protected; the owner confirms the legal side). Target: at most a few hundred thousand parameters, a fixed small input (for example 160 x 120 or 128 x 96, a multiple of 4), RGB 0..255 in and out like the spike model so `NeuralStylizer` works unchanged, ONNX opset supported by the Inference Engine 2.6 (checked by loading it in the project). Needs a PC with a GPU for a few hours; COCO images as content data (as the ONNX Model Zoo models were trained).

**6. Licences.** Shipped networks must have a licence that allows shipping the app. Spike model: ONNX Model Zoo "candy-9", BSD-3-Clause. AnimeGANv2 and v3 are non-commercial (commercial use needs the author's authorisation letter) and are not shipped. Any model added later records its source and licence in this file.

**7. Status of the other designs.** `cartoon-object-redraw`: code (`ToonObjects`, `Floret/ToonObject`, `SquashStretch`, `ToonKit`, tests) stays in the project, not wired. `cuphead-painted-frame`: stays as the fallback and the pen-line source.

## Risks / Trade-offs

- Even a small network may cost too much beside rendering; the fallback is the painted pass at 72 fps.
- Picture age of several hundred ms: moving objects ghost; acceptable only for a calm look.
- Cross-fading two pictures with different rotations needs two lookups per pixel; cheap.
- Training needs a GPU machine and a style picture the owner chooses.
