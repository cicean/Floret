# Tasks

## 1. Version 1 (GPU painting, offline)

- [ ] 1.1 Shader `Hidden/Floret/PaintedFrame`: tensor, blur (H and V), anisotropic Kuwahara, ink and palette passes
- [ ] 1.2 `CupheadToon`: render textures, per-camera-frame pass chain, painted mode properties
- [ ] 1.3 Overlay shader painted mode: painted colour, wobbled ink, wash beyond the picture, camera-aware film vignette, opaque
- [ ] 1.4 Scene builder: paint material, overlay wiring, filter asset (no detection, fixed gain, edge rendering off, LUT kept as fallback)
- [ ] 1.5 Edit-mode tests green; scene regenerated; Quest build with no errors

## 2. Measure and judge on the headset

- [ ] 2.1 Cost: fps with the debug readout (66 target) and pass cost
- [ ] 2.2 Look: screenshots of rooms and objects; compare against the previous version
- [ ] 2.3 Calm: frame-difference measurement on a still scene (below 0.3%)
- [ ] 2.4 Corners and seam: wearer judges; adjust `_VigWidth`, wash, vignette
- [ ] 2.5 Tune ink width, Kuwahara radius, palette hue share

## 3. Optional later

- [ ] 3.1 Neural stylisation spike with licence-clear weights (own training on public-domain frames)
- [ ] 3.2 Depth-based ink for the whole field if corners still show a seam
- [ ] 3.3 README and CHANGELOG
