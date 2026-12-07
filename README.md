# Floret

A Meta Quest 3 app that shows your real surroundings through the headset cameras with a live filter on top, a bit like a
phone camera filter but for the whole room. Made by Choked Broccoli Studio.

The first filter is a **surveillance-style HUD**: the whole view turns black and white, a red frame and data panels sit
over it, and people in view get a red target box with a label (`TARGET 001 / PERSON 89%`). A second filter turns the
view into a **Minecraft world**.

> Status: working MVP on a Quest 3. See [CHANGELOG.md](CHANGELOG.md) and [docs/test-notes.md](docs/test-notes.md).

## What it does

- **Immersive filtered view.** The middle of the view comes from the headset cameras (stereo, one camera per eye). The
  edges, which the cameras do not cover, come from the system passthrough with the same look. The camera picture fades
  into the edges, so there is no visible window.
- **Filters.** HUD (black and white, red frame, side panels, person boxes), Matrix, Minecraft (the real room rebuilt as 3D cubes from the headset depth, needs the scene permission) and Cuphead (a 1930s hand-drawn cartoon: cel fills, ink outlines, paper texture, film grain, 12 Hz boil). Switch with the right controller.
- **Person detection on the headset.** A small model (YOLO11n) runs a few times per second. Boxes are anchored in the
  room, smoothed, and keep the same id for the same person.
- **Privacy.** Camera frames are processed on the device only. They are never saved or sent anywhere, and the built app
  does not even have the network permission.
- **Permission handling.** Camera access is asked for at first launch. If you refuse, the app still works with the
  system passthrough and shows a short notice.

## Controls

| Control | Action |
| --- | --- |
| Right controller **A** | Next filter |
| Right controller **B** | Raw view on / off (to compare with the unfiltered picture) |
| Left controller **X** | Debug readout on / off (frame rate, camera frame age, camera state, detector state) |

The same numbers are written to the device log every few seconds (`[Floret] perf: ...`, `[Floret] detect: ...`).

## Requirements

- Meta Quest 3 (or Quest 3S) with **Horizon OS 74 or newer** (needed for camera access). Developed on OS 209.
- Unity **6000.0.85f2** with the Android build support module (IL2CPP, ARM64).
- Meta XR Core SDK and MR Utility Kit 209.0.0 (installed through the package manifest, Meta registry).
- USB cable with data support and Developer Mode on the headset.

## Build and run

1. Open the project in Unity 6000.0.85f2 and let the packages resolve.
2. Build the scene and the app from the command line (the editor must be closed):

   ```bash
   Unity -batchmode -quit -projectPath . -executeMethod Floret.EditorTools.FloretSceneBuilder.CreateMainScene
   Unity -batchmode -quit -projectPath . -executeMethod Floret.EditorTools.FloretSceneBuilder.BuildAndroid -floretApk Builds/Floret.apk
   ```

   `CreateMainScene` rebuilds `Assets/Scenes/Main.unity`, the filters and the HUD from code, so the scene can always be
   recreated. `BuildAndroid` sets the icon, regenerates the Android manifest, removes the network permission and makes a
   development build.

3. Install and start it on the headset:

   ```bash
   adb install -r Builds/Floret.apk
   adb shell monkey -p com.chokedbroccoli.floret -c android.intent.category.LAUNCHER 1
   adb logcat -s Unity:I | grep "\[Floret\]"
   ```

   Accept the camera permission in the headset the first time.

4. Run the unit tests:

   ```bash
   Unity -batchmode -projectPath . -runTests -testPlatform EditMode -testResults tests.xml
   ```

## Models

The Terminator filter needs two YOLO11 models that are **not in the repository** (exported locally, Ultralytics weights, AGPL-3.0):
`Assets/Models/yolo11n-seg-416.onnx` (people, animals and objects with silhouette masks) and `Assets/Models/yolo11n-pose-416.onnx`
(body joints for the wire grids and the face for the head analysis). Export them once, then regenerate the scene:

```
pip install ultralytics onnx onnxslim
yolo export model=yolo11n-seg.pt  format=onnx imgsz=416 opset=17 simplify=True
yolo export model=yolo11n-pose.pt format=onnx imgsz=416 opset=17 simplify=True
```

Copy the two `.onnx` files into `Assets/Models/` (renamed `yolo11n-seg-416.onnx` and `yolo11n-pose-416.onnx`), then run
`Floret.EditorTools.FloretSceneBuilder.CreateMainScene`. Without them the scene builder logs a warning and detection stays off.
`yolo11n-320.onnx` (older, boxes only) is no longer used.

## Project layout

```
Assets/
  Scripts/          Runtime: camera access, frame display, filters, HUD, person detection, debug readout
  Scripts/Core/     Pure logic with unit tests (filter selection, detection tracking)
  Shaders/          Camera feed, black-and-white filter, Minecraft world (depth cubes), Cuphead toon, letterbox for the model
  Editor/           Project setup, scene builder, Android build
  Models/           yolo11n-320.onnx (person detector)
  Tests/EditMode/   Unit tests
docs/               Camera access notes and test notes
openspec/           Specs, design and tasks for the change that built this MVP
```

## How it works (short)

- `CameraAccessGate` asks for the headset camera permission and reports the state.
- `CameraFrameDisplay` draws each eye's camera image on a quad placed from the camera intrinsics, and keeps it at the head
  pose of its frame so the picture does not swim when you turn.
- The filter shaders (`FloretFilterGray`, `FloretFilterMinecraft`) restyle the image; the system passthrough layer gets the
  same look through its colour map.
- `PersonDetector` runs the model a few layers per frame (so the frame rate holds), turns results into room-anchored boxes,
  and `DetectionTracker` keeps ids steady.

Details and decisions are in [openspec/changes/floret-quest3-passthrough-filter-mvp](openspec/changes/floret-quest3-passthrough-filter-mvp).

## Measured on a Quest 3

Indoor room, HUD filter with person detection on: 68 to 72 fps (target 72), camera frame age 24 to 54 ms, one detection run
150 to 256 ms. Full numbers and notes are in [docs/test-notes.md](docs/test-notes.md).

## Known limits

- The cameras see about 73 degrees; the display is about 110 degrees. The outer ring is the system passthrough with the
  same grey look, not per-pixel camera processing. The Minecraft filter covers the whole view with cubes; beyond the camera view they only use the average colour.
- Boxes trail a person who moves fast, because one detection takes 150 to 250 ms.
- Boxes are placed at the distance the camera picture is drawn at (1 m), so they can be slightly off for objects very
  near or far, when the head moves sideways.

## Licence notes

- The person model is Ultralytics YOLO11n, taken from Unity's `inference-engine-yolo` repository, under **GPL-3.0 / AGPL-3.0**.
  `Assets/Models/yolo11n-320.onnx` is that model with its fixed sizes changed to a 320 by 320 input. This is fine for
  development; before a store release, use a model whose licence allows it or get a commercial licence.
- Meta XR SDK packages are under Meta's own licence terms.
- The repository has no licence file yet. Add one before accepting outside contributions.
