# Proposal

## Why

The Cuphead filter should turn **the picture the wearer sees** into a 1930s American studio cartoon, as one picture, without recognising anything. Two earlier designs were tried on a Quest 3 and set aside:

- `cartoon-object-redraw` (recognise things, draw cartoon characters over them): too slow (44 to 60 fps with six characters) and it cannot cover the real object. Code kept in the project, not enabled.
- `cuphead-painted-frame` (GPU painting: Kuwahara, pen lines, vintage palette): fast (72 fps) and calm, but it still reads as a painted photo.

The wearer's idea for the next step: take a camera frame, let a neural network turn **that whole frame** into a cartoon picture, show it, and when the head moves keep showing the latest cartoon picture and replace it when the next one is ready, so playback stays continuous.

## Spike result (2026-12-09, Quest 3, "candy" style network)

- The idea works end to end on the headset, offline: capture, network, picture drawn by the pose it was captured at, pen lines from the painted pass on top.
- **Cost is too high with this network**: about 340 to 460 ms per picture (about 2.5 pictures a second) and the render rate fell to **23 to 32 fps of 72** (the painted version holds 72).
- **Look**: real cartoon quality (flat colour blocks, thick ink), but the palette is rainbow-bright, not 1930s; the model is a generic art style.
- When the head moves the edges go dark: the picture was captured 0.4 s ago and there is no data beyond its field of view.

## What Changes

1. **Make the neural picture affordable**: fewer network layers per rendered frame and fewer pictures a second, with a hard goal of at least 66 fps; the render loop must never wait for the network.
2. **Vintage palette on the network's output**: map the neural colours through the five-tone vintage palette (plum, mauve brown, terracotta, tan, cream) so the picture is 1930s toned whatever the network's own style; keep the network's shapes and the sharp pen lines.
3. **Calm in time**: cross-fade between consecutive neural pictures so the update rate is not visible as flicker.
4. **A small model of our own** (the lasting fix for both speed and style): train a very small image-to-image style network on a 1930s style picture from public-domain 1928 to 1930 animation frames, with a licence that allows shipping it; replace the spike network without code changes (same input and output contract).
5. Keep offline, full view, no recognition, no auto exposure, as in the other Cuphead changes.

Out of scope: object recognition, character overlays, network use, diffusion models, shipping any network whose licence does not allow it.

## Capabilities

### New Capabilities
- `neural-frame`: asynchronous whole-picture neural cartoonisation shown by capture pose, with a vintage palette, for the Cuphead filter.

### Modified Capabilities
<!-- painted-frame: its pass stays as fallback and as the source of pen lines. -->

## Impact

- Code already in the branch: `NeuralStylizer` (Inference Engine worker, layers spread over frames, capture rotation kept with each result), `CupheadToon` (neural settings and publishing), overlay shader (reads the neural picture by its own rotation), scene builder (assigns the model). To do: palette mapping, cross-fade, load limits, model swap.
- Model: `Assets/Models/candy-9.onnx` (ONNX Model Zoo fast neural style, BSD-3-Clause, 6.7 MB, fixed 224 by 224 input in RGB 0..255, output the same size) is a spike model only.
- Performance budget: at least 66 fps with the network running; picture age (capture to display) as low as the budget allows.
- Privacy: frames only go to the GPU; nothing stored or sent; no network.
