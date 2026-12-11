# Design

## Approach

A per-pixel layer inside `Assets/Shaders/FloretMatrixRain.shader`, mixed with the existing surface look by a weight `wDots` in 0..1.

### Tone
- `L` = luminance of the passthrough sample at the pixel (the shader already samples it for the rain's brightness).
- Local contrast stretch: `Lc = saturate((L - lo) / (hi - lo))` where `lo` and `hi` come from a small blurred neighbourhood (a few taps at a coarse mip) so the face's own light and shade fill the range, not the room's.
- Shaping: `t = pow(Lc, toneGamma)` with `toneGamma` around 1.6, so mid-tones thin out and shadows go black.

### Dots
- Screen-pixel grid, cell `dotCell` (1 to 2 px). A hash of the cell gives `h` in 0..1.
- A dot is drawn when `h < t`. Colour is the Matrix green, with a little brightness from `t`; no white.
- Screen-fixed on purpose: a fixed grid under a moving picture gives grain, and costs no tracking.

### Where (`wDots`)
No recognition. Two cues, both from data the shader already has:
- `miss`: the depth is invalid or fails the stability check at the pixel (the hole-fill already finds invalid depth).
- `near`: `1 - smoothstep(nearA, nearB, dist)` with about 0.9 m to 1.4 m.
- `wDots = max(miss, near)`, smoothed in screen space over a few pixels so the boundary does not flicker.
- The surface code's weight is multiplied by `1 - wDots`, so there is no overlap.

### Tuning keys
`dotGain`, `toneGamma`, `dotCell`, `dotNearA`, `dotNearB`, `dotContrast` in the existing Tunables table, so they can be changed on the device through `tune.json`.

## Alternatives considered
- **Detect people and apply dots only to them.** Rejected: it brought lag and wrong detections earlier, and the user dropped detection.
- **World-fixed dots on the measured surface.** Not possible where depth is missing, which is the main case.
- **Depth-based shading for the face.** Not possible for the same reason.
- **Use the code glyphs with tone-driven size instead of dots.** Possible later; dots match the reference.

## Open questions
- Value of the near threshold, to be set on the device with a person at 0.5 to 1.5 m.
- Whether to also apply dots to near furniture, or only where depth is missing. Start with both and compare.
- Whether the contrast stretch needs temporal smoothing to avoid pumping.
