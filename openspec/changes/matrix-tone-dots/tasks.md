# Tasks

Scope: Matrix filter only. Do not edit other filters' scripts, shaders, scenes, assets or specs. Proposal only: nothing below is started.

## 1. Tone and dots
- [ ] 1.1 Local contrast stretch of the passthrough luminance (blurred neighbourhood), shaping with `toneGamma`
- [ ] 1.2 Screen-pixel hash grid, dot drawn when `hash < tone`; Matrix green colour, no white
- [ ] 1.3 Dot cell size shrinking with distance to about one pixel

## 2. Where and blend
- [ ] 2.1 `miss` from invalid or unstable depth, `near` from distance; `wDots` smoothed in screen space
- [ ] 2.2 Multiply the surface code and strand weights by `1 - wDots`; keep structure lines unchanged
- [ ] 2.3 Tunables `dotGain`, `toneGamma`, `dotCell`, `dotNearA`, `dotNearB`, `dotContrast` in the existing table and `FloretMatrixRain.mat`

## 3. Device checks (Quest 3, phone-cast recording)
- [ ] 3.1 Person at 0.5, 1 and 1.5 m: face form readable, no code on the figure, no halo or box
- [ ] 3.2 Person moving: grain, not lag
- [ ] 3.3 Look for other areas without depth turning into dots (glass, black, shiny, far edges) and tune the `miss` rule
- [ ] 3.4 Dim room: dots not blotchy from sensor noise
- [ ] 3.5 Frame rate at least the surface look's target over 30 s with a person close

## 4. Docs
- [ ] 4.1 Update the `matrix-surface-rain` spec text on people ("ordinary objects") to point at this change once it is built
