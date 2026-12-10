# Train the small Cuphead style network

Replaces `Assets/Models/candy-9.onnx` (spike model: 23 to 32 fps and rainbow colours on a Quest 3). Goal: a network that is much cheaper (at least ten times fewer operations) and 1930s in colour. Part of `openspec/changes/cuphead-neural-frame` (tasks 3.x). Written for a PC with a GPU (12 GB is plenty).

## What to prepare

1. **Style picture(s)**: one or a few frames from public-domain 1928 to 1930 American studio animation, flat colours and thick ink (for example the opening of *Steamboat Willie* 1928, *The Skeleton Dance* 1929; the US public-domain status applies to the films, not to later trademarks). The owner confirms the legal side. Crop to a typical scene frame, about 640 px wide. Put the file at `tools/style-train/style.png` (not committed if it is large).
2. **Content images**: any set of ordinary photos (COCO `train2017`, 118 k photos, is the usual one; a few thousand is enough to try). Indoor scenes help.
3. `pip install torch torchvision pillow onnx` (a CUDA build of torch).

## Run

```
python train.py --style style.png --content D:/coco/train2017 --out cuphead_small.onnx
```

It prints the parameter count and the losses, and exports the ONNX every 2000 iterations. About 1 to 3 hours for 20 000 iterations on a 12 GB card. Look at a result before going on:

```
python -c "import onnxruntime as o,numpy as n;from PIL import Image;s=o.InferenceSession('cuphead_small.onnx');x=n.asarray(Image.open('test.jpg').convert('RGB').resize((160,160)),'float32').transpose(2,0,1)[None];Image.fromarray(s.run(None,{'input':x})[0][0].transpose(1,2,0).astype('uint8')).save('out.png')"
```

Tuning: `--style-weight` higher means more style and less photo (1e5 is the start; try 3e4 to 3e5); `--width 16 --res 3` is the small size, `--width 24` if the look is too poor and the headset has room; `--size 128` is cheaper still.

## Contract with the app

Input `input` 1 x 3 x H x W float, RGB 0..255; output the same shape, RGB 0..255 (scaling is inside the model); H and W fixed (square: the app squeezes the 4:3 camera picture into it and reads it back with the same uv). Only operators the Unity Inference Engine 2.6 supports (convolution, instance normalisation, ReLU, nearest resize, add, clamp: all fine).

## Put it into the app

1. Copy the file to `Assets/Models/cuphead_small.onnx`.
2. In `Assets/Editor/FloretSceneBuilder.cs` change the model path from `candy-9.onnx` to the new file; in `CupheadToon` set `neuralWidth` to the export size (square) if it is not 224.
3. Regenerate the scene (`CreateMainScene`), build, install, and read the log: `[Floret] neural: results=.. lastRun=.. ms` and `perf: fps`. Goal: at least 66 fps and `lastRun` far below 340 ms.
4. Record the style picture source and the licence in `openspec/changes/cuphead-neural-frame/design.md` and tick tasks 3.x.

Trained weights are yours (the style picture and the VGG16 weights used for the loss do not end up in the shipped model; the content photos' licence is irrelevant to the output model, but record the dataset used).
