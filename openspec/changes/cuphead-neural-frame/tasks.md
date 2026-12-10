# Tasks

## 1. Spike (done)

- [x] 1.1 `NeuralStylizer`: Inference Engine worker, layers spread over frames, capture rotation kept with each result
- [x] 1.2 `CupheadToon`: runs it from the painted pass, publishes the neural picture and its rotation; overlay reads it by its own rotation; pen lines from the painted pass
- [x] 1.3 Model `candy-9.onnx` (BSD-3-Clause) loaded; fixed 224 x 224 input
- [x] 1.4 Measured on a Quest 3: 340 to 460 ms per picture, 23 to 32 fps; look is vivid, not 1930s

## 2. Make it affordable and 1930s

- [ ] 2.1 Load limits: layers per frame 1 to 2, runs per second 3 to 4; measure fps and picture age
- [ ] 2.2 Palette mapping of the neural output through the five-tone palette, with a hue share property
- [ ] 2.3 Cross-fade between consecutive neural pictures (two pictures, two rotations)
- [ ] 2.4 Measure: fps log (66 target), flicker (frame difference on a still scene), screenshots
- [ ] 2.5 Decision: keep the candy network as is, or go to our own small model

## 3. Own small model

- [ ] 3.1 Owner chooses the style picture(s) from public-domain 1928 to 1930 animation frames and confirms the legal side
- [x] 3.2 Training script `tools/style-train/train.py` (fast neural style, small width, fixed square input, RGB 0..255 in and out) and README; run it on the PC with a 12 GB GPU
- [ ] 3.3 Export to ONNX, load in the project, check operators with the Inference Engine 2.6
- [ ] 3.4 Swap the model (same contract), measure again, record source and licence in design.md

## 4. Finish

- [ ] 4.1 Fallback to the painted picture verified (no model, failed load)
- [ ] 4.2 README and CHANGELOG
- [ ] 4.3 Hand over for the wearer's feedback
